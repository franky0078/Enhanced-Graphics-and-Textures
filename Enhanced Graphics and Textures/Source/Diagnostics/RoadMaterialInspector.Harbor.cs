using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Game.Prefabs;
using Game.Rendering;
using Unity.Entities;
using UnityEngine;

namespace Advanced_Graphics
{
    // Harbor survey: materials of harbor meshes plus all lane decals.
    public partial class RoadMaterialInspector
    {
        private sealed class HarborUse
        {
            internal readonly HashSet<string> Meshes = new HashSet<string>(StringComparer.Ordinal);
            internal readonly HashSet<string> Surfaces = new HashSet<string>(StringComparer.Ordinal);
            internal int Batches;
        }

        private static bool IsHarborName(string name) => name != null && name.IndexOf("Harbor", StringComparison.OrdinalIgnoreCase) >= 0;

        private static void ExportHarborMaterials(string folder, BatchManagerSystem batchManager, PrefabSystem prefabSystem,
            PropertyInfo meshProperty, PropertyInfo surfaceProperty)
        {
            string harborFolder = Path.Combine(folder, "Harbor");
            Directory.CreateDirectory(harborFolder);
            var harbor = new Dictionary<Material, HarborUse>();
            var decals = new Dictionary<string, HarborUse>(StringComparer.Ordinal);

            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
                if (material != null && IsHarborName(material.name) && !harbor.ContainsKey(material)) harbor[material] = new HarborUse();

            if (batchManager != null)
            {
                var batches = batchManager.GetManagedBatches();
                for (int i = 0; i < batches.BatchCount; i++)
                {
                    if (!(batches.GetBatch(i) is CustomBatch batch)) continue;
                    var material = batch.loadedMaterial ?? batch.material;
                    if (material == null || material.shader == null) continue;
                    string mesh = prefabSystem != null && ReadProperty(meshProperty, batch) is Entity entity && entity != Entity.Null
                        ? MeshPrefabName(prefabSystem, entity) : "";
                    string surface = AssetName(ReadProperty(surfaceProperty, batch));
                    if (IsHarborName(material.name) || IsHarborName(mesh) || IsHarborName(surface))
                    {
                        if (!harbor.TryGetValue(material, out var use)) harbor[material] = use = new HarborUse();
                        AddUse(use, mesh, surface);
                    }
                    // All decals, so harbor lanes show up under any name.
                    if (material.shader.name.StartsWith("BH/Decals/", StringComparison.Ordinal))
                    {
                        var map = material.HasProperty("_BaseColorMap") ? material.GetTexture("_BaseColorMap") : null;
                        string key = material.shader.name + " | " + (map != null ? map.name : "<no _BaseColorMap>") + " | " + material.name;
                        if (!decals.TryGetValue(key, out var use)) decals[key] = use = new HarborUse();
                        AddUse(use, mesh, surface);
                    }
                }
            }

            var report = new StringBuilder("Enhanced Graphics and Textures – harbor road materials\n");
            report.AppendLine("Materials whose name, mesh prefab or surface asset contains \"Harbor\". Textures exported as PNG.\n");
            var exported = new HashSet<Texture>();
            int images = 0, index = 0;
            foreach (var pair in harbor)
            {
                var material = pair.Key;
                var use = pair.Value;
                if (material == null || material.shader == null) continue;
                string label = "H" + (++index).ToString("00");
                report.AppendLine(label + ": " + material.name + " | shader: " + material.shader.name + " | queue: " + material.renderQueue);
                report.AppendLine("  Keywords: " + string.Join(", ", material.shaderKeywords));
                report.AppendLine("  Batches: " + use.Batches + " | Meshes: " + string.Join(", ", use.Meshes) + " | Surfaces: " + string.Join(", ", use.Surfaces));
                for (int i = 0; i < material.shader.GetPropertyCount(); i++)
                {
                    string property = material.shader.GetPropertyName(i);
                    string kind = material.shader.GetPropertyType(i).ToString();
                    if (kind == "Float" || kind == "Range") report.AppendLine("  " + property + " = " + material.GetFloat(property));
                    else if (kind == "Color" || kind == "Vector") report.AppendLine("  " + property + " = " + material.GetVector(property));
                }
                foreach (var slot in material.GetTexturePropertyNames())
                {
                    var texture = material.GetTexture(slot);
                    if (texture == null) continue;
                    report.AppendLine("  " + slot + " = " + TextureLabel(texture) + " scale=" + material.GetTextureScale(slot) + " offset=" + material.GetTextureOffset(slot));
                    if (images >= 48 || !exported.Add(texture) || texture.width > 4096 || texture.height > 4096) continue;
                    string path = Path.Combine(harborFolder, label + "_" + slot.TrimStart('_') + ".png");
                    try { SaveTexture(texture, path); images++; report.AppendLine("    Exported: " + Path.GetFileName(path)); }
                    catch (Exception ex) { report.AppendLine("    Export failed: " + ex.Message); }
                }
                report.AppendLine();
            }

            report.AppendLine("All decal materials (shader | _BaseColorMap | material):");
            foreach (var pair in decals)
                report.AppendLine("  " + pair.Key + " | batches " + pair.Value.Batches + " | meshes: " + string.Join(", ", Limit(pair.Value.Meshes, 6)) +
                    (pair.Value.Surfaces.Count > 0 ? " | surfaces: " + string.Join(", ", Limit(pair.Value.Surfaces, 3)) : ""));

            File.WriteAllText(Path.Combine(harborFolder, "HarborMaterials.txt"), report.ToString(), Encoding.UTF8);
            Mod.log.Info("Harbor survey: " + harbor.Count + " materials, " + decals.Count + " decal materials, " + images + " textures in " + harborFolder);
        }

        private static void AddUse(HarborUse use, string mesh, string surface)
        {
            use.Batches++;
            if (mesh.Length > 0 && use.Meshes.Count < 30) use.Meshes.Add(mesh);
            if (surface.Length > 0 && use.Surfaces.Count < 10) use.Surfaces.Add(surface);
        }

        private static IEnumerable<string> Limit(HashSet<string> values, int count)
        {
            foreach (var value in values)
            {
                if (count-- <= 0) yield break;
                yield return value;
            }
        }
    }
}

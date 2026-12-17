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
    // Lists every worldspace net surface with its meshes; unknown ones are exported as PNG.
    public partial class RoadMaterialInspector
    {
        private sealed class NetSurfaceInfo
        {
            internal string Albedo, Normal, Mask, UvScale, Shader;
            internal readonly HashSet<string> Materials = new HashSet<string>(StringComparer.Ordinal);
            internal readonly HashSet<string> Surfaces = new HashSet<string>(StringComparer.Ordinal);
            internal readonly HashSet<string> Meshes = new HashSet<string>(StringComparer.Ordinal);
            internal int Batches;
            internal Texture AlbedoTexture, NormalTexture;
        }

        private void ExportNetSurfaces()
        {
            string folder = Path.Combine(TextureStorage.DataRoot, "Diagnostics", "NetSurfaces");
            Directory.CreateDirectory(folder);
            var surfaces = new Dictionary<string, NetSurfaceInfo>(StringComparer.Ordinal);
            var byMaterial = new Dictionary<Material, NetSurfaceInfo>();

            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                var info = ReadNetSurface(material, surfaces);
                if (info != null) byMaterial[material] = info;
            }

            var batchManager = World.GetExistingSystemManaged<BatchManagerSystem>();
            var prefabSystem = World.GetExistingSystemManaged<PrefabSystem>();
            var meshProperty = BatchProperty("sourceMeshEntity");
            var surfaceProperty = BatchProperty("sourceSurface");
            if (batchManager != null)
            {
                var batches = batchManager.GetManagedBatches();
                for (int i = 0; i < batches.BatchCount; i++)
                {
                    if (!(batches.GetBatch(i) is CustomBatch batch)) continue;
                    var material = batch.loadedMaterial ?? batch.material;
                    if (material == null) continue;
                    if (!byMaterial.TryGetValue(material, out var info))
                    {
                        info = ReadNetSurface(material, surfaces);
                        if (info == null) continue;
                        byMaterial[material] = info;
                    }
                    info.Batches++;
                    string surface = AssetName(ReadProperty(surfaceProperty, batch));
                    if (surface.Length > 0) info.Surfaces.Add(surface);
                    if (prefabSystem != null && ReadProperty(meshProperty, batch) is Entity mesh && mesh != Entity.Null && info.Meshes.Count < 40)
                    {
                        string meshName = MeshPrefabName(prefabSystem, mesh);
                        if (meshName.Length > 0) info.Meshes.Add(meshName);
                    }
                }
            }

            var report = new StringBuilder("Enhanced Graphics and Textures – net surfaces\n");
            report.AppendLine("All materials with a worldspace surface texture. [known] = already handled by the mod.\n");
            int images = 0;
            foreach (var info in surfaces.Values)
            {
                bool known = IsKnownSurface(info.Albedo);
                report.AppendLine((known ? "[known] " : "[NEW]   ") + info.Albedo);
                report.AppendLine("  Normal: " + info.Normal + " | Mask: " + info.Mask + " | UV scale: " + info.UvScale + " | Shader: " + info.Shader);
                report.AppendLine("  Materials: " + string.Join(", ", info.Materials));
                if (info.Surfaces.Count > 0) report.AppendLine("  Surface assets: " + string.Join(", ", info.Surfaces));
                report.AppendLine("  Batches: " + info.Batches + (info.Meshes.Count > 0 ? " | Meshes: " + string.Join(", ", info.Meshes) : ""));
                if (!known && images < 24)
                {
                    string label = SafeFileName(info.Albedo);
                    images += SaveSurfaceTexture(info.AlbedoTexture, Path.Combine(folder, label + "_Color.png"), report);
                    images += SaveSurfaceTexture(info.NormalTexture, Path.Combine(folder, label + "_Normal.png"), report);
                }
                report.AppendLine();
            }
            File.WriteAllText(Path.Combine(folder, "NetSurfaces.txt"), report.ToString(), Encoding.UTF8);
            Mod.log.Info("Net surface survey: " + surfaces.Count + " surfaces, " + images + " textures in " + folder);
            ExportHarborMaterials(folder, batchManager, prefabSystem, meshProperty, surfaceProperty);
        }

        private static NetSurfaceInfo ReadNetSurface(Material material, Dictionary<string, NetSurfaceInfo> surfaces)
        {
            if (material == null || material.shader == null || !material.HasProperty("_WorldspaceAlbedo")) return null;
            var albedo = material.GetTexture("_WorldspaceAlbedo");
            if (albedo == null) return null;
            string key = albedo.name + " (" + albedo.width + "x" + albedo.height + ")";
            if (!surfaces.TryGetValue(key, out var info))
            {
                var normal = material.HasProperty("_WorldspaceNormalMap") ? material.GetTexture("_WorldspaceNormalMap") : null;
                var mask = material.HasProperty("_WorldspaceMaskMap") ? material.GetTexture("_WorldspaceMaskMap") : null;
                info = new NetSurfaceInfo
                {
                    Albedo = key,
                    Normal = TextureLabel(normal),
                    Mask = TextureLabel(mask),
                    UvScale = material.HasProperty("_WorldspaceUVScale") ? material.GetFloat("_WorldspaceUVScale").ToString("0.###") : "-",
                    Shader = material.shader.name,
                    AlbedoTexture = albedo,
                    NormalTexture = normal
                };
                surfaces[key] = info;
            }
            if (info.Materials.Count < 12) info.Materials.Add(material.name);
            return info;
        }

        private static bool IsKnownSurface(string albedo) =>
            SurfaceNames.StartsWithAny(albedo, SurfaceNames.AsphaltColor) || SurfaceNames.StartsWithAny(albedo, SurfaceNames.GravelColor) ||
            SurfaceNames.StartsWithAny(albedo, SurfaceNames.RailColor) || SurfaceNames.StartsWithAny(albedo, SurfaceNames.FootpathColor) ||
            SurfaceNames.IsGrassColor(albedo) || SurfaceNames.IsHarborColor(albedo) || albedo.StartsWith("Advanced Graphics", StringComparison.Ordinal);

        private static string TextureLabel(Texture texture) =>
            texture == null ? "<empty>" : texture.name + " (" + texture.width + "x" + texture.height + ")";

        private static int SaveSurfaceTexture(Texture texture, string path, StringBuilder report)
        {
            if (texture == null || texture.width > 4096 || texture.height > 4096) return 0;
            try { SaveTexture(texture, path); report.AppendLine("  Exported: " + Path.GetFileName(path)); return 1; }
            catch (Exception ex) { report.AppendLine("  Export failed: " + ex.Message); return 0; }
        }

        private static string SafeFileName(string name)
        {
            var text = new StringBuilder();
            foreach (char c in name)
                text.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return text.Length > 80 ? text.ToString(0, 80) : text.ToString();
        }

        private static PropertyInfo BatchProperty(string name)
        {
            try { return typeof(CustomBatch).GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance); }
            catch { return null; }
        }

        private static object ReadProperty(PropertyInfo property, object target)
        {
            if (property == null) return null;
            try { return property.GetValue(target); }
            catch { return null; }
        }

        // Composition meshes are no prefabs (empty name); lane meshes are.
        private static string MeshPrefabName(PrefabSystem prefabSystem, Entity mesh)
        {
            try { return prefabSystem.TryGetPrefab<PrefabBase>(mesh, out var prefab) && prefab != null ? prefab.name ?? "" : ""; }
            catch { return ""; }
        }

        private static string AssetName(object asset)
        {
            if (asset == null) return "";
            try { return asset.GetType().GetProperty("name")?.GetValue(asset) as string ?? asset.ToString() ?? ""; }
            catch { return ""; }
        }
    }
}

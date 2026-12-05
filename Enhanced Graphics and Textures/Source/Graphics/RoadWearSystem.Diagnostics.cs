using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Advanced_Graphics
{
    // Debug only: writes matched lane wear materials and textures to Diagnostics/RoadWear.
    public partial class RoadWearSystem
    {
        private readonly HashSet<Material> diagnosed = new HashSet<Material>();

        // Debug test pattern: left half red, right half blue, eight alpha bands along the lane.
        internal static bool LayoutTest;

        private static Color32[] LayoutTestPixels(int w, int h)
        {
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte alpha = (byte)(32 * (y * 8 / h + 1) - 1);
                bool line = x % (w / 16) < Mathf.Max(2, w / 256);
                pixels[y * w + x] = line ? new Color32(255, 255, 255, 255) :
                    x < w / 2 ? new Color32(230, 40, 40, alpha) : new Color32(40, 90, 230, alpha);
            }
            return pixels;
        }

        private void DiagnoseWear(Material material, Original original, Texture applied)
        {
            if (material == null || !diagnosed.Add(material)) return;
            try
            {
                string folder = Path.Combine(DebugPanelUISystem.DiagnosticsFolder, "RoadWear");
                Directory.CreateDirectory(folder);
                string name = diagnosed.Count.ToString("00") + "_" + Safe(material.name);
                var report = new StringBuilder();
                report.AppendLine("Material: " + material.name);
                report.AppendLine("Shader: " + (material.shader != null ? material.shader.name : "-"));
                report.AppendLine("Keywords: " + string.Join(" ", material.shaderKeywords));
                report.AppendLine("Render queue: " + material.renderQueue);
                report.AppendLine("Color slot: " + original.ColorSlot + " = " + Describe(original.Color) + ", virtual " + original.Virtual);
                report.AppendLine("Normal slot: " + (original.NormalSlot ?? "-") + " = " + Describe(original.Normal));
                report.AppendLine("Applied: " + Describe(applied) + ", now in slot: " + Describe(material.GetTexture(original.ColorSlot)));
                report.AppendLine("Settings: lanes tint " + looks[0].Tint + ", opacity " + looks[0].Opacity + ", gloss " + looks[0].Gloss + ", depth " + looks[0].Depth +
                    " | gravel lanes tint " + looks[1].Tint + ", opacity " + looks[1].Opacity + ", gloss " + looks[1].Gloss + ", depth " + looks[1].Depth + ", layout test " + layoutTest);
                report.AppendLine("Base colour: " + (original.HasBaseColor ? original.BaseColor.ToString("0.###") : "-") + ", now " +
                    (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor").ToString("0.###") : "-"));
                report.AppendLine();
                report.AppendLine("Shader properties:");
                var shader = material.shader;
                if (shader != null)
                    for (int i = 0; i < shader.GetPropertyCount(); i++)
                    {
                        string property = shader.GetPropertyName(i);
                        var kind = shader.GetPropertyType(i);
                        string value;
                        switch (kind)
                        {
                            case ShaderPropertyType.Texture: value = Describe(material.GetTexture(property)); break;
                            case ShaderPropertyType.Color:
                            case ShaderPropertyType.Vector: value = material.GetVector(property).ToString("0.###"); break;
                            default: value = material.GetFloat(property).ToString("0.####"); break;
                        }
                        report.AppendLine("  " + property + " (" + kind + ") = " + value);
                    }
                if (original.Color != null)
                {
                    var read = SidewalkRoadAtlasSystem.Readback(original.Color, false);
                    try
                    {
                        AppendAlphaLayout(report, read.GetPixels32(), read.width, read.height);
                        File.WriteAllBytes(Path.Combine(folder, name + "_original.png"), read.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(read); }
                }
                if (applied != null)
                {
                    var read = SidewalkRoadAtlasSystem.Readback(applied, false);
                    try
                    {
                        report.AppendLine("Applied halves: mean difference left/right " +
                            HalfDifference(read.GetPixels32(), read.width, read.height).ToString("0.0") + " of 255");
                        File.WriteAllBytes(Path.Combine(folder, name + "_applied.png"), read.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(read); }
                }
                File.WriteAllText(Path.Combine(folder, name + ".txt"), report.ToString());
                Mod.LogLater("Road wear diagnostic written: " + name);
            }
            catch (Exception ex) { Mod.ErrorLater(ex, "Road wear diagnostic failed."); }
        }

        private static float HalfDifference(Color32[] pixels, int width, int height)
        {
            int half = width / 2;
            long sum = 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < half; x++)
                {
                    Color32 a = pixels[y * width + x], b = pixels[y * width + width - half + x];
                    sum += Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) + Math.Abs(a.a - b.a);
                }
            return half * height > 0 ? sum / (4f * half * height) : 0f;
        }

        private int laneReportHash;

        private void WriteLaneReport()
        {
            try
            {
                var report = new StringBuilder();
                report.AppendLine("Lane batch materials (gravel/other batches, matched, gravel, mesh, surface, shader, colour texture):");
                foreach (var pair in laneUse)
                {
                    var m = pair.Key;
                    var use = pair.Value;
                    materials.TryGetValue(m, out var original);
                    report.AppendLine("  " + m.name + " | " + use.Gravel + "/" + use.Other + " | matched " + (original != null) +
                        " | gravel " + (original?.Gravel.ToString() ?? "-") + " | mesh " + use.Info.Mesh + " | surface " + use.Info.Surface +
                        " | " + use.Info.Shader + " | " + Describe(original?.Color));
                }
                report.AppendLine();
                report.AppendLine("Matched materials without lane batch:");
                foreach (var pair in materials)
                    if (pair.Key != null && !laneUse.ContainsKey(pair.Key))
                        report.AppendLine("  " + pair.Key.name + " | gravel " + pair.Value.Gravel + " | " + Describe(pair.Value.Color));
                report.AppendLine();
                report.AppendLine("Other decal materials with \"Gravel\" in a name:");
                foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (m == null || m.shader == null || materials.ContainsKey(m) || laneUse.ContainsKey(m) ||
                        !m.shader.name.StartsWith("BH/Decals/", StringComparison.Ordinal)) continue;
                    string textures = "";
                    foreach (var slot in m.GetTexturePropertyNames())
                    {
                        var texture = m.GetTexture(slot);
                        if (texture != null) textures += " " + slot + "=" + texture.name;
                    }
                    if (HasGravel(m.name) || HasGravel(textures)) report.AppendLine("  " + m.name + " | " + m.shader.name + " |" + textures);
                }
                report.AppendLine();
                report.AppendLine("Gravel lane meshes: " + gravelMeshes.Count + ", lane prefabs seen: " + lanePrefabs.Count);
                foreach (var mesh in gravelMeshes) report.AppendLine("  " + PrefabName(mesh));
                string text = report.ToString();
                if (text.GetHashCode() == laneReportHash) return;
                laneReportHash = text.GetHashCode();
                string folder = Path.Combine(DebugPanelUISystem.DiagnosticsFolder, "RoadWear");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "LaneMaterials.txt"), text);
                Mod.LogLater("Road wear lane report written: LaneMaterials.txt");
            }
            catch (Exception ex) { Mod.ErrorLater(ex, "Road wear lane report failed."); }
        }

        private static void AppendAlphaLayout(StringBuilder report, Color32[] pixels, int w, int h)
        {
            const int cells = 8;
            var histogram = new int[8];
            report.AppendLine();
            report.AppendLine("Alpha " + w + "x" + h + " (mean alpha / share of texels with alpha > 0, " + cells + "x" + cells + " cells, top row = last texture row):");
            for (int cy = cells - 1; cy >= 0; cy--)
            {
                var line = new StringBuilder("  ");
                for (int cx = 0; cx < cells; cx++)
                {
                    long sum = 0;
                    int count = 0, covered = 0;
                    for (int y = cy * h / cells; y < (cy + 1) * h / cells; y++)
                    for (int x = cx * w / cells; x < (cx + 1) * w / cells; x++)
                    {
                        byte a = pixels[y * w + x].a;
                        sum += a;
                        count++;
                        if (a > 0) covered++;
                    }
                    line.Append(count == 0 ? "   -/-  " : (sum / count).ToString().PadLeft(4) + "/" + (covered * 100 / count).ToString().PadLeft(3) + "%");
                }
                report.AppendLine(line.ToString());
            }
            foreach (var p in pixels) histogram[p.a >> 5]++;
            report.Append("Alpha histogram (0–31, 32–63, …):");
            foreach (int n in histogram) report.Append(' ').Append((n * 100.0 / Math.Max(1, pixels.Length)).ToString("0.0")).Append('%');
            report.AppendLine();
        }

        private static string Describe(Texture texture) => texture == null ? "-" :
            texture.name + " " + texture.width + "x" + texture.height + " " + texture.graphicsFormat + " " + texture.dimension +
            " wrap " + texture.wrapModeU + "/" + texture.wrapModeV;

        private static string Safe(string text)
        {
            var result = new StringBuilder();
            foreach (char c in text ?? "material") result.Append(char.IsLetterOrDigit(c) ? c : '_');
            return result.Length > 60 ? result.ToString(0, 60) : result.ToString();
        }
    }
}

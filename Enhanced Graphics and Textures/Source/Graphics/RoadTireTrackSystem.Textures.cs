using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Advanced_Graphics
{
    public partial class RoadTireTrackSystem
    {
        private const int BuiltInCount = 4, BuiltInWidth = 256, BuiltInHeight = 96;
        private const int MaxCustomCount = 8, MaxPngSize = 1024;
        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private readonly List<TrackStyle> materials = new List<TrackStyle>();

        private sealed class TrackStyle
        {
            internal Material Material;
            internal Color32[] Pixels;
            internal int Width, Height;
        }
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private Mesh box;
        private Texture2D flatNormal;
        private string templateName;
        private float templateSearchAt;
        private bool reload = true;
        private bool reapplyOpacity;
        internal int CustomCount { get; private set; }

        internal void Reload()
        {
            reload = true;
            templateSearchAt = 0f;
        }

        private bool PrepareMaterials(float now)
        {
            if (!reload && materials.Count > 0) return true;
            if (now < templateSearchAt) return materials.Count > 0;
            templateSearchAt = now + 5f;
            var template = RoadDamageSystem.FindRoadDecalTemplate(out _, out var usable);
            if (template != null && !template.IsKeywordEnabled("_MATERIAL_AFFECTS_ALBEDO") && usable.Length > 0)
                template = usable[0];
            if (template == null) return materials.Count > 0;
            try
            {
                ClearMaterials();
                if (box == null) box = RoadDamageSystem.CreateBox();
                templateName = template.name;
                flatNormal = NewTexture(1, 1, "EGT Tire track flat normal", true);
                textures.Add(flatNormal);
                flatNormal.SetPixels32(new[] { new Color32(255, 128, 128, 128) });
                flatNormal.Apply(false, true);
                for (int i = 0; i < BuiltInCount; i++)
                    AddStyle(template, PaintTread(i), BuiltInWidth, BuiltInHeight, "Tire tracks " + (i + 1));
                LoadCustomTextures(template);
                reload = false;
                reapplyOpacity = true;
                return true;
            }
            catch (Exception ex)
            {
                ClearMaterials();
                Mod.ErrorLater(ex, "Tire track decals could not be prepared.");
                return false;
            }
        }

        private void AddStyle(Material template, Color32[] pixels, int width, int height, string name)
        {
            materials.Add(new TrackStyle
            {
                Material = CreateMaterial(template, pixels, width, height, name),
                Pixels = pixels,
                Width = width,
                Height = height
            });
        }

        private Material CreateMaterial(Material template, Color32[] pixels, int width, int height, string name)
        {
            var texture = NewTexture(width, height, name);
            textures.Add(texture);
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            var normal = TrackNormal(pixels, width, height, name);
            if (normal != flatNormal) textures.Add(normal);
            var material = RoadDamageSystem.CreateRoadDecalMaterial(template, "EGT " + name, 18);
            if (material.HasProperty("_DecalColorMask0") && material.GetFloat("_DecalColorMask0") == 0f)
                material.SetFloat("_DecalColorMask0", (float)UnityEngine.Rendering.ColorWriteMask.All);
            material.SetFloat("_DecalColorMask2", 0f);
            material.SetFloat("_DecalColorMask3", 0f);
            if (material.HasProperty("_DecalBlend")) material.SetFloat("_DecalBlend", 1f);
            if (material.HasProperty("_NormalMap")) material.SetTexture("_NormalMap", normal);
            material.SetTexture("_BaseColorMap", texture);
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, Mathf.Max(0f, opacity)));
            return material;
        }

        private void LoadCustomTextures(Material template)
        {
            string folder = TextureStorage.RoadTireTracks;
            string[] files;
            try
            {
                if (!Directory.Exists(folder)) return;
                files = Directory.EnumerateFiles(folder)
                    .Where(path => string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(path => path, StringComparer.Ordinal)
                    .ToArray();
            }
            catch (Exception ex)
            {
                Mod.ErrorLater(ex, "Tire track decal folder could not be read.");
                return;
            }

            foreach (string file in files)
            {
                if (CustomCount >= MaxCustomCount) break;
                Texture2D texture = null;
                Color32[] pixels;
                int width, height;
                try
                {
                    if (new FileInfo(file).Length > 8 * 1024 * 1024)
                        throw new InvalidDataException("A tire track PNG must be 8 MB or smaller.");
                    byte[] data = File.ReadAllBytes(file);
                    if (data.Length < 33 || !PngSignature.SequenceEqual(data.Take(8)) ||
                        data[12] != 'I' || data[13] != 'H' || data[14] != 'D' || data[15] != 'R' ||
                        !ValidPngDimension(data, 16) || !ValidPngDimension(data, 20))
                        throw new InvalidDataException("Expected a PNG up to 1024 × 1024 pixels.");
                    texture = NewTexture(2, 2, Path.GetFileName(file));
                    if (!texture.LoadImage(data, false))
                        throw new InvalidDataException("Could not decode the tire track PNG.");
                    width = texture.width;
                    height = texture.height;
                    pixels = texture.GetPixels32();
                    if (!Array.Exists(pixels, p => p.a > 0) || !Array.Exists(pixels, p => p.a == 0))
                        throw new InvalidDataException("The PNG needs visible marks and a transparent background.");
                }
                catch (Exception ex)
                {
                    Mod.ErrorLater(ex, "Could not import tire track decal " + Path.GetFileName(file) + ".");
                    continue;
                }
                finally
                {
                    if (texture != null) UnityEngine.Object.Destroy(texture);
                }
                AddStyle(template, pixels, width, height, Path.GetFileName(file));
                CustomCount++;
            }
        }

        private static bool ValidPngDimension(byte[] data, int offset)
        {
            uint value = ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) |
                ((uint)data[offset + 2] << 8) | data[offset + 3];
            return value > 0 && value <= MaxPngSize;
        }

        private static Color32[] PaintTread(int variant)
        {
            const int width = BuiltInWidth, height = BuiltInHeight;
            var random = new Unity.Mathematics.Random((uint)variant + 108113u);
            var pixels = new Color32[width * height];
            float bend = (variant - 1.5f) * 0.058f;
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Min(u / 0.21f, (1f - u) / (0.25f + variant * 0.05f)));
                float wobble = bend * Mathf.Sin(u * Mathf.PI) + Mathf.Sin(u * 24f + variant) * 0.009f;
                for (int y = 0; y < height; y++)
                {
                    float v = (y + 0.5f) / height;
                    float left = v - 0.22f - wobble;
                    float right = v - 0.78f - wobble * 0.8f;
                    float across = Mathf.Abs(left) < Mathf.Abs(right) ? left : right;
                    float stripe = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(across) - 0.025f) / 0.064f);
                    float tread = Mathf.Repeat(u * (32f + variant * 2f) + Mathf.Abs(across) * 11f, 1f);
                    float grain = random.NextFloat(0.65f, 1f);
                    float side = Mathf.Abs(left) < Mathf.Abs(right) ? 1f : 0.82f;
                    float pattern = tread < 0.66f ? 1f : 0.58f;
                    byte alpha = (byte)Mathf.RoundToInt(195f * fade * stripe * grain * side * pattern);
                    byte tone = (byte)(18 + random.NextInt(0, 10));
                    pixels[y * width + x] = new Color32(tone, tone, (byte)(tone - 2), alpha);
                }
            }

            return pixels;
        }

        // Work buffers grow only; curved tracks build up to two textures per frame.
        private float[] heightBuffer = Array.Empty<float>(), softBuffer = Array.Empty<float>(), gxBuffer = Array.Empty<float>(), gyBuffer = Array.Empty<float>();
        private Color32[] normalBuffer = Array.Empty<Color32>(), pixelBuffer = Array.Empty<Color32>();

        private static T[] Grow<T>(ref T[] buffer, int count)
        {
            if (buffer.Length < count) buffer = new T[count];
            return buffer;
        }

        // Writes into the texture's own memory, so a pooled buffer longer than the texture works.
        private static void Upload(Texture2D texture, Color32[] pixels, int count)
        {
            var data = texture.GetPixelData<Color32>(0);
            Unity.Collections.NativeArray<Color32>.Copy(pixels, data, count);
            texture.Apply(true, true);
        }

        private Texture2D TrackNormal(Color32[] pixels, int width, int height, string name)
        {
            if (trackDepth <= 0 || flatNormal == null) return flatNormal;
            int count = width * height;
            var height0 = Grow(ref heightBuffer, count);
            for (int i = 0; i < count; i++) height0[i] = pixels[i].a / 255f;
            var soft = Grow(ref softBuffer, count);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float sum = 0f;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    sum += height0[Mathf.Clamp(y + dy, 0, height - 1) * width + Mathf.Clamp(x + dx, 0, width - 1)];
                soft[y * width + x] = sum / 9f;
            }
            var gx = Grow(ref gxBuffer, count);
            var gy = Grow(ref gyBuffer, count);
            float peak = 1e-6f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                gx[i] = soft[y * width + Math.Min(width - 1, x + 1)] - soft[y * width + Math.Max(0, x - 1)];
                gy[i] = soft[Math.Min(height - 1, y + 1) * width + x] - soft[Math.Max(0, y - 1) * width + x];
                peak = Mathf.Max(peak, Mathf.Sqrt(gx[i] * gx[i] + gy[i] * gy[i]));
            }
            float maxTilt = Mathf.Deg2Rad * 85f * Mathf.Sqrt(Mathf.Clamp01(trackDepth / 400f));
            var normals = Grow(ref normalBuffer, count);
            for (int i = 0; i < count; i++)
            {
                float length = Mathf.Sqrt(gx[i] * gx[i] + gy[i] * gy[i]);
                float nx = 0f, ny = 0f;
                if (length > 1e-6f)
                {
                    float tilt = Mathf.Sin(maxTilt * Mathf.Sqrt(length / peak)) / length;
                    nx = gx[i] * tilt;
                    ny = gy[i] * tilt;
                }
                byte px = (byte)Mathf.RoundToInt((nx + 1f) * 127.5f);
                byte py = (byte)Mathf.RoundToInt((ny + 1f) * 127.5f);
                normals[i] = new Color32(255, py, py, px);
            }
            var texture = NewTexture(width, height, name + " normal", true);
            Upload(texture, normals, count);
            return texture;
        }

        private static Texture2D NewTexture(int width, int height, string name, bool linear = false) =>
            new Texture2D(width, height, TextureFormat.RGBA32, !linear || width > 1, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };

        private void ClearMaterials()
        {
            ClearBentMaterials();
            foreach (var style in materials)
                if (style.Material != null) UnityEngine.Object.Destroy(style.Material);
            foreach (var texture in textures) UnityEngine.Object.Destroy(texture);
            materials.Clear();
            textures.Clear();
            CustomCount = 0;
            flatNormal = null;
            templateName = null;
        }
    }
}

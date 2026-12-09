using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Advanced_Graphics
{
    // Edits only the dedicated TrainGravelWorldspace maps on track materials.
    public partial class RailGravelSystem : RoadSurfaceSystemBase
    {
        public static string RailTextureFolder => TextureStorage.Rail;

        protected override string TextureFolder => RailTextureFolder;
        protected override string TextureFileName => "RailGravel_BaseColor.png";
        protected override string SurfaceName => "Rail gravel";
        protected override bool BakeUvSizeIntoTexture => false;
        protected override bool NeedsNormalAtZeroDepth => true;
        protected override bool AlwaysBuildSurfaceNormal => CurrentLevel != 0;

        private const string AtlasColorSlot = "_BaseColorMap";
        private const string AtlasNormalSlot = "_NormalMap";
        private const string WorldspaceScaleSlot = "_WorldspaceUVScale";
        private sealed class AtlasPair
        {
            public Texture OriginalColor, OriginalNormal;
            public Texture2D FlatColor, FlatNormal;
        }
        private readonly Dictionary<Material, AtlasPair> m_Atlases = new Dictionary<Material, AtlasPair>();
        private readonly HashSet<Material> m_UnavailableAtlases = new HashSet<Material>();
        private Texture m_OriginalWorldspaceNormal;
        private Texture2D m_GeneratedNormal, m_DecodedOriginalNormal;

        protected override bool BlendTextureSeams => CurrentLevel == 0;
        protected override float TextureSampleOffset => CurrentLevel != 0 ? 0f : 0.5f;

        protected override bool MatchesShader(Material material) => material.shader != null &&
            material.shader.name == "BH/NetCompositionMeshLitShader" &&
            SurfaceNames.StartsWithAny(material.name, SurfaceNames.RailMaterial);

        protected override bool TryGetOriginal(Material material, out string colorSlot, out string normalSlot,
            out Texture color, out Texture normal)
        {
            colorSlot = "_WorldspaceAlbedo";
            normalSlot = "_WorldspaceNormalMap";
            color = material.HasProperty(colorSlot) ? material.GetTexture(colorSlot) : null;
            normal = material.HasProperty(normalSlot) ? material.GetTexture(normalSlot) : null;
            bool matched = color != null && normal != null &&
                SurfaceNames.StartsWithAny(color.name, SurfaceNames.RailColor) &&
                SurfaceNames.StartsWithAny(normal.name, SurfaceNames.RailNormal);
            if (matched && m_OriginalWorldspaceNormal == null) m_OriginalWorldspaceNormal = normal;
            return matched;
        }

        protected override string NeutralSourceResource => "Advanced_Graphics.RailGravel_BaseColor.png";
        protected override Texture2D GenerateNeutralAsphalt() => LoadBundledBallast(false);

        internal static Texture2D LoadBundledBallast(bool normal)
        {
            string resource = "Advanced_Graphics.RailGravel_" + (normal ? "Normal" : "BaseColor") + ".png";
            Texture2D texture = null;
            try
            {
                using (var stream = typeof(RailGravelSystem).Assembly.GetManifestResourceStream(resource))
                {
                    if (stream == null) throw new InvalidDataException("Missing embedded texture: " + resource);
                    using (var buffer = new MemoryStream())
                    {
                        stream.CopyTo(buffer);
                        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, normal);
                        if (!texture.LoadImage(buffer.ToArray(), false) || texture.width != 2048 || texture.height != 2048)
                            throw new InvalidDataException("Invalid embedded ballast texture: " + resource);
                    }
                }
                texture.name = "Advanced Graphics Generated Rail Ballast " + (normal ? "Normal" : "Color");
                return texture;
            }
            catch
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        protected override bool SupportsAsyncBuild => true;
        // The colour does not depend on the depth, so depth changes only rebuild the normal map.
        protected override bool ReuseColorForDepthChanges => true;
        protected override bool CacheSourceColor => true;
        protected override NormalEncoding AsyncNormalEncoding => NormalEncoding.GameChannels;

        // Level 1: bundled ballast normal; level 0: the game's normal, decoded once.
        private Texture2D NormalSource()
        {
            if (CurrentLevel == 1)
            {
                if (m_GeneratedNormal == null) m_GeneratedNormal = LoadBundledBallast(true);
                return m_GeneratedNormal;
            }
            if (CurrentLevel != 0) return null;
            if (m_DecodedOriginalNormal != null) return m_DecodedOriginalNormal;
            Texture source = m_OriginalWorldspaceNormal;
            if (source == null)
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material == null || !MatchesShader(material)) continue;
                var candidate = material.GetTexture("_WorldspaceNormalMap");
                if (candidate != null && candidate.name.StartsWith("TrainGravelWorldspace_Normal_", StringComparison.Ordinal))
                {
                    source = candidate;
                    break;
                }
            }
            if (source == null || source.width != source.height || source.width > 4096) return null;
            try { m_DecodedOriginalNormal = DecodeGameNormal(source); }
            catch (Exception ex) { Mod.log.Error(ex, "Rail original normal could not be adjusted."); }
            return m_DecodedOriginalNormal;
        }

        private int BoundedDepth(int depth) => Mathf.RoundToInt(100f * Mathf.Sqrt(depth / 100f));

        protected override bool PlanSurfaceNormal(int colorSize, out NormalPlan plan)
        {
            var source = NormalSource();
            plan = source != null
                ? NormalPlan.FromTexture(source, AuthoredNormalStrength, source.width,
                    CurrentLevel == 0 ? "Advanced Graphics Rail Original Normal" : "Advanced Graphics Rail Custom Normal", false)
                : NormalPlan.FromColor(BoundedDepth(CurrentDepth), 100, "Advanced Graphics Road Asphalt Normal", KeepTileReadable);
            return true;
        }

        protected override Texture2D BuildSurfaceNormal(Texture2D color, int depth, int uvSize, byte[] crackMask)
        {
            var source = NormalSource();
            if (source == null) return base.BuildSurfaceNormal(color, BoundedDepth(depth), 100, crackMask);
            Texture2D transformed = null;
            try
            {
                transformed = Transform(source, true, true);
                var pixels = transformed.GetPixels32();
                EncodeNormalPixels(pixels);
                transformed.SetPixels32(pixels);
                transformed.Apply(true, true);
                transformed.name = CurrentLevel == 0 ? "Advanced Graphics Rail Original Normal" : "Advanced Graphics Rail Custom Normal";
                return transformed;
            }
            catch
            {
                if (transformed != null) UnityEngine.Object.Destroy(transformed);
                throw;
            }
        }

        protected override void OnSurfaceMaterialApplied(Material material)
        {
            if (!m_Atlases.TryGetValue(material, out var pair))
            {
                if (m_UnavailableAtlases.Contains(material)) return;
                var originalColor = material.GetTexture(AtlasColorSlot);
                var originalNormal = material.GetTexture(AtlasNormalSlot);
                if (originalColor == null || originalNormal == null || !material.HasProperty(WorldspaceScaleSlot) ||
                    !originalColor.name.StartsWith("TrainSubwayTrack_BaseColor_", StringComparison.Ordinal) ||
                    !originalNormal.name.StartsWith("TrainSubwayTrack_Normal_", StringComparison.Ordinal) ||
                    originalColor.width != 2048 || originalColor.height != 4096 ||
                    originalNormal.width != originalColor.width || originalNormal.height != originalColor.height)
                {
                    m_UnavailableAtlases.Add(material);
                    return;
                }
                try
                {
                    pair = new AtlasPair { OriginalColor = originalColor, OriginalNormal = originalNormal };
                    pair.FlatColor = FlattenBallastAtlas(originalColor, false);
                    pair.FlatNormal = FlattenBallastAtlas(originalNormal, true);
                    m_Atlases.Add(material, pair);
                }
                catch (Exception ex)
                {
                    if (pair?.FlatColor != null) UnityEngine.Object.Destroy(pair.FlatColor);
                    if (pair?.FlatNormal != null) UnityEngine.Object.Destroy(pair.FlatNormal);
                    m_UnavailableAtlases.Add(material);
                    Mod.log.Error(ex, "Rail ballast base atlas could not be prepared.");
                    return;
                }
            }

            bool useFlat = CurrentLevel != 0 || CurrentUvSize != 100 || CurrentDepth != 0;
            if (!useFlat)
            {
                OnSurfaceMaterialRestored(material);
                return;
            }
            // UV size: RoadSurfaceSystemBase sets _WorldspaceUVScale (also without this atlas, game 1.7).
            var currentColor = material.GetTexture(AtlasColorSlot);
            var currentNormal = material.GetTexture(AtlasNormalSlot);
            if ((currentColor != pair.OriginalColor && currentColor != pair.FlatColor) ||
                (currentNormal != pair.OriginalNormal && currentNormal != pair.FlatNormal)) return;
            material.SetTexture(AtlasColorSlot, pair.FlatColor);
            material.SetTexture(AtlasNormalSlot, pair.FlatNormal);
        }

        protected override void OnSurfaceMaterialRestored(Material material)
        {
            if (!m_Atlases.TryGetValue(material, out var pair)) return;
            if (material.GetTexture(AtlasColorSlot) == pair.FlatColor)
                material.SetTexture(AtlasColorSlot, pair.OriginalColor);
            if (material.GetTexture(AtlasNormalSlot) == pair.FlatNormal)
                material.SetTexture(AtlasNormalSlot, pair.OriginalNormal);
        }

        protected override void OnSurfaceReset()
        {
            if (m_GeneratedNormal != null) UnityEngine.Object.Destroy(m_GeneratedNormal);
            if (m_DecodedOriginalNormal != null) UnityEngine.Object.Destroy(m_DecodedOriginalNormal);
            m_GeneratedNormal = m_DecodedOriginalNormal = null;
            foreach (var pair in m_Atlases.Values)
            {
                if (pair.FlatColor != null) UnityEngine.Object.Destroy(pair.FlatColor);
                if (pair.FlatNormal != null) UnityEngine.Object.Destroy(pair.FlatNormal);
            }
            m_Atlases.Clear();
            m_UnavailableAtlases.Clear();
            m_OriginalWorldspaceNormal = null;
        }

        internal override void UpdateTextureSampling()
        {
            base.UpdateTextureSampling();
            foreach (var pair in m_Atlases.Values)
            {
                SurfaceTextureSampling.Apply(pair.FlatColor);
                SurfaceTextureSampling.Apply(pair.FlatNormal);
            }
        }

        private static Texture2D FlattenBallastAtlas(Texture source, bool normal)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0,
                RenderTextureFormat.ARGB32, normal ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                UnityEngine.Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true, normal);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                var pixels = copy.GetPixels32();
                int width = source.width, band = width / 4;
                var flat = pixels[width - 1];
                for (int y = 0; y < source.height; y++)
                for (int x = 0; x < band; x++)
                {
                    int i = y * width + x;
                    float edge = Mathf.Clamp01((band - x) / 8f);
                    var old = pixels[i];
                    old.r = (byte)Mathf.Lerp(old.r, flat.r, edge);
                    old.g = (byte)Mathf.Lerp(old.g, flat.g, edge);
                    old.b = (byte)Mathf.Lerp(old.b, flat.b, edge);
                    if (normal) old.a = (byte)Mathf.Lerp(old.a, flat.a, edge);
                    pixels[i] = old;
                }
                copy.SetPixels32(pixels);
                copy.Apply(true, true);
                copy.name = "Advanced Graphics Rail Base " + (normal ? "Normal" : "Color");
                copy.filterMode = source.filterMode;
                copy.wrapMode = source.wrapMode;
                SurfaceTextureSampling.Apply(copy);
                return copy;
            }
            catch
            {
                if (copy != null) UnityEngine.Object.Destroy(copy);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        protected override void EncodeNormalPixels(Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                var value = pixels[i];
                value.a = value.r;
                value.r = 255;
                value.b = value.g;
                pixels[i] = value;
            }
        }

    }
}





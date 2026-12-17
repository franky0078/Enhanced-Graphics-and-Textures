using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Advanced_Graphics
{
    // Game 1.7 harbor road surface HarborIntersectionMiddle400cm (4 m tile).
    public partial class HarborSurfaceSystem : RoadSurfaceSystemBase
    {
        private const string ConcreteResource = "Advanced_Graphics.SidewalkConcrete_BaseColor.png";
        private const string MaskSlot = "_WorldspaceMaskMap";

        protected override string TextureFolder => TextureStorage.Harbor;
        protected override string TextureFileName => "Harbor_BaseColor.png";
        protected override string SurfaceName => "Harbor road";
        protected override int MinimumUvSize => 10;
        protected override bool CacheSourceColor => true;
        protected override bool ReuseColorForDepthChanges => true;
        protected override bool AlwaysBuildSurfaceNormal => true;
        protected override int SeamBlendDivisor => 64;
        protected override float AuthoredNormalStrength => CurrentLevel == 0 ? Mathf.Pow(5f, CurrentDepth / 1000f) : CurrentDepth / 100f;
        protected override string NeutralSourceResource => ConcreteResource;
        protected override bool SupportsAsyncBuild => true;
        protected override NormalEncoding AsyncNormalEncoding => NormalEncoding.GameChannels;

        private Texture m_OriginalNormal;
        private Texture2D m_DecodedNormal;
        private readonly Dictionary<Material, Texture> m_OriginalMasks = new Dictionary<Material, Texture>();
        private Texture2D m_MatteMask;

        protected override bool TryGetOriginal(Material material, out string colorSlot, out string normalSlot,
            out Texture color, out Texture normal)
        {
            colorSlot = "_WorldspaceAlbedo";
            normalSlot = "_WorldspaceNormalMap";
            color = material.HasProperty(colorSlot) ? material.GetTexture(colorSlot) : null;
            normal = material.HasProperty(normalSlot) ? material.GetTexture(normalSlot) : null;
            bool matched = color != null && normal != null &&
                SurfaceNames.IsHarborColor(color.name) && SurfaceNames.IsHarborNormal(normal.name);
            if (matched && m_OriginalNormal == null) m_OriginalNormal = normal;
            return matched;
        }

        // Synchronous fallback of the embedded concrete.
        protected override Texture2D GenerateNeutralAsphalt()
        {
            Texture2D texture = null;
            try
            {
                using (var stream = typeof(HarborSurfaceSystem).Assembly.GetManifestResourceStream(ConcreteResource))
                {
                    if (stream == null) throw new InvalidDataException("Missing embedded texture: " + ConcreteResource);
                    using (var buffer = new MemoryStream())
                    {
                        stream.CopyTo(buffer);
                        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                        if (!texture.LoadImage(buffer.ToArray(), false))
                            throw new InvalidDataException("Invalid embedded concrete texture: " + ConcreteResource);
                    }
                }
                texture.name = "Advanced Graphics Generated Harbor Concrete Color";
                texture.wrapMode = TextureWrapMode.Repeat;
                return texture;
            }
            catch
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        private Texture2D DecodedNormal()
        {
            if (m_DecodedNormal == null && m_OriginalNormal != null) m_DecodedNormal = DecodeGameNormal(m_OriginalNormal);
            return m_DecodedNormal;
        }

        // Original keeps the slab joints (also at depth 0); others derive relief from colour.
        protected override bool PlanSurfaceNormal(int colorSize, out NormalPlan plan)
        {
            var source = CurrentLevel == 0 ? DecodedNormal() : null;
            if (source == null) return base.PlanSurfaceNormal(colorSize, out plan);
            plan = NormalPlan.FromTexture(source, AuthoredNormalStrength, source.width, "Advanced Graphics Harbor Normal", false);
            return true;
        }

        protected override Texture2D BuildSurfaceNormal(Texture2D color, int depth, int uvSize, byte[] crackMask)
        {
            var source = CurrentLevel == 0 ? DecodedNormal() : null;
            if (source == null) return base.BuildSurfaceNormal(color, depth, uvSize, crackMask);
            var normal = Transform(source, true, true);
            try
            {
                var pixels = normal.GetPixels32();
                EncodeNormalPixels(pixels);
                normal.SetPixels32(pixels);
                normal.Apply(true, true);
                return normal;
            }
            catch { UnityEngine.Object.Destroy(normal); throw; }
        }

        protected override void EncodeNormalPixels(Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                p.a = p.r;
                p.r = 255;
                p.b = p.g;
                pixels[i] = p;
            }
        }

        // Original mask holds the slab joints; generated/custom get an even mask.
        protected override void OnSurfaceMaterialApplied(Material material)
        {
            base.OnSurfaceMaterialApplied(material);
            if (!material.HasProperty(MaskSlot)) return;
            var current = material.GetTexture(MaskSlot);
            if (!m_OriginalMasks.TryGetValue(material, out var original))
            {
                if (current == null || current == m_MatteMask) return;
                original = current;
                m_OriginalMasks[material] = original;
            }
            if (CurrentLevel == 0)
            {
                if (current == m_MatteMask) material.SetTexture(MaskSlot, original);
                return;
            }
            if (current != original && current != m_MatteMask) return;
            var matte = MatteMask(original);
            if (matte != null) material.SetTexture(MaskSlot, matte);
        }

        protected override void OnSurfaceMaterialRestored(Material material)
        {
            base.OnSurfaceMaterialRestored(material);
            if (m_MatteMask != null && m_OriginalMasks.TryGetValue(material, out var original) && material.GetTexture(MaskSlot) == m_MatteMask)
                material.SetTexture(MaskSlot, original);
        }

        private Texture2D MatteMask(Texture original)
        {
            if (m_MatteMask != null) return m_MatteMask;
            Texture2D read = null;
            try
            {
                read = SidewalkRoadAtlasSystem.Readback(original, true, 512);
                var pixels = read.GetPixels32();
                if (pixels.Length == 0) return null;
                long r = 0, g = 0, b = 0;
                var alpha = new int[256];
                foreach (var p in pixels) { r += p.r; g += p.g; b += p.b; alpha[p.a]++; }
                int quarter = Math.Max(1, pixels.Length / 4), taken = 0;
                long roughSum = 0;
                for (int a = 0; a < 256 && taken < quarter; a++)
                {
                    int use = Math.Min(alpha[a], quarter - taken);
                    roughSum += (long)a * use;
                    taken += use;
                }
                var value = new Color32((byte)(r / pixels.Length), (byte)(g / pixels.Length), (byte)(b / pixels.Length), (byte)(roughSum / taken));
                var mask = new Texture2D(4, 4, TextureFormat.RGBA32, false, true)
                {
                    name = "EGT Harbor Matte Mask",
                    wrapMode = TextureWrapMode.Repeat
                };
                var fill = new Color32[16];
                for (int i = 0; i < fill.Length; i++) fill[i] = value;
                mask.SetPixels32(fill);
                mask.Apply(false, true);
                m_MatteMask = mask;
                return mask;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Harbor matte mask could not be created.");
                return null;
            }
            finally { if (read != null) UnityEngine.Object.Destroy(read); }
        }

        protected override void OnSurfaceReset()
        {
            if (m_MatteMask != null) UnityEngine.Object.Destroy(m_MatteMask);
            m_MatteMask = null;
            m_OriginalMasks.Clear();
            if (m_DecodedNormal != null) UnityEngine.Object.Destroy(m_DecodedNormal);
            m_DecodedNormal = null;
            m_OriginalNormal = null;
        }
    }
}

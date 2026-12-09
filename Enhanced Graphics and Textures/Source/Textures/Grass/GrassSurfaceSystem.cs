using System;
using UnityEngine;

namespace Advanced_Graphics
{
    public partial class GrassSurfaceSystem : RoadSurfaceSystemBase
    {
        protected override string TextureFolder => TextureStorage.Grass;
        protected override string TextureFileName => "Grass_BaseColor.png";
        protected override string SurfaceName => "Roadside grass";
        protected override bool CacheSourceColor => true;
        protected override bool ReuseColorForDepthChanges => true;
        protected override bool AlwaysBuildSurfaceNormal => true;
        protected override int SeamBlendDivisor => 64;
        protected override float AuthoredNormalStrength => Mathf.Pow(5f, CurrentDepth / 1000f);
        private Texture m_OriginalNormal;
        private Texture2D m_DecodedNormal;

        protected override bool MatchesShader(Material material) => material.shader != null &&
            material.shader.name == "BH/NetCompositionMeshLitShader" &&
            SurfaceNames.StartsWithAny(material.name, SurfaceNames.GrassMaterial);

        protected override bool TryGetOriginal(Material material, out string colorSlot, out string normalSlot,
            out Texture color, out Texture normal)
        {
            colorSlot = "_WorldspaceAlbedo";
            normalSlot = "_WorldspaceNormalMap";
            color = material.HasProperty(colorSlot) ? material.GetTexture(colorSlot) : null;
            normal = material.HasProperty(normalSlot) ? material.GetTexture(normalSlot) : null;
            bool matched = color != null && normal != null &&
                SurfaceNames.IsGrassColor(color.name) && SurfaceNames.IsGrassNormal(normal.name);
            if (matched && m_OriginalNormal == null) m_OriginalNormal = normal;
            return matched;
        }

        protected override Texture2D GenerateNeutralAsphalt()
        {
            const int size = 1024;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                uint h;
                unchecked
                {
                    h = (uint)(x * 374761393 + y * 668265263);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    h ^= h >> 16;
                }
                float fine = (h & 255u) / 255f - 0.5f;
                float soft = Mathf.Sin(x * 2f * Mathf.PI / size) * Mathf.Sin(y * 4f * Mathf.PI / size);
                float blade = ((x + y * 3) % 11 < 2 ? 3f : 0f);
                float brightness = fine * 14f + soft * 3f + blade;
                pixels[y * size + x] = new Color32(
                    (byte)Mathf.Clamp(78f + brightness, 0f, 255f),
                    (byte)Mathf.Clamp(92f + brightness, 0f, 255f),
                    (byte)Mathf.Clamp(48f + brightness * 0.7f, 0f, 255f), 255);
            }
            var result = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            result.SetPixels32(pixels);
            result.Apply(false, false);
            return result;
        }

        protected override bool SupportsAsyncBuild => true;
        protected override NormalEncoding AsyncNormalEncoding => NormalEncoding.GameChannels;

        private Texture2D DecodedNormal()
        {
            if (m_DecodedNormal == null && m_OriginalNormal != null) m_DecodedNormal = DecodeGameNormal(m_OriginalNormal);
            return m_DecodedNormal;
        }

        protected override bool PlanSurfaceNormal(int colorSize, out NormalPlan plan)
        {
            var decoded = CurrentLevel == 0 ? DecodedNormal() : null;
            if (decoded == null) return base.PlanSurfaceNormal(colorSize, out plan);
            plan = NormalPlan.FromTexture(decoded, AuthoredNormalStrength, decoded.width, "Advanced Graphics Grass Normal", false);
            return true;
        }

        protected override Texture2D BuildSurfaceNormal(Texture2D color, int depth, int uvSize, byte[] crackMask)
        {
            if (CurrentLevel != 0) return base.BuildSurfaceNormal(color, depth, uvSize, crackMask);
            if (DecodedNormal() == null) return base.BuildSurfaceNormal(color, depth, uvSize, crackMask);
            var normal = Transform(m_DecodedNormal, true, true);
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

        protected override void OnSurfaceReset()
        {
            if (m_DecodedNormal != null) UnityEngine.Object.Destroy(m_DecodedNormal);
            m_DecodedNormal = null;
            m_OriginalNormal = null;
        }
    }
}

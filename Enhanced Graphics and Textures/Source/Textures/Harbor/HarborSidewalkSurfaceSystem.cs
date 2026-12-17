using System.IO;
using UnityEngine;

namespace Advanced_Graphics
{
    // Harbor sidewalk tile; must not derive from SidewalkSurfaceSystem (world lookup).
    public partial class HarborSidewalkSurfaceSystem : RoadSurfaceSystemBase
    {
        private const string ConcreteResource = "Advanced_Graphics.SidewalkConcrete_BaseColor.png";

        protected override string TextureFolder => TextureStorage.HarborSidewalk;
        protected override string TextureFileName => "HarborSidewalk_BaseColor.png";
        protected override string SurfaceName => "Harbor sidewalk surface";
        protected override bool ApplyToSourceMaterials => false;
        protected override int MaximumTileResolution => 4096;
        protected override bool KeepTileReadable => true;
        protected override bool CacheSourceColor => true;
        protected override int MinimumUvSize => 10;
        protected override float UvSizeMultiplier => CurrentLevel == 1 ? 0.5f : 1f;
        protected override bool SupportsAsyncBuild => true;
        protected override NormalEncoding AsyncNormalEncoding => NormalEncoding.Stabilize;
        protected override bool ReuseColorForDepthChanges => false;
        protected override int SeamBlendDivisor => CurrentLevel != 0 ? 64 : 8;
        protected override string NeutralSourceResource => ConcreteResource;

        protected override int NormalReliefUvSize(int uvSize) => Mathf.RoundToInt(uvSize * UvSizeMultiplier);

        protected override Texture2D BuildSurfaceNormal(Texture2D color, int depth, int uvSize, byte[] crackMask) =>
            base.BuildSurfaceNormal(color, depth, NormalReliefUvSize(uvSize), crackMask);

        // Same grey as the generated road sidewalk.
        protected override bool TryGetIntrinsicFilter(out int color, out int opacityPercent)
        {
            color = 0x8c8a8d;
            opacityPercent = 100;
            return CurrentLevel == 1;
        }

        protected override void ApplyIntrinsicColor(Texture2D color)
        {
            if (TryGetIntrinsicFilter(out int filter, out int opacity)) TextureColorFilter.Apply(color, filter, opacity);
        }

        protected override void EncodeNormalPixels(Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = RoadNormalEncoding.Stabilize(pixels[i]);
        }

        // Original is edited in place by HarborAtlasSystem: no tile, no material.
        protected override Texture OriginalColorSource(out RectInt region)
        {
            region = default;
            return null;
        }

        protected override Texture2D LoadOriginalColor() => null;

        protected override bool TryGetOriginal(Material material, out string colorSlot, out string normalSlot,
            out Texture color, out Texture normal)
        {
            colorSlot = normalSlot = null;
            color = normal = null;
            return false;
        }

        protected override Texture2D GenerateNeutralAsphalt()
        {
            Texture2D texture = null;
            try
            {
                using (var stream = typeof(HarborSidewalkSurfaceSystem).Assembly.GetManifestResourceStream(ConcreteResource))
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
                texture.name = "Advanced Graphics Generated Harbor Sidewalk Concrete Color";
                texture.wrapMode = TextureWrapMode.Repeat;
                return texture;
            }
            catch
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                throw;
            }
        }
    }
}

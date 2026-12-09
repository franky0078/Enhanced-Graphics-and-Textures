using UnityEngine;

namespace Advanced_Graphics
{
    // Replaces only the RoadEU world-space asphalt detail maps.
    public partial class RoadAsphaltSystem : RoadSurfaceSystemBase
    {
        // 1.7 shows the asphalt tile three times larger.
        private const float SurfaceAssetUvFactor = 1f / 3f;

        protected override bool CacheSourceColor => TexturePerformance.CacheAsphaltSource;

        protected override bool KeepTileReadable => TexturePerformance.KeepAsphaltReadable;

        protected override float UvSizeMultiplier => SurfaceNames.SurfaceAssets && CurrentLevel != 0 ? SurfaceAssetUvFactor : 1f;

        protected override bool SupportsAsyncBuild => true;

        protected override NormalEncoding AsyncNormalEncoding => NormalEncoding.Stabilize;

        protected override int NormalReliefUvSize(int uvSize) => Mathf.Max(1, Mathf.RoundToInt(uvSize * UvSizeMultiplier));

        protected override Texture2D BuildSurfaceNormal(Texture2D color, int depth, int uvSize, byte[] crackMask) =>
            base.BuildSurfaceNormal(color, depth, NormalReliefUvSize(uvSize), crackMask);

        protected override void EncodeNormalPixels(Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = RoadNormalEncoding.Stabilize(pixels[i]);
        }
    }
}

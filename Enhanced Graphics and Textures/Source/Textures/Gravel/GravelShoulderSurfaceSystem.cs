using UnityEngine;

namespace Advanced_Graphics
{
    public partial class GravelShoulderSurfaceSystem : RoadGravelSystem
    {
        protected override string TextureFolder => TextureStorage.GravelShoulder;
        protected override string TextureFileName => "GravelShoulder_BaseColor.png";
        protected override string SurfaceName => "Gravel sidewalk";
        protected override bool ApplyToSourceMaterials => SurfaceNames.SurfaceAssets;
        protected override bool KeepTileReadable => true;
        protected override bool CacheSourceColor => true;
        protected override float AuthoredNormalStrength => SurfaceNames.SurfaceAssets ? base.AuthoredNormalStrength : 1f;
        protected override float CustomNormalStrength => SurfaceNames.SurfaceAssets ? base.CustomNormalStrength : 1f;
        protected override Texture OriginalNormalSource => SurfaceNames.SurfaceAssets
            ? base.OriginalNormalSource : Mod.RoadGravel?.OriginalGravelNormal;

        protected override Texture OriginalColorSource(out RectInt region)
        {
            region = default;
            return SurfaceNames.SurfaceAssets ? base.OriginalColorSource(out region) : null;
        }

        protected override Texture2D LoadOriginalColor()
        {
            return SurfaceNames.SurfaceAssets ? base.LoadOriginalColor()
                : Mod.RoadGravel?.CopyOriginalGravelColor() ?? base.LoadOriginalColor();
        }

        protected override NormalEncoding AsyncNormalEncoding => SurfaceNames.SurfaceAssets ? NormalEncoding.GameChannels : NormalEncoding.None;

        protected override void EncodeNormalPixels(Color32[] pixels)
        {
            if (SurfaceNames.SurfaceAssets) base.EncodeNormalPixels(pixels);
        }
    }
}


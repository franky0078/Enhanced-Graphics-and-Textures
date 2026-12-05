using System;
using System.Diagnostics;
using System.IO;
using Game.Settings;

namespace Advanced_Graphics
{
    public sealed partial class Setting
    {
        public const string GrassSection = "Grass";
        public const string GrassGroup = "Roadside grass materials";

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool GrassEnabled { get; set; }

        private int m_GrassDetail;
        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = 2, step = 1, scalarMultiplier = 1)]
        public int GrassDetail
        {
            get => m_GrassDetail;
            set => SwitchTextureMode(6, ref m_GrassDetail, value);
        }

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 50, max = MaxTextureUvSize, step = 25, scalarMultiplier = 1)]
        public int GrassUvSizePercent { get; set; } = DefaultScaledUvSize;

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureDepthStrength, step = 25, scalarMultiplier = 1)]
        public int GrassDepthStrengthPercent { get; set; }

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureUvOffset, step = 5, scalarMultiplier = 1)]
        public int GrassUvOffsetX { get; set; }

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureUvOffset, step = 5, scalarMultiplier = 1)]
        public int GrassUvOffsetY { get; set; }

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = 360, step = 1, scalarMultiplier = 1)]
        public int GrassUvRotation { get; set; }

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool OpenGrassTextureFolder
        {
            set
            {
                if (!value) return;
                try
                {
                    Directory.CreateDirectory(TextureStorage.Grass);
                    Process.Start(new ProcessStartInfo { FileName = TextureStorage.Grass, UseShellExecute = true });
                }
                catch (Exception ex) { Mod.log.Error(ex, "Could not open grass texture folder."); }
            }
        }

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool ReloadGrassTexture { set { if (value) Mod.Grass?.ReloadCustomTexture(); } }

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool ResetGrass { set { if (value) { SetGrassDefaults(); ApplyAndSave(); } } }

        private void SetGrassDefaults()
        {
            ClearTextureModeProfiles(6); UseGrassNormalMap = false;
            GrassEnabled = false;
            GrassDetail = 0;
            GrassUvSizePercent = DefaultScaledUvSize;
            GrassDepthStrengthPercent = 0;
            GrassUvOffsetX = GrassUvOffsetY = GrassUvRotation = 0;
            GrassFilterColor = 0xffffff;
            GrassFilterOpacityPercent = 0;
        }

        // Grass and gravel road: 300 = original size, 3000 = former 1000.
        internal const int SurfaceSliderScale = 3, DefaultScaledUvSize = 100 * SurfaceSliderScale;

        private static int ScaledSlider(int value, int minimum) =>
            Math.Max(minimum, (int)Math.Round(value / (double)SurfaceSliderScale, MidpointRounding.AwayFromZero));

        internal void MigrateSurfaceScales()
        {
            if (SurfaceScaleVersion >= 1) return;
            GrassUvSizePercent = Math.Min(MaxTextureUvSize, GrassUvSizePercent * SurfaceSliderScale);
            GrassDepthStrengthPercent = Math.Min(MaxTextureDepthStrength, GrassDepthStrengthPercent * SurfaceSliderScale);
            RoadGravelUvSizePercent = Math.Min(MaxTextureUvSize, RoadGravelUvSizePercent * SurfaceSliderScale);
            RoadGravelDepthStrengthPercent = Math.Min(MaxTextureDepthStrength, RoadGravelDepthStrengthPercent * SurfaceSliderScale);
            GrassModeProfiles = ScaleProfileSliders(GrassModeProfiles);
            RoadGravelModeProfiles = ScaleProfileSliders(RoadGravelModeProfiles);
            SurfaceScaleVersion = 1;
        }

        private static string ScaleProfileSliders(string encoded)
        {
            if (string.IsNullOrEmpty(encoded)) return encoded;
            var modes = encoded.Split(';');
            for (int mode = 0; mode < modes.Length; mode++)
            {
                var values = modes[mode].Split(',');
                for (int i = 0; i < 2 && i < values.Length; i++)
                    if (double.TryParse(values[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value))
                        values[i] = Math.Min(i == 0 ? MaxTextureUvSize : MaxTextureDepthStrength, value * SurfaceSliderScale)
                            .ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                modes[mode] = string.Join(",", values);
            }
            return string.Join(";", modes);
        }

        private void ApplyGrassToSystem()
        {
            Mod.Grass?.Configure(TexturesEnabled && GrassEnabled && (GrassDetail != 0 || GrassUvSizePercent != DefaultScaledUvSize ||
                GrassDepthStrengthPercent != 0 || GrassUvOffsetX != 0 || GrassUvOffsetY != 0 ||
                GrassUvRotation != 0 || TextureColorFilter.IsActive(GrassFilterColor, GrassFilterOpacityPercent)),
                GrassDetail, GrassDetail == 2 ? RoadTextureSource.Custom : RoadTextureSource.Generated,
                ScaledSlider(GrassUvSizePercent, 1), ScaledSlider(GrassDepthStrengthPercent, 0), 1f,
                GrassUvOffsetX, GrassUvOffsetY, GrassUvRotation, 0, 100, 100, 100, 50,
                GrassFilterColor, GrassFilterOpacityPercent);
        }
    }
}


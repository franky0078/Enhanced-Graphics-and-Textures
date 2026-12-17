using System;
using System.Diagnostics;
using System.IO;
using Game.Settings;

namespace Advanced_Graphics
{
    public sealed partial class Setting
    {
        public const string HarborSidewalkSection = "Harbor sidewalk";
        public const string HarborSidewalkGroup = "Harbor sidewalk materials";

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool HarborSidewalkEnabled { get; set; }

        private int m_HarborSidewalkDetail;
        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = 2, step = 1, scalarMultiplier = 1)]
        public int HarborSidewalkDetail
        {
            get => m_HarborSidewalkDetail;
            set => SwitchTextureMode(HarborSidewalkSurface, ref m_HarborSidewalkDetail, value);
        }

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 10, max = MaxTextureUvSize, step = 5, scalarMultiplier = 1)]
        public int HarborSidewalkUvSizePercent { get; set; } = 100;

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureDepthStrength, step = 25, scalarMultiplier = 1)]
        public int HarborSidewalkDepthStrengthPercent { get; set; }

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureUvOffset, step = 5, scalarMultiplier = 1)]
        public int HarborSidewalkUvOffsetX { get; set; }

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureUvOffset, step = 5, scalarMultiplier = 1)]
        public int HarborSidewalkUvOffsetY { get; set; }

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = 360, step = 1, scalarMultiplier = 1)]
        public int HarborSidewalkUvRotation { get; set; }

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseHarborSidewalkNormalMap { get; set; } = false;

        // Off by default: the yellow line on the harbor curb becomes grey concrete.
        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool HarborYellowCurbLine { get; set; }

        [SettingsUIHidden]
        public int HarborSidewalkFilterColor { get; set; } = 0xffffff;

        [SettingsUIHidden]
        public int HarborSidewalkFilterOpacityPercent { get; set; } = 100;

        [SettingsUIHidden]
        public string HarborSidewalkModeProfiles { get; set; } = "";

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool OpenHarborSidewalkTextureFolder
        {
            set
            {
                if (!value) return;
                try
                {
                    Directory.CreateDirectory(TextureStorage.HarborSidewalk);
                    Process.Start(new ProcessStartInfo { FileName = TextureStorage.HarborSidewalk, UseShellExecute = true });
                }
                catch (Exception ex) { Mod.log.Error(ex, "Could not open harbor sidewalk texture folder."); }
            }
        }

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool ReloadHarborSidewalkTexture { set { if (value) Mod.HarborSidewalk?.ReloadCustomTexture(); } }

        [SettingsUISection(HarborSidewalkSection, HarborSidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool ResetHarborSidewalk { set { if (value) { SetHarborSidewalkDefaults(); ApplyAndSave(); } } }

        private void SetHarborSidewalkDefaults()
        {
            ClearTextureModeProfiles(HarborSidewalkSurface); UseHarborSidewalkNormalMap = false;
            HarborSidewalkEnabled = false;
            HarborSidewalkDetail = 0;
            HarborSidewalkUvSizePercent = 100;
            HarborSidewalkDepthStrengthPercent = 0;
            HarborSidewalkUvOffsetX = HarborSidewalkUvOffsetY = HarborSidewalkUvRotation = 0;
            HarborSidewalkFilterColor = 0xffffff;
            HarborSidewalkFilterOpacityPercent = 0;
        }

        // Only modes 1 and 2 need a tile; Original is edited in place by HarborAtlasSystem.
        private void ApplyHarborSidewalkToSystem()
        {
            Mod.HarborSidewalk?.Configure(TexturesEnabled && HarborSidewalkEnabled && HarborSidewalkDetail != 0,
                HarborSidewalkDetail, HarborSidewalkDetail == 2 ? RoadTextureSource.Custom : RoadTextureSource.Generated,
                HarborSidewalkUvSizePercent, HarborSidewalkDepthStrengthPercent, 1f,
                HarborSidewalkUvOffsetX, HarborSidewalkUvOffsetY, HarborSidewalkUvRotation, 0, 100, 100, 100, 50,
                HarborSidewalkFilterColor, HarborSidewalkFilterOpacityPercent);
        }
    }
}

using System;
using System.Diagnostics;
using System.IO;
using Game.Settings;

namespace Advanced_Graphics
{
    public sealed partial class Setting
    {
        public const string HarborSection = "Harbor";
        public const string HarborGroup = "Harbor materials";

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool HarborEnabled { get; set; }

        private int m_HarborDetail;
        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = 2, step = 1, scalarMultiplier = 1)]
        public int HarborDetail
        {
            get => m_HarborDetail;
            set => SwitchTextureMode(HarborSurface, ref m_HarborDetail, value);
        }

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 10, max = MaxTextureUvSize, step = 5, scalarMultiplier = 1)]
        public int HarborUvSizePercent { get; set; } = 100;

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureDepthStrength, step = 25, scalarMultiplier = 1)]
        public int HarborDepthStrengthPercent { get; set; }

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureUvOffset, step = 5, scalarMultiplier = 1)]
        public int HarborUvOffsetX { get; set; }

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = MaxTextureUvOffset, step = 5, scalarMultiplier = 1)]
        public int HarborUvOffsetY { get; set; }

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUISlider(min = 0, max = 360, step = 1, scalarMultiplier = 1)]
        public int HarborUvRotation { get; set; }

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseHarborNormalMap { get; set; } = false;

        [SettingsUIHidden]
        public int HarborFilterColor { get; set; } = 0xffffff;

        [SettingsUIHidden]
        public int HarborFilterOpacityPercent { get; set; } = 100;

        [SettingsUIHidden]
        public string HarborModeProfiles { get; set; } = "";

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool OpenHarborTextureFolder
        {
            set
            {
                if (!value) return;
                try
                {
                    Directory.CreateDirectory(TextureStorage.Harbor);
                    Process.Start(new ProcessStartInfo { FileName = TextureStorage.Harbor, UseShellExecute = true });
                }
                catch (Exception ex) { Mod.log.Error(ex, "Could not open harbor texture folder."); }
            }
        }

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool ReloadHarborTexture { set { if (value) Mod.Harbor?.ReloadCustomTexture(); } }

        [SettingsUISection(HarborSection, HarborGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        [SettingsUIButton]
        public bool ResetHarbor { set { if (value) { SetHarborDefaults(); ApplyAndSave(); } } }

        // Harbor road lanes (surface HarborDriveLane400cm), edited in the road wear tab.
        [SettingsUIHidden] public bool HarborLaneEnabled { get; set; }
        [SettingsUIHidden] public bool HarborLaneColorSelected { get; set; }
        [SettingsUIHidden] public int HarborLaneColor { get; set; } = 0xffffff;
        [SettingsUIHidden] public int HarborLaneColorOpacity { get; set; } = 100;
        [SettingsUIHidden] public int HarborLaneGloss { get; set; } = -1;
        [SettingsUIHidden] public int HarborLaneDepth { get; set; } = 100;
        // Lane effect strength: 0 = like the road, 100 = as set.
        [SettingsUIHidden] public int HarborLaneOpacity { get; set; } = 100;

        internal void ResetHarborLane()
        {
            HarborLaneEnabled = HarborLaneColorSelected = false;
            HarborLaneColor = 0xffffff;
            HarborLaneColorOpacity = HarborLaneDepth = HarborLaneOpacity = 100;
            HarborLaneGloss = -1;
        }

        private void SetHarborDefaults()
        {
            ClearTextureModeProfiles(HarborSurface); UseHarborNormalMap = false;
            HarborEnabled = false;
            HarborDetail = 0;
            HarborUvSizePercent = 100;
            HarborDepthStrengthPercent = 0;
            HarborUvOffsetX = HarborUvOffsetY = HarborUvRotation = 0;
            HarborFilterColor = 0xffffff;
            HarborFilterOpacityPercent = 0;
        }

        private void ApplyHarborToSystem()
        {
            Mod.Harbor?.Configure(TexturesEnabled && HarborEnabled && (HarborDetail != 0 || HarborUvSizePercent != 100 ||
                HarborDepthStrengthPercent != 0 || HarborUvOffsetX != 0 || HarborUvOffsetY != 0 ||
                HarborUvRotation != 0 || TextureColorFilter.IsActive(HarborFilterColor, HarborFilterOpacityPercent)),
                HarborDetail, HarborDetail == 2 ? RoadTextureSource.Custom : RoadTextureSource.Generated,
                HarborUvSizePercent, HarborDepthStrengthPercent, 1f,
                HarborUvOffsetX, HarborUvOffsetY, HarborUvRotation, 0, 100, 100, 100, 50,
                HarborFilterColor, HarborFilterOpacityPercent);
        }
    }
}

using Game.Settings;

namespace Advanced_Graphics
{
    // Harbor curbs: like road curbs (default) or own settings.
    public sealed partial class Setting
    {
        [SettingsUIHidden] public bool HarborCurbOwn { get; set; }
        [SettingsUIHidden] public int HarborCurbMode { get; set; }
        [SettingsUIHidden] public int HarborCurbSize { get; set; } = 100;
        [SettingsUIHidden] public int HarborCurbJointSpacing { get; set; }
        [SettingsUIHidden] public int HarborCurbJointOpacity { get; set; } = 100;
        [SettingsUIHidden] public int HarborCurbDepth { get; set; } = 100;
        [SettingsUIHidden] public int HarborCurbRotation { get; set; }
        [SettingsUIHidden] public int HarborCurbOffsetX { get; set; }
        [SettingsUIHidden] public int HarborCurbOffsetY { get; set; }
        [SettingsUIHidden] public int HarborCurbColor { get; set; } = 0xffffff;
        [SettingsUIHidden] public int HarborCurbOpacity { get; set; } = 100;
        [SettingsUIHidden] public bool HarborCurbNormalMap { get; set; }

        internal void ResetHarborCurb()
        {
            HarborCurbOwn = HarborCurbNormalMap = HarborYellowCurbLine = false;
            HarborCurbMode = HarborCurbJointSpacing = HarborCurbRotation = HarborCurbOffsetX = HarborCurbOffsetY = 0;
            HarborCurbSize = HarborCurbDepth = HarborCurbJointOpacity = HarborCurbOpacity = 100;
            HarborCurbColor = 0xffffff;
        }
    }
}

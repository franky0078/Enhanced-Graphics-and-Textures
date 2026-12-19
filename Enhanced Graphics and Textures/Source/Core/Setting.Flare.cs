using System;
using Game.Settings;

namespace Advanced_Graphics
{
    // Lens flare and sun glare, edited in the in-game graphics window. 100 % = game value.
    public sealed partial class Setting
    {
        public const int MaxLensFlarePercent = 300, MinLensFlareSizePercent = 25, MaxLensFlareSizePercent = 300, MaxSunGlarePercent = 200;

        private int m_LensFlarePercent = 100;
        [SettingsUIHidden]
        [SettingsUISection(MainSection, BloomGroup)]
        public int LensFlarePercent
        {
            get => m_LensFlarePercent;
            set => m_LensFlarePercent = Math.Max(0, Math.Min(MaxLensFlarePercent, value));
        }

        private int m_LensFlareSizePercent = 100;
        [SettingsUIHidden]
        [SettingsUISection(MainSection, BloomGroup)]
        public int LensFlareSizePercent
        {
            get => m_LensFlareSizePercent;
            set => m_LensFlareSizePercent = Math.Max(MinLensFlareSizePercent, Math.Min(MaxLensFlareSizePercent, value));
        }

        private int m_SunGlarePercent = 100;
        [SettingsUIHidden]
        [SettingsUISection(MainSection, BloomGroup)]
        public int SunGlarePercent
        {
            get => m_SunGlarePercent;
            set => m_SunGlarePercent = Math.Max(0, Math.Min(MaxSunGlarePercent, value));
        }

        internal void ResetFlareDefaults()
        {
            LensFlarePercent = 100;
            LensFlareSizePercent = 100;
            SunGlarePercent = 100;
        }
    }
}

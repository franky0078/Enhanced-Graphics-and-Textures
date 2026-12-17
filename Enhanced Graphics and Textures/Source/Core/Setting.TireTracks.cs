using System;
using System.Diagnostics;
using System.IO;
using Game.Settings;

namespace Advanced_Graphics
{
    public sealed partial class Setting
    {
        internal const int MaxTireRoadDensity = 300;
        internal const int DefaultTireRoadDensity = 25, DefaultTireJunctionChance = 50, DefaultTireJunctionAmount = 2, DefaultTireOpacity = 65, DefaultTireDepth = 50, MaxTireOpacity = 200;

        public bool WearTireTracksDisabled => TexturesDisabled || !WearTireTracks;

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool WearTireTracks { get; set; }

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(WearTireTracksDisabled))]
        [SettingsUISlider(min = 0, max = MaxTireRoadDensity, step = 1, scalarMultiplier = 1)]
        public int WearTireRoadDensity { get; set; } = DefaultTireRoadDensity;

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(WearTireTracksDisabled))]
        [SettingsUISlider(min = 0, max = 100, step = 5, scalarMultiplier = 1)]
        public int WearTireJunctionChance { get; set; } = DefaultTireJunctionChance;

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(WearTireTracksDisabled))]
        [SettingsUISlider(min = 1, max = 8, step = 1, scalarMultiplier = 1)]
        public int WearTireJunctionAmount { get; set; } = DefaultTireJunctionAmount;

        public enum TireJunctionTracks { Both, Straight, Curved }

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(WearTireTracksDisabled))]
        public TireJunctionTracks WearTireJunctionMode { get; set; }

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(WearTireTracksDisabled))]
        [SettingsUISlider(min = 0, max = MaxTireOpacity, step = 5, scalarMultiplier = 1)]
        public int WearTireOpacity { get; set; } = DefaultTireOpacity;

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(WearTireTracksDisabled))]
        [SettingsUISlider(min = 0, max = 400, step = 10, scalarMultiplier = 1)]
        public int WearTireDepth { get; set; } = DefaultTireDepth;

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIButton]
        public bool OpenTireTrackFolder
        {
            set
            {
                if (!value) return;
                try
                {
                    Directory.CreateDirectory(TextureStorage.RoadTireTracks);
                    Process.Start(new ProcessStartInfo { FileName = TextureStorage.RoadTireTracks, UseShellExecute = true });
                }
                catch (Exception ex) { Mod.log.Error(ex, "Could not open the tire track decal folder."); }
            }
        }

        [SettingsUISection(MainSection, RoadWearGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(WearTireTracksDisabled))]
        [SettingsUIButton]
        public bool ReloadTireTracks { set { if (value) Mod.RoadTireTracks?.Reload(); } }

        // Harbor roads can carry more tracks than other roads.
        internal const int DefaultHarborTireRoadDensity = 60, DefaultHarborTireJunctionChance = 80, DefaultHarborTireJunctionAmount = 3, DefaultHarborTireOpacity = 80;
        // Track width in % (trucks are wider); track opacity on new roads.
        internal const int DefaultHarborTireWidth = 100, DefaultTireNewRoads = 30;

        [SettingsUIHidden] public int WearTireNewRoads { get; set; } = DefaultTireNewRoads;
        [SettingsUIHidden] public int WearTireHarborWidth { get; set; } = DefaultHarborTireWidth;

        [SettingsUIHidden] public bool WearTireHarbor { get; set; }
        [SettingsUIHidden] public int WearTireHarborRoadDensity { get; set; } = DefaultHarborTireRoadDensity;
        [SettingsUIHidden] public int WearTireHarborJunctionChance { get; set; } = DefaultHarborTireJunctionChance;
        [SettingsUIHidden] public int WearTireHarborJunctionAmount { get; set; } = DefaultHarborTireJunctionAmount;
        [SettingsUIHidden] public int WearTireHarborOpacity { get; set; } = DefaultHarborTireOpacity;

        internal void ResetHarborTireTracks()
        {
            WearTireHarbor = false;
            WearTireHarborRoadDensity = DefaultHarborTireRoadDensity;
            WearTireHarborJunctionChance = DefaultHarborTireJunctionChance;
            WearTireHarborJunctionAmount = DefaultHarborTireJunctionAmount;
            WearTireHarborOpacity = DefaultHarborTireOpacity;
            WearTireHarborWidth = DefaultHarborTireWidth;
        }
    }
}

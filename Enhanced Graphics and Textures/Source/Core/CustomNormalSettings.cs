using Game.Settings;

namespace Advanced_Graphics
{
    public sealed partial class Setting
    {
        [SettingsUISection(RoadSection, RoadGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseRoadNormalMap { get; set; } = false;

        [SettingsUISection(SidewalkSection, SidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseSidewalkNormalMap { get; set; } = false;

        [SettingsUIHideByCondition(typeof(Setting), nameof(LegacySurfacesHidden))]

        [SettingsUISection(AlleySidewalkSection, AlleySidewalkGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseAlleySidewalkNormalMap { get; set; } = false;

        [SettingsUISection(GravelSection, GravelGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseRoadGravelNormalMap { get; set; } = false;

        [SettingsUIHideByCondition(typeof(Setting), nameof(LegacySurfacesHidden))]

        [SettingsUISection(GravelSidewalkSection, ShoulderGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseGravelShoulderNormalMap { get; set; } = false;

        [SettingsUISection(RailSection, RailGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseRailNormalMap { get; set; } = false;

        [SettingsUISection(GrassSection, GrassGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseGrassNormalMap { get; set; } = false;

        [SettingsUISection(FootpathSection, FootpathGroup)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(TexturesDisabled))]
        public bool UseFootpathNormalMap { get; set; } = false;

        [SettingsUIHidden] public bool UseCurbNormalMap { get; set; }

        internal bool GetCustomNormalEnabled(string surface)
        {
            switch (surface)
            {
                case "curb": return UseCurbNormalMap;
                case "road": case "Road_BaseColor.png": return UseRoadNormalMap;
                case "sidewalk": case "Sidewalk_BaseColor.png": return UseSidewalkNormalMap;
                case "alley": case "AlleySidewalk_BaseColor.png": return UseAlleySidewalkNormalMap;
                case "gravel": case "RoadGravel_BaseColor.png": return UseRoadGravelNormalMap;
                case "shoulder": case "GravelShoulder_BaseColor.png": return UseGravelShoulderNormalMap;
                case "rail": case "RailGravel_BaseColor.png": return UseRailNormalMap;
                case "grass": case "Grass_BaseColor.png": return UseGrassNormalMap;
                case "footpath": case "Footpath_BaseColor.png": return UseFootpathNormalMap;
                case "harbor": case "Harbor_BaseColor.png": return UseHarborNormalMap;
                case "harborSidewalk": case "HarborSidewalk_BaseColor.png": return UseHarborSidewalkNormalMap;
                default: return false;
            }
        }
        internal bool SetCustomNormalEnabled(string surface, bool enabled)
        {
            switch (surface)
            {
                case "curb": UseCurbNormalMap = enabled; break;
                case "road": UseRoadNormalMap = enabled; break;
                case "sidewalk": UseSidewalkNormalMap = enabled; break;
                case "alley": UseAlleySidewalkNormalMap = enabled; break;
                case "gravel": UseRoadGravelNormalMap = enabled; break;
                case "shoulder": UseGravelShoulderNormalMap = enabled; break;
                case "rail": UseRailNormalMap = enabled; break;
                case "grass": UseGrassNormalMap = enabled; break;
                case "footpath": UseFootpathNormalMap = enabled; break;
                case "harbor": UseHarborNormalMap = enabled; break;
                case "harborSidewalk": UseHarborSidewalkNormalMap = enabled; break;
                default: return false;
            }
            return true;
        }
    }
}

using System;

namespace Advanced_Graphics
{
    // Game 1.7.0f1 moved net surfaces to surface assets and renamed their batches and textures
    // (e.g. RoadEUWorldspace_BaseColor_ -> Asphalt_WorldspaceBaseColor_). Old names stay for older game versions.
    internal static class SurfaceNames
    {
        // Game 1.7+: net surfaces are surface assets; gravel sidewalk and alley sidewalk surfaces no longer exist.
        internal static readonly bool SurfaceAssets = Type.GetType("Game.Prefabs.NetSurfaceInitializeSystem, Game") != null;

        internal static readonly string[] AsphaltColor = { "RoadEUWorldspace_BaseColor_", "Asphalt_WorldspaceBaseColor_" };
        internal static readonly string[] AsphaltNormal = { "RoadEUWorldspace_Normal_", "Asphalt_WorldspaceNormal_" };

        internal static readonly string[] RoadAtlasColor = { "RoadEU_BaseColor_", "ConcreteSidewalk_BaseColor_" };
        internal static readonly string[] RoadAtlasNormal = { "RoadEU_Normal_", "ConcreteSidewalk_Normal_" };
        internal static readonly string[] RoadAtlasAny = { "RoadEU_", "ConcreteSidewalk_" };

        internal static readonly string[] GravelMaterial = { "Batch (Gravel_", "Batch (GravelRoad_" };
        internal static readonly string[] GravelColor = { "GravelWorldspace_BaseColor_", "GravelRoad_WorldspaceBaseColor_" };
        internal static readonly string[] GravelNormal = { "GravelWorldspace_Normal_", "GravelRoad_WorldspaceNormal_" };

        internal static readonly string[] RailMaterial = { "Batch (TrainSubwayTrack_", "Batch (RailBallast_" };
        internal static readonly string[] RailColor = { "TrainGravelWorldspace_BaseColor_", "Ballast_Tracks_BaseColor_" };
        internal static readonly string[] RailNormal = { "TrainGravelWorldspace_Normal_", "Ballast_Tracks_Normal_" };

        // 1.7 name for footpaths is not confirmed yet; the second entries follow the new naming scheme.
        // 1.7 test cities only contain PathwayTiles footpaths.
        internal static readonly string[] FootpathMaterial = { "Batch (PathwayPavement", "Batch (PathwayTiles" };
        internal static readonly string[] FootpathColor = { "PathwayPavementWorldspace_BaseColor_", "PathwayPavement_WorldspaceBaseColor_", "PathwayTilesWorldspace_BaseColor_" };
        internal static readonly string[] FootpathNormal = { "PathwayPavementWorldspace_Normal_", "PathwayPavement_WorldspaceNormal_", "PathwayTilesWorldspace_Normal_" };

        // 1.7: Batch (RoadGrassTemperate_…) with RoadGrassTemperate_WorldspaceBaseColor_…; other climates may use other suffixes.
        internal static readonly string[] GrassMaterial = { "Batch (RoadGrass" };

        internal static bool IsGrassColor(string name) => name != null &&
            (name.StartsWith("Grass01_BaseColor", StringComparison.Ordinal) ||
             name.StartsWith("RoadGrass", StringComparison.Ordinal) && name.IndexOf("_WorldspaceBaseColor_", StringComparison.Ordinal) > 0);

        internal static bool IsGrassNormal(string name) => name != null &&
            (name.StartsWith("Grass01_Normal", StringComparison.Ordinal) ||
             name.StartsWith("RoadGrass", StringComparison.Ordinal) && name.IndexOf("_WorldspaceNormal_", StringComparison.Ordinal) > 0);

        // Game 1.7 harbor roads: HarborIntersectionMiddle400cm worldspace maps.
        internal static bool IsHarborColor(string name) => name != null &&
            name.StartsWith("Harbor", StringComparison.Ordinal) && name.IndexOf("_WorldspaceBaseColor_", StringComparison.Ordinal) > 0;

        internal static bool IsHarborNormal(string name) => name != null &&
            name.StartsWith("Harbor", StringComparison.Ordinal) && name.IndexOf("_WorldspaceNormal_", StringComparison.Ordinal) > 0;

        internal static bool StartsWithAny(string name, string[] prefixes)
        {
            if (name == null) return false;
            foreach (var prefix in prefixes)
                if (name.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}

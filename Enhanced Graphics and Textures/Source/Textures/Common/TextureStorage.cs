using System;
using System.IO;
using UnityEngine;

namespace Advanced_Graphics
{
    internal static class TextureStorage
    {
        internal static string DataRoot => Path.Combine(Application.persistentDataPath, "ModsData", "Enhanced_Graphics_and_Textures");
        internal static string DefaultRoot => Path.Combine(DataRoot, "Textures");
        // Texture folder of the active texture profile; null = shared folder.
        internal static string ProfileRoot { get; set; }
        internal static string Root => ProfileRoot ?? DefaultRoot;
        internal static string Road => Path.Combine(Root, "Road");
        internal static string RoadTireTracks => Path.Combine(Road, "TireTracks");
        internal static string RoadCracks => Path.Combine(Road, "Cracks");
        internal static string Sidewalk => Path.Combine(Root, "Sidewalk");
        internal static string AlleySidewalk => Path.Combine(Root, "AlleySidewalk");
        internal static string Footpath => Path.Combine(Root, "Footpath");
        internal static string Harbor => Path.Combine(Root, "Harbor");
        internal static string HarborSidewalk => Path.Combine(Root, "HarborSidewalk");
        internal static string Grass => Path.Combine(Root, "Grass");
        internal static string Rail => Path.Combine(Root, "Rail");
        internal static string RailCrossing => Path.Combine(Rail, "Crossing");
        internal static string RoadGravel => Path.Combine(Root, "Gravel");
        internal static string GravelShoulder => Path.Combine(Root, "GravelSidewalk");
        internal static void EnsureDirectories()
        {
            var folders = new[] { Road, RoadCracks, RoadTireTracks, Footpath, Harbor, HarborSidewalk, Grass, Sidewalk, AlleySidewalk, Rail, RailCrossing, RoadGravel, GravelShoulder };
            foreach (string folder in folders)
            {
                try { Directory.CreateDirectory(folder); }
                catch (Exception ex) { Mod.log.Error(ex, "Could not create texture folder."); }
            }
        }
    }
}

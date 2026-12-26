using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Advanced_Graphics
{
    // Harbor atlas (1.7): GPU copy per map; only changed column ranges are uploaded.
    public partial class HarborAtlasSystem : GameSystemBase
    {
        private const string ColorSlot = "_BaseColorMap", NormalSlot = "_NormalMap", MaskSlot = "_MaskMap";
        private const string NetShader = "BH/NetCompositionMeshLitShader";
        private const int MapColor = 0, MapNormal = 1, MapMask = 2;
        private const int RegionEdge = 0, RegionWalk = 1, RegionLane = 2, RegionGate = 3, RegionWrap = 4, Regions = 5;
        // Atlas columns, measured on the 4096 px atlas.
        private const float Reference = 4096f;
        private const int YellowLeft = 244, YellowRight = 356, YellowShift = 112;
        // Curb edge: gutter 0..26, face 26..272, top 272..332 (0.2 m each), yellow line.
        private const int EdgeRight = 410, CurbFaceLeft = 26, CurbTopLeft = 272, CurbTopRight = 332;
        private const float CurbStripMetres = 0.2f, AtlasLengthMetres = 21.32f;
        private const int WalkLeft = 410, WalkRight = 1533, WalkTile = 1066;
        // Lane columns from mesh UVs; 40 px padding keeps mips off the grey neighbours.
        private const int LaneLeft = 2760, LaneRight = 3784, LanePad = 40;
        // Sidewalk road strip wraps at u = 0: the right end repeats the gutter.
        private const int WrapLeft = LaneRight + LanePad;
        // Paver band of the gate road shoulder (HarborGateShoulder200cm).
        private const int GateLeft = 1599, GateRight = 2234, GateAnchor = 1820;
        // Gate shoulder: 184 px/m across, 16 m along; a 4 m tile repeats 4 times.
        private const int GateTile = 736, GateRepeats = 4;
        // Atlas spans 16.67 m x 21.32 m: the sidewalk tile repeats 5 times along.
        private const int WalkRepeats = 5;
        // Lanes are 4 m wide over 16 m: the 4 m harbor tile repeats 4 times.
        private const int LaneRepeats = 4;

        private struct Look
        {
            internal int LaneTint, LaneTintStrength, LaneGloss, LaneDepth, LaneGlossWeight;
            internal bool Walk, HideYellow, LaneSurface;
            internal int WalkDetail, WalkDepth, WalkFilter, WalkFilterOpacity, Tile, LaneTile;
            // Curb tile: 0 = original curb, 1 = road curb settings, 2 = own harbor curb settings.
            internal int Curb, CurbRevision;
            internal bool CurbNormal;

            internal bool IsDefault => LaneTint < 0 && LaneGloss < 0 && LaneDepth == 100 && !LaneSurface && !Walk && !HideYellow && Curb == 0;
            internal bool UsesTile => Walk && WalkDetail != 0;

            internal bool Same(Look o) => LaneTint == o.LaneTint && LaneTintStrength == o.LaneTintStrength && LaneGlossWeight == o.LaneGlossWeight &&
                LaneGloss == o.LaneGloss && LaneDepth == o.LaneDepth && Walk == o.Walk && HideYellow == o.HideYellow &&
                WalkDetail == o.WalkDetail && WalkDepth == o.WalkDepth && WalkFilter == o.WalkFilter &&
                WalkFilterOpacity == o.WalkFilterOpacity && Tile == o.Tile && LaneSurface == o.LaneSurface && LaneTile == o.LaneTile &&
                Curb == o.Curb && CurbRevision == o.CurbRevision && CurbNormal == o.CurbNormal;

            // Which column range of which map this look changes.
            internal bool Needs(int region, int map)
            {
                switch (region)
                {
                    // Yellow line is colour only; the curb changes colour and, with relief, normals.
                    case RegionEdge: return map == MapColor ? HideYellow || Curb != 0 : map == MapNormal && Curb != 0 && CurbNormal;
                    case RegionWrap: return LaneSurface;
                    case RegionWalk:
                    case RegionGate:
                        if (!Walk) return false;
                        if (UsesTile) return true;
                        // Gate pavers are matched to the sidewalk brightness in Original mode.
                        if (region == RegionGate && map == MapColor) return true;
                        return map == MapColor ? TextureColorFilter.IsActive(WalkFilter, WalkFilterOpacity) : map == MapNormal && WalkDepth != 0;
                    default:
                        if (LaneSurface) return true;
                        return map == MapColor ? LaneTint >= 0 : map == MapNormal ? LaneDepth != 100 : LaneGloss >= 0;
                }
            }

            // Identifies what a column range of a map shows; 0 = original pixels.
            internal int Key(int region, int map)
            {
                if (!Needs(region, map)) return 0;
                unchecked
                {
                    int h = 17 + region * 7919 + map * 104729;
                    if (region == RegionEdge)
                        h = (((h * 31 + (HideYellow ? 1 : 0)) * 31 + Curb) * 31 + CurbRevision) * 31 + (CurbNormal ? 1 : 0);
                    else if (region == RegionWalk || region == RegionGate)
                        h = ((((h * 31 + WalkDetail) * 31 + WalkDepth) * 31 + WalkFilter) * 31 + WalkFilterOpacity) * 31 + Tile;
                    else if (region == RegionLane)
                        h = ((((((h * 31 + (LaneSurface ? 1 : 0)) * 31 + LaneTile) * 31 + LaneTint) * 31 + LaneTintStrength) * 31 + LaneDepth) * 31 + LaneGloss) * 31 + LaneGlossWeight;
                    return h == 0 ? 1 : h;
                }
            }
        }

        private sealed class Atlas
        {
            internal Texture[] Source = new Texture[3];
            internal RenderTexture[] Applied = new RenderTexture[3];
            // Original pixels per [region][map], read once.
            internal Color32[][][] Bands = { new Color32[3][], new Color32[3][], new Color32[3][], new Color32[3][], new Color32[3][] };
            // Key of what each [region, map] currently shows on the GPU.
            internal int[,] Shown = new int[Regions, 3];
            internal int Width, Height;
            internal int[] Left = new int[Regions], Right = new int[Regions];
            internal float Smoothness = 1f;
            internal Color32 WalkMask, LaneMask, GateMask;
            internal float GateLevel = -1f;
            internal Look Built;
            internal bool HasBuilt;
        }

        private sealed class Binding
        {
            internal Atlas Atlas;
            internal bool VirtualTexturing;
        }

        // Part of a finished job, uploaded within the per-frame budget.
        private struct Chunk
        {
            internal BandJob Job;
            internal int Y, Rows;
        }

        private sealed class BandJob
        {
            internal Atlas Atlas;
            internal int Region, Map, Key;
            internal Color32[] Pixels;
            internal CurbPaint Curb;
        }

        // Curb paint jobs (face, top) on copies of the edge band, run in the background.
        private sealed class CurbPaint
        {
            internal NativeArray<Color32> Target, Source;
            internal CurbPaintRowsJob Face, Top;
            internal readonly List<NativeArray<Color32>> Owned = new List<NativeArray<Color32>>();

            internal void Dispose()
            {
                foreach (var array in Owned) if (array.IsCreated) array.Dispose();
                Owned.Clear();
            }
        }

        private sealed class TileData
        {
            internal Color32[] Color, Normal;
            internal int Width, Height, NormalWidth, NormalHeight;
            // Harbor road normals use game channels (X in alpha), sidewalk tiles RGB (X in red).
            internal bool GameNormal;
            // Filter already applied to the tile colour.
            internal int FilterColor = 0xffffff, FilterOpacity;
        }

        // Tile of a surface system, read once per revision.
        private sealed class TileSource
        {
            internal Texture Color, Normal;
            internal int Key = int.MinValue;
            internal TileData Data;
            internal float WaitSince = -1f;

            internal void Reset()
            {
                Color = Normal = null;
                Key = int.MinValue;
                Data = null;
                WaitSince = -1f;
            }
        }

        private readonly Dictionary<Material, Binding> m_Materials = new Dictionary<Material, Binding>();
        private readonly Dictionary<Texture, Atlas> m_Atlases = new Dictionary<Texture, Atlas>();
        private readonly MaterialScanGate m_ScanGate = new MaterialScanGate();
        private Task<List<BandJob>> m_Work;
        // Uploads in row chunks per frame; mips and materials after the last chunk.
        private const int ChunkRows = 512;
        private const double UploadBudgetMs = 4.0;
        private List<Chunk> m_Uploads;
        private int m_UploadIndex;
        private HashSet<RenderTexture> m_Touched;
        private List<Atlas> m_UploadAtlases;
        private Look m_UploadLook;
        private List<Atlas> m_WorkAtlases;
        private Look m_Wanted, m_WorkLook;
        private bool m_Active, m_ForceScan = true, m_Unsupported;
        private int m_Version, m_WorkVersion, m_Frames;
        private float m_SettleAt;
        private readonly TileSource m_WalkTile = new TileSource(), m_LaneTile = new TileSource();

        // Harbor materials using the edited atlas; -1 while nothing is changed.
        internal int MatchCount => m_Active ? m_Materials.Count : -1;

        protected override void OnUpdate()
        {
            var s = Mod.ActiveSetting;
            if (s == null || s.HasPendingApply) return;
            using var ownTime = TexturePerformance.MeasureSystem("Harbor atlas");
            var look = ReadLook(s);
            if (!s.TexturesEnabled || !SurfaceNames.SurfaceAssets || look.IsDefault || Unsupported())
            {
                if (m_Active) RestoreNow();
                return;
            }
            if (!m_Active) { m_Active = true; m_ForceScan = true; }
            CompleteWork();
            if (m_Work != null || m_Uploads != null) return;
            DropLostTargets();
            // Without a tile after 5 s (e.g. missing PNG) the original stays.
            if (look.UsesTile && !TileReady(m_WalkTile, Mod.HarborSidewalk, false))
            {
                if (Waiting(m_WalkTile)) return;
                look.WalkDetail = 0;
            }
            if (look.LaneSurface && !TileReady(m_LaneTile, Mod.Harbor, true))
            {
                if (Waiting(m_LaneTile)) return;
                look.LaneSurface = false;
            }
            if (look.UsesTile) look.Tile = m_WalkTile.Key;
            if (look.LaneSurface) look.LaneTile = m_LaneTile.Key;
            if (!look.Same(m_Wanted))
            {
                m_Wanted = look;
                m_Version++;
                m_SettleAt = UnityEngine.Time.unscaledTime + 0.3f;
            }
            if (UnityEngine.Time.unscaledTime < m_SettleAt) return;
            // The counter restarts with every check; otherwise the batch signature is computed every frame.
            bool poll = ++m_Frames >= 120;
            if (poll) m_Frames = 0;
            if (m_ForceScan || (poll && m_ScanGate.ShouldScan(World, false)))
            {
                m_Frames = 0;
                m_ForceScan = false;
                try { Scan(); }
                catch (Exception ex) { Mod.log.Error(ex, "Harbor atlas scan failed."); }
                m_ScanGate.Passed(World, m_Materials.Count == 0);
            }
            foreach (var atlas in m_Atlases.Values)
            {
                if (atlas.HasBuilt && atlas.Built.Same(m_Wanted)) continue;
                try { StartWork(); }
                catch (Exception ex)
                {
                    Mod.log.Error(ex, "Harbor atlas could not be read.");
                    RestoreNow();
                }
                break;
            }
        }

        // Partial uploads need texture-to-RT copies (all DX11/DX12/Vulkan devices).
        private bool Unsupported()
        {
            if (m_Unsupported) return true;
            if ((SystemInfo.copyTextureSupport & CopyTextureSupport.TextureToRT) != 0) return false;
            m_Unsupported = true;
            Mod.log.Warn("Harbor atlas: texture copies into render textures are not supported; harbor lanes, sidewalks and curb line stay original.");
            return true;
        }

        private static Look ReadLook(Setting s)
        {
            bool lanes = s.HarborLaneEnabled;
            bool walk = s.HarborSidewalkEnabled && (s.HarborSidewalkDetail != 0 || s.HarborSidewalkDepthStrengthPercent != 0 ||
                TextureColorFilter.IsActive(s.HarborSidewalkFilterColor, s.HarborSidewalkFilterOpacityPercent));
            // Lane opacity scales colour, relief and gloss of the lanes; 0 = like the road.
            int strength = lanes ? Mathf.Clamp(s.HarborLaneOpacity, 0, 300) : 100;
            int tint = Mathf.Clamp(Mathf.RoundToInt(s.HarborLaneColorOpacity * strength / 100f), 0, 100);
            var look = new Look
            {
                LaneTint = lanes && (s.HarborLaneColorSelected || s.HarborLaneColor != 0xffffff) && tint > 0 ? s.HarborLaneColor : -1,
                LaneTintStrength = tint,
                LaneGloss = lanes && strength > 0 ? s.HarborLaneGloss : -1,
                LaneGlossWeight = strength,
                LaneDepth = lanes ? Mathf.Clamp(Mathf.RoundToInt(100 + (s.HarborLaneDepth - 100) * strength / 100f), 0, 1000) : 100,
                // Lanes take the harbor road texture so they match e.g. asphalt.
                LaneSurface = s.HarborEnabled && s.HarborDetail != 0,
                Walk = walk,
                WalkDetail = walk ? Mathf.Clamp(s.HarborSidewalkDetail, 0, 2) : 0,
                WalkDepth = walk ? s.HarborSidewalkDepthStrengthPercent : 0,
                WalkFilter = walk ? s.HarborSidewalkFilterColor : 0xffffff,
                WalkFilterOpacity = walk ? s.HarborSidewalkFilterOpacityPercent : 0,
                HideYellow = !s.HarborYellowCurbLine
            };
            var curb = s.HarborCurbOwn ? CurbTexture.Harbor : CurbTexture.Road;
            if (curb.Active)
            {
                look.Curb = s.HarborCurbOwn ? 2 : 1;
                look.CurbRevision = curb.Revision;
                look.CurbNormal = curb.NeedsNormal;
            }
            return look;
        }

        // Reads the tile once per revision; false while it is still being built.
        private static bool TileReady(TileSource source, RoadSurfaceSystemBase surface, bool gameNormal)
        {
            var color = surface?.ActiveColorTexture;
            if (color == null || surface.TextureBuildPending)
            {
                if (source.WaitSince < 0f) source.WaitSince = UnityEngine.Time.unscaledTime;
                return false;
            }
            source.WaitSince = -1f;
            var normal = surface.ActiveNormalTexture;
            int key = unchecked(((surface.ColorRevision * 31 + surface.NormalRevision) * 31 + surface.ActiveFilterColor) * 31 + surface.ActiveFilterOpacity);
            if (source.Data != null && color == source.Color && normal == source.Normal && key == source.Key) return true;
            var tile = new TileData { GameNormal = gameNormal, FilterColor = surface.ActiveFilterColor, FilterOpacity = surface.ActiveFilterOpacity };
            tile.Color = ReadTile(color, false, out tile.Width, out tile.Height);
            if (normal != null) tile.Normal = ReadTile(normal, true, out tile.NormalWidth, out tile.NormalHeight);
            source.Data = tile;
            source.Color = color;
            source.Normal = normal;
            source.Key = key;
            return true;
        }

        private static bool Waiting(TileSource source) =>
            source.WaitSince >= 0f && UnityEngine.Time.unscaledTime - source.WaitSince < 5f;

        private static Color32[] ReadTile(Texture2D texture, bool linear, out int width, out int height)
        {
            width = texture.width;
            height = texture.height;
            if (texture.isReadable) return texture.GetPixels32();
            var copy = SidewalkRoadAtlasSystem.Readback(texture, linear);
            try { return copy.GetPixels32(); }
            finally { UnityEngine.Object.Destroy(copy); }
        }

        private void Scan()
        {
            var gone = new List<Material>();
            foreach (var material in m_Materials.Keys) if (material == null) gone.Add(material);
            foreach (var material in gone) m_Materials.Remove(material);
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material == null || material.shader == null || material.shader.name != NetShader ||
                    !material.HasProperty(ColorSlot)) continue;
                var current = material.GetTexture(ColorSlot);
                if (current == null) continue;
                if (!m_Materials.TryGetValue(material, out var binding))
                {
                    // Materials copied from an edited one already carry the copy.
                    var copied = FindApplied(current);
                    if (copied != null)
                    {
                        m_Materials.Add(material, new Binding { Atlas = copied, VirtualTexturing = UsesVirtualTexturing(copied) });
                        continue;
                    }
                    if (!current.name.StartsWith("HarborDriveLane", StringComparison.Ordinal) ||
                        current.name.IndexOf("BaseColor", StringComparison.Ordinal) < 0) continue;
                    if (!m_Atlases.TryGetValue(current, out var atlas))
                    {
                        atlas = CreateAtlas(material, current);
                        if (atlas == null) continue;
                        m_Atlases.Add(current, atlas);
                    }
                    binding = new Binding { Atlas = atlas, VirtualTexturing = material.IsKeywordEnabled("ENABLE_VT") };
                    m_Materials.Add(material, binding);
                }
                Assign(material, binding);
            }
        }

        private Atlas FindApplied(Texture texture)
        {
            foreach (var atlas in m_Atlases.Values)
                for (int map = 0; map < 3; map++)
                    if (atlas.Applied[map] != null && atlas.Applied[map] == texture) return atlas;
            return null;
        }

        private bool UsesVirtualTexturing(Atlas atlas)
        {
            foreach (var binding in m_Materials.Values) if (binding.Atlas == atlas) return binding.VirtualTexturing;
            return false;
        }

        private static Atlas CreateAtlas(Material material, Texture color)
        {
            if (color.width < 1024 || color.width > 4096 || color.height < 256 || color.height > 4096) return null;
            var normal = material.HasProperty(NormalSlot) ? material.GetTexture(NormalSlot) : null;
            var mask = material.HasProperty(MaskSlot) ? material.GetTexture(MaskSlot) : null;
            if (normal != null && (normal.width != color.width || normal.height != color.height)) normal = null;
            if (mask != null && (mask.width != color.width || mask.height != color.height)) mask = null;
            float scale = color.width / Reference;
            var atlas = new Atlas { Width = color.width, Height = color.height };
            atlas.Source[MapColor] = color;
            atlas.Source[MapNormal] = normal;
            atlas.Source[MapMask] = mask;
            atlas.Left[RegionEdge] = 0;
            atlas.Right[RegionEdge] = Mathf.RoundToInt(EdgeRight * scale);
            atlas.Left[RegionWalk] = Mathf.RoundToInt(WalkLeft * scale);
            atlas.Right[RegionWalk] = Mathf.RoundToInt(WalkRight * scale);
            atlas.Left[RegionLane] = Mathf.RoundToInt((LaneLeft - LanePad) * scale);
            atlas.Right[RegionLane] = Mathf.RoundToInt((LaneRight + LanePad) * scale);
            atlas.Left[RegionGate] = Mathf.RoundToInt(GateLeft * scale);
            atlas.Right[RegionGate] = Mathf.RoundToInt(GateRight * scale);
            atlas.Left[RegionWrap] = Mathf.RoundToInt(WrapLeft * scale);
            atlas.Right[RegionWrap] = color.width;
            if (material.HasProperty("_Smoothness")) atlas.Smoothness = Mathf.Max(0.05f, material.GetFloat("_Smoothness"));
            Mod.LogLater("Harbor atlas: " + color.name + " " + atlas.Width + "x" + atlas.Height +
                (normal != null ? ", normal" : "") + (mask != null ? ", mask" : "") + ", wrap " + color.wrapModeU + ".");
            return atlas;
        }

        // Collects changed column ranges; their pixels are built in the background.
        private void StartWork()
        {
            var look = m_Wanted;
            var tile = look.UsesTile ? m_WalkTile.Data : null;
            var laneTile = look.LaneSurface ? m_LaneTile.Data : null;
            var jobs = new List<BandJob>();
            var atlases = new List<Atlas>();
            try
            {
                foreach (var atlas in m_Atlases.Values)
                {
                    if (atlas.HasBuilt && atlas.Built.Same(look)) continue;
                    atlases.Add(atlas);
                    for (int map = 0; map < 3; map++)
                    {
                        if (atlas.Source[map] == null) continue;
                        bool needed = false;
                        for (int region = 0; region < Regions; region++) needed |= look.Needs(region, map);
                        if (!needed) { ReleaseMap(atlas, map); continue; }
                        if (atlas.Applied[map] == null) atlas.Applied[map] = CreateTarget(atlas, map);
                        var missing = new List<int>();
                        for (int region = 0; region < Regions; region++)
                            if (look.Needs(region, map) && atlas.Bands[region][map] == null) missing.Add(region);
                        // The wrap columns repeat the gutter of the edge band.
                        if (look.Needs(RegionWrap, map) && atlas.Bands[RegionEdge][map] == null && !missing.Contains(RegionEdge)) missing.Add(RegionEdge);
                        // The gate brightness match compares with the sidewalk colour.
                        if (map == MapColor && look.Needs(RegionGate, map) && atlas.Bands[RegionWalk][map] == null && !missing.Contains(RegionWalk)) missing.Add(RegionWalk);
                        if (missing.Count > 0) ReadBands(atlas, map, missing);
                        for (int region = 0; region < Regions; region++)
                        {
                            int key = look.Key(region, map);
                            if (key == atlas.Shown[region, map]) continue;
                            var job = new BandJob { Atlas = atlas, Region = region, Map = map, Key = key };
                            if (region == RegionEdge && look.Curb != 0 && key != 0) job.Curb = CreateCurbPaint(atlas, map, look);
                            jobs.Add(job);
                        }
                    }
                    var walkMask = atlas.Bands[RegionWalk][MapMask];
                    if (walkMask != null && atlas.WalkMask.a == 0) atlas.WalkMask = Average(walkMask);
                    var gateMask = atlas.Bands[RegionGate][MapMask];
                    if (gateMask != null && atlas.GateMask.a == 0) atlas.GateMask = Average(gateMask);
                    var walkColor = atlas.Bands[RegionWalk][MapColor];
                    var gateColor = atlas.Bands[RegionGate][MapColor];
                    if (walkColor != null && gateColor != null && atlas.GateLevel < 0f)
                        atlas.GateLevel = Mathf.Clamp(Luma(Average(walkColor)) / Mathf.Max(1f, Luma(Average(gateColor))), 0.5f, 1.5f);
                    var laneMask = atlas.Bands[RegionLane][MapMask];
                    if (laneMask != null && atlas.LaneMask.a == 0) atlas.LaneMask = Average(laneMask);
                }
            }
            catch
            {
                foreach (var job in jobs) job.Curb?.Dispose();
                throw;
            }
            if (atlases.Count == 0) return;
            int version = m_Version;
            m_WorkVersion = version;
            m_WorkLook = look;
            m_WorkAtlases = atlases;
            m_Work = Task.Run(() =>
            {
                try
                {
                    foreach (var job in jobs)
                    {
                        if (System.Threading.Volatile.Read(ref m_Version) != version) return null;
                        var atlas = job.Atlas;
                        if (job.Key == 0) job.Pixels = atlas.Bands[job.Region][job.Map];
                        else if (job.Region == RegionEdge) job.Pixels = BuildEdge(atlas, job.Map, look, job.Curb);
                        else if (job.Region == RegionWrap) job.Pixels = BuildWrap(atlas, job.Map);
                        else if (job.Region == RegionWalk || job.Region == RegionGate) job.Pixels = BuildWalk(atlas, job.Region, job.Map, look, tile);
                        else job.Pixels = BuildLanes(atlas, job.Map, look, laneTile);
                    }
                    return jobs;
                }
                // Also runs when RestoreNow dropped the task.
                finally { foreach (var job in jobs) job.Curb?.Dispose(); }
            });
        }

        private void CompleteWork()
        {
            if (m_Uploads != null)
            {
                ContinueUploads();
                return;
            }
            if (m_Work == null || !m_Work.IsCompleted) return;
            var work = m_Work;
            m_Work = null;
            if (work.IsFaulted) Mod.ErrorLater(work.Exception?.GetBaseException(), "Harbor atlas could not be generated.");
            if (work.IsFaulted || work.Result == null || m_WorkVersion != m_Version) return;
            m_Uploads = new List<Chunk>();
            m_UploadIndex = 0;
            m_Touched = new HashSet<RenderTexture>();
            m_UploadLook = m_WorkLook;
            m_UploadAtlases = m_WorkAtlases;
            var regions = new List<string>();
            foreach (var job in work.Result)
            {
                var atlas = job.Atlas;
                if (!m_Atlases.ContainsValue(atlas) || atlas.Applied[job.Map] == null || job.Pixels == null) continue;
                for (int y = 0; y < atlas.Height; y += ChunkRows)
                    m_Uploads.Add(new Chunk { Job = job, Y = y, Rows = Math.Min(ChunkRows, atlas.Height - y) });
                atlas.Shown[job.Region, job.Map] = job.Key;
                if (Mod.DebugBackendEnabled) regions.Add(RegionName(job.Region) + "/" + SlotOf(job.Map));
            }
            if (Mod.DebugBackendEnabled)
                Mod.LogLater("Harbor atlas: " + m_Uploads.Count + " upload chunks for " + string.Join(", ", regions) + ".");
            ContinueUploads();
        }

        private void ContinueUploads()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (m_UploadIndex < m_Uploads.Count)
            {
                var chunk = m_Uploads[m_UploadIndex++];
                var job = chunk.Job;
                var atlas = job.Atlas;
                var target = atlas.Applied[job.Map];
                if (target != null && target.IsCreated() && m_Atlases.ContainsValue(atlas))
                {
                    int left = atlas.Left[job.Region];
                    Upload(target, job.Pixels, left, atlas.Right[job.Region] - left, chunk.Y, chunk.Rows, job.Map != MapColor);
                    m_Touched.Add(target);
                }
                if (watch.Elapsed.TotalMilliseconds >= UploadBudgetMs) break;
            }
            if (m_UploadIndex < m_Uploads.Count) return;
            foreach (var target in m_Touched) if (target != null && target.IsCreated()) target.GenerateMips();
            foreach (var atlas in m_UploadAtlases)
            {
                atlas.Built = m_UploadLook;
                atlas.HasBuilt = true;
            }
            m_Uploads = null;
            m_Touched = null;
            m_UploadAtlases = null;
            foreach (var pair in m_Materials) if (pair.Key != null) Assign(pair.Key, pair.Value);
        }

        private static string RegionName(int region) =>
            region == RegionEdge ? "curb edge" : region == RegionWalk ? "sidewalk" : region == RegionLane ? "lanes" : region == RegionGate ? "gate shoulder" : "wrap";

        // GPU copy of the original map; edited column ranges are copied into it later.
        private static RenderTexture CreateTarget(Atlas atlas, int map)
        {
            var source = atlas.Source[map];
            var target = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                map != MapColor ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB)
            {
                name = "EGT Harbor atlas " + (source.name ?? ""),
                useMipMap = true,
                autoGenerateMips = false,
                wrapModeU = source.wrapModeU,
                wrapModeV = source.wrapModeV,
                filterMode = source.filterMode,
                anisoLevel = source.anisoLevel,
                mipMapBias = source.mipMapBias
            };
            target.Create();
            UnityEngine.Graphics.Blit(source, target);
            target.GenerateMips();
            for (int region = 0; region < Regions; region++) atlas.Shown[region, map] = 0;
            return target;
        }

        // Original pixels of the requested column ranges; read once per range and map.
        private static void ReadBands(Atlas atlas, int map, List<int> regions)
        {
            var source = atlas.Source[map];
            bool linear = map != MapColor;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0,
                RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                UnityEngine.Graphics.Blit(source, target);
                RenderTexture.active = target;
                foreach (int region in regions)
                {
                    int left = atlas.Left[region], width = atlas.Right[region] - left;
                    var copy = new Texture2D(width, source.height, TextureFormat.RGBA32, false, linear);
                    try
                    {
                        copy.ReadPixels(new Rect(left, 0, width, source.height), 0, 0, false);
                        atlas.Bands[region][map] = copy.GetPixels32();
                    }
                    finally { UnityEngine.Object.Destroy(copy); }
                }
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
        }

        // Rows y..y+rows of a column band; the pixel array holds the whole band height.
        private static void Upload(RenderTexture target, Color32[] pixels, int left, int width, int y, int rows, bool linear)
        {
            var band = new Texture2D(width, rows, TextureFormat.RGBA32, false, linear);
            try
            {
                band.SetPixelData(pixels, 0, y * width);
                band.Apply(false, true);
                UnityEngine.Graphics.CopyTexture(band, 0, 0, 0, 0, width, rows, target, 0, 0, left, y);
            }
            finally { UnityEngine.Object.Destroy(band); }
        }

        // Materials on the copy go back to the original map and the copy is released.
        private void ReleaseMap(Atlas atlas, int map)
        {
            var target = atlas.Applied[map];
            if (target == null) return;
            string slot = SlotOf(map);
            foreach (var material in m_Materials.Keys)
                if (material != null && material.HasProperty(slot) && material.GetTexture(slot) == target)
                    material.SetTexture(slot, atlas.Source[map]);
            atlas.Applied[map] = null;
            for (int region = 0; region < Regions; region++) atlas.Shown[region, map] = 0;
            target.Release();
            UnityEngine.Object.Destroy(target);
        }

        // Render textures can lose their content (device reset); such maps are rebuilt.
        private void DropLostTargets()
        {
            foreach (var atlas in m_Atlases.Values)
                for (int map = 0; map < 3; map++)
                    if (atlas.Applied[map] != null && !atlas.Applied[map].IsCreated())
                    {
                        ReleaseMap(atlas, map);
                        atlas.HasBuilt = false;
                    }
        }

        private static string SlotOf(int map) => map == MapColor ? ColorSlot : map == MapNormal ? NormalSlot : MaskSlot;

        private static void Assign(Material material, Binding binding)
        {
            var atlas = binding.Atlas;
            if (!atlas.HasBuilt) return;
            bool owned = false;
            for (int map = 0; map < 3; map++)
            {
                if (atlas.Applied[map] == null) continue;
                string slot = SlotOf(map);
                if (!material.HasProperty(slot)) continue;
                var current = material.GetTexture(slot);
                if (current == atlas.Source[map]) material.SetTexture(slot, atlas.Applied[map]);
                owned |= current == atlas.Source[map] || current == atlas.Applied[map];
            }
            if (owned && material.IsKeywordEnabled("ENABLE_VT")) material.DisableKeyword("ENABLE_VT");
        }

        private static float Luma(Color32 p) => p.r * 0.299f + p.g * 0.587f + p.b * 0.114f;

        private static Color32 Average(Color32[] band)
        {
            long r = 0, g = 0, b = 0, a = 0, count = 0;
            for (int i = 0; i < band.Length; i += 7)
            {
                var p = band[i];
                r += p.r; g += p.g; b += p.b; a += p.a; count++;
            }
            if (count == 0) return new Color32(0, 255, 0, 128);
            return new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)Math.Max(1, a / count));
        }

        // Curb paint jobs; tile arrays are copied so later edits cannot change them.
        private static CurbPaint CreateCurbPaint(Atlas atlas, int map, Look look)
        {
            var tile = look.Curb == 2 ? CurbTexture.Harbor : CurbTexture.Road;
            bool normal = map == MapNormal;
            int width = atlas.Right[RegionEdge], height = atlas.Height;
            var paint = new CurbPaint();
            try
            {
                paint.Target = new NativeArray<Color32>(width * height, Allocator.Persistent);
                paint.Owned.Add(paint.Target);
                paint.Source = new NativeArray<Color32>(width * height, Allocator.Persistent);
                paint.Owned.Add(paint.Source);
                float vPerMetre = 1f / AtlasLengthMetres;
                if (!tile.TryCreatePaintJob(paint.Target, paint.Source, width, height, CurbFaceLeft, CurbTopLeft, EdgeRight, normal, vPerMetre, paint.Owned, out paint.Face) ||
                    !tile.TryCreatePaintJob(paint.Target, paint.Source, width, height, CurbTopLeft, CurbTopRight, EdgeRight, normal, vPerMetre, paint.Owned, out paint.Top))
                {
                    paint.Dispose();
                    return null;
                }
                paint.Face.Repeats = CurbRepeats(paint.Face);
                paint.Top.Repeats = CurbRepeats(paint.Top);
                return paint;
            }
            catch
            {
                paint.Dispose();
                throw;
            }
        }

        // Face and top are both 0.2 m: repeats follow metres, not pixel aspect.
        private static int CurbRepeats(CurbPaintRowsJob job)
        {
            if (job.Original) return job.Repeats;
            float tileLength = CurbStripMetres * job.TileHeight / Mathf.Max(1f, job.TileWidth);
            return Mathf.Max(1, Mathf.RoundToInt(AtlasLengthMetres / Mathf.Max(0.01f, tileLength)));
        }

        // Right atlas end mirrors the gutter, so the wrap at u = 0 shows no seam.
        private static Color32[] BuildWrap(Atlas atlas, int map)
        {
            var edge = atlas.Bands[RegionEdge][map];
            int edgeWidth = atlas.Right[RegionEdge], left = atlas.Left[RegionWrap];
            int width = atlas.Right[RegionWrap] - left, height = atlas.Height;
            int gutter = Mathf.Max(1, Mathf.RoundToInt(CurbFaceLeft * atlas.Width / Reference));
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = edge[y * edgeWidth + Mathf.Min(atlas.Width - 1 - (left + x), gutter - 1)];
            return pixels;
        }

        // Curb edge: hide the yellow line, paint face and top, re-add a shown line.
        private static Color32[] BuildEdge(Atlas atlas, int map, Look look, CurbPaint curb)
        {
            var band = atlas.Bands[RegionEdge][map];
            var pixels = (Color32[])band.Clone();
            int width = atlas.Right[RegionEdge], height = atlas.Height;
            float scale = atlas.Width / Reference;
            int yellowLeft = Mathf.RoundToInt(YellowLeft * scale), yellowRight = Mathf.Min(width, Mathf.RoundToInt(YellowRight * scale));
            int shift = Mathf.RoundToInt(YellowShift * scale);
            bool color = map == MapColor;
            if (color && look.HideYellow)
                for (int y = 0; y < height; y++)
                    for (int x = yellowLeft; x < yellowRight; x++)
                        pixels[y * width + x] = band[y * width + x - shift];
            if (curb == null) return pixels;
            curb.Source.CopyFrom(pixels);
            curb.Target.CopyFrom(pixels);
            for (int y = 0; y < height; y++)
            {
                curb.Face.Execute(y);
                curb.Top.Execute(y);
            }
            curb.Target.CopyTo(pixels);
            if (color && !look.HideYellow) RestoreYellow(pixels, band, width, height, yellowLeft, yellowRight, shift);
            return pixels;
        }

        // Re-adds the original yellow paint, weighted by each pixel's yellowness.
        private static void RestoreYellow(Color32[] pixels, Color32[] band, int width, int height, int left, int right, int shift)
        {
            float peak = 0f;
            for (int y = 0; y < height; y += 4)
                for (int x = left; x < right; x++)
                    peak = Mathf.Max(peak, Yellowness(band[y * width + x]) - Yellowness(band[y * width + x - shift]));
            if (peak < 8f) return;
            float full = peak * 0.6f;
            for (int y = 0; y < height; y++)
                for (int x = left; x < right; x++)
                {
                    int i = y * width + x;
                    float weight = Mathf.Clamp01((Yellowness(band[i]) - Yellowness(band[i - shift])) / full);
                    if (weight <= 0f) continue;
                    var painted = pixels[i];
                    var paint = band[i];
                    pixels[i] = new Color32((byte)Mathf.RoundToInt(Mathf.Lerp(painted.r, paint.r, weight)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(painted.g, paint.g, weight)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(painted.b, paint.b, weight)), painted.a);
                }
        }

        private static float Yellowness(Color32 p) => (p.r + p.g) * 0.5f - p.b;

        // Panels and gate pavers: filter/depth in Original, otherwise the tile.
        private static Color32[] BuildWalk(Atlas atlas, int region, int map, Look look, TileData tile)
        {
            var pixels = (Color32[])atlas.Bands[region][map].Clone();
            int band = atlas.Right[region] - atlas.Left[region], height = atlas.Height;
            bool gate = region == RegionGate;
            float scale = atlas.Width / Reference;
            int tileWidth = Mathf.Max(1, Mathf.RoundToInt((gate ? GateTile : WalkTile) * scale));
            int anchor = gate ? Mathf.RoundToInt(GateAnchor * scale) - atlas.Left[region] : 0;
            int repeats = gate ? GateRepeats : WalkRepeats;
            var mask = gate ? atlas.GateMask : atlas.WalkMask;
            float strength = Mathf.Pow(5f, look.WalkDepth / 1000f);
            bool useTile = look.UsesTile && tile != null;
            bool filter = TextureColorFilter.IsActive(look.WalkFilter, look.WalkFilterOpacity);
            float level = gate && atlas.GateLevel > 0f ? atlas.GateLevel : 1f;
            for (int y = 0; y < height; y++)
            {
                int row = y * band;
                float v = (y + 0.5f) / height * repeats;
                for (int x = 0; x < band; x++)
                {
                    var current = pixels[row + x];
                    if (!useTile)
                    {
                        if (map == MapColor)
                        {
                            if (level != 1f) current = new Color32((byte)Mathf.Min(255f, current.r * level), (byte)Mathf.Min(255f, current.g * level), (byte)Mathf.Min(255f, current.b * level), current.a);
                            pixels[row + x] = filter ? TextureColorFilter.Apply(current, look.WalkFilter, look.WalkFilterOpacity) : current;
                        }
                        else if (map == MapNormal) pixels[row + x] = ScaleNormal(current, strength);
                        continue;
                    }
                    float u = (x - anchor + 0.5f) / tileWidth;
                    if (map == MapColor)
                    {
                        var value = Sample(tile.Color, tile.Width, tile.Height, u, v);
                        value.a = current.a;
                        pixels[row + x] = value;
                    }
                    else if (map == MapNormal) pixels[row + x] = TileNormal(tile, u, v);
                    else pixels[row + x] = mask;
                }
            }
            return pixels;
        }

        // Lanes: harbor road tile (modes 1/2), then colour, relief and gloss.
        private static Color32[] BuildLanes(Atlas atlas, int map, Look look, TileData tile)
        {
            var pixels = (Color32[])atlas.Bands[RegionLane][map].Clone();
            int band = atlas.Right[RegionLane] - atlas.Left[RegionLane], height = atlas.Height;
            float scale = atlas.Width / Reference;
            int anchor = Mathf.RoundToInt(LaneLeft * scale) - atlas.Left[RegionLane];
            float laneWidth = Mathf.Max(1f, (LaneRight - LaneLeft) * scale);
            if (look.LaneSurface && tile != null)
            {
                for (int y = 0; y < height; y++)
                {
                    int row = y * band;
                    float v = (y + 0.5f) / height * LaneRepeats;
                    for (int x = 0; x < band; x++)
                    {
                        // The padding continues the tile across the lane edge.
                        float u = (x - anchor + 0.5f) / laneWidth;
                        if (map == MapColor)
                        {
                            var value = Sample(tile.Color, tile.Width, tile.Height, u, v);
                            value.a = pixels[row + x].a;
                            pixels[row + x] = value;
                        }
                        else if (map == MapNormal) pixels[row + x] = TileNormal(tile, u, v);
                        else pixels[row + x] = atlas.LaneMask;
                    }
                }
            }
            if (map == MapColor && look.LaneTint >= 0)
            {
                if (look.LaneSurface && tile != null) Refilter(pixels, tile.FilterColor, tile.FilterOpacity, look.LaneTint, look.LaneTintStrength);
                else for (int i = 0; i < pixels.Length; i++) pixels[i] = TextureColorFilter.Apply(pixels[i], look.LaneTint, look.LaneTintStrength);
            }
            else if (map == MapNormal && look.LaneDepth != 100)
            {
                float strength = Mathf.Clamp(look.LaneDepth, 0, 1000) / 100f;
                for (int i = 0; i < pixels.Length; i++) pixels[i] = ScaleNormal(pixels[i], strength);
            }
            else if (map == MapMask && look.LaneGloss >= 0)
            {
                // Shader multiplies mask alpha by _Smoothness; opacity blends from current gloss.
                float target = Mathf.Clamp01(look.LaneGloss / 100f / atlas.Smoothness) * 255f, weight = look.LaneGlossWeight / 100f;
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i].a = (byte)Mathf.Clamp(Mathf.RoundToInt(pixels[i].a + (target - pixels[i].a) * weight), 0, 255);
            }
            return pixels;
        }

        // Harbor tile carries the road filter: swap it for the lane filter.
        private static void Refilter(Color32[] pixels, int fromColor, int fromOpacity, int toColor, int toOpacity)
        {
            float r = Factor(toColor >> 16, toOpacity) / Factor(fromColor >> 16, fromOpacity);
            float g = Factor(toColor >> 8, toOpacity) / Factor(fromColor >> 8, fromOpacity);
            float b = Factor(toColor, toOpacity) / Factor(fromColor, fromOpacity);
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                p.r = (byte)Mathf.Min(255, Mathf.RoundToInt(p.r * r));
                p.g = (byte)Mathf.Min(255, Mathf.RoundToInt(p.g * g));
                p.b = (byte)Mathf.Min(255, Mathf.RoundToInt(p.b * b));
                pixels[i] = p;
            }
        }

        // TextureColorFilter channel factor; min 0.05 so dark filters can be undone.
        private static float Factor(int channel, int opacity)
        {
            opacity = Mathf.Clamp(opacity, 0, 100);
            return Mathf.Max(0.05f, (255f * (100 - opacity) + (channel & 255) * opacity) / 25500f);
        }

        // Tile normal in game channels; flat without a normal map.
        private static Color32 TileNormal(TileData tile, float u, float v)
        {
            if (tile.Normal == null) return new Color32(255, 128, 128, 128);
            var n = Sample(tile.Normal, tile.NormalWidth, tile.NormalHeight, u, v);
            byte nx = tile.GameNormal ? n.a : n.r;
            return new Color32(255, n.g, n.g, nx);
        }

        // Game normal channels: X in alpha (times red), Y in green.
        private static Color32 ScaleNormal(Color32 p, float strength)
        {
            float nx = 2f * p.r * p.a / 65025f - 1f, ny = p.g / 127.5f - 1f;
            float nz = Mathf.Sqrt(Mathf.Max(0.001f, 1f - nx * nx - ny * ny));
            nx = nx / nz * strength;
            ny = ny / nz * strength;
            float length = Mathf.Sqrt(nx * nx + ny * ny + 1f);
            byte px = (byte)Mathf.RoundToInt((nx / length + 1f) * 127.5f), py = (byte)Mathf.RoundToInt((ny / length + 1f) * 127.5f);
            return new Color32(255, py, py, px);
        }

        private static Color32 Sample(Color32[] pixels, int width, int height, float u, float v)
        {
            float x = u * width - 0.5f, y = v * height - 0.5f;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            int x0 = (ix % width + width) % width, x1 = (x0 + 1) % width;
            int y0 = (iy % height + height) % height, y1 = (y0 + 1) % height;
            var a = pixels[y0 * width + x0]; var b = pixels[y0 * width + x1];
            var c = pixels[y1 * width + x0]; var d = pixels[y1 * width + x1];
            float wa = (1f - fx) * (1f - fy), wb = fx * (1f - fy), wc = (1f - fx) * fy, wd = fx * fy;
            return new Color32((byte)(a.r * wa + b.r * wb + c.r * wc + d.r * wd + 0.5f),
                (byte)(a.g * wa + b.g * wb + c.g * wc + d.g * wd + 0.5f),
                (byte)(a.b * wa + b.b * wb + c.b * wc + d.b * wd + 0.5f),
                (byte)(a.a * wa + b.a * wb + c.a * wc + d.a * wd + 0.5f));
        }

        public void RestoreNow()
        {
            m_Version++;
            m_Work = null;
            foreach (var pair in m_Materials)
            {
                var material = pair.Key;
                var atlas = pair.Value.Atlas;
                if (material == null) continue;
                bool owned = false;
                for (int map = 0; map < 3; map++)
                {
                    string slot = SlotOf(map);
                    if (atlas.Applied[map] == null || !material.HasProperty(slot) || material.GetTexture(slot) != atlas.Applied[map]) continue;
                    material.SetTexture(slot, atlas.Source[map]);
                    owned = true;
                }
                if (owned && pair.Value.VirtualTexturing) material.EnableKeyword("ENABLE_VT");
            }
            foreach (var atlas in m_Atlases.Values)
                for (int map = 0; map < 3; map++)
                {
                    var target = atlas.Applied[map];
                    atlas.Applied[map] = null;
                    if (target == null) continue;
                    target.Release();
                    UnityEngine.Object.Destroy(target);
                }
            m_Materials.Clear();
            m_Atlases.Clear();
            m_WorkAtlases = null;
            m_Uploads = null;
            m_Touched = null;
            m_UploadAtlases = null;
            m_WalkTile.Reset();
            m_LaneTile.Reset();
            m_Wanted = default;
            m_Active = false;
            m_ForceScan = true;
            m_ScanGate.Reset();
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            if (m_Active) RestoreNow();
            base.OnGamePreload(purpose, mode);
        }

        protected override void OnDestroy()
        {
            RestoreNow();
            base.OnDestroy();
        }
    }
}

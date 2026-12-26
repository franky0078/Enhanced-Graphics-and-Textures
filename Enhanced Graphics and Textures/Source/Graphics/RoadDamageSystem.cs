using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Advanced_Graphics
{
    // Cracks, potholes and patches as decals per lane, drawn without entities so nothing is saved.
    public partial class RoadDamageSystem : GameSystemBase
    {
        private struct Spot
        {
            internal Matrix4x4 Matrix;
            internal Bounds Bounds;
            internal float3 Position;
            internal float Chance;
            internal byte Variant;
        }

        private sealed class LaneSpots
        {
            internal int Hash;
            internal Spot[] Spots;
        }

        private struct Kind
        {
            internal int Amount, Size, Start, Opacity, Depth, Angle, Spread, Random, Color, Gloss, Width;

            internal static Kind Read(int amount, int maxAmount, int size, int start, int opacity, int depth, int maxDepth, int angle, int spread, int random, int color, int gloss, int width = 100) => new Kind
            {
                Gloss = Mathf.Clamp(gloss, -1, 100),
                Width = Mathf.Clamp(width, 25, 400),
                Amount = Mathf.Clamp(amount, 0, maxAmount),
                Size = Mathf.Clamp(size, 25, 400),
                Start = Mathf.Clamp(start, 0, 100),
                Color = color & 0xffffff,
                Opacity = Mathf.Clamp(opacity, 0, 100),
                Depth = Mathf.Clamp(depth, 0, maxDepth),
                Angle = Mathf.Clamp(angle, 0, 90),
                Spread = Mathf.Clamp(spread, 0, 100),
                Random = Mathf.Clamp(random, 0, 100)
            };

            internal int Placement => unchecked(((((Amount * 401 + Size) * 91 + Angle) * 101 + Spread) * 101) + Random);
            internal int Look => unchecked(((Start * 101 + Opacity) * 16777259 + Color) * 103 + Gloss);
        }

        private const float Radius = 260f, RebuildInterval = 0.25f, FadeRange = 0.08f, BoxHeight = 1.2f;
        private static readonly float[] PerMetre = { 0.1f, 0.035f, 0.03f };
        private const int Levels = 4, MaxDecals = 4000, LayerMask = 7, DrawOrder = 15;
        private const float NearMargin = 80f, NearRefresh = 2f, NearSafety = 30f;
        // Rebuild only after camera movement or road changes; lane wear is picked up every 2 s.
        private const float WearRefresh = 2f, FastRebuild = 0.1f, MoveStep = 2f;
        internal const int MaxCrackPatchDepth = 600;

        private PrefabSystem prefabSystem;
        private ToolSystem toolSystem;
        private EntityQuery lanes, laneChanges;
        private ComponentLookup<LaneCondition> conditions;
        private ComponentLookup<Game.Net.Curve> curves;
        private ComponentLookup<Deleted> deleted;
        private bool lanesChanged = true;
        private float refreshAt;
        private static readonly Comparer<(float Distance, int Batch, int Lane, int Spot)> ByDistance =
            Comparer<(float Distance, int Batch, int Lane, int Spot)>.Create((a, b) => a.Distance.CompareTo(b.Distance));
        private readonly Dictionary<Entity, LaneSpots> spots = new Dictionary<Entity, LaneSpots>();
        private readonly Dictionary<Entity, (bool Damage, float Width)> laneTypes = new Dictionary<Entity, (bool, float)>();
        private readonly List<(Matrix4x4 Matrix, Bounds Bounds)>[] batches = Enumerable.Range(0, Variants * Levels).Select(_ => new List<(Matrix4x4, Bounds)>()).ToArray();
        private readonly MaterialPropertyBlock[] blocks = Enumerable.Range(0, Kinds * Levels).Select(_ => new MaterialPropertyBlock()).ToArray();
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly List<(float Distance, int Batch, int Lane, int Spot)> candidates = new List<(float, int, int, int)>();
        private readonly List<Spot[]> candidateSpots = new List<Spot[]>();
        private readonly List<(Entity Lane, float Width)> near = new List<(Entity, float)>();
        private float3 nearCenter;
        private float nearUntil, nearSince;
        private int nearLaneCount = -1;
        private Material[] materials;
        private Mesh box;
        private Task<Painted[]> painting;
        private Painted[] waiting, current;
        private readonly int[] colored = { -1, -1, -1 }, glossed = { -2, -2, -2 };
        private float maskWrite2 = 11f, maskWrite3 = 8f;
        private int paintedDepth = -1, wantedDepth = -1, placement, look, applyNext, applyFrames;
        private long paintStart;
        private double paintMs, applyMs;
        private readonly Kind[] kinds = new Kind[Kinds];
        private float settleAt, nextRebuild, nextTemplateSearch, nextLog;
        private int templateMisses;
        private static readonly string[] RoadDecalNames = { "Marking", "Crosswalk", "Crossing", "Arrow", "Lane", "Road", "Street", "Parking" };
        private Vector3 lastCamera;
        private bool active;

        protected override void OnCreate()
        {
            base.OnCreate();
            prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            toolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            lanes = GetEntityQuery(ComponentType.ReadOnly<LaneCondition>(), ComponentType.ReadOnly<Game.Net.Curve>(), ComponentType.ReadOnly<Game.Net.CarLane>(),
                ComponentType.ReadOnly<PrefabRef>(), ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());
            laneChanges = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<LaneCondition>() },
                Any = new[] { ComponentType.ReadOnly<Updated>(), ComponentType.ReadOnly<Deleted>() },
                None = new[] { ComponentType.ReadOnly<Temp>() }
            });
            conditions = GetComponentLookup<LaneCondition>(true);
            curves = GetComponentLookup<Game.Net.Curve>(true);
            deleted = GetComponentLookup<Deleted>(true);
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            foreach (var batch in batches) batch.Clear();
            near.Clear();
            spots.Clear();
            laneTypes.Clear();
            nearLaneCount = -1;
            lanesChanged = true;
            Invalidate();
        }

        private void Invalidate() => nextRebuild = refreshAt = 0f;

        protected override void OnDestroy()
        {
            Release();
            base.OnDestroy();
        }

        protected override void OnUpdate()
        {
            using var ownTime = TexturePerformance.MeasureSystem("Road damage");
            var s = Mod.ActiveSetting;
            if (s == null || !s.TexturesEnabled || !s.WearDamageEnabled ||
                ((s.WearCracks <= 0 || s.WearCrackOpacity <= 0) && (s.WearPotholes <= 0 || s.WearPotholeOpacity <= 0) &&
                 (s.WearPatches <= 0 || s.WearPatchOpacity <= 0)))
            {
                if (active) Release();
                return;
            }
            active = true;
            // Updated/Deleted live for one frame only.
            if (!lanesChanged && !laneChanges.IsEmptyIgnoreFilter) lanesChanged = true;
            ReadSettings(s);
            if (!PrepareMaterials())
            {
                if (Mod.DebugBackendEnabled && UnityEngine.Time.unscaledTime >= nextLog)
                {
                    nextLog = UnityEngine.Time.unscaledTime + 10f;
                    Mod.LogLater("Road damage decals: waiting for materials (painting " + (painting != null) + ", painted " + (waiting != null || current != null) +
                        ", template searches without result " + templateMisses + ").");
                }
                return;
            }
            if (toolSystem.activeInfoview != null) return;
            var camera = Camera.main;
            if (camera == null) return;
            var position = camera.transform.position;
            float now = UnityEngine.Time.unscaledTime, moved = (position - lastCamera).sqrMagnitude;
            if ((now >= nextRebuild && (lanesChanged || now >= refreshAt || moved > MoveStep * MoveStep)) ||
                (moved > 400f && now >= nextRebuild - RebuildInterval + FastRebuild))
            {
                nextRebuild = now + RebuildInterval;
                refreshAt = now + WearRefresh;
                lastCamera = position;
                try { Rebuild(position); }
                catch (Exception ex)
                {
                    Mod.ErrorLater(ex, "Road damage decals could not be placed.");
                    Release();
                    return;
                }
            }
            Draw(new ViewCone(camera));
        }

        private void ReadSettings(Setting s)
        {
            kinds[Crack] = Kind.Read(s.WearCracks, 600, s.WearCrackSize, s.WearCrackStart, s.WearCrackOpacity, s.WearCrackDepth, MaxCrackPatchDepth,
                s.WearCrackAngle, s.WearCrackSpread, s.WearCrackRandom, s.WearCrackColor, s.WearCrackGloss, s.WearCrackWidth);
            kinds[Pothole] = Kind.Read(s.WearPotholes, 300, s.WearPotholeSize, s.WearPotholeStart, s.WearPotholeOpacity, s.WearPotholeDepth, 400,
                s.WearPotholeAngle, s.WearPotholeSpread, s.WearPotholeRandom, s.WearPotholeColor, s.WearPotholeGloss);
            kinds[Patch] = Kind.Read(s.WearPatches, 300, s.WearPatchSize, s.WearPatchStart, s.WearPatchOpacity, s.WearPatchDepth, MaxCrackPatchDepth,
                s.WearPatchAngle, s.WearPatchSpread, s.WearPatchRandom, s.WearPatchColor, s.WearPatchGloss);
            int nextPlacement = unchecked((kinds[Crack].Placement * 7919 + kinds[Pothole].Placement) * 7919 + kinds[Patch].Placement);
            if (nextPlacement != placement)
            {
                placement = nextPlacement;
                spots.Clear();
                Invalidate();
            }
            int nextLook = unchecked((kinds[Crack].Look * 10201 + kinds[Pothole].Look) * 10201 + kinds[Patch].Look);
            if (nextLook != look)
            {
                look = nextLook;
                UpdateBlocks();
                Invalidate();
            }
            int depth = unchecked(((kinds[Crack].Depth * 1000 + kinds[Pothole].Depth) * 1000 + kinds[Patch].Depth) * 401 + kinds[Crack].Width);
            if (depth != wantedDepth)
            {
                wantedDepth = depth;
                settleAt = UnityEngine.Time.unscaledTime + (materials != null ? 0.4f : 0f);
            }
        }

        private void UpdateBlocks()
        {
            for (int kind = 0; kind < Kinds; kind++)
            {
                var tint = Color.white;
                float opacity = Opacity(kind);
                for (int level = 0; level < Levels; level++)
                {
                    tint.a = opacity * (level + 1) / Levels;
                    blocks[kind * Levels + level].SetColor("_BaseColor", tint);
                    blocks[kind * Levels + level].SetFloat("_DecalMaskMapBlueScale", tint.a);
                }
                tint.a = opacity;
                if (materials != null)
                    for (int v = 0; v < Variants; v++)
                        if (KindOf(v) == kind) materials[v].SetColor("_BaseColor", tint);
            }
            Recolor();
        }

        private static readonly int[] Natural = { 0x161615, 0x252421, 0x2d2c29 };

        private void Recolor()
        {
            if (materials == null || current == null || waiting != null) return;
            for (int kind = 0; kind < Kinds; kind++)
            {
                if (colored[kind] != kinds[kind].Color)
                {
                    colored[kind] = kinds[kind].Color;
                    for (int v = 0; v < Variants; v++)
                        if (KindOf(v) == kind)
                            SetTexture(materials[v], "_BaseColorMap", Upload(Colorize(current[v], Natural[kind], kinds[kind].Color), current[v].Size, false, v + " colour"));
                }
                if (glossed[kind] != kinds[kind].Gloss)
                {
                    glossed[kind] = kinds[kind].Gloss;
                    bool own = kinds[kind].Gloss >= 0;
                    for (int v = 0; v < Variants; v++)
                    {
                        if (KindOf(v) != kind) continue;
                        materials[v].SetFloat("_DecalColorMask2", own ? maskWrite2 : 0f);
                        materials[v].SetFloat("_DecalColorMask3", own ? maskWrite3 : 0f);
                        SetTexture(materials[v], "_MaskMap", Upload(Masked(current[v], kinds[kind].Gloss), current[v].Size, true, v + " mask"));
                    }
                }
            }
        }

        private float Opacity(int kind) => kinds[kind].Opacity / 100f;

        private static float CrackSizeFactor(int size) => (size <= 100 ? size : 100f + (size - 100) * 2f / 3f) / 100f;

        private bool PrepareMaterials()
        {
            if (painting != null)
            {
                if (!painting.IsCompleted) return materials != null;
                var task = painting;
                painting = null;
                if (task.IsFaulted) Mod.ErrorLater(task.Exception?.GetBaseException(), "Road damage textures could not be painted.");
                else
                {
                    waiting = task.Result;
                    paintMs = (System.Diagnostics.Stopwatch.GetTimestamp() - paintStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    applyNext = applyFrames = 0;
                    applyMs = 0;
                }
            }
            if (waiting != null && ApplyTextures(waiting))
            {
                waiting = null;
                Recolor();
            }
            if (painting == null && paintedDepth != wantedDepth && UnityEngine.Time.unscaledTime >= settleAt)
            {
                int depth = wantedDepth, crackDepth = kinds[Crack].Depth, potholeDepth = kinds[Pothole].Depth, patchDepth = kinds[Patch].Depth;
                float crackWidth = kinds[Crack].Width / 100f;
                var colors = new int[Kinds];
                var glosses = new int[Kinds];
                for (int kind = 0; kind < Kinds; kind++)
                {
                    colors[kind] = kinds[kind].Color;
                    glosses[kind] = kinds[kind].Gloss;
                }
                paintedDepth = depth;
                paintStart = System.Diagnostics.Stopwatch.GetTimestamp();
                painting = Task.Run(() => PaintAll(crackDepth, potholeDepth, patchDepth, crackWidth, colors, glosses));
            }
            return materials != null;
        }

        private bool ApplyTextures(Painted[] painted)
        {
            if (materials == null)
            {
                if (UnityEngine.Time.unscaledTime < nextTemplateSearch) return false;
                var template = FindRoadDecalTemplate(out var decals, out var usable);
                if (template != null && Mod.DebugBackendEnabled)
                    Mod.LogLater("Road damage decals: " + usable.Length + " usable decal batches: " + string.Join(", ", usable.Take(30).Select(m => m.name)) + ".");
                if (template == null)
                {
                    nextTemplateSearch = UnityEngine.Time.unscaledTime + 5f;
                    if (++templateMisses == 3)
                        Mod.LogLater("Road damage decals: no game decal material to copy yet (" + decals.Length + " decal batches" +
                            (decals.Length > 0 ? ": " + string.Join(", ", decals.Take(8).Select(m => m.name)) : "") + ").");
                    return false;
                }
                Mod.LogLater("Road damage decals: using " + template.name + " as material template.");
                box = CreateBox();
                owned.Add(box);
                materials = new Material[Variants];
                for (int v = 0; v < Variants; v++)
                {
                    int order = DrawOrder + (KindOf(v) == Crack ? 0 : KindOf(v) == Patch ? 1 : 2);
                    var m = CreateRoadDecalMaterial(template, "EGT Road damage " + v, order);
                    maskWrite2 = template.GetFloat("_DecalColorMask2");
                    maskWrite3 = template.GetFloat("_DecalColorMask3");
                    materials[v] = m;
                    owned.Add(m);
                }
                UpdateBlocks();
            }
            // Uploads spread over frames; colour and mask only when the crack width changed.
            bool first = current == null;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            applyFrames++;
            while (applyNext < Variants)
            {
                int v = applyNext++;
                var p = painted[v];
                SetTexture(materials[v], "_NormalMap", Upload(p.Normal, p.Size, true, v + " normal"));
                if (first || current[v].Shape != p.Shape)
                {
                    bool own = p.GlossUsed >= 0;
                    SetTexture(materials[v], "_BaseColorMap", Upload(p.ColorPixels, p.Size, false, v + " colour"));
                    SetTexture(materials[v], "_MaskMap", Upload(p.MaskPixels, p.Size, true, v + " mask"));
                    materials[v].SetFloat("_DecalColorMask2", own ? maskWrite2 : 0f);
                    materials[v].SetFloat("_DecalColorMask3", own ? maskWrite3 : 0f);
                }
                else
                {
                    p.Shade = current[v].Shade;
                    p.Alpha = current[v].Alpha;
                }
                p.ColorPixels = p.MaskPixels = null;
                if (!first && (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency > 3.0) break;
            }
            applyMs += (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (applyNext < Variants) return false;
            bool[] reshaped = new bool[Kinds];
            for (int v = 0; v < Variants; v++)
                if (first || current[v].Shape != painted[v].Shape) reshaped[KindOf(v)] = true;
            for (int kind = 0; kind < Kinds; kind++)
            {
                if (!reshaped[kind]) continue;
                int v = kind == Crack ? 0 : kind == Pothole ? CrackVariants : CrackVariants + PotholeVariants;
                colored[kind] = painted[v].ColorUsed;
                glossed[kind] = painted[v].GlossUsed;
            }
            current = painted;
            applyNext = 0;
            if (TexturePerformance.LogTimings)
                Mod.LogLater("[Timing] Road damage textures: paint " + paintMs.ToString("0") + " ms in the background, upload " + applyMs.ToString("0") +
                    " ms over " + applyFrames + " frames.");
            return true;
        }

        private void SetTexture(Material material, string slot, Texture2D texture)
        {
            var old = material.GetTexture(slot);
            if (old != null && owned.Remove(old)) UnityEngine.Object.Destroy(old);
            material.SetTexture(slot, texture);
            owned.Add(texture);
        }

        private void Rebuild(Vector3 camera)
        {
            foreach (var batch in batches) batch.Clear();
            candidates.Clear();
            candidateSpots.Clear();
            float from = 1f;
            foreach (var kind in kinds)
                if (kind.Amount > 0 && kind.Opacity > 0) from = Mathf.Min(from, kind.Start / 100f);
            float3 eye = camera;
            float now = UnityEngine.Time.unscaledTime;
            int laneCount = lanes.CalculateEntityCount();
            if (now >= nearUntil || laneCount != nearLaneCount || (lanesChanged && now >= nearSince + NearRefresh) ||
                math.distancesq(eye, nearCenter) > NearMargin * NearMargin)
                CollectNearLanes(eye, laneCount, now);
            EntityManager.CompleteDependencyBeforeRO<LaneCondition>();
            EntityManager.CompleteDependencyBeforeRO<Game.Net.Curve>();
            conditions.Update(this);
            curves.Update(this);
            deleted.Update(this);
            foreach (var (lane, width) in near)
            {
                if (!conditions.TryGetComponent(lane, out var condition) || deleted.HasComponent(lane)) continue;
                float wear = math.saturate(condition.m_Wear / 10f);
                if (wear <= 0f || wear < from || !curves.TryGetComponent(lane, out var curve)) continue;
                float reach = Radius + curve.m_Length * 0.5f;
                if (math.distancesq(MathUtils.Position(curve.m_Bezier, 0.5f), eye) > reach * reach) continue;
                var laneSpots = GetSpots(lane, curve, width);
                int listIndex = -1;
                for (int index = 0; index < laneSpots.Length; index++)
                {
                    ref var spot = ref laneSpots[index];
                    ref var kind = ref kinds[KindOf(spot.Variant)];
                    if (kind.Opacity <= 0) continue;
                    float start = kind.Start / 100f;
                    float threshold = start + spot.Chance * (1f - start) * 0.999f;
                    if (wear < threshold) continue;
                    float distance = math.distancesq(spot.Position, eye);
                    if (distance > Radius * Radius) continue;
                    int level = Mathf.Clamp(Mathf.CeilToInt(math.saturate((wear - threshold) / FadeRange) * Levels) - 1, 0, Levels - 1);
                    if (listIndex < 0)
                    {
                        listIndex = candidateSpots.Count;
                        candidateSpots.Add(laneSpots);
                    }
                    candidates.Add((distance, spot.Variant * Levels + level, listIndex, index));
                }
            }
            if (candidates.Count > MaxDecals) candidates.Sort(ByDistance);
            for (int i = 0; i < candidates.Count && i < MaxDecals; i++)
            {
                var c = candidates[i];
                ref var spot = ref candidateSpots[c.Lane][c.Spot];
                batches[c.Batch].Add((spot.Matrix, spot.Bounds));
            }
            candidateSpots.Clear();
            if (spots.Count > 40000) spots.Clear();
            if (Mod.DebugBackendEnabled && now >= nextLog)
            {
                nextLog = now + 10f;
                Mod.LogLater("Road damage decals: " + Math.Min(candidates.Count, MaxDecals) + " drawn of " + candidates.Count +
                    ", lanes near " + near.Count + " of " + nearLaneCount + ", lanes cached " + spots.Count + ", lane types " +
                    laneTypes.Count(t => !t.Value.Damage) + " without damage of " + laneTypes.Count);
            }
        }

        private void CollectNearLanes(float3 eye, int laneCount, float now)
        {
            near.Clear();
            nearCenter = eye;
            nearSince = now;
            nearUntil = now + NearSafety;
            lanesChanged = false;
            nearLaneCount = laneCount;
            using (var entities = lanes.ToEntityArray(Allocator.Temp))
            using (var curves = lanes.ToComponentDataArray<Game.Net.Curve>(Allocator.Temp))
            using (var prefabs = lanes.ToComponentDataArray<PrefabRef>(Allocator.Temp))
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    var curve = curves[i];
                    float reach = Radius + NearMargin + curve.m_Length * 0.5f;
                    if (math.distancesq(MathUtils.Position(curve.m_Bezier, 0.5f), eye) > reach * reach) continue;
                    var type = LaneType(prefabs[i].m_Prefab);
                    if (type.Damage) near.Add((entities[i], type.Width));
                }
            }
        }

        private (bool Damage, float Width) LaneType(Entity prefab)
        {
            if (laneTypes.TryGetValue(prefab, out var type)) return type;
            type = ReadLaneType(EntityManager, prefabSystem, prefab);
            laneTypes[prefab] = type;
            return type;
        }

        internal static (bool Damage, float Width) ReadLaneType(EntityManager entities, PrefabSystem prefabs, Entity prefab)
        {
            float width = entities.HasComponent<NetLaneData>(prefab) ? entities.GetComponentData<NetLaneData>(prefab).m_Width : 3f;
            bool damage = (prefabs.GetPrefabName(prefab) ?? "").IndexOf("Gravel", StringComparison.OrdinalIgnoreCase) < 0;
            if (damage && entities.HasBuffer<SubMesh>(prefab))
                foreach (var sub in entities.GetBuffer<SubMesh>(prefab, true))
                    if ((prefabs.GetPrefabName(sub.m_SubMesh) ?? "").IndexOf("Gravel", StringComparison.OrdinalIgnoreCase) >= 0) damage = false;
            return (damage, width > 0.5f ? width : 3f);
        }

        private Spot[] GetSpots(Entity lane, Game.Net.Curve curve, float width)
        {
            var a = curve.m_Bezier.a;
            var d = curve.m_Bezier.d;
            int hash = (int)math.hash(new int4((int)math.round(a.x * 10f), (int)math.round(a.z * 10f), (int)math.round(d.x * 10f), (int)math.round(d.z * 10f)));
            if (spots.TryGetValue(lane, out var cached) && cached.Hash == hash) return cached.Spots;
            var list = new List<Spot>();
            var cracks = new List<(float3 Position, float Radius)>();
            var potholes = new List<(float3 Position, float Radius)>();
            var patches = new List<(float3 Position, float Radius)>();
            // Own random sequence per kind, so changing one leaves the others in place.
            Place(curve, width, Crack, hash, list, cracks, null);
            Place(curve, width, Pothole, hash, list, potholes, null);
            Place(curve, width, Patch, hash, list, patches, potholes);
            var result = list.ToArray();
            spots[lane] = new LaneSpots { Hash = hash, Spots = result };
            return result;
        }

        private void Place(Game.Net.Curve curve, float width, int kindIndex, int hash, List<Spot> list,
            List<(float3 Position, float Radius)> taken, List<(float3 Position, float Radius)> avoid)
        {
            var kind = kinds[kindIndex];
            var random = new Unity.Mathematics.Random(math.hash(new uint2((uint)hash, (uint)kindIndex + 1u)) | 1u);
            int count = Math.Min(256, (int)math.floor(curve.m_Length * PerMetre[kindIndex] * kind.Amount / 100f + random.NextFloat()));
            if (count <= 0) return;
            bool isCrack = kindIndex == Crack;
            float chaos = kind.Random / 100f, spread = kind.Spread / 100f;
            int first = kindIndex == Crack ? 0 : kindIndex == Pothole ? CrackVariants : CrackVariants + PotholeVariants;
            int last = kindIndex == Crack ? CrackVariants : kindIndex == Pothole ? CrackVariants + PotholeVariants : Variants;
            for (int i = 0; i < count; i++)
            {
                byte variant = (byte)random.NextInt(first, last);
                float scale = 1f + (random.NextFloat() - 0.5f) * chaos;
                float size, footprint;
                if (isCrack)
                {
                    size = 2.4f * CrackSizeFactor(kind.Size) * scale;
                    footprint = size * 0.44f;
                }
                else
                {
                    bool pothole = kindIndex == Pothole;
                    footprint = math.min((pothole ? 0.45f : 0.75f) * kind.Size / 100f * scale, width * 0.45f);
                    size = footprint / (pothole ? 0.43f : 0.47f);
                }
                // Texture U runs across the lane in the box: +90° puts 0° along the lane.
                float turn = math.radians(kind.Angle) + (random.NextFloat() - 0.5f) * math.PI * chaos;
                float angle = turn + math.PI / 2f + (random.NextBool() ? math.PI : 0f);
                float side = kindIndex == Crack ? size * (0.44f * math.abs(math.sin(turn)) + 0.04f) :
                    kindIndex == Patch ? size * (0.44f * math.abs(math.sin(turn)) + 0.36f * math.abs(math.cos(turn))) : footprint;
                float chance = random.NextFloat();
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    float even = (i + 0.5f) / count;
                    float t = math.clamp(attempt == 0 ? math.lerp(even, random.NextFloat(), chaos) : random.NextFloat(), 0.03f, 0.97f);
                    var position = MathUtils.Position(curve.m_Bezier, t);
                    var tangent = MathUtils.Tangent(curve.m_Bezier, t);
                    if (math.lengthsq(tangent) < 1e-6f) break;
                    var forward = math.normalize(tangent);
                    var right = math.normalize(math.cross(new float3(0f, 1f, 0f), forward));
                    float limit = math.max(0f, width * 0.5f - side);
                    float track = (random.NextBool() ? -1f : 1f) * width * 0.22f;
                    float scatter = (random.NextFloat() - 0.5f) * chaos * width * 0.6f;
                    float offset = math.clamp(math.lerp(track, random.NextFloat(-0.5f, 0.5f) * width, spread) + scatter, -limit, limit);
                    position += right * offset;
                    bool clear = true;
                    foreach (var other in taken)
                        if (math.distancesq(other.Position, position) < math.square((other.Radius + footprint) * (isCrack ? 0.6f : 1.05f))) { clear = false; break; }
                    if (!clear) continue;
                    if (avoid != null && avoid.Exists(other => math.distancesq(other.Position, position) < math.square((other.Radius + footprint) * 1.05f))) break;
                    taken.Add((position, footprint));
                    var rotation = math.mul(quaternion.LookRotationSafe(forward, new float3(0f, 1f, 0f)), quaternion.RotateY(angle));
                    var matrix = Matrix4x4.TRS(position, rotation, new Vector3(size, BoxHeight, size));
                    list.Add(new Spot
                    {
                        Matrix = matrix,
                        Bounds = new Bounds(position, matrix.lossyScale * 1.5f),
                        Position = position,
                        Chance = chance,
                        Variant = variant
                    });
                    break;
                }
            }
        }

        private void Draw(ViewCone view)
        {
            for (int b = 0; b < batches.Length; b++)
            {
                var list = batches[b];
                if (list.Count == 0) continue;
                var rp = new RenderParams(materials[b / Levels])
                {
                    layer = 0,
                    renderingLayerMask = uint.MaxValue,
                    shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                    receiveShadows = false,
                    matProps = blocks[KindOf(b / Levels) * Levels + b % Levels]
                };
                for (int i = 0; i < list.Count; i++)
                {
                    var item = list[i];
                    if (!view.Sees(item.Bounds.center)) continue;
                    rp.worldBounds = item.Bounds;
                    Graphics.RenderMesh(rp, box, 0, item.Matrix);
                }
            }
        }

        private void Release()
        {
            active = false;
            painting = null;
            waiting = current = null;
            applyNext = 0;
            for (int kind = 0; kind < Kinds; kind++)
            {
                colored[kind] = -1;
                glossed[kind] = -2;
            }
            paintedDepth = -1;
            templateMisses = 0;
            placement = look = 0;
            wantedDepth = -1;
            spots.Clear();
            laneTypes.Clear();
            candidates.Clear();
            candidateSpots.Clear();
            near.Clear();
            nearUntil = 0f;
            nearLaneCount = -1;
            lanesChanged = true;
            Invalidate();
            foreach (var batch in batches) batch.Clear();
            foreach (var o in owned)
                if (o != null) UnityEngine.Object.Destroy(o);
            owned.Clear();
            materials = null;
            box = null;
        }

        internal static Material FindRoadDecalTemplate(out Material[] decals, out Material[] usable)
        {
            decals = Resources.FindObjectsOfTypeAll<Material>().Where(m => m != null && m.shader != null &&
                m.shader.name == "BH/Decals/DefaultDecalShader" && m.name.StartsWith("Batch (", StringComparison.Ordinal)).ToArray();
            usable = decals.Where(m => m.IsKeywordEnabled("_MATERIAL_AFFECTS_ALBEDO") && m.IsKeywordEnabled("_MATERIAL_AFFECTS_NORMAL")).ToArray();
            return decals.FirstOrDefault(m => m.name.StartsWith("Batch (LaneMarkings", StringComparison.Ordinal)) ??
                usable.FirstOrDefault(m => RoadDecalNames.Any(n => m.name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)) ??
                usable.FirstOrDefault();
        }

        internal static Material CreateRoadDecalMaterial(Material template, string name, int order)
        {
            var material = new Material(template) { name = name };
            material.DisableKeyword("ENABLE_VT");
            material.SetVector("colossal_TextureArea", new Vector4(0f, 0f, 1f, 1f));
            material.SetVector("colossal_MeshSize", new Vector4(1f, 1f, 1f, 0f));
            material.SetFloat("colossal_DecalLayerMask", BitConverter.Int32BitsToSingle(LayerMask));
            material.SetFloat("_DrawOrder", order);
            // Normal and gloss fade with the colour alpha.
            if (material.HasProperty("_NormalBlendSrc")) material.SetFloat("_NormalBlendSrc", 0f);
            if (material.HasProperty("_MaskBlendSrc")) material.SetFloat("_MaskBlendSrc", 0f);
            material.renderQueue = 2000 + order;
            material.enableInstancing = true;
            return material;
        }

        internal static Mesh CreateBox()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var mesh = UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
                mesh.name = "EGT Road damage box";
                return mesh;
            }
            finally { UnityEngine.Object.Destroy(go); }
        }
    }
}

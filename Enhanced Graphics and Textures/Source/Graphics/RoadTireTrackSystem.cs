using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using CarLane = Game.Net.CarLane;
using SubLane = Game.Net.SubLane;

namespace Advanced_Graphics
{
    // Cosmetic only.
    public partial class RoadTireTrackSystem : GameSystemBase
    {
        private const float Radius = 220f, Margin = 40f;
        private const int MaxProjections = 320, OpacitySteps = 16, MaxLaneCandidates = 128;
        // Density slider curve: >1 spreads the low range (50 % ≈ old 24 %, 100 % ≈ old 64 %).
        private const float DensityCurve = 1.4f, ClusterScale = 55f;
        private const CarLaneFlags TurnFlags = CarLaneFlags.TurnLeft | CarLaneFlags.TurnRight |
            CarLaneFlags.UTurnLeft | CarLaneFlags.UTurnRight | CarLaneFlags.Roundabout;
        private EntityQuery roadLanes, junctionNodes, laneChanges;
        // Without road changes or camera movement only the lane wear is refreshed.
        private const float WearRefresh = 15f, FastScan = 0.1f;
        private bool lanesChanged = true;
        private float refreshAt, moveScanAt;
        private Vector3 selectCenter;
        private PrefabSystem prefabs;
        private ToolSystem tools;
        private readonly Dictionary<Entity, (bool Damage, float Width)> laneTypes = new Dictionary<Entity, (bool, float)>();
        private readonly Dictionary<Entity, List<Track>> roadGroups = new Dictionary<Entity, List<Track>>();
        // List instead of Stack: Stack exists in both mscorlib and System of the game (CS0433).
        private readonly List<List<Track>> groupPool = new List<List<Track>>();
        // Cached comparers; List.Sort(Comparison) wraps the delegate anew on every call.
        private static readonly Comparer<Track> ByPriority = Comparer<Track>.Create((a, b) => a.Priority.CompareTo(b.Priority));
        private static readonly Comparer<(float Distance, int Index)> ByDistance =
            Comparer<(float Distance, int Index)>.Create((a, b) => a.Distance.CompareTo(b.Distance));
        private readonly List<Track> junctionCandidates = new List<Track>();
        private readonly HashSet<Entity> junctionLanes = new HashSet<Entity>();
        private readonly List<Track> nearby = new List<Track>();
        private readonly List<(float Distance, int Index)> visible = new List<(float, int)>();
        private readonly MaterialPropertyBlock[] opacityBlocks = new MaterialPropertyBlock[OpacitySteps + 1];
        private readonly MaterialPropertyBlock[] harborBlocks = new MaterialPropertyBlock[OpacitySteps + 1];
        // Edge prefabs of harbor roads (HarborRoad02, HarborQuay01, ...).
        private readonly Dictionary<Entity, bool> harborPrefabs = new Dictionary<Entity, bool>();
        private Vector3 scanCenter;
        private float scanAt, selectAt, logAt;
        private int scannedLanes, roadTracks, activeJunctions, curvedTracks;
        private bool hasScanned, placementDirty;
        private int roadDensity, junctionChance, junctionAmount;
        private bool harborOwn;
        private int harborDensity, harborChance, harborAmount, harborWidth = 100, newRoads = 100;
        private float harborOpacity = -1f;
        private Setting.TireJunctionTracks junctionMode;
        private float opacity = -1f;
        private int trackDepth = -1;

        private struct Track
        {
            internal Vector3 Position;
            internal Matrix4x4 Matrix;
            internal Bounds Bounds;
            internal uint Variant;
            internal float Priority;
            internal float2 Direction;
            internal int Strength;
            internal float Fade;
            internal CurveDecal Bend;
            internal bool Harbor;
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            prefabs = World.GetOrCreateSystemManaged<PrefabSystem>();
            tools = World.GetOrCreateSystemManaged<ToolSystem>();
            roadLanes = GetEntityQuery(ComponentType.ReadOnly<Curve>(), ComponentType.ReadOnly<CarLane>(),
                ComponentType.ReadOnly<EdgeLane>(), ComponentType.ReadOnly<Owner>(), ComponentType.ReadOnly<PrefabRef>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>(), ComponentType.Exclude<MasterLane>());
            junctionNodes = GetEntityQuery(ComponentType.ReadOnly<Node>(), ComponentType.ReadOnly<ConnectedEdge>(),
                ComponentType.ReadOnly<SubLane>(), ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());
            laneChanges = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<CarLane>() },
                Any = new[] { ComponentType.ReadOnly<Updated>(), ComponentType.ReadOnly<Deleted>() },
                None = new[] { ComponentType.ReadOnly<Temp>() }
            });
            for (int i = 1; i < opacityBlocks.Length; i++)
            {
                opacityBlocks[i] = new MaterialPropertyBlock();
                harborBlocks[i] = new MaterialPropertyBlock();
            }
        }

        protected override void OnUpdate()
        {
            using var ownTime = TexturePerformance.MeasureSystem("Tire tracks");
            var setting = Mod.ActiveSetting;
            bool harborVisible = setting != null && setting.WearTireHarbor && setting.WearTireHarborOpacity > 0 &&
                (setting.WearTireHarborRoadDensity > 0 || setting.WearTireHarborJunctionChance > 0);
            bool othersVisible = setting != null && setting.WearTireOpacity > 0 && (setting.WearTireRoadDensity > 0 || setting.WearTireJunctionChance > 0);
            if (setting == null || !setting.TexturesEnabled || !setting.WearTireTracks || (!othersVisible && !harborVisible))
            {
                if (box != null) Release();
                return;
            }

            // Updated/Deleted live for one frame only.
            if (!lanesChanged && !laneChanges.IsEmptyIgnoreFilter) lanesChanged = true;
            var camera = Camera.main;
            if (camera == null || tools.activeInfoview != null) return;
            float now = UnityEngine.Time.unscaledTime;
            if (trackDepth != setting.WearTireDepth)
            {
                trackDepth = setting.WearTireDepth;
                Reload();
            }
            if (!PrepareMaterials(now)) return;

            if (roadDensity != setting.WearTireRoadDensity || junctionChance != setting.WearTireJunctionChance ||
                junctionAmount != setting.WearTireJunctionAmount || junctionMode != setting.WearTireJunctionMode ||
                harborOwn != setting.WearTireHarbor || harborDensity != setting.WearTireHarborRoadDensity ||
                harborChance != setting.WearTireHarborJunctionChance || harborAmount != setting.WearTireHarborJunctionAmount ||
                harborWidth != setting.WearTireHarborWidth || newRoads != setting.WearTireNewRoads)
            {
                harborWidth = setting.WearTireHarborWidth;
                newRoads = setting.WearTireNewRoads;
                harborOwn = setting.WearTireHarbor;
                harborDensity = setting.WearTireHarborRoadDensity;
                harborChance = setting.WearTireHarborJunctionChance;
                harborAmount = setting.WearTireHarborJunctionAmount;
                roadDensity = setting.WearTireRoadDensity;
                junctionChance = setting.WearTireJunctionChance;
                junctionAmount = setting.WearTireJunctionAmount;
                junctionMode = setting.WearTireJunctionMode;
                scanAt = hasScanned ? now + 0.15f : now;
                placementDirty = true;
            }
            float nextOpacity = TrackAlpha(setting.WearTireOpacity);
            if (opacity != nextOpacity || reapplyOpacity)
            {
                opacity = nextOpacity;
                reapplyOpacity = false;
                var tint = new Color(1f, 1f, 1f, opacity);
                for (int i = 1; i < opacityBlocks.Length; i++)
                    opacityBlocks[i].SetColor("_BaseColor", new Color(1f, 1f, 1f, opacity * i / OpacitySteps));
                foreach (var style in materials) style.Material.SetColor("_BaseColor", tint);
            }
            float nextHarbor = TrackAlpha(setting.WearTireHarborOpacity);
            if (harborOpacity != nextHarbor)
            {
                harborOpacity = nextHarbor;
                for (int i = 1; i < harborBlocks.Length; i++)
                    harborBlocks[i].SetColor("_BaseColor", new Color(1f, 1f, 1f, harborOpacity * i / OpacitySteps));
            }

            Vector3 eye = camera.transform.position;
            bool collected = false;
            if ((now >= scanAt && (!hasScanned || placementDirty || lanesChanged || now >= refreshAt)) ||
                (hasScanned && !placementDirty && now >= moveScanAt && HorizontalDistanceSquared(eye, scanCenter) > Margin * Margin))
            {
                Collect(eye);
                collected = hasScanned = true;
                placementDirty = lanesChanged = false;
                scanAt = now + 2f;
                refreshAt = now + WearRefresh;
                moveScanAt = now + FastScan;
            }
            if (collected || (now >= selectAt && (eye - selectCenter).sqrMagnitude > 1f))
            {
                SelectVisible(eye);
                selectCenter = eye;
                selectAt = now + 0.2f;
            }
            int projections = Draw(new ViewCone(camera));
            if (Mod.DebugBackendEnabled && now >= logAt)
            {
                logAt = now + 10f;
                Mod.LogLater("Tire tracks: " + scannedLanes + " car lanes scanned, " + roadTracks +
                    " road and " + (nearby.Count - roadTracks) + " junction tracks (" + curvedTracks +
                    " curved at " + activeJunctions + " junctions) near the camera, " +
                    visible.Count + " in range, " + projections + " projections submitted, " +
                    CustomCount + " custom textures, template " + templateName + ".");
            }
        }

        private static float TrackAlpha(int percent) =>
            percent <= 0 ? 0f : 2.2f * Mathf.Pow(Mathf.Clamp(percent, 0, Setting.MaxTireOpacity) / (float)Setting.MaxTireOpacity, 0.75f);

        private void Collect(Vector3 eye)
        {
            scanCenter = eye;
            nearby.Clear();
            scannedLanes = roadTracks = activeJunctions = curvedTracks = 0;
            curveScan++;
            if (laneTypes.Count > 2048) laneTypes.Clear();
            if (roadDensity > 0 || (harborOwn && harborDensity > 0)) CollectRoads(eye);
            roadTracks = nearby.Count;
            if (junctionChance > 0 || (harborOwn && harborChance > 0)) CollectJunctions(eye);
            PruneCurveDecals();
        }

        // Track lists per road are reused across scans.
        private void ReturnGroups()
        {
            foreach (var group in roadGroups.Values)
            {
                group.Clear();
                groupPool.Add(group);
            }
            roadGroups.Clear();
        }

        private List<Track> TakeGroup()
        {
            int last = groupPool.Count - 1;
            if (last < 0) return new List<Track>();
            var group = groupPool[last];
            groupPool.RemoveAt(last);
            return group;
        }

        private void CollectRoads(float3 eye)
        {
            ReturnGroups();
            using (var curves = roadLanes.ToComponentDataArray<Curve>(Allocator.Temp))
            using (var owners = roadLanes.ToComponentDataArray<Owner>(Allocator.Temp))
            using (var references = roadLanes.ToComponentDataArray<PrefabRef>(Allocator.Temp))
            using (var entities = roadLanes.ToEntityArray(Allocator.Temp))
            {
                scannedLanes = curves.Length;
                for (int i = 0; i < curves.Length; i++)
                {
                    var curve = curves[i];
                    if (curve.m_Length < 3f) continue;
                    float reach = Radius + Margin + curve.m_Length * 0.5f;
                    if (HorizontalDistanceSquared(MathUtils.Position(curve.m_Bezier, 0.5f), eye) > reach * reach) continue;
                    var owner = owners[i].m_Owner;
                    if (!EntityManager.HasComponent<Road>(owner)) continue;
                    var type = GetLaneType(references[i].m_Prefab);
                    if (!type.Damage) continue;
                    if (!roadGroups.TryGetValue(owner, out var group))
                    {
                        group = TakeGroup();
                        roadGroups.Add(owner, group);
                    }
                    var bezier = curve.m_Bezier;
                    var random = LaneRandom(bezier);
                    float laneLength = curve.m_Length;
                    float widthScale = harborOwn && IsHarbor(owner) ? harborWidth / 100f : 1f;
                    // New roads carry fainter tracks; full strength from 50 % lane wear.
                    float wear = WearFactor(LaneWear(entities[i]) ?? 1f);
                    if (wear * OpacitySteps < 0.5f) continue;
                    // Random gaps instead of a fixed 8 m grid; average spacing stays about 8 m.
                    float along = random.NextFloat(0f, 7f);
                    for (int n = 0; n < MaxLaneCandidates; n++)
                    {
                        float length = 2.6f + 6.4f * math.pow(random.NextFloat(), 1.6f);
                        float center = along + length * 0.5f;
                        along += length + random.NextFloat(0.4f, 5.5f);
                        if (center >= laneLength - 0.5f) break;
                        if (!TryPlace(bezier, laneLength, type.Width, widthScale, center / laneLength, length, false, false, ref random, out var track))
                            continue;
                        track.Fade *= wear;
                        float endDistance = math.min(center, laneLength - center);
                        float cluster = math.smoothstep(-0.65f, 0.65f, noise.snoise(new float2(track.Position.x, track.Position.z) / ClusterScale));
                        float weight = (0.15f + 0.85f * cluster) * (1f + 1.2f * math.saturate(1f - endDistance / 20f));
                        // Weighted random order: busy stretches and junction approaches fill first.
                        track.Priority = -math.log(math.max(random.NextFloat(), 1e-6f)) / weight;
                        group.Add(track);
                    }
                }
            }

            float density = math.pow(math.saturate(roadDensity / (float)Setting.MaxTireRoadDensity), DensityCurve);
            float harborShare = math.pow(math.saturate(harborDensity / (float)Setting.MaxTireRoadDensity), DensityCurve);
            foreach (var pair in roadGroups)
            {
                var group = pair.Value;
                bool harbor = harborOwn && IsHarbor(pair.Key);
                group.Sort(ByPriority);
                float amount = group.Count * (harbor ? harborShare : density);
                for (int i = 0; i < group.Count && i < amount; i++)
                {
                    var track = group[i];
                    track.Strength = math.max(1, Mathf.RoundToInt(Mathf.Clamp01(amount - i) * track.Fade * OpacitySteps));
                    track.Harbor = harbor;
                    if (track.Strength > 0 && HorizontalDistanceSquared(track.Position, scanCenter) <= math.square(Radius + Margin))
                        nearby.Add(track);
                }
            }
        }

        private void CollectJunctions(float3 eye)
        {
            using (var nodes = junctionNodes.ToEntityArray(Allocator.Temp))
            using (var data = junctionNodes.ToComponentDataArray<Node>(Allocator.Temp))
            {
                for (int i = 0; i < nodes.Length; i++)
                {
                    if (HorizontalDistanceSquared(data[i].m_Position, eye) > math.square(Radius + Margin + 24f)) continue;
                    var random = new Unity.Mathematics.Random(PositionHash(data[i].m_Position) | 1u);
                    if (!IsRoadJunction(nodes[i], out bool harbor)) continue;
                    harbor &= harborOwn;
                    if (random.NextFloat() >= Mathf.Clamp01((harbor ? harborChance : junctionChance) / 100f)) continue;
                    PlaceJunction(nodes[i], harbor);
                }
            }
        }

        // Three road arms make a junction; one harbor arm makes it a harbor junction.
        private bool IsRoadJunction(Entity node, out bool harbor)
        {
            int arms = 0;
            harbor = false;
            foreach (var edge in EntityManager.GetBuffer<ConnectedEdge>(node, true))
            {
                if (!EntityManager.HasComponent<Road>(edge.m_Edge) || EntityManager.HasComponent<Deleted>(edge.m_Edge) ||
                    EntityManager.HasComponent<Temp>(edge.m_Edge)) continue;
                arms++;
                harbor |= harborOwn && IsHarbor(edge.m_Edge);
            }
            return arms >= 3;
        }

        private bool IsHarbor(Entity edge)
        {
            if (!EntityManager.HasComponent<PrefabRef>(edge)) return false;
            var prefab = EntityManager.GetComponentData<PrefabRef>(edge).m_Prefab;
            if (harborPrefabs.TryGetValue(prefab, out bool harbor)) return harbor;
            harbor = prefabs.TryGetPrefab<PrefabBase>(prefab, out var data) && data != null &&
                data.name.StartsWith("Harbor", StringComparison.Ordinal);
            harborPrefabs.Add(prefab, harbor);
            return harbor;
        }

        private void PlaceJunction(Entity node, bool harbor)
        {
            float? nodeWear = null;
            float widthScale = harbor ? harborWidth / 100f : 1f;
            junctionCandidates.Clear();
            junctionLanes.Clear();
            foreach (var subLane in EntityManager.GetBuffer<SubLane>(node, true))
            {
                var lane = subLane.m_SubLane;
                if (!junctionLanes.Add(lane) || !EntityManager.HasComponent<CarLane>(lane) ||
                    !EntityManager.HasComponent<NodeLane>(lane) || !EntityManager.HasComponent<Curve>(lane) ||
                    !EntityManager.HasComponent<PrefabRef>(lane) ||
                    EntityManager.HasComponent<Deleted>(lane) || EntityManager.HasComponent<Temp>(lane) ||
                    EntityManager.HasComponent<MasterLane>(lane)) continue;

                var carLane = EntityManager.GetComponentData<CarLane>(lane);
                if ((carLane.m_Flags & (CarLaneFlags.Forbidden | CarLaneFlags.SideConnection)) != 0) continue;
                var curve = EntityManager.GetComponentData<Curve>(lane);
                float length = curve.m_Length;
                if (length < 2f) continue;
                bool curved = (carLane.m_Flags & TurnFlags) != 0 || ChangesDirection(curve.m_Bezier, 0.10f, 0.90f);
                if ((curved && junctionMode == Setting.TireJunctionTracks.Straight) ||
                    (!curved && junctionMode == Setting.TireJunctionTracks.Curved)) continue;
                var type = GetLaneType(EntityManager.GetComponentData<PrefabRef>(lane).m_Prefab);
                if (!type.Damage) continue;
                var random = LaneRandom(curve.m_Bezier);
                float t = random.NextFloat(0.46f, 0.54f);
                float nominalLength = random.NextFloat(5f, 8.5f);
                // Stretch the image along the arc on turns so a mark covers more of the bend.
                if (curved) nominalLength = math.min(18f, math.max(nominalLength * 1.25f, length * 0.68f));
                // Junction lanes without wear data take the wear of the connected roads.
                float? laneWear = LaneWear(lane);
                if (laneWear == null && nodeWear == null) nodeWear = NodeWear(node);
                float wear = WearFactor(laneWear ?? nodeWear.Value);
                if (wear * OpacitySteps < 0.5f) continue;
                if (TryPlace(curve.m_Bezier, length, type.Width, widthScale, t, nominalLength, true, curved, ref random, out var track))
                {
                    track.Harbor = harbor;
                    track.Strength = math.max(1, Mathf.RoundToInt(wear * OpacitySteps));
                    junctionCandidates.Add(track);
                }
            }

            junctionCandidates.Sort(ByPriority);
            int start = nearby.Count;
            int limit = math.clamp(harbor ? harborAmount : junctionAmount, 1, 8);
            if (junctionMode == Setting.TireJunctionTracks.Both && limit > 1 && junctionCandidates.Count > 1)
            {
                bool firstIsCurved = junctionCandidates[0].Bend != null;
                int other = junctionCandidates.FindIndex(1, track => (track.Bend != null) != firstIsCurved);
                if (other > 1)
                {
                    var track = junctionCandidates[other];
                    junctionCandidates.RemoveAt(other);
                    junctionCandidates.Insert(1, track);
                }
            }
            foreach (var track in junctionCandidates)
            {
                bool duplicate = false;
                for (int i = start; i < nearby.Count; i++)
                {
                    var other = nearby[i];
                    if ((track.Bend == null) == (other.Bend == null) &&
                        HorizontalDistanceSquared(track.Position, other.Position) < 0.36f &&
                        math.dot(track.Direction, other.Direction) > 0.97f)
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate) continue;
                nearby.Add(track);
                if (track.Bend != null) curvedTracks++;
                if (nearby.Count - start == limit) break;
            }
            if (nearby.Count > start) activeJunctions++;
        }

        private (bool Damage, float Width) GetLaneType(Entity prefab)
        {
            if (laneTypes.TryGetValue(prefab, out var type)) return type;
            type = RoadDamageSystem.ReadLaneType(EntityManager, prefabs, prefab);
            laneTypes.Add(prefab, type);
            return type;
        }

        private static uint PositionHash(float3 position) => math.hash((int3)math.round(position * 100f));

        private static Unity.Mathematics.Random LaneRandom(Bezier4x3 curve) =>
            new Unity.Mathematics.Random(math.hash(new uint2(PositionHash(curve.a), PositionHash(curve.d))) | 1u);

        private float WearFactor(float wear)
        {
            float fresh = math.saturate(newRoads / 100f);
            return fresh + (1f - fresh) * math.saturate(wear / 0.5f);
        }

        // Lane wear 0..1; null without wear data.
        private float? LaneWear(Entity lane)
        {
            if (!EntityManager.HasComponent<LaneCondition>(lane)) return null;
            return math.saturate(EntityManager.GetComponentData<LaneCondition>(lane).m_Wear / 10f);
        }

        // Average wear of the car lanes on the roads at a node; 1 without data.
        private float NodeWear(Entity node)
        {
            float sum = 0f;
            int count = 0;
            foreach (var edge in EntityManager.GetBuffer<ConnectedEdge>(node, true))
            {
                if (!EntityManager.HasBuffer<SubLane>(edge.m_Edge)) continue;
                foreach (var subLane in EntityManager.GetBuffer<SubLane>(edge.m_Edge, true))
                {
                    var wear = LaneWear(subLane.m_SubLane);
                    if (wear == null || !EntityManager.HasComponent<CarLane>(subLane.m_SubLane)) continue;
                    sum += wear.Value;
                    count++;
                }
            }
            return count == 0 ? 1f : sum / count;
        }

        private bool TryPlace(Bezier4x3 curve, float laneLength, float width, float widthScale, float t, float length, bool junction,
            bool curved, ref Unity.Mathematics.Random random, out Track track)
        {
            track = default;
            float lateral = width * random.NextFloat(-1f, 1f) * (junction ? 0.09f : 0.15f);
            uint variant = random.NextUInt();
            float priority = random.NextFloat();
            var position = LanePosition(curve, t, lateral);
            var forward = math.normalizesafe(MathUtils.Tangent(curve, t));
            if (math.lengthsq(forward.xz) < 0.1f) return false;

            // Wide harbor tracks may pass the lane edge; normal roads stay inside.
            float trackWidth = math.min(math.min(2.4f, width * 0.7f) * widthScale, width * math.max(1f, widthScale * 0.6f));
            float fade = 1f;
            if (!junction)
            {
                // Slight swerve, random direction, wheel spacing and strength per mark.
                float yaw = math.radians(3.5f) * random.NextFloat(-1f, 1f) * random.NextFloat();
                if (random.NextBool()) yaw += math.PI;
                math.sincos(yaw, out float sin, out float cos);
                forward = new float3(forward.x * cos - forward.z * sin, forward.y, forward.x * sin + forward.z * cos);
                trackWidth *= random.NextFloat(0.92f, 1.06f);
                fade = 0.45f + 0.55f * math.sqrt(random.NextFloat());
            }
            float endpointDistance = math.min(math.distance(position, curve.a), math.distance(position, curve.d));
            if (!curved)
            {
                float halfSpan = length / (2f * laneLength);
                length = math.min(length, 2f * math.max(0f, endpointDistance - (junction ? 0.2f : 0.75f)));
                if (ChangesDirection(curve, math.max(0f, t - halfSpan), math.min(1f, t + halfSpan))) length *= 0.7f;
                if (length < 1f) return false;
            }
            track = new Track
            {
                Position = position,
                Direction = math.normalizesafe(forward.xz),
                Variant = variant,
                Priority = priority,
                Strength = OpacitySteps,
                Fade = fade
            };
            if (curved)
            {
                float span = math.min(0.82f, length / laneLength);
                track.Bend = GetCurveDecal(curve, t - span * 0.5f, t + span * 0.5f, lateral, trackWidth, variant);
                if (track.Bend == null) return false;
                track.Bounds = track.Bend.Bounds;
                track.Matrix = track.Bend.Matrix;
            }
            else
            {
                track.Bounds = new Bounds(position, Vector3.one * (length + trackWidth));
                track.Matrix = Project(position, forward, length, trackWidth);
            }
            return true;
        }

        private static bool ChangesDirection(Bezier4x3 curve, float from, float to)
        {
            var incoming = math.normalizesafe(MathUtils.Tangent(curve, from).xz);
            var outgoing = math.normalizesafe(MathUtils.Tangent(curve, to).xz);
            return math.dot(incoming, outgoing) < 0.985f;
        }

        private static float3 LanePosition(Bezier4x3 curve, float t, float lateral)
        {
            var tangent = MathUtils.Tangent(curve, t);
            var right = math.normalizesafe(new float3(tangent.z, 0f, -tangent.x));
            return MathUtils.Position(curve, t) + right * lateral;
        }

        private static Matrix4x4 Project(float3 position, float3 forward, float length, float width)
        {
            // Texture U is local X; rotate it along the lane for every section.
            var rotation = math.mul(quaternion.LookRotationSafe(forward, new float3(0f, 1f, 0f)), quaternion.RotateY(-math.PI / 2f));
            return Matrix4x4.TRS(position, rotation, new Vector3(length, 1.1f, width));
        }

        private static float HorizontalDistanceSquared(float3 position, float3 eye) =>
            math.distancesq(position.xz, eye.xz);

        private void SelectVisible(Vector3 eye)
        {
            visible.Clear();
            for (int i = 0; i < nearby.Count; i++)
            {
                var position = nearby[i].Position;
                if (HorizontalDistanceSquared(position, eye) <= Radius * Radius)
                    visible.Add(((position - eye).sqrMagnitude, i));
            }
            visible.Sort(ByDistance);
        }

        private int Draw(ViewCone view)
        {
            int projections = 0, buildsRemaining = 2;
            int scanned = Math.Min(visible.Count, MaxProjections);
            for (int i = 0; i < scanned; i++)
            {
                var track = nearby[visible[i].Index];
                var style = materials[(int)(track.Variant % (uint)materials.Count)];
                var material = track.Bend == null ? style.Material : GetBentMaterial(track.Bend, style, ref buildsRemaining);
                if (material == null || !view.Sees(track.Bounds.center)) continue;
                var render = new RenderParams(material)
                {
                    layer = 0,
                    renderingLayerMask = uint.MaxValue,
                    shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                    receiveShadows = false,
                    worldBounds = track.Bounds,
                    matProps = (track.Harbor ? harborBlocks : opacityBlocks)[track.Strength]
                };
                Graphics.RenderMesh(render, box, 0, track.Matrix);
                projections++;
            }
            return projections;
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            Release();
            base.OnGamePreload(purpose, mode);
        }

        protected override void OnDestroy()
        {
            Release();
            base.OnDestroy();
        }

        internal void Release()
        {
            ClearMaterials();
            if (box != null) UnityEngine.Object.Destroy(box);
            box = null;
            nearby.Clear();
            visible.Clear();
            laneTypes.Clear();
            harborPrefabs.Clear();
            roadGroups.Clear();
            groupPool.Clear();
            junctionCandidates.Clear();
            junctionLanes.Clear();
            hasScanned = placementDirty = false;
            lanesChanged = true;
            refreshAt = moveScanAt = scanAt = selectAt = templateSearchAt = logAt = 0f;
            scannedLanes = roadTracks = activeJunctions = curvedTracks = 0;
        }
    }
}

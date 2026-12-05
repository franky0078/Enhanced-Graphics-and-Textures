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
        private const int MaxProjections = 320, OpacitySteps = 16;
        private const CarLaneFlags TurnFlags = CarLaneFlags.TurnLeft | CarLaneFlags.TurnRight |
            CarLaneFlags.UTurnLeft | CarLaneFlags.UTurnRight | CarLaneFlags.Roundabout;
        private EntityQuery roadLanes, junctionNodes;
        private PrefabSystem prefabs;
        private ToolSystem tools;
        private readonly Dictionary<Entity, (bool Damage, float Width)> laneTypes = new Dictionary<Entity, (bool, float)>();
        private readonly Dictionary<Entity, List<Track>> roadGroups = new Dictionary<Entity, List<Track>>();
        private readonly List<Track> junctionCandidates = new List<Track>();
        private readonly HashSet<Entity> junctionLanes = new HashSet<Entity>();
        private readonly List<Track> nearby = new List<Track>();
        private readonly List<(float Distance, int Index)> visible = new List<(float, int)>();
        private readonly MaterialPropertyBlock[] opacityBlocks = new MaterialPropertyBlock[OpacitySteps + 1];
        private Vector3 scanCenter;
        private float scanAt, selectAt, logAt;
        private int scannedLanes, roadTracks, activeJunctions, curvedTracks;
        private bool hasScanned, placementDirty;
        private int roadDensity, junctionChance, junctionAmount;
        private Setting.TireJunctionTracks junctionMode;
        private float opacity = -1f;
        private int trackDepth = -1;

        private struct Track
        {
            internal Vector3 Position;
            internal Matrix4x4 Matrix;
            internal Bounds Bounds;
            internal uint Variant;
            internal uint Priority;
            internal float2 Direction;
            internal int Strength;
            internal CurveDecal Bend;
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
            for (int i = 1; i < opacityBlocks.Length; i++) opacityBlocks[i] = new MaterialPropertyBlock();
        }

        protected override void OnUpdate()
        {
            var setting = Mod.ActiveSetting;
            if (setting == null || !setting.TexturesEnabled || !setting.WearTireTracks ||
                setting.WearTireOpacity <= 0 || (setting.WearTireRoadDensity <= 0 && setting.WearTireJunctionChance <= 0))
            {
                if (box != null) Release();
                return;
            }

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
                junctionAmount != setting.WearTireJunctionAmount || junctionMode != setting.WearTireJunctionMode)
            {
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

            Vector3 eye = camera.transform.position;
            if (now >= scanAt || (hasScanned && !placementDirty && HorizontalDistanceSquared(eye, scanCenter) > Margin * Margin))
            {
                Collect(eye);
                hasScanned = true;
                placementDirty = false;
                scanAt = now + 2f;
                selectAt = now;
            }
            if (now >= selectAt)
            {
                SelectVisible(eye);
                selectAt = now + 0.2f;
            }
            int projections = Draw();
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
            if (laneTypes.Count > 2048) laneTypes.Clear();
            if (roadDensity > 0) CollectRoads(eye);
            roadTracks = nearby.Count;
            if (junctionChance > 0) CollectJunctions(eye);
        }

        private void CollectRoads(float3 eye)
        {
            roadGroups.Clear();
            using (var curves = roadLanes.ToComponentDataArray<Curve>(Allocator.Temp))
            using (var owners = roadLanes.ToComponentDataArray<Owner>(Allocator.Temp))
            using (var references = roadLanes.ToComponentDataArray<PrefabRef>(Allocator.Temp))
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
                        group = new List<Track>();
                        roadGroups.Add(owner, group);
                    }
                    var bezier = curve.m_Bezier;
                    var random = LaneRandom(bezier);
                    int slots = Mathf.Clamp(Mathf.CeilToInt(curve.m_Length / 8f), 1, 96);
                    for (int slot = 0; slot < slots; slot++)
                    {
                        float t = (slot + random.NextFloat(0.38f, 0.62f)) / slots;
                        float length = math.min(random.NextFloat(3.2f, 7.2f), curve.m_Length / slots * 0.85f);
                        if (TryPlace(bezier, curve.m_Length, type.Width, t, length, false, false, ref random, out var track))
                            group.Add(track);
                    }
                }
            }

            float density = math.clamp(roadDensity / (float)Setting.MaxTireRoadDensity, 0f, 1f);
            foreach (var group in roadGroups.Values)
            {
                group.Sort((a, b) => a.Priority.CompareTo(b.Priority));
                float amount = group.Count * density;
                for (int i = 0; i < group.Count && i < amount; i++)
                {
                    var track = group[i];
                    track.Strength = Mathf.RoundToInt(Mathf.Clamp01(amount - i) * OpacitySteps);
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
                    if (random.NextFloat() >= Mathf.Clamp01(junctionChance / 100f) || !IsRoadJunction(nodes[i])) continue;
                    PlaceJunction(nodes[i]);
                }
            }
        }

        private bool IsRoadJunction(Entity node)
        {
            int arms = 0;
            foreach (var edge in EntityManager.GetBuffer<ConnectedEdge>(node, true))
                if (EntityManager.HasComponent<Road>(edge.m_Edge) && !EntityManager.HasComponent<Deleted>(edge.m_Edge) &&
                    !EntityManager.HasComponent<Temp>(edge.m_Edge) && ++arms == 3) return true;
            return false;
        }

        private void PlaceJunction(Entity node)
        {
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
                if (TryPlace(curve.m_Bezier, length, type.Width, t, nominalLength, true, curved, ref random, out var track))
                    junctionCandidates.Add(track);
            }

            junctionCandidates.Sort((a, b) => a.Priority.CompareTo(b.Priority));
            int start = nearby.Count;
            int limit = math.clamp(junctionAmount, 1, 8);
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

        private static bool TryPlace(Bezier4x3 curve, float laneLength, float width, float t, float length, bool junction,
            bool curved, ref Unity.Mathematics.Random random, out Track track)
        {
            track = default;
            float lateral = width * random.NextFloat(-0.09f, 0.09f);
            uint variant = random.NextUInt();
            uint priority = random.NextUInt();
            var position = LanePosition(curve, t, lateral);
            var forward = math.normalizesafe(MathUtils.Tangent(curve, t));
            if (math.lengthsq(forward.xz) < 0.1f) return false;

            float trackWidth = math.min(2.4f, width * 0.7f);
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
                Strength = OpacitySteps
            };
            if (curved)
            {
                float span = math.min(0.82f, length / laneLength);
                track.Bend = CreateCurveDecal(curve, t - span * 0.5f, t + span * 0.5f, lateral, trackWidth, variant);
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
            visible.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        }

        private int Draw()
        {
            int projections = 0, buildsRemaining = 2;
            int scanned = Math.Min(visible.Count, MaxProjections);
            for (int i = 0; i < scanned; i++)
            {
                var track = nearby[visible[i].Index];
                var style = materials[(int)(track.Variant % (uint)materials.Count)];
                var material = track.Bend == null ? style.Material : GetBentMaterial(track.Bend, style, ref buildsRemaining);
                if (material == null) continue;
                var render = new RenderParams(material)
                {
                    layer = 0,
                    renderingLayerMask = uint.MaxValue,
                    shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                    receiveShadows = false,
                    worldBounds = track.Bounds,
                    matProps = opacityBlocks[track.Strength]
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
            roadGroups.Clear();
            junctionCandidates.Clear();
            junctionLanes.Clear();
            hasScanned = placementDirty = false;
            scanAt = selectAt = templateSearchAt = logAt = 0f;
            scannedLanes = roadTracks = activeJunctions = curvedTracks = 0;
        }
    }
}

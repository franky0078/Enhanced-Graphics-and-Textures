using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Advanced_Graphics
{
    // Sorts lane decal materials into car and gravel lanes.
    public partial class RoadWearSystem
    {
        private sealed class LaneBatch
        {
            internal Material Material;
            internal int Version;
            internal bool Candidate, Gravel;
            internal string Mesh = "", Surface = "", Shader = "";
        }

        private sealed class LaneUse
        {
            internal int Gravel, Other;
            internal LaneBatch Info;
        }

        private static readonly PropertyInfo MeshProperty = Find("sourceMeshEntity");
        private static readonly PropertyInfo SurfaceProperty = Find("sourceSurface");
        private static readonly PropertyInfo DefaultMaterialProperty = Find("defaultMaterial");
        private static readonly PropertyInfo SourceMaterialProperty = Find("sourceMaterial");

        private readonly Dictionary<CustomBatch, LaneBatch> laneBatches = new Dictionary<CustomBatch, LaneBatch>();
        private readonly Dictionary<Material, LaneUse> laneUse = new Dictionary<Material, LaneUse>();
        private readonly HashSet<Entity> lanePrefabs = new HashSet<Entity>();
        private readonly HashSet<Entity> gravelMeshes = new HashSet<Entity>();
        private PrefabSystem prefabSystem;
        private EntityQuery laneMeshQuery;
        private int gravelMeshVersion, loggedLanes = -1, loggedGravel = -1;
        private float nextMeshRefresh;
        private bool batchReadFailed;

        private static PropertyInfo Find(string name)
        {
            try { return typeof(CustomBatch).GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance); }
            catch { return null; }
        }

        private void CreateGravelQuery()
        {
            laneMeshQuery = GetEntityQuery(ComponentType.ReadOnly<LaneCondition>(), ComponentType.ReadOnly<Game.Prefabs.PrefabRef>(),
                ComponentType.Exclude<Game.Common.Deleted>(), ComponentType.Exclude<Game.Tools.Temp>());
        }

        private static bool HasGravel(string name) => name != null && name.IndexOf("Gravel", StringComparison.OrdinalIgnoreCase) >= 0;

        private string PrefabName(Entity entity)
        {
            if (entity == Entity.Null || prefabSystem == null) return "";
            try { return prefabSystem.GetPrefabName(entity) ?? ""; }
            catch { return ""; }
        }

        private int LaneBatchSignature()
        {
            try
            {
                var manager = World.GetExistingSystemManaged<BatchManagerSystem>();
                if (manager == null) return 0;
                RefreshGravelMeshes();
                var batches = manager.GetManagedBatches();
                int count = batches.BatchCount;
                if (laneBatches.Count > count * 2 + 1024) laneBatches.Clear();
                laneUse.Clear();
                unchecked
                {
                    int hash = 17;
                    for (int i = 0; i < count; i++)
                    {
                        var batch = batches.GetBatch(i) as CustomBatch;
                        if (batch == null) continue;
                        var material = batch.loadedMaterial;
                        if (material == null) { hash = hash * 31 + i; continue; }
                        if (!laneBatches.TryGetValue(batch, out var info) || info.Material != material || info.Version != gravelMeshVersion)
                        {
                            info = ReadLaneBatch(batch, material);
                            laneBatches[batch] = info;
                        }
                        if (!info.Candidate) continue;
                        hash = hash * 31 + material.GetInstanceID() * 2 + (info.Gravel ? 1 : 0);
                        CountUse(material, info);
                        if (batch.material != material) CountUse(batch.material, info);
                        CountUse(Read<Material>(DefaultMaterialProperty, batch), info);
                        CountUse(Read<Material>(SourceMaterialProperty, batch), info);
                    }
                    return hash;
                }
            }
            catch (Exception ex)
            {
                if (!batchReadFailed) Mod.ErrorLater(ex, "Road wear: lane batches could not be read.");
                batchReadFailed = true;
                return laneSignature;
            }
        }

        private LaneBatch ReadLaneBatch(CustomBatch batch, Material material)
        {
            var info = new LaneBatch { Material = material, Version = gravelMeshVersion,
                Shader = material.shader != null ? material.shader.name : "" };
            bool wear = info.Shader == WearShader;
            var mesh = Read<Entity>(MeshProperty, batch);
            bool gravelLane = mesh != Entity.Null && gravelMeshes.Contains(mesh);
            info.Candidate = wear || (gravelLane && info.Shader.StartsWith("BH/Decals/", StringComparison.Ordinal));
            if (!info.Candidate) return info;
            info.Mesh = PrefabName(mesh);
            info.Surface = NameOf(Read<object>(SurfaceProperty, batch));
            info.Gravel = gravelLane || HasGravel(info.Mesh) || HasGravel(info.Surface);
            return info;
        }

        private static T Read<T>(PropertyInfo property, object target)
        {
            if (property == null) return default;
            try { return property.GetValue(target) is T value ? value : default; }
            catch { return default; }
        }

        private static string NameOf(object asset)
        {
            if (asset == null) return "";
            try { return asset.GetType().GetProperty("name")?.GetValue(asset) as string ?? asset.ToString() ?? ""; }
            catch { return ""; }
        }

        private void CountUse(Material material, LaneBatch info)
        {
            if (material == null) return;
            if (!laneUse.TryGetValue(material, out var use)) laneUse[material] = use = new LaneUse();
            if (info.Gravel) use.Gravel++;
            else use.Other++;
            use.Info = info;
        }

        private void RefreshGravelMeshes()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (now < nextMeshRefresh) return;
            nextMeshRefresh = now + 10f;
            if (prefabSystem == null) prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            using (var refs = laneMeshQuery.ToComponentDataArray<Game.Prefabs.PrefabRef>(Allocator.Temp))
            {
                for (int i = 0; i < refs.Length; i++)
                {
                    var prefab = refs[i].m_Prefab;
                    if (!lanePrefabs.Add(prefab) || !EntityManager.HasBuffer<Game.Prefabs.SubMesh>(prefab)) continue;
                    var subs = EntityManager.GetBuffer<Game.Prefabs.SubMesh>(prefab, true);
                    bool gravel = HasGravel(PrefabName(prefab));
                    for (int s = 0; !gravel && s < subs.Length; s++) gravel = HasGravel(PrefabName(subs[s].m_SubMesh));
                    if (!gravel) continue;
                    for (int s = 0; s < subs.Length; s++)
                        if (gravelMeshes.Add(subs[s].m_SubMesh)) gravelMeshVersion++;
                }
            }
        }

        private bool? GravelOf(Material material, Texture color)
        {
            if (HasGravel(material.name) || (color != null && HasGravel(color.name))) return true;
            if (!laneUse.TryGetValue(material, out var use)) return null;
            return use.Gravel > 0 && use.Other == 0;
        }

        private void ResetGravelState()
        {
            laneBatches.Clear();
            laneUse.Clear();
            lanePrefabs.Clear();
            gravelMeshes.Clear();
            gravelMeshVersion++;
            nextMeshRefresh = 0f;
            loggedLanes = loggedGravel = -1;
        }

        private void LogLaneCount()
        {
            int gravel = 0;
            foreach (var original in materials.Values) if (original.Gravel) gravel++;
            if (materials.Count == loggedLanes && gravel == loggedGravel) return;
            loggedLanes = materials.Count;
            loggedGravel = gravel;
            Mod.LogLater("Road wear: " + materials.Count + " lane materials, " + gravel + " of them gravel lanes, " +
                gravelMeshes.Count + " gravel lane meshes.");
        }
    }
}

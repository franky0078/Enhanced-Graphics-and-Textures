using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Game;
using Game.Rendering;
using UnityEngine;

namespace Advanced_Graphics
{
    // Harbor road lanes (surface HarborDriveLane400cm, atlas shared with the harbor curb side):
    // lane batches get an own material copy with colour, relief and gloss from the road wear tab.
    public partial class HarborLaneSystem : GameSystemBase
    {
        private const string LanePrefix = "HarborDriveLane";
        private const string ColorSlot = "_BaseColorMap", NormalSlot = "_NormalMap", MaskSlot = "_MaskMap";
        private static readonly PropertyInfo SurfaceProperty = BatchProperty("sourceSurface");

        private struct Look
        {
            internal int Tint, TintStrength, Gloss, Depth;
            internal bool IsDefault => Tint < 0 && Gloss < 0 && Depth == 100;
            internal bool SameTextures(Look other) => Tint == other.Tint && TintStrength == other.TintStrength && Depth == other.Depth;
        }

        private sealed class Binding
        {
            internal int Index;
            internal Material Original, Copy;
        }

        private sealed class Pixels
        {
            internal Color32[] Data;
            internal int Width, Height;
        }

        private readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        private readonly Dictionary<CustomBatch, Binding> bindings = new Dictionary<CustomBatch, Binding>();
        private readonly Dictionary<CustomBatch, bool> laneCache = new Dictionary<CustomBatch, bool>();
        private readonly Dictionary<Texture, Texture2D> colors = new Dictionary<Texture, Texture2D>();
        private readonly Dictionary<Texture, Texture2D> normals = new Dictionary<Texture, Texture2D>();
        private readonly Dictionary<Texture, Texture2D> masks = new Dictionary<Texture, Texture2D>();
        private Task<Dictionary<(Texture, int), Pixels>> building;
        private Look current, pending;
        private bool active, dirty;
        private float nextPoll, settleAt;
        private int loggedBatches = -1;

        // Isolated lane batches; -1 while the section is off.
        internal int MatchCount => active ? bindings.Count : -1;

        protected override void OnUpdate()
        {
            var s = Mod.ActiveSetting;
            if (s == null || s.HasPendingApply) return;
            using var ownTime = TexturePerformance.MeasureSystem("Harbor lanes");
            var look = new Look
            {
                Tint = s.HarborLaneEnabled && (s.HarborLaneColorSelected || s.HarborLaneColor != 0xffffff) && s.HarborLaneColorOpacity > 0 ? s.HarborLaneColor : -1,
                TintStrength = Mathf.Clamp(s.HarborLaneColorOpacity, 0, 100),
                Gloss = s.HarborLaneEnabled ? s.HarborLaneGloss : -1,
                Depth = s.HarborLaneEnabled ? s.HarborLaneDepth : 100
            };
            if (!s.TexturesEnabled || !SurfaceNames.SurfaceAssets || look.IsDefault)
            {
                if (active) Restore();
                return;
            }
            if (building != null)
            {
                if (!building.IsCompleted) return;
                FinishBuild();
                return;
            }
            float now = UnityEngine.Time.unscaledTime;
            if (!active || !look.Equals(pending))
            {
                pending = look;
                settleAt = now + (active ? 0.4f : 0f);
            }
            if (now < settleAt) return;
            bool changed = !active || !look.Equals(current);
            if (!changed && now < nextPoll) return;
            nextPoll = now + 2f;
            if (changed && (!active || !look.SameTextures(current))) ReleaseTextures();
            active = true;
            if (changed) dirty = true;
            current = look;
            try
            {
                bool added = Isolate();
                if (StartBuild()) return;
                if (dirty || added) ApplyAll();
            }
            catch (Exception ex)
            {
                Mod.ErrorLater(ex, "Harbor lanes could not be applied.");
                Restore();
            }
        }

        // Puts the lane batches on the copies; true when a new copy was created.
        private bool Isolate()
        {
            var manager = World.GetExistingSystemManaged<BatchManagerSystem>();
            if (manager == null) return false;
            var batches = manager.GetManagedBatches();
            if (laneCache.Count > batches.BatchCount * 2 + 1024) laneCache.Clear();
            var found = new List<(int Index, CustomBatch Batch, Material Copy)>();
            bool added = false;
            for (int i = 0; i < batches.BatchCount; i++)
            {
                if (!(batches.GetBatch(i) is CustomBatch batch) || batch.loadedMaterial == null) continue;
                if (!laneCache.TryGetValue(batch, out bool lane))
                {
                    lane = AssetName(ReadSurface(batch)).StartsWith(LanePrefix, StringComparison.Ordinal);
                    laneCache[batch] = lane;
                }
                if (!lane) continue;
                var original = batch.loadedMaterial;
                if (!copies.TryGetValue(original, out var copy))
                {
                    copy = new Material(original) { name = "Enhanced Graphics and Textures Harbor lane " + original.name, hideFlags = HideFlags.HideAndDontSave };
                    copies.Add(original, copy);
                    added = true;
                }
                if (batch.material != original && batch.material != copy) continue;
                found.Add((i, batch, copy));
            }

            var seen = new HashSet<CustomBatch>();
            bool needsGroups = false;
            foreach (var entry in found)
            {
                seen.Add(entry.Batch);
                if (!bindings.TryGetValue(entry.Batch, out var binding)) bindings[entry.Batch] = binding = new Binding();
                binding.Index = entry.Index;
                binding.Original = entry.Batch.loadedMaterial;
                binding.Copy = entry.Copy;
                if (entry.Batch.material != entry.Copy) needsGroups = true;
            }
            if (needsGroups)
            {
                var groups = manager.GetNativeBatchGroups(readOnly: false, out var dependencies);
                dependencies.Complete();
                foreach (var entry in found)
                    if (entry.Batch.material != entry.Copy) batches.SetMaterial(entry.Index, entry.Copy, groups);
            }
            var removed = new List<CustomBatch>();
            foreach (var pair in bindings)
                if (!seen.Contains(pair.Key)) removed.Add(pair.Key);
            foreach (var batch in removed) bindings.Remove(batch);
            if (bindings.Count != loggedBatches)
            {
                loggedBatches = bindings.Count;
                Mod.LogLater("Harbor lanes: " + bindings.Count + " lane batches on " + copies.Count + " material copies.");
            }
            return added;
        }

        // Missing textures for the current look are read here and built in the background; true while a build runs.
        private bool StartBuild()
        {
            var jobs = new List<(Texture Source, int Kind, Pixels Pixels)>();
            foreach (var original in copies.Keys)
            {
                if (original == null) continue;
                AddJob(jobs, current.Tint >= 0, original, ColorSlot, 0, colors, false);
                AddJob(jobs, current.Depth != 100, original, NormalSlot, 1, normals, true);
                AddJob(jobs, current.Gloss >= 0, original, MaskSlot, 2, masks, true);
            }
            if (jobs.Count == 0) return false;
            var look = current;
            building = Task.Run(() =>
            {
                var result = new Dictionary<(Texture, int), Pixels>();
                foreach (var job in jobs)
                    result[(job.Source, job.Kind)] = new Pixels { Data = Process(job.Pixels.Data, job.Kind, look), Width = job.Pixels.Width, Height = job.Pixels.Height };
                return result;
            });
            return true;
        }

        private static void AddJob(List<(Texture, int, Pixels)> jobs, bool needed, Material original, string slot, int kind,
            Dictionary<Texture, Texture2D> built, bool linear)
        {
            if (!needed || !original.HasProperty(slot)) return;
            var texture = original.GetTexture(slot);
            if (texture == null || built.ContainsKey(texture) || jobs.Exists(job => job.Item1 == texture && job.Item2 == kind)) return;
            var read = SidewalkRoadAtlasSystem.Readback(texture, linear);
            try { jobs.Add((texture, kind, new Pixels { Data = read.GetPixels32(), Width = read.width, Height = read.height })); }
            finally { UnityEngine.Object.Destroy(read); }
        }

        private void FinishBuild()
        {
            var task = building;
            building = null;
            if (task.IsFaulted)
            {
                Mod.ErrorLater(task.Exception?.GetBaseException(), "Harbor lane textures could not be generated.");
                return;
            }
            foreach (var pair in task.Result)
            {
                var (source, kind) = pair.Key;
                if (source == null) continue;
                var map = kind == 0 ? colors : kind == 1 ? normals : masks;
                if (map.ContainsKey(source)) continue;
                map[source] = MakeMap(source, pair.Value, kind != 0);
            }
            dirty = true;
            ApplyAll();
        }

        private static Color32[] Process(Color32[] source, int kind, Look look)
        {
            var data = (Color32[])source.Clone();
            if (kind == 0)
            {
                for (int i = 0; i < data.Length; i++) data[i] = TextureColorFilter.Apply(data[i], look.Tint, look.TintStrength);
                return data;
            }
            if (kind == 2)
            {
                for (int i = 0; i < data.Length; i++) data[i].a = 255;
                return data;
            }
            // Game normal channels (X in alpha, Y in green); depth scales the slope.
            float strength = Mathf.Clamp(look.Depth, 0, 1000) / 100f;
            for (int i = 0; i < data.Length; i++)
            {
                var p = data[i];
                float nx = 2f * p.r * p.a / 65025f - 1f, ny = p.g / 127.5f - 1f;
                float nz = Mathf.Sqrt(Mathf.Max(0.001f, 1f - nx * nx - ny * ny));
                nx = nx / nz * strength;
                ny = ny / nz * strength;
                nz = 1f;
                TextureMath.Normalize(ref nx, ref ny, ref nz);
                byte px = (byte)Mathf.RoundToInt((nx + 1f) * 127.5f), py = (byte)Mathf.RoundToInt((ny + 1f) * 127.5f);
                data[i] = new Color32(255, py, py, px);
            }
            return data;
        }

        private static Texture2D MakeMap(Texture template, Pixels source, bool linear)
        {
            var result = new Texture2D(source.Width, source.Height, TextureFormat.RGBA32, true, linear);
            try
            {
                result.name = "EGT Harbor lane " + (linear ? "Map" : "Color");
                result.wrapModeU = template.wrapModeU;
                result.wrapModeV = template.wrapModeV;
                result.filterMode = template.filterMode;
                result.anisoLevel = template.anisoLevel;
                result.mipMapBias = template.mipMapBias;
                result.SetPixels32(source.Data);
                TexturePerformance.ApplyWithMips(result, true);
                return result;
            }
            catch { UnityEngine.Object.Destroy(result); throw; }
        }

        private void ApplyAll()
        {
            if (!dirty) return;
            dirty = false;
            foreach (var pair in copies)
            {
                var original = pair.Key;
                var copy = pair.Value;
                if (original == null || copy == null) continue;
                copy.CopyPropertiesFromMaterial(original);
                bool replaced = Swap(copy, original, ColorSlot, current.Tint >= 0, colors);
                replaced |= Swap(copy, original, NormalSlot, current.Depth != 100, normals);
                replaced |= Swap(copy, original, MaskSlot, current.Gloss >= 0, masks);
                if (current.Gloss >= 0 && copy.HasProperty("_Smoothness")) copy.SetFloat("_Smoothness", Mathf.Clamp01(current.Gloss / 100f));
                if (replaced && copy.IsKeywordEnabled("ENABLE_VT")) copy.DisableKeyword("ENABLE_VT");
            }
        }

        private static bool Swap(Material copy, Material original, string slot, bool needed, Dictionary<Texture, Texture2D> built)
        {
            if (!needed || !original.HasProperty(slot)) return false;
            var texture = original.GetTexture(slot);
            if (texture == null || !built.TryGetValue(texture, out var map) || map == null) return false;
            copy.SetTexture(slot, map);
            return true;
        }

        private void ReleaseTextures()
        {
            foreach (var pair in copies)
                if (pair.Key != null && pair.Value != null) pair.Value.CopyPropertiesFromMaterial(pair.Key);
            foreach (var map in new[] { colors, normals, masks })
            {
                foreach (var texture in map.Values) if (texture != null) UnityEngine.Object.Destroy(texture);
                map.Clear();
            }
        }

        internal void Restore()
        {
            building = null;
            if (bindings.Count > 0 && World != null && World.IsCreated)
            {
                var manager = World.GetExistingSystemManaged<BatchManagerSystem>();
                if (manager != null)
                {
                    var groups = manager.GetNativeBatchGroups(readOnly: false, out var dependencies);
                    dependencies.Complete();
                    var batches = manager.GetManagedBatches();
                    // Indices can shift, so every batch is checked.
                    for (int i = 0; i < batches.BatchCount; i++)
                    {
                        if (!(batches.GetBatch(i) is CustomBatch batch) || !bindings.TryGetValue(batch, out var binding)) continue;
                        if (batch.material == binding.Copy && binding.Original != null) batches.SetMaterial(i, binding.Original, groups);
                    }
                }
            }
            bindings.Clear();
            laneCache.Clear();
            foreach (var copy in copies.Values) if (copy != null) UnityEngine.Object.Destroy(copy);
            copies.Clear();
            ReleaseTextures();
            active = dirty = false;
            loggedBatches = -1;
        }

        private static PropertyInfo BatchProperty(string name)
        {
            try { return typeof(CustomBatch).GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance); }
            catch { return null; }
        }

        private static object ReadSurface(CustomBatch batch)
        {
            if (SurfaceProperty == null) return null;
            try { return SurfaceProperty.GetValue(batch); }
            catch { return null; }
        }

        private static string AssetName(object asset)
        {
            if (asset == null) return "";
            try { return asset.GetType().GetProperty("name")?.GetValue(asset) as string ?? ""; }
            catch { return ""; }
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            if (active) Restore();
            base.OnGamePreload(purpose, mode);
        }

        protected override void OnDestroy()
        {
            Restore();
            base.OnDestroy();
        }
    }
}

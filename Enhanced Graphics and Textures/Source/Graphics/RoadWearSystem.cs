using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using Game.Rendering;
using UnityEngine;

namespace Advanced_Graphics
{
    public partial class RoadWearSystem : GameSystemBase
    {
        private sealed class Original
        {
            internal Texture Color, Normal;
            internal float Gloss, Depth;
            internal string DepthSlot;
            internal string ColorSlot, NormalSlot;
            internal bool HasGloss, Virtual, HasBaseColor, Gravel;
            internal UnityEngine.Color BaseColor;
        }

        private struct Look
        {
            internal int Tint, Opacity, Gloss, Depth;
            internal static readonly Look Default = new Look { Tint = -1, Opacity = 100, Gloss = -1, Depth = 100 };
            internal bool IsDefault => Tint < 0 && Opacity == 100 && Gloss < 0 && Depth == 100;

            internal static Look From(bool custom, bool hidden, bool colorSelected, int color, int opacity, int gloss, int depth) => new Look
            {
                Tint = custom && !hidden && (colorSelected || color != 0xffffff) ? color : -1,
                Opacity = !custom ? 100 : hidden ? 0 : opacity,
                Gloss = !custom || hidden ? -1 : gloss,
                Depth = !custom ? 100 : hidden ? 0 : depth
            };
        }

        private sealed class Source
        {
            internal Color32[] Pixels;
            internal int Width, Height;
        }

        private sealed class Prepared
        {
            internal readonly Dictionary<Texture, Source> Colors = new Dictionary<Texture, Source>();
            internal readonly Dictionary<(Texture, Texture), Source> Normals = new Dictionary<(Texture, Texture), Source>();
        }

        private readonly Dictionary<Material, Original> materials = new Dictionary<Material, Original>();
        private readonly Dictionary<Texture, Texture2D> colors = new Dictionary<Texture, Texture2D>();
        private readonly MaterialScanGate gate = new MaterialScanGate();
        private readonly Dictionary<(Texture, Texture), Texture2D> normals = new Dictionary<(Texture, Texture), Texture2D>();
        private readonly Dictionary<(Texture, bool), Source> sources = new Dictionary<(Texture, bool), Source>();
        internal int MatchCount => active ? materials.Count : -1;
        internal int GravelMatchCount
        {
            get
            {
                if (!active) return -1;
                int count = 0;
                foreach (var original in materials.Values) if (original.Gravel) count++;
                return count;
            }
        }
        private readonly Look[] looks = { Look.Default, Look.Default };
        private const string WearShader = "BH/Decals/CurvedDecalDeteriorationShader";
        private readonly Dictionary<CustomBatch, bool> laneBatches = new Dictionary<CustomBatch, bool>();
        private int laneSignature;
        private float nextPoll, settleAt;
        private int pendingSignature;
        private bool active, pendingRecolor, pendingRelief, layoutTest;
        private Task<Prepared> building;
        private Prepared prepared;

        protected override void OnUpdate()
        {
            var s = Mod.ActiveSetting;
            if (s == null || s.HasPendingApply) return;
            UpdateWearData(s.TexturesEnabled && (s.WearEnabled || s.WearDamageEnabled));
            if (building != null)
            {
                if (!building.IsCompleted) return;
                FinishBuild();
            }
            var car = Look.From(s.WearEnabled, s.WearHidden, s.WearColorSelected, s.WearColor, s.WearOpacity, s.WearGloss, s.WearDepth);
            var gravel = Look.From(s.GravelWearEnabled, s.GravelWearHidden, s.GravelWearColorSelected, s.GravelWearColor,
                s.GravelWearOpacity, s.GravelWearGloss, s.GravelWearDepth);
            bool nextLayoutTest = LayoutTest && Mod.DebugMode;
            if (!s.TexturesEnabled || (car.IsDefault && gravel.IsDefault && !nextLayoutTest))
            {
                if (active) Restore();
                return;
            }
            int signature = unchecked((Hash(car) * 31 + Hash(gravel)) * 31 + (nextLayoutTest ? 1 : 0));
            if (signature != pendingSignature)
            {
                pendingSignature = signature;
                settleAt = UnityEngine.Time.unscaledTime + (active ? 0.4f : 0f);
            }
            if (UnityEngine.Time.unscaledTime < settleAt) return;

            bool recolor = layoutTest != nextLayoutTest || ColorChanged(looks[0], car) || ColorChanged(looks[1], gravel);
            bool relief = looks[0].Depth != car.Depth || looks[1].Depth != gravel.Depth;
            bool changed = !active || recolor || relief || looks[0].Gloss != car.Gloss || looks[1].Gloss != gravel.Gloss;
            if (!changed && UnityEngine.Time.unscaledTime < nextPoll) return;
            nextPoll = UnityEngine.Time.unscaledTime + 2f;
            int lanes = LaneBatchSignature();
            bool newLanes = lanes != laneSignature;
            laneSignature = lanes;
            bool scan = gate.ShouldScan(World, !active || newLanes || (changed && materials.Count == 0));
            if (!changed && !scan) return;
            active = true;
            looks[0] = car;
            looks[1] = gravel;
            layoutTest = nextLayoutTest;
            if (scan) ScanMaterials();
            if (recolor || relief)
            {
                StartBuild(recolor, relief);
                return;
            }
            ApplyMaterials();
        }

        private static int Hash(Look look) =>
            unchecked((((17 * 31 + look.Tint) * 31 + look.Opacity) * 31 + look.Gloss) * 31 + look.Depth);

        private static bool ColorChanged(Look a, Look b) => a.Tint != b.Tint || a.Opacity != b.Opacity;

        private Look LookOf(Original original) => looks[original.Gravel ? 1 : 0];

        private int LaneBatchSignature()
        {
            try
            {
                var manager = World.GetExistingSystemManaged<BatchManagerSystem>();
                if (manager == null) return 0;
                var batches = manager.GetManagedBatches();
                int count = batches.BatchCount;
                if (laneBatches.Count > count * 2 + 1024) laneBatches.Clear();
                unchecked
                {
                    int hash = 17;
                    for (int i = 0; i < count; i++)
                    {
                        var batch = batches.GetBatch(i) as CustomBatch;
                        if (batch == null) continue;
                        var material = batch.loadedMaterial;
                        if (material == null) { hash = hash * 31 + i; continue; }
                        if (!laneBatches.TryGetValue(batch, out bool lane))
                        {
                            lane = material.shader != null && material.shader.name == WearShader;
                            laneBatches[batch] = lane;
                        }
                        if (lane) hash = hash * 31 + material.GetInstanceID();
                    }
                    return hash;
                }
            }
            catch { return laneSignature; }
        }

        private void ScanMaterials()
        {
            var expired = new List<Material>();
            foreach (var entry in materials)
                if (entry.Key == null || entry.Value.Color == null) expired.Add(entry.Key);
            foreach (var m in expired) materials.Remove(m);
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || materials.ContainsKey(m)) continue;
                bool gravelLane = m.name.StartsWith("Batch (GravelLane", StringComparison.OrdinalIgnoreCase);
                bool namedLane = gravelLane || m.name.StartsWith("Batch (CarLane", StringComparison.OrdinalIgnoreCase);
                bool wearShader = m.shader != null && m.shader.name == WearShader;
                string slot = FindLaneColorSlot(m, namedLane || wearShader);
                if (slot == null) continue;
                string normalSlot = slot == "_BaseColorMap" ? "_NormalMap" : "_WorldspaceNormalMap";
                if (!m.HasProperty(normalSlot)) normalSlot = null;
                string normal = m.HasProperty("_NormalScale") ? "_NormalScale" :
                    m.HasProperty("_NormalStrength") ? "_NormalStrength" : null;
                bool hasBase = m.HasProperty("_BaseColor");
                var laneColor = m.GetTexture(slot);
                gravelLane |= laneColor != null && laneColor.name.StartsWith("GravelLane_BaseColor", StringComparison.OrdinalIgnoreCase);
                materials.Add(m, new Original {
                    Gravel = gravelLane,
                    ColorSlot = slot, Color = m.GetTexture(slot), Virtual = m.IsKeywordEnabled("ENABLE_VT"),
                    NormalSlot = normalSlot, Normal = normalSlot == null ? null : m.GetTexture(normalSlot),
                    HasGloss = m.HasProperty("_Smoothness"), Gloss = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f,
                    DepthSlot = normal, Depth = normal == null ? 0f : m.GetFloat(normal),
                    HasBaseColor = hasBase, BaseColor = hasBase ? m.GetColor("_BaseColor") : Color.white
                });
            }
            gate.Passed(World, materials.Count == 0);
        }

        private bool NeedsColor(Original original)
        {
            var look = LookOf(original);
            return look.Tint >= 0 || look.Opacity != 100 || layoutTest;
        }

        private bool NeedsRelief(Original original)
        {
            var look = LookOf(original);
            return original.NormalSlot != null && look.Opacity != 0 && look.Depth != 100 &&
                (look.Depth > 100 || original.DepthSlot == null || original.Depth <= 0f || original.Normal == null);
        }

        private void StartBuild(bool recolor, bool relief)
        {
            pendingRecolor = recolor;
            pendingRelief = relief;
            var colorJobs = new List<(Texture Texture, Source Source, Look Look)>();
            var normalJobs = new List<((Texture, Texture) Key, Source Color, Source Normal, Look Look)>();
            try
            {
                foreach (var original in materials.Values)
                {
                    if (original.Color == null) continue;
                    var look = LookOf(original);
                    if (NeedsColor(original) && look.Opacity != 0 && !colorJobs.Exists(job => job.Texture == original.Color))
                        colorJobs.Add((original.Color, ReadSource(original.Color, false), look));
                    var key = (original.Color, original.Normal);
                    if (NeedsRelief(original) && !normalJobs.Exists(job => job.Key == key))
                        normalJobs.Add((key, ReadSource(original.Color, false),
                            original.Normal != null ? ReadSource(original.Normal, true) : null, look));
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Road wear textures could not be read.");
                return;
            }
            bool test = layoutTest;
            building = Task.Run(() =>
            {
                var result = new Prepared();
                foreach (var job in colorJobs)
                    result.Colors[job.Texture] = new Source { Pixels = TintPixels(job.Source, job.Look, test),
                        Width = job.Source.Width, Height = job.Source.Height };
                foreach (var job in normalJobs)
                    result.Normals[job.Key] = new Source { Pixels = ReliefPixels(job.Color, job.Normal, job.Look.Depth),
                        Width = job.Color.Width, Height = job.Color.Height };
                return result;
            });
        }

        private void FinishBuild()
        {
            var task = building;
            building = null;
            if (task.IsFaulted)
            {
                Mod.log.Error(task.Exception?.GetBaseException(), "Road wear textures could not be generated.");
                prepared = null;
            }
            else prepared = task.Result;
            if (pendingRecolor) RestoreColors();
            if (pendingRelief) RestoreNormals();
            ApplyMaterials();
            prepared = null;
        }

        private void ApplyMaterials()
        {
            foreach (var pair in materials)
            {
                var m = pair.Key;
                var original = pair.Value;
                if (m == null || original.Color == null) continue;
                var look = LookOf(original);
                if (original.HasGloss) m.SetFloat("_Smoothness", look.Gloss < 0 ? original.Gloss : Mathf.Clamp01(look.Gloss / 100f));
                if (look.Opacity != 0) ApplyDepth(m, original);
                else if (original.DepthSlot != null) m.SetFloat(original.DepthSlot, 0f);
                if (!NeedsColor(original)) continue;
                if (!colors.TryGetValue(original.Color, out var copy))
                {
                    try { copy = ColorTexture(original); }
                    catch (Exception ex) { Mod.log.Error(ex, "Road wear texture could not be tinted."); }
                    colors.Add(original.Color, copy);
                }
                if (copy != null && m.GetTexture(original.ColorSlot) == original.Color)
                {
                    m.SetTexture(original.ColorSlot, copy);
                    if (original.Virtual) m.DisableKeyword("ENABLE_VT");
                }
                if (Mod.DebugBackendEnabled) DiagnoseWear(m, original, copy);
            }
        }

        private static readonly string[] AlbedoSlots = { "_BaseColorMap", "_WorldspaceAlbedo" };

        private static string FindLaneColorSlot(Material m, bool knownLane)
        {
            string fallback = null;
            foreach (var slot in AlbedoSlots)
            {
                if (!m.HasProperty(slot)) continue;
                var texture = m.GetTexture(slot);
                if (texture == null || texture.name.StartsWith("EGT Road wear", StringComparison.Ordinal)) continue;
                if (texture.name.StartsWith("CarLane_BaseColor", StringComparison.OrdinalIgnoreCase) ||
                    texture.name.StartsWith("GravelLane_BaseColor", StringComparison.OrdinalIgnoreCase)) return slot;
                if (knownLane && (fallback == null || (m.GetTexture(fallback).width <= 4 && texture.width > 4)))
                    fallback = slot;
            }
            return fallback;
        }

        private void ApplyDepth(Material material, Original original)
        {
            int depth = LookOf(original).Depth;
            if (!NeedsRelief(original))
            {
                if (original.DepthSlot != null) material.SetFloat(original.DepthSlot, original.Depth * depth / 100f);
                return;
            }
            var key = (original.Color, original.Normal);
            if (!normals.TryGetValue(key, out var copy))
            {
                try
                {
                    Source pixels = null;
                    if (prepared == null || !prepared.Normals.TryGetValue(key, out pixels))
                    {
                        var color = ReadSource(original.Color, false);
                        pixels = new Source { Pixels = ReliefPixels(color, original.Normal != null ? ReadSource(original.Normal, true) : null, depth),
                            Width = color.Width, Height = color.Height };
                    }
                    copy = MakeMap(original.Normal ?? original.Color, pixels, true);
                }
                catch (Exception ex) { Mod.log.Error(ex, "Road wear relief could not be generated."); }
                normals.Add(key, copy);
            }
            if (copy == null) return;
            var current = material.GetTexture(original.NormalSlot);
            if (current != original.Normal && current != copy) return;
            material.SetTexture(original.NormalSlot, copy);
            if (original.DepthSlot != null) material.SetFloat(original.DepthSlot, original.Depth > 0f ? original.Depth : 1f);
            if (original.Virtual) material.DisableKeyword("ENABLE_VT");
        }

        private static Texture2D MakeMap(Texture template, Source source, bool linear)
        {
            var result = new Texture2D(source.Width, source.Height, TextureFormat.RGBA32, true, linear);
            try
            {
                result.name = "EGT Road wear " + (linear ? "Normal" : "Color");
                result.wrapModeU = template.wrapModeU;
                result.wrapModeV = template.wrapModeV;
                result.filterMode = template.filterMode;
                result.anisoLevel = template.anisoLevel;
                result.mipMapBias = template.mipMapBias;
                result.SetPixels32(source.Pixels);
                result.Apply(true, true);
                return result;
            }
            catch { UnityEngine.Object.Destroy(result); throw; }
        }

        private Texture2D ColorTexture(Original original)
        {
            var look = LookOf(original);
            if (look.Opacity == 0)
                return MakeMap(original.Color, new Source { Pixels = new[] { new Color32(0, 0, 0, 0) }, Width = 1, Height = 1 }, false);
            if (prepared == null || !prepared.Colors.TryGetValue(original.Color, out var pixels))
            {
                var source = ReadSource(original.Color, false);
                pixels = new Source { Pixels = TintPixels(source, look, layoutTest),
                    Width = source.Width, Height = source.Height };
            }
            return MakeMap(original.Color, pixels, false);
        }

        private static Color32[] TintPixels(Source source, Look look, bool test)
        {
            if (test) return LayoutTestPixels(source.Width, source.Height);
            var data = (Color32[])source.Pixels.Clone();
            int tint = look.Tint;
            int r = (tint >> 16) & 255, g = (tint >> 8) & 255, b = tint & 255;
            float alphaScale = look.Opacity / 100f;
            for (int i = 0; i < data.Length; i++)
            {
                var c = data[i];
                if (tint >= 0)
                {
                    int shade = 192 + ((54 * c.r + 183 * c.g + 19 * c.b) >> 10);
                    c.r = (byte)(r * shade / 255);
                    c.g = (byte)(g * shade / 255);
                    c.b = (byte)(b * shade / 255);
                }
                c.a = (byte)Mathf.Clamp(Mathf.RoundToInt(c.a * alphaScale), 0, 255);
                data[i] = c;
            }
            return data;
        }

        private static Color32[] ReliefPixels(Source wear, Source normal, int depth)
        {
            var input = wear.Pixels;
            int w = wear.Width, h = wear.Height;
            var packed = normal?.Pixels;
            int nw = normal?.Width ?? 0, nh = normal?.Height ?? 0;
            var output = new Color32[input.Length];
            float strength = Mathf.Clamp(depth, 0, 1000) / 100f;
            float extra = Mathf.Max(0f, strength - 1f) * 4f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = 0f, ny = 0f, nz = 1f;
                if (packed != null)
                {
                    var p = packed[(y * nh / h) * nw + x * nw / w];
                    nx = 2f * p.r * p.a / 65025f - 1f;
                    ny = p.g / 127.5f - 1f;
                    nz = Mathf.Sqrt(Mathf.Max(0.001f, 1f - nx * nx - ny * ny));
                }
                int row = y * w;
                nx = nx / nz * strength + extra * (Height(input[row + Mathf.Max(0, x - 1)]) -
                    Height(input[row + Mathf.Min(w - 1, x + 1)]));
                ny = ny / nz * strength + extra * (Height(input[Mathf.Max(0, y - 1) * w + x]) -
                    Height(input[Mathf.Min(h - 1, y + 1) * w + x]));
                nz = 1f;
                TextureMath.Normalize(ref nx, ref ny, ref nz);
                byte px = (byte)Mathf.RoundToInt((nx + 1f) * 127.5f);
                byte py = (byte)Mathf.RoundToInt((ny + 1f) * 127.5f);
                output[row + x] = new Color32(255, py, py, px);
            }
            return output;
        }

        private Source ReadSource(Texture texture, bool linear)
        {
            if (!sources.TryGetValue((texture, linear), out var cached))
            {
                var read = SidewalkRoadAtlasSystem.Readback(texture, linear);
                try { cached = new Source { Pixels = read.GetPixels32(), Width = read.width, Height = read.height }; }
                finally { UnityEngine.Object.Destroy(read); }
                sources[(texture, linear)] = cached;
            }
            return cached;
        }

        private static float Height(Color32 p) =>
            p.a / 255f * (1f - (p.r + p.g + p.b) / 1530f);

        private void RestoreNormals()
        {
            foreach (var pair in materials)
            {
                var m = pair.Key;
                var o = pair.Value;
                if (m == null || o.NormalSlot == null || !normals.TryGetValue((o.Color, o.Normal), out var copy) ||
                    copy == null || m.GetTexture(o.NormalSlot) != copy) continue;
                m.SetTexture(o.NormalSlot, o.Normal);
                if (o.Virtual && m.GetTexture(o.ColorSlot) == o.Color) m.EnableKeyword("ENABLE_VT");
            }
            foreach (var copy in normals.Values) if (copy != null) UnityEngine.Object.Destroy(copy);
            normals.Clear();
        }

        private void RestoreColors()
        {
            foreach (var pair in materials)
            {
                var m = pair.Key;
                var original = pair.Value;
                if (m == null || original.Color == null) continue;
                if (original.HasBaseColor) m.SetColor("_BaseColor", original.BaseColor);
                if (!colors.TryGetValue(original.Color, out var copy) || copy == null || m.GetTexture(original.ColorSlot) != copy) continue;
                m.SetTexture(original.ColorSlot, original.Color);
                if (original.Virtual && (original.NormalSlot == null || m.GetTexture(original.NormalSlot) == original.Normal)) m.EnableKeyword("ENABLE_VT");
            }
            foreach (var copy in colors.Values) if (copy != null) UnityEngine.Object.Destroy(copy);
            colors.Clear();
        }

        internal void Restore()
        {
            building = null;
            prepared = null;
            RestoreColors();
            RestoreNormals();
            foreach (var pair in materials)
            {
                if (pair.Key == null) continue;
                if (pair.Value.HasGloss) pair.Key.SetFloat("_Smoothness", pair.Value.Gloss);
                if (pair.Value.DepthSlot != null) pair.Key.SetFloat(pair.Value.DepthSlot, pair.Value.Depth);
            }
            materials.Clear();
            sources.Clear();
            diagnosed.Clear();
            looks[0] = looks[1] = Look.Default;
            laneBatches.Clear();
            laneSignature = 0;
            pendingSignature = 0;
            active = false;
            gate.Reset();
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

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using UnityEngine;

namespace Advanced_Graphics
{
    public partial class RoadWearSystem : GameSystemBase
    {
        private sealed class Original
        {
            internal Texture Color, Normal, Mask;
            internal float Gloss, Depth;
            internal string DepthSlot;
            internal string ColorSlot, NormalSlot;
            internal bool HasGloss, Virtual, HasBaseColor, Gravel;
            internal UnityEngine.Color BaseColor;
        }

        private struct Look
        {
            internal int Tint, TintStrength, Opacity, Gloss, Depth;
            internal int Boost;
            internal static readonly Look Default = new Look { Tint = -1, TintStrength = 100, Opacity = 100, Gloss = -1, Depth = 100 };
            internal bool IsDefault => Tint < 0 && Opacity == 100 && Gloss < 0 && Depth == 100;

            internal static Look From(bool custom, bool hidden, bool colorSelected, int color, int colorOpacity, int opacity, int gloss, int depth) => new Look
            {
                Tint = custom && !hidden && (colorSelected || color != 0xffffff) && colorOpacity > 0 ? color : -1,
                TintStrength = Mathf.Clamp(colorOpacity, 0, 100),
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
            internal readonly Dictionary<(Texture, bool), Source> Colors = new Dictionary<(Texture, bool), Source>();
            internal readonly Dictionary<(Texture, Texture, bool), Source> Normals = new Dictionary<(Texture, Texture, bool), Source>();
        }

        private readonly Dictionary<Material, Original> materials = new Dictionary<Material, Original>();
        private readonly Dictionary<(Texture, bool), Texture2D> colors = new Dictionary<(Texture, bool), Texture2D>();
        private readonly MaterialScanGate gate = new MaterialScanGate();
        private readonly Dictionary<(Texture, Texture, bool), Texture2D> normals = new Dictionary<(Texture, Texture, bool), Texture2D>();
        private readonly Dictionary<(Texture, bool), Source> sources = new Dictionary<(Texture, bool), Source>();
        private readonly Dictionary<Texture, Texture2D> glossMasks = new Dictionary<Texture, Texture2D>();
        private const string MaskSlot = "_MaskMap";
        private const string NormalOpacitySlot = "_NormalOpacity";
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
        private int laneSignature;
        private float nextPoll, settleAt;
        private int pendingSignature;
        private bool active, pendingRecolor, pendingRelief, layoutTest;
        private Task<Prepared> building;
        private Prepared prepared;
        private double readMs, backgroundMs;
        private readonly List<(Material, Original, Texture)> pendingDiagnoses = new List<(Material, Original, Texture)>();
        private long buildStart;
        private float nextSlowLog;
        private string pendingSlow;
        private int pendingSlowFrames;
        private double pendingSlowMs;

        protected override void OnUpdate()
        {
            if (Mod.DebugTimingLog) LogSlowFrame();
            using var ownTime = TexturePerformance.MeasureSystem("Road wear");
            if (pendingDiagnoses.Count > 0 && building == null)
            {
                var next = pendingDiagnoses[pendingDiagnoses.Count - 1];
                pendingDiagnoses.RemoveAt(pendingDiagnoses.Count - 1);
                DiagnoseWear(next.Item1, next.Item2, next.Item3);
            }
            var s = Mod.ActiveSetting;
            if (s == null || s.HasPendingApply) return;
            UpdateWearData(s.TexturesEnabled && (s.WearEnabled || s.WearDamageEnabled));
            if (building != null)
            {
                if (!building.IsCompleted) return;
                FinishBuild();
            }
            var car = Look.From(s.WearEnabled, s.WearHidden, s.WearColorSelected, s.WearColor, s.WearColorOpacity, s.WearOpacity, s.WearGloss, s.WearDepth);
            var gravel = Look.From(s.GravelWearEnabled, s.GravelWearHidden, s.GravelWearColorSelected, s.GravelWearColor, s.GravelWearColorOpacity,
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
            bool relief = layoutTest != nextLayoutTest || looks[0].Depth != car.Depth || looks[1].Depth != gravel.Depth;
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
            bool moved = scan && ScanMaterials();
            if (recolor || relief || moved)
            {
                StartBuild(recolor || moved, relief || moved);
                return;
            }
            ApplyMaterials();
        }

        private static int Hash(Look look) =>
            unchecked(((((17 * 31 + look.Tint) * 31 + look.TintStrength) * 31 + look.Opacity) * 31 + look.Gloss) * 31 + look.Depth);

        private static bool ColorChanged(Look a, Look b) => a.Tint != b.Tint || a.TintStrength != b.TintStrength || a.Opacity != b.Opacity;

        private Look LookOf(Original original) => looks[original.Gravel ? 1 : 0];

        private bool ScanMaterials()
        {
            var expired = new List<Material>();
            var moved = new List<Material>();
            foreach (var entry in materials)
            {
                if (entry.Key == null || entry.Value.Color == null) { expired.Add(entry.Key); continue; }
                var gravel = GravelOf(entry.Key, entry.Value.Color);
                if (gravel.HasValue && gravel.Value != entry.Value.Gravel) moved.Add(entry.Key);
            }
            foreach (var m in expired) materials.Remove(m);
            if (moved.Count > 0)
            {
                RestoreColors();
                RestoreNormals();
                foreach (var m in moved) materials[m].Gravel = !materials[m].Gravel;
            }
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || materials.ContainsKey(m)) continue;
                bool namedLane = m.name.StartsWith("Batch (GravelLane", StringComparison.OrdinalIgnoreCase) ||
                    m.name.StartsWith("Batch (CarLane", StringComparison.OrdinalIgnoreCase);
                bool wearShader = m.shader != null && m.shader.name == WearShader;
                string slot = FindLaneColorSlot(m, namedLane || wearShader || laneUse.ContainsKey(m));
                if (slot == null) continue;
                string normalSlot = slot == "_BaseColorMap" ? "_NormalMap" : "_WorldspaceNormalMap";
                if (!m.HasProperty(normalSlot)) normalSlot = null;
                string normal = m.HasProperty("_NormalScale") ? "_NormalScale" :
                    m.HasProperty("_NormalStrength") ? "_NormalStrength" : m.HasProperty(NormalOpacitySlot) ? NormalOpacitySlot : null;
                var mask = m.HasProperty(MaskSlot) ? m.GetTexture(MaskSlot) : null;
                bool hasBase = m.HasProperty("_BaseColor");
                materials.Add(m, new Original {
                    Gravel = GravelOf(m, m.GetTexture(slot)) ?? false,
                    ColorSlot = slot, Color = m.GetTexture(slot), Virtual = m.IsKeywordEnabled("ENABLE_VT"),
                    NormalSlot = normalSlot, Normal = normalSlot == null ? null : m.GetTexture(normalSlot),
                    HasGloss = m.HasProperty("_Smoothness"), Gloss = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f,
                    DepthSlot = normal, Depth = normal == null ? 0f : m.GetFloat(normal),
                    HasBaseColor = hasBase, BaseColor = hasBase ? m.GetColor("_BaseColor") : Color.white,
                    Mask = mask != null && mask.width > 4 ? mask : null
                });
            }
            gate.Passed(World, materials.Count == 0);
            LogLaneCount();
            if (Mod.DebugBackendEnabled) WriteLaneReport();
            return moved.Count > 0;
        }

        private static float BaseAlpha(Original original, Look look) =>
            !original.HasBaseColor || original.BaseColor.a <= 0f ? 1f : Mathf.Min(1f, original.BaseColor.a * look.Opacity / 100f);

        private const int MaxWearOpacity = 300;

        private static Look TextureLook(Original original, Look look)
        {
            look.Boost = 0;
            if (!original.HasBaseColor || original.BaseColor.a <= 0f || look.Opacity == 0) return look;
            float full = 100f / original.BaseColor.a;
            if (look.Opacity > full && full < MaxWearOpacity)
                look.Boost = Mathf.Clamp(Mathf.RoundToInt((look.Opacity - full) / (MaxWearOpacity - full) * 100f), 0, 100);
            look.Opacity = 100;
            return look;
        }

        private static int TextureOpacity(Original original, Look look)
        {
            var texture = TextureLook(original, look);
            return texture.Boost > 0 ? 100 + texture.Boost : texture.Opacity;
        }

        private bool NeedsColor(Original original)
        {
            var look = LookOf(original);
            return look.Tint >= 0 || TextureOpacity(original, look) != 100 || layoutTest;
        }

        private bool NeedsRelief(Original original)
        {
            var look = LookOf(original);
            bool opacityOnly = original.DepthSlot == NormalOpacitySlot && !(original.Gravel && look.Depth > 100 && original.Normal != null);
            return original.NormalSlot != null && !opacityOnly && look.Opacity != 0 && look.Depth != 100 &&
                (look.Depth > 100 || original.DepthSlot == null || original.Depth <= 0f || original.Normal == null);
        }

        private void StartBuild(bool recolor, bool relief)
        {
            pendingRecolor = recolor;
            pendingRelief = relief;
            buildStart = System.Diagnostics.Stopwatch.GetTimestamp();
            var colorJobs = new List<((Texture, bool) Key, Source Source, Look Look)>();
            var normalJobs = new List<((Texture, Texture, bool) Key, Source Color, Source Normal, Look Look)>();
            try
            {
                foreach (var original in materials.Values)
                {
                    if (original.Color == null) continue;
                    var look = LookOf(original);
                    var colorKey = (original.Color, original.Gravel);
                    if (NeedsColor(original) && look.Opacity != 0 && !colorJobs.Exists(job => job.Key == colorKey))
                        colorJobs.Add((colorKey, ReadSource(original.Color, false), TextureLook(original, look)));
                    var key = (original.Color, original.Normal, original.Gravel);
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
            readMs = Milliseconds(buildStart);
            building = Task.Run(() =>
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                var result = new Prepared();
                foreach (var job in colorJobs)
                    result.Colors[job.Key] = new Source { Pixels = TintPixels(job.Source, job.Look, test),
                        Width = job.Source.Width, Height = job.Source.Height };
                foreach (var job in normalJobs)
                    result.Normals[job.Key] = new Source { Pixels = ReliefPixels(job.Color, job.Normal, job.Look.Depth, !job.Key.Item3),
                        Width = job.Color.Width, Height = job.Color.Height };
                backgroundMs = Milliseconds(start);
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
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            int colorCount = prepared?.Colors.Count ?? 0, normalCount = prepared?.Normals.Count ?? 0;
            if (pendingRecolor) RestoreColors();
            if (pendingRelief) RestoreNormals();
            ApplyMaterials();
            prepared = null;
            if (Mod.DebugTimingLog)
                Mod.LogLater("[Timing] Road wear: read " + readMs.ToString("0") + " ms, background " + backgroundMs.ToString("0") + " ms, apply " +
                    Milliseconds(start).ToString("0") + " ms on the main thread (" + colorCount + " colour, " + normalCount + " normal textures).");
        }

        private static double Milliseconds(long start) =>
            (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        private void LogSlowFrame()
        {
            PlayerLoopTiming.Install();
            TexturePerformance.CaptureFrameTimings();
            string gc = TexturePerformance.GarbageCollectionsSinceLastCall();
            if (pendingSlow != null && --pendingSlowFrames <= 0) FlushSlowFrame();
            float frame = UnityEngine.Time.unscaledDeltaTime;
            if (frame < 0.05f) return;
            string notes = TexturePerformance.RecentFrameNotes(3);
            // While textures are rebuilt every slow frame is listed, otherwise at most four per second.
            if (notes.Length == 0 && UnityEngine.Time.unscaledTime < nextSlowLog) return;
            nextSlowLog = UnityEngine.Time.unscaledTime + 0.25f;
            if (pendingSlow != null) FlushSlowFrame();
            string own = TexturePerformance.RecentSystemTimes(3);
            pendingSlow = "[Timing] Slow frame: " + (frame * 1000f).ToString("0") + " ms." + gc + (notes.Length > 0 ? " Texture work in recent frames: " + notes + "." : "") +
                (own.Length > 0 ? " Mod systems: " + own + "." : " Mod systems: under 1 ms.");
            string loop = PlayerLoopTiming.RecentText(2);
            if (loop.Length > 0) pendingSlow += " Player loop: " + loop + ".";
            pendingSlowMs = frame * 1000.0;
            pendingSlowFrames = 8;
        }

        private void FlushSlowFrame()
        {
            Mod.LogLater(pendingSlow + TexturePerformance.FrameTimingText(pendingSlowMs));
            pendingSlow = null;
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
                ApplyGlossMask(m, original, look.Gloss >= 0);
                if (original.HasBaseColor)
                {
                    var baseColor = original.BaseColor;
                    baseColor.a = BaseAlpha(original, look);
                    m.SetColor("_BaseColor", baseColor);
                }
                if (look.Opacity != 0) ApplyDepth(m, original);
                else if (original.DepthSlot != null) m.SetFloat(original.DepthSlot, 0f);
                if (!NeedsColor(original)) continue;
                if (!colors.TryGetValue((original.Color, original.Gravel), out var copy))
                {
                    try { copy = ColorTexture(original); }
                    catch (Exception ex) { Mod.log.Error(ex, "Road wear texture could not be tinted."); }
                    colors.Add((original.Color, original.Gravel), copy);
                }
                if (copy != null && m.GetTexture(original.ColorSlot) == original.Color)
                {
                    m.SetTexture(original.ColorSlot, copy);
                    if (original.Virtual) m.DisableKeyword("ENABLE_VT");
                }
                if (Mod.DebugBackendEnabled && !diagnosed.Contains(m)) pendingDiagnoses.Add((m, original, copy));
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
                if (original.DepthSlot == null) return;
                float value = original.Depth * depth / 100f;
                if (original.Gravel && original.DepthSlot == NormalOpacitySlot) value = GravelNormalOpacity(original.Depth, depth);
                else if (original.DepthSlot == NormalOpacitySlot) value = Mathf.Min(value, original.Depth);
                material.SetFloat(original.DepthSlot, value);
                return;
            }
            var key = (original.Color, original.Normal, original.Gravel);
            if (!normals.TryGetValue(key, out var copy))
            {
                try
                {
                    Source pixels = null;
                    if (prepared == null || !prepared.Normals.TryGetValue(key, out pixels))
                    {
                        var color = ReadSource(original.Color, false);
                        pixels = new Source { Pixels = ReliefPixels(color, original.Normal != null ? ReadSource(original.Normal, true) : null, depth, !original.Gravel),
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
            if (original.Gravel && original.DepthSlot == NormalOpacitySlot) material.SetFloat(original.DepthSlot, GravelNormalOpacity(original.Depth, depth));
            else if (original.DepthSlot != null) material.SetFloat(original.DepthSlot, original.Depth > 0f ? original.Depth : 1f);
            if (original.Virtual) material.DisableKeyword("ENABLE_VT");
        }

        // Gravel ruts: 0 = none, 100 = game, above that a stronger normal.
        private static float GravelNormalOpacity(float original, int depth)
        {
            if (depth <= 100) return original * depth / 100f;
            return Mathf.Lerp(original, 1f, Mathf.Clamp01((depth - 100) / 300f));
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
                TexturePerformance.ApplyWithMips(result, true);
                return result;
            }
            catch { UnityEngine.Object.Destroy(result); throw; }
        }

        private Texture2D ColorTexture(Original original)
        {
            var look = LookOf(original);
            if (look.Opacity == 0)
                return MakeMap(original.Color, new Source { Pixels = new[] { new Color32(0, 0, 0, 0) }, Width = 1, Height = 1 }, false);
            if (prepared == null || !prepared.Colors.TryGetValue((original.Color, original.Gravel), out var pixels))
            {
                var source = ReadSource(original.Color, false);
                pixels = new Source { Pixels = TintPixels(source, TextureLook(original, look), layoutTest),
                    Width = source.Width, Height = source.Height };
            }
            return MakeMap(original.Color, pixels, false);
        }

        private void ApplyGlossMask(Material m, Original original, bool custom)
        {
            if (original.Mask == null) return;
            var current = m.GetTexture(MaskSlot);
            if (!custom)
            {
                if (current != original.Mask && glossMasks.TryGetValue(original.Mask, out var used) && current == used) m.SetTexture(MaskSlot, original.Mask);
                return;
            }
            if (current != original.Mask) return;
            if (!glossMasks.TryGetValue(original.Mask, out var copy))
            {
                try
                {
                    var source = ReadSource(original.Mask, true);
                    var pixels = (Color32[])source.Pixels.Clone();
                    for (int i = 0; i < pixels.Length; i++) pixels[i].a = 255;
                    copy = MakeMap(original.Mask, new Source { Pixels = pixels, Width = source.Width, Height = source.Height }, true);
                    copy.name = "EGT Road wear Mask";
                }
                catch (Exception ex) { Mod.log.Error(ex, "Road wear mask could not be generated."); }
                glossMasks.Add(original.Mask, copy);
            }
            if (copy != null) m.SetTexture(MaskSlot, copy);
        }

        private void RestoreGlossMasks()
        {
            foreach (var pair in materials)
                if (pair.Key != null) ApplyGlossMask(pair.Key, pair.Value, false);
            foreach (var copy in glossMasks.Values) if (copy != null) UnityEngine.Object.Destroy(copy);
            glossMasks.Clear();
        }

        private static int AlphaPeak(Color32[] pixels, int width, int height)
        {
            var histogram = new int[256];
            int half = Math.Max(1, width / 2), count = 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < half; x++)
                {
                    int a = pixels[y * width + x].a;
                    if (a == 0) continue;
                    histogram[a]++;
                    count++;
                }
            int target = count - count / 100, sum = 0;
            for (int a = 1; a < 256; a++)
            {
                sum += histogram[a];
                if (sum >= target) return Math.Max(16, a);
            }
            return 255;
        }

        private static Color32[] TintPixels(Source source, Look look, bool test)
        {
            if (test) return LayoutTestPixels(source.Width, source.Height);
            var data = (Color32[])source.Pixels.Clone();
            int tint = look.Tint;
            float alphaScale = look.Opacity / 100f;
            if (look.Boost > 0)
                alphaScale = Mathf.Lerp(alphaScale, Mathf.Max(alphaScale, 255f / AlphaPeak(data, source.Width, source.Height)), look.Boost / 100f);
            for (int i = 0; i < data.Length; i++)
            {
                var c = data[i];
                // Same filter as the surfaces.
                if (tint >= 0) c = TextureColorFilter.Apply(c, tint, look.TintStrength);
                c.a = (byte)Mathf.Clamp(Mathf.RoundToInt(c.a * alphaScale), 0, 255);
                data[i] = c;
            }
            return data;
        }

        private static Color32[] ReliefPixels(Source wear, Source normal, int depth, bool grooves)
        {
            var input = wear.Pixels;
            int w = wear.Width, h = wear.Height;
            var packed = normal?.Pixels;
            int nw = normal?.Width ?? 0, nh = normal?.Height ?? 0;
            var output = new Color32[input.Length];
            float strength = Mathf.Clamp(depth, 0, 1000) / 100f;
            float extra = grooves ? Mathf.Max(0f, strength - 1f) * 4f : 0f;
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
                if (m == null || o.NormalSlot == null || !normals.TryGetValue((o.Color, o.Normal, o.Gravel), out var copy) ||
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
                if (!colors.TryGetValue((original.Color, original.Gravel), out var copy) || copy == null || m.GetTexture(original.ColorSlot) != copy) continue;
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
            RestoreGlossMasks();
            foreach (var pair in materials)
            {
                if (pair.Key == null) continue;
                if (pair.Value.HasGloss) pair.Key.SetFloat("_Smoothness", pair.Value.Gloss);
                if (pair.Value.DepthSlot != null) pair.Key.SetFloat(pair.Value.DepthSlot, pair.Value.Depth);
            }
            materials.Clear();
            sources.Clear();
            diagnosed.Clear();
            pendingDiagnoses.Clear();
            looks[0] = looks[1] = Look.Default;
            ResetGravelState();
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
            PlayerLoopTiming.Uninstall();
            Restore();
            base.OnDestroy();
        }
    }
}

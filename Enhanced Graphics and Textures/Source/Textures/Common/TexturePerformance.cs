using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Advanced_Graphics
{
    internal enum TextureComputeMode
    {
        Burst,
        Parallel,
        Single
    }

    // Fixed settings: Burst with automatic fallback, all optimizations on, no timing log.
    internal static class TexturePerformance
    {
        internal static TextureComputeMode Mode = TextureComputeMode.Burst;
        internal static bool CacheAsphaltSource = true;
        internal static bool KeepAsphaltReadable = true;
        internal static bool FilterOnlyRebuild = true;
        internal static bool KeepAtlasReadable = true;
        internal static bool ReuseTextures = true;
        internal static bool BurstMipmaps = true;
        internal static bool LogTimings => Mod.DebugTimingLog;

        private static bool s_BurstFailed, s_BurstProbed;

        // Logs once if the jobs do not run Burst-compiled.
        private static void ProbeBurst()
        {
            s_BurstProbed = true;
            var result = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new BurstProbeJob { Result = result }.Schedule(1, 1).Complete();
                if (result[0] != 1)
                    Mod.log.Info("Texture jobs run without Burst; Burst compiler enabled " + Unity.Burst.BurstCompiler.IsEnabled + ".");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Burst check could not run.");
            }
            finally { result.Dispose(); }
        }

        // Jobs can be scheduled without waiting for them (Burst mode, no earlier scheduling error).
        internal static bool CanSchedule => Mode == TextureComputeMode.Burst && !s_BurstFailed;

        internal static void EnsureProbed()
        {
            if (!s_BurstProbed) ProbeBurst();
        }

        internal static void LogBatchIsolation(string label, double milliseconds, bool nodesOnly, int applied, int endcapTextures)
        {
            if (!LogTimings || (milliseconds < 10.0 && endcapTextures == 0)) return;
            Mod.log.Info("[Timing] " + label + " batch isolation: " + milliseconds.ToString("0") + " ms (mode " + Mode +
                (nodesOnly ? ", nodes only" : "") + ", " + applied + " batches, " + endcapTextures + " endcap textures built)");
        }

        // Runs a kernel over count work items in the selected mode.
        internal static void Run<T>(T job, int count) where T : struct, IJobParallelFor
        {
            if (count <= 0) return;
            var mode = Mode;
            if (mode == TextureComputeMode.Burst && !s_BurstFailed)
            {
                if (!s_BurstProbed) ProbeBurst();
                try
                {
                    job.Schedule(count, 8).Complete();
                    return;
                }
                catch (Exception ex)
                {
                    s_BurstFailed = true;
                    Mod.log.Error(ex, "Texture job could not be scheduled; using Parallel mode for this session.");
                }
                mode = TextureComputeMode.Parallel;
            }
            if (mode == TextureComputeMode.Single)
            {
                for (int i = 0; i < count; i++) job.Execute(i);
                return;
            }
            Parallel.For(0, count, i => job.Execute(i));
        }

        // Uploads a texture; with burstMipmaps the mip chain is computed by a kernel instead of Unity's CPU path.
        internal static void ApplyWithMips(Texture2D texture, bool makeNoLongerReadable, Timer timer = null)
        {
            if (!BurstMipmaps || texture == null || texture.mipmapCount <= 1 || !texture.isReadable ||
                texture.format != TextureFormat.RGBA32)
            {
                texture.Apply(true, makeNoLongerReadable);
                return;
            }
            int width = texture.width, height = texture.height;
            for (int mip = 1; mip < texture.mipmapCount; mip++)
            {
                int targetWidth = Math.Max(1, width >> 1), targetHeight = Math.Max(1, height >> 1);
                var source = texture.GetPixelData<Color32>(mip - 1);
                var target = texture.GetPixelData<Color32>(mip);
                if (source.Length != width * height || target.Length != targetWidth * targetHeight)
                {
                    texture.Apply(true, makeNoLongerReadable);
                    return;
                }
                Run(new MipDownsampleRowsJob
                {
                    Source = source,
                    Target = target,
                    SourceWidth = width,
                    SourceHeight = height,
                    TargetWidth = targetWidth
                }, targetHeight);
                width = targetWidth;
                height = targetHeight;
            }
            timer?.Mark("mips");
            texture.Apply(false, makeNoLongerReadable);
        }

        internal static Timer StartTimer(string label) => new Timer(label);

        private static TextureCreationFlags? s_FastFlags;

        // RGBA32 texture with mip chain whose pixels are filled by the caller: skips clearing and the first GPU upload where Unity supports it.
        internal static Texture2D NewTexture(int width, int height, bool linear)
        {
            if (s_FastFlags == null)
            {
                var flags = TextureCreationFlags.MipChain;
                if (Enum.TryParse("DontInitializePixels", out TextureCreationFlags skipInit)) flags |= skipInit;
                if (Enum.TryParse("DontUploadUponCreate", out TextureCreationFlags skipUpload)) flags |= skipUpload;
                s_FastFlags = flags;
            }
            if (s_FastFlags.Value != TextureCreationFlags.MipChain)
            {
                try
                {
                    var format = linear ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.R8G8B8A8_SRGB;
                    var texture = new Texture2D(width, height, format, s_FastFlags.Value);
                    if (texture.format == TextureFormat.RGBA32 && texture.mipmapCount > 1) return texture;
                    UnityEngine.Object.Destroy(texture);
                }
                catch (Exception ex) { Mod.log.Warn("Fast texture creation is not available: " + ex.Message); }
                s_FastFlags = TextureCreationFlags.MipChain;
            }
            return new Texture2D(width, height, TextureFormat.RGBA32, true, linear);
        }

        // Timing log only: what the texture systems did in recent frames, listed with slow frames.
        private static readonly List<KeyValuePair<int, string>> s_FrameNotes = new List<KeyValuePair<int, string>>();

        internal static void FrameNote(string note)
        {
            if (!LogTimings) return;
            s_FrameNotes.Add(new KeyValuePair<int, string>(UnityEngine.Time.frameCount, note));
            if (s_FrameNotes.Count > 64) s_FrameNotes.RemoveRange(0, s_FrameNotes.Count - 64);
        }

        internal static string RecentFrameNotes(int frames)
        {
            int now = UnityEngine.Time.frameCount;
            var text = new StringBuilder();
            foreach (var note in s_FrameNotes)
            {
                if (note.Key < now - frames) continue;
                text.Append(text.Length == 0 ? "" : "; ").Append('[').Append(note.Key - now).Append("] ").Append(note.Value);
            }
            return text.ToString();
        }

        // Completing jobs that still run blocks the main thread; the timing log records how long.
        internal static void CompleteJobs(JobHandle handle, string what)
        {
            if (!LogTimings || handle.IsCompleted)
            {
                handle.Complete();
                return;
            }
            var watch = Stopwatch.StartNew();
            handle.Complete();
            string note = "waited " + watch.Elapsed.TotalMilliseconds.ToString("0") + " ms for " + what;
            FrameNote(note);
            Mod.LogLater("[Timing] Main thread " + note + ".");
        }

        // Timing log only: Unity's frame timing separates main-thread work from waiting for the render thread or GPU.
        private static bool s_FrameTimingOff;
        private static readonly FrameTiming[] s_Timings = new FrameTiming[16];

        internal static void CaptureFrameTimings()
        {
            if (s_FrameTimingOff) return;
            try { CaptureFrameTimingsCore(); }
            catch (Exception ex)
            {
                s_FrameTimingOff = true;
                Mod.LogLater("[Timing] Frame timing stats are not available: " + ex.Message);
            }
        }

        private static void CaptureFrameTimingsCore()
        {
            if (!FrameTimingManager.IsFeatureEnabled())
            {
                s_FrameTimingOff = true;
                Mod.LogLater("[Timing] Frame timing stats are switched off in this game build.");
                return;
            }
            FrameTimingManager.CaptureFrameTimings();
        }

        // The recorded frame closest to the given duration; the stats arrive a few frames late.
        internal static string FrameTimingText(double frameMs)
        {
            if (s_FrameTimingOff) return "";
            try { return FrameTimingTextCore(frameMs); }
            catch (Exception) { s_FrameTimingOff = true; return ""; }
        }

        private static string FrameTimingTextCore(double frameMs)
        {
            uint count = FrameTimingManager.GetLatestTimings((uint)s_Timings.Length, s_Timings);
            if (count == 0) return "";
            int best = 0;
            for (int i = 1; i < count; i++)
                if (Math.Abs(s_Timings[i].cpuFrameTime - frameMs) < Math.Abs(s_Timings[best].cpuFrameTime - frameMs)) best = i;
            var t = s_Timings[best];
            // Another frame of a different length would be misleading.
            if (Math.Abs(t.cpuFrameTime - frameMs) > Math.Max(10.0, frameMs * 0.25)) return " Frame timing: not recorded yet.";
            return " Frame timing: CPU " + t.cpuFrameTime.ToString("0") + " ms, main thread " + t.cpuMainThreadFrameTime.ToString("0") +
                " ms (present wait " + t.cpuMainThreadPresentWaitTime.ToString("0") + " ms), render thread " +
                t.cpuRenderThreadFrameTime.ToString("0") + " ms, GPU " + t.gpuFrameTime.ToString("0") + " ms.";
        }

        // Timing log only: main-thread time of the mod's own systems per frame, listed with slow frames.
        internal struct SystemScope : IDisposable
        {
            private readonly string m_Name;
            private readonly long m_Start;

            internal SystemScope(string name)
            {
                m_Name = name;
                m_Start = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                if (m_Name == null) return;
                double ms = (Stopwatch.GetTimestamp() - m_Start) * 1000.0 / Stopwatch.Frequency;
                if (ms >= 1.0) AddSystemTime(m_Name, ms);
            }
        }

        private struct SystemTime
        {
            internal int Frame;
            internal string Name;
            internal double Milliseconds;
        }

        private static readonly List<SystemTime> s_SystemTimes = new List<SystemTime>();

        internal static SystemScope MeasureSystem(string name) => LogTimings ? new SystemScope(name) : default;

        private static void AddSystemTime(string name, double ms)
        {
            int frame = UnityEngine.Time.frameCount;
            for (int i = s_SystemTimes.Count - 1; i >= 0 && s_SystemTimes[i].Frame == frame; i--)
            {
                if (s_SystemTimes[i].Name != name) continue;
                var entry = s_SystemTimes[i];
                entry.Milliseconds += ms;
                s_SystemTimes[i] = entry;
                return;
            }
            s_SystemTimes.Add(new SystemTime { Frame = frame, Name = name, Milliseconds = ms });
            if (s_SystemTimes.Count > 256) s_SystemTimes.RemoveRange(0, s_SystemTimes.Count - 256);
        }

        // Per frame: the mod's total and its systems from 5 ms on.
        internal static string RecentSystemTimes(int frames)
        {
            int now = UnityEngine.Time.frameCount;
            var text = new StringBuilder();
            for (int frame = now - frames; frame <= now; frame++)
            {
                double total = 0;
                var parts = new StringBuilder();
                foreach (var entry in s_SystemTimes)
                {
                    if (entry.Frame != frame) continue;
                    total += entry.Milliseconds;
                    if (entry.Milliseconds >= 5.0)
                        parts.Append(parts.Length == 0 ? "" : ", ").Append(entry.Name).Append(' ').Append(entry.Milliseconds.ToString("0")).Append(" ms");
                }
                if (total < 1.0) continue;
                text.Append(text.Length == 0 ? "" : "; ").Append('[').Append(frame - now).Append("] mod ").Append(total.ToString("0")).Append(" ms");
                if (parts.Length > 0) text.Append(" (").Append(parts).Append(')');
            }
            return text.ToString();
        }

        // Timing log only: garbage collections pause the main thread without showing up in any timer.
        private static int s_GcCount = -1;

        internal static string GarbageCollectionsSinceLastCall()
        {
            int count = GC.CollectionCount(0);
            if (s_GcCount < 0)
            {
                try { Mod.LogLater("[Timing] Garbage collector: incremental " + UnityEngine.Scripting.GarbageCollector.isIncremental + "."); }
                catch (Exception) { }
            }
            int runs = s_GcCount < 0 ? 0 : count - s_GcCount;
            s_GcCount = count;
            return runs > 0 ? " GC runs " + runs + " (managed heap " + (GC.GetTotalMemory(false) / (1024 * 1024)) + " MB)." : "";
        }

        // Timing log only: worker time when a job chain finished, to tell job time from polling delay.
        private struct StampJob : IJob
        {
            public NativeArray<long> Stamp;
            public void Execute() => Stamp[0] = Stopwatch.GetTimestamp();
        }

        internal static JobHandle ScheduleStamp(NativeArray<long> stamp, JobHandle dependency) =>
            new StampJob { Stamp = stamp }.Schedule(dependency);

        // Views of all mip levels; mipJobs is false when the chain cannot be computed by jobs.
        internal static NativeArray<Color32>[] MipViews(Texture2D texture, out bool mipJobs)
        {
            int count = BurstMipmaps ? texture.mipmapCount : 1;
            var views = new NativeArray<Color32>[Math.Max(1, count)];
            int width = texture.width, height = texture.height;
            mipJobs = count > 1;
            for (int mip = 0; mip < views.Length; mip++)
            {
                views[mip] = texture.GetPixelData<Color32>(mip);
                if (views[mip].Length != width * height)
                {
                    if (mip == 0) throw new InvalidOperationException("Texture pixel data has an unexpected size.");
                    mipJobs = false;
                    return new[] { views[0] };
                }
                width = Math.Max(1, width >> 1);
                height = Math.Max(1, height >> 1);
            }
            return views;
        }

        internal static JobHandle ScheduleMips(NativeArray<Color32>[] views, int width, int height, JobHandle dependency)
        {
            for (int mip = 1; mip < views.Length; mip++)
            {
                int targetWidth = Math.Max(1, width >> 1), targetHeight = Math.Max(1, height >> 1);
                dependency = new MipDownsampleRowsJob
                {
                    Source = views[mip - 1],
                    Target = views[mip],
                    SourceWidth = width,
                    SourceHeight = height,
                    TargetWidth = targetWidth
                }.Schedule(targetHeight, 8, dependency);
                width = targetWidth;
                height = targetHeight;
            }
            return dependency;
        }

        // Collects the step durations of one rebuild and logs them as one line.
        internal sealed class Timer
        {
            private readonly string m_Label;
            private readonly Stopwatch m_Total = Stopwatch.StartNew();
            private readonly Stopwatch m_Step = Stopwatch.StartNew();
            private readonly List<KeyValuePair<string, double>> m_Steps = new List<KeyValuePair<string, double>>();

            internal Timer(string label) { m_Label = label; }

            internal void Mark(string step)
            {
                m_Steps.Add(new KeyValuePair<string, double>(step, m_Step.Elapsed.TotalMilliseconds));
                m_Step.Reset();
                m_Step.Start();
            }

            internal void Log(string detail = null)
            {
                if (!LogTimings) return;
                var text = new StringBuilder();
                text.Append("[Timing] ").Append(m_Label).Append(": ")
                    .Append(m_Total.Elapsed.TotalMilliseconds.ToString("0")).Append(" ms (mode ").Append(Mode);
                if (!string.IsNullOrEmpty(detail)) text.Append(", ").Append(detail);
                text.Append(")");
                foreach (var step in m_Steps)
                    text.Append(" | ").Append(step.Key).Append(' ').Append(step.Value.ToString("0")).Append(" ms");
                Mod.log.Info(text.ToString());
                FrameNote(m_Label + " " + m_Total.Elapsed.TotalMilliseconds.ToString("0") + " ms");
            }

            internal string Label => m_Label;
        }
    }

    internal static class TexturePool
    {
        // Long enough to reuse the textures of the previous rebuild while settings are being adjusted.
        private const float MaxIdleSeconds = 20f;
        private const int MaxPerSize = 4;
        private static readonly Dictionary<(int, int, bool), List<KeyValuePair<Texture2D, float>>> s_Free =
            new Dictionary<(int, int, bool), List<KeyValuePair<Texture2D, float>>>();
        private static float s_NextTrim;
        internal static int Reused, Created;

        internal static Texture2D Get(int width, int height, bool linear) => Get(width, height, linear, out _);

        internal static Texture2D Get(int width, int height, bool linear, out bool reused)
        {
            reused = false;
            if (TexturePerformance.ReuseTextures && s_Free.TryGetValue((width, height, linear), out var list))
            {
                while (list.Count > 0)
                {
                    var texture = list[list.Count - 1].Key;
                    list.RemoveAt(list.Count - 1);
                    if (texture != null && texture.isReadable)
                    {
                        Reused++;
                        reused = true;
                        return texture;
                    }
                    if (texture != null) UnityEngine.Object.Destroy(texture);
                }
            }
            Created++;
            return TexturePerformance.NewTexture(width, height, linear);
        }

        internal static void Release(Texture2D texture, bool linear)
        {
            if (texture == null) return;
            TextureReaders.Wait(texture);
            if (!TexturePerformance.ReuseTextures || !texture.isReadable || texture.format != TextureFormat.RGBA32 ||
                texture.mipmapCount <= 1)
            {
                UnityEngine.Object.Destroy(texture);
                return;
            }
            var key = (texture.width, texture.height, linear);
            if (!s_Free.TryGetValue(key, out var list)) s_Free.Add(key, list = new List<KeyValuePair<Texture2D, float>>());
            foreach (var entry in list) if (ReferenceEquals(entry.Key, texture)) return;
            if (list.Count >= MaxPerSize)
            {
                UnityEngine.Object.Destroy(list[0].Key);
                list.RemoveAt(0);
            }
            list.Add(new KeyValuePair<Texture2D, float>(texture, Time.realtimeSinceStartup));
        }

        // Destroys textures that were not reused within a few seconds; checks at most once per second.
        internal static void Trim()
        {
            float now = Time.realtimeSinceStartup;
            if (now < s_NextTrim) return;
            s_NextTrim = now + 1f;
            foreach (var list in s_Free.Values)
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (now - list[i].Value < MaxIdleSeconds && TexturePerformance.ReuseTextures) continue;
                    if (list[i].Key != null) UnityEngine.Object.Destroy(list[i].Key);
                    list.RemoveAt(i);
                }
        }

        internal static void Clear()
        {
            foreach (var list in s_Free.Values)
                foreach (var entry in list)
                    if (entry.Key != null) UnityEngine.Object.Destroy(entry.Key);
            s_Free.Clear();
        }
    }

    // Jobs that read a texture's pixel memory directly; destroying or reusing the texture waits for them first.
    internal static class TextureReaders
    {
        private static readonly List<KeyValuePair<Texture, JobHandle>> s_Readers = new List<KeyValuePair<Texture, JobHandle>>();

        internal static void Add(Texture texture, JobHandle handle)
        {
            if (ReferenceEquals(texture, null)) return;
            Prune();
            s_Readers.Add(new KeyValuePair<Texture, JobHandle>(texture, handle));
        }

        internal static void Wait(Texture texture)
        {
            for (int i = s_Readers.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(s_Readers[i].Key, texture)) continue;
                TexturePerformance.CompleteJobs(s_Readers[i].Value, "jobs reading " + texture.name);
                s_Readers.RemoveAt(i);
            }
        }

        private static void Prune()
        {
            for (int i = s_Readers.Count - 1; i >= 0; i--)
                if (s_Readers[i].Value.IsCompleted) s_Readers.RemoveAt(i);
        }
    }

    internal struct PixelBuffer : IDisposable
    {
        internal NativeArray<Color32> Pixels;
        private bool m_Owned;

        internal bool IsView => !m_Owned;
        internal int Length => Pixels.Length;

        // View into mip 0 of a readable RGBA32 texture, otherwise an owned copy.
        internal static PixelBuffer Read(Texture2D texture)
        {
            if (CanView(texture))
                return new PixelBuffer { Pixels = texture.GetPixelData<Color32>(0), m_Owned = false };
            return new PixelBuffer { Pixels = new NativeArray<Color32>(texture.GetPixels32(), Allocator.TempJob), m_Owned = true };
        }

        internal static PixelBuffer Copy(Color32[] pixels) =>
            new PixelBuffer { Pixels = new NativeArray<Color32>(pixels, Allocator.TempJob), m_Owned = true };

        internal static PixelBuffer Allocate(int length) =>
            new PixelBuffer { Pixels = new NativeArray<Color32>(length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory), m_Owned = true };

        internal static bool TryWrite(Texture2D texture, out NativeArray<Color32> view)
        {
            if (CanView(texture))
            {
                view = texture.GetPixelData<Color32>(0);
                return true;
            }
            view = default;
            return false;
        }

        internal static bool CanView(Texture2D texture)
        {
            if (texture == null || !texture.isReadable || texture.format != TextureFormat.RGBA32) return false;
            var view = texture.GetPixelData<Color32>(0);
            return view.IsCreated && view.Length == texture.width * texture.height;
        }

        public void Dispose()
        {
            if (m_Owned && Pixels.IsCreated) Pixels.Dispose();
            Pixels = default;
        }
    }
}

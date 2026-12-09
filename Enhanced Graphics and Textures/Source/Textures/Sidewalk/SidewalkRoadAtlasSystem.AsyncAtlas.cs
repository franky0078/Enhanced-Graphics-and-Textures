using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Advanced_Graphics
{
    // Atlas builds run as jobs over several frames; materials keep the previous atlas until the new one is uploaded.
    public partial class SidewalkRoadAtlasSystem
    {
        private static bool s_AtlasAsyncFailed;
        private AtlasBuild m_PendingAtlas;
        private readonly List<AtlasBuild> m_RetiredBuilds = new List<AtlasBuild>();

        protected sealed class AtlasBuild
        {
            internal object Key;
            internal Texture2D Texture;
            internal bool Linear, MipJobs;
            internal int Frames, StartFrame;
            internal long ScheduledAt;
            internal NativeArray<long> DoneStamp;
            internal JobHandle Handle;
            internal NativeArray<Color32>[] Views;
            internal TexturePerformance.Timer Timer;
            internal Action<AtlasBuild> Finish;
            internal readonly List<NativeArray<Color32>> Arrays = new List<NativeArray<Color32>>();
            internal readonly List<Texture2D> OwnedTextures = new List<Texture2D>();
            private readonly List<Texture> m_Viewed = new List<Texture>();

            internal int Width => Texture.width;
            internal int Height => Texture.height;

            // View into a readable texture, otherwise a copy owned by the build.
            internal NativeArray<Color32> Read(Texture2D texture)
            {
                if (PixelBuffer.CanView(texture))
                {
                    m_Viewed.Add(texture);
                    return texture.GetPixelData<Color32>(0);
                }
                return Own(new NativeArray<Color32>(texture.GetPixels32(), Allocator.Persistent));
            }

            internal NativeArray<Color32> Own(NativeArray<Color32> array)
            {
                Arrays.Add(array);
                return array;
            }

            internal void Scheduled(JobHandle handle)
            {
                StartFrame = UnityEngine.Time.frameCount;
                if (TexturePerformance.LogTimings)
                {
                    ScheduledAt = System.Diagnostics.Stopwatch.GetTimestamp();
                    DoneStamp = new NativeArray<long>(1, Allocator.Persistent);
                    handle = TexturePerformance.ScheduleStamp(DoneStamp, handle);
                    TexturePerformance.FrameNote(Timer?.Label + " jobs started");
                }
                Handle = handle;
                foreach (var texture in m_Viewed) TextureReaders.Add(texture, handle);
                JobHandle.ScheduleBatchedJobs();
            }

            internal void Release()
            {
                TexturePerformance.CompleteJobs(Handle, "retired atlas jobs");
                if (DoneStamp.IsCreated) DoneStamp.Dispose();
                foreach (var array in Arrays) if (array.IsCreated) array.Dispose();
                Arrays.Clear();
                foreach (var texture in OwnedTextures) if (texture != null) UnityEngine.Object.Destroy(texture);
                OwnedTextures.Clear();
                if (Texture != null) TexturePool.Release(Texture, Linear);
                Texture = null;
                Views = null;
            }
        }

        private static bool AsyncAtlases
        {
            get
            {
                if (s_AtlasAsyncFailed || !TexturePerformance.CanSchedule) return false;
                TexturePerformance.EnsureProbed();
                return TexturePerformance.CanSchedule;
            }
        }

        private const int MaxSourceWaitFrames = 180;
        private int m_SourceWaitFrames;

        // Waits while a source surface is still rebuilding, so one change builds the atlas once.
        protected bool WaitForSourceBuilds(RoadSurfaceSystemBase first, RoadSurfaceSystemBase second = null)
        {
            bool pending = first?.TextureBuildPending == true || second?.TextureBuildPending == true;
            if (pending && ++m_SourceWaitFrames < MaxSourceWaitFrames) return true;
            m_SourceWaitFrames = 0;
            return false;
        }

        protected bool AtlasJobsRunning => m_PendingAtlas != null && !m_PendingAtlas.Handle.IsCompleted;

        // Target texture with views of all mip levels; null if its memory cannot be written directly.
        private protected static AtlasBuild NewAtlasBuild(Texture2D target, bool linear, TexturePerformance.Timer timer)
        {
            if (!PixelBuffer.CanView(target)) return null;
            var build = new AtlasBuild { Texture = target, Linear = linear, Timer = timer };
            build.Views = TexturePerformance.MipViews(target, out build.MipJobs);
            return build;
        }

        // Finished atlas for this key, or null while its jobs run or another atlas is due first (the pass resumes later).
        protected Texture2D TakeAtlas(object key, bool built, Func<AtlasBuild> schedule, Func<Texture2D> buildNow)
        {
            var pending = m_PendingAtlas;
            if (pending != null)
            {
                if (!Equals(pending.Key, key)) RetirePendingAtlas();
                else
                {
                    pending.Frames++;
                    if (!pending.Handle.IsCompleted) return null;
                    m_PendingAtlas = null;
                    return FinishAtlas(pending);
                }
            }
            if (built) return null;
            if (AsyncAtlases)
            {
                AtlasBuild build = null;
                try { build = schedule(); }
                catch (Exception ex)
                {
                    s_AtlasAsyncFailed = true;
                    Mod.log.Error(ex, "Atlas jobs could not be scheduled; atlases are built synchronously for this session.");
                }
                if (build != null)
                {
                    build.Key = key;
                    m_PendingAtlas = build;
                    return null;
                }
            }
            return buildNow();
        }

        private Texture2D FinishAtlas(AtlasBuild build)
        {
            try
            {
                build.Handle.Complete();
                var timer = build.Timer;
                timer.Mark("jobs + other work");
                build.Finish?.Invoke(build);
                build.Texture.Apply(!build.MipJobs, !KeepOwnAtlasReadable && !TexturePerformance.ReuseTextures);
                timer.Mark("upload");
                SurfaceTextureSampling.Apply(build.Texture);
                timer.Log(build.Width + "x" + build.Height + ", async " + (UnityEngine.Time.frameCount - build.StartFrame) + " frames" + JobsDone(build));
                var texture = build.Texture;
                build.Texture = null;
                return texture;
            }
            finally { build.Release(); }
        }

        // Timing log only: when the jobs finished on the workers, measured from scheduling.
        private static string JobsDone(AtlasBuild build)
        {
            if (!build.DoneStamp.IsCreated || build.DoneStamp[0] == 0) return "";
            double ms = (build.DoneStamp[0] - build.ScheduledAt) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            return ", jobs done after " + ms.ToString("0") + " ms";
        }

        // A changed setting replaces the running build; it is released once its jobs are done.
        protected void RetirePendingAtlas()
        {
            if (m_PendingAtlas == null) return;
            m_RetiredBuilds.Add(m_PendingAtlas);
            m_PendingAtlas = null;
        }

        protected void ReleaseRetiredBuilds(bool wait)
        {
            for (int i = m_RetiredBuilds.Count - 1; i >= 0; i--)
            {
                if (!wait && !m_RetiredBuilds[i].Handle.IsCompleted) continue;
                m_RetiredBuilds[i].Release();
                m_RetiredBuilds.RemoveAt(i);
            }
        }

        // Before readbacks are destroyed: no job may still read them.
        protected void CancelAtlasBuilds()
        {
            RetirePendingAtlas();
            ReleaseRetiredBuilds(true);
        }

        // The pool is shared with all surfaces; a disabled atlas must not empty it, so it is only cleared here.
        protected override void OnDestroy()
        {
            CancelAtlasBuilds();
            TexturePool.Clear();
            base.OnDestroy();
        }

        private AtlasBuild ScheduleAtlas(Texture source, Texture overlay, bool linear, bool diagnostic,
            bool customTexture, bool alleyShoulder, Texture referenceColor)
        {
            if (source.width > 4096 || source.height > 4096)
                throw new InvalidOperationException("RoadEU atlas exceeds 4096 pixels per side.");
            var timer = TexturePerformance.StartTimer(SurfaceLabel + " atlas " + (linear ? "normal" : "color"));
            Texture2D cached;
            if (IsDirectlyReadable(source)) cached = (Texture2D)source;
            else if (!m_Readbacks.TryGetValue(source, out cached))
            {
                cached = Readback(source, linear);
                m_Readbacks.Add(source, cached);
                timer.Mark("atlas readback");
            }
            var target = TexturePool.Get(cached.width, cached.height, linear, out bool reused);
            var build = NewAtlasBuild(target, linear, timer);
            if (build == null)
            {
                TexturePool.Release(target, linear);
                return null;
            }
            timer.Mark(reused ? "texture reused" : "texture new");
            try
            {
                var detail = diagnostic ? null : overlay as Texture2D;
                if (overlay != null && !diagnostic && (detail == null || !detail.isReadable))
                {
                    detail = Readback(overlay, linear);
                    build.OwnedTextures.Add(detail);
                    timer.Mark("tile readback");
                }
                int width = target.width, height = target.height;
                int left = diagnostic || alleyShoulder ? 0 : Mathf.RoundToInt(width * (X0 / 1024f));
                int right = diagnostic || alleyShoulder ? width : Mathf.RoundToInt(width * (X1 / 1024f));
                int bottom = diagnostic ? 0 : Mathf.RoundToInt(height * (1f - Y1 / 2048f));
                int top = diagnostic ? height : Mathf.RoundToInt(height * (1f - Y0 / 2048f));
                float referenceAspect = referenceColor != null ? referenceColor.height / (float)referenceColor.width : 2f;
                float stripFraction = alleyShoulder ? 1f / 8f : (X1 - X0) / 1024f;
                float verticalRepeats = referenceAspect / stripFraction;
                if (customTexture && !diagnostic)
                    verticalRepeats = Mathf.Max(1, Mathf.RoundToInt(verticalRepeats));
                if (UsesSidewalkShift && !alleyShoulder && !linear)
                {
                    RoadPatternValid = !diagnostic && overlay != null;
                    RoadPatternRepeatsV = verticalRepeats;
                    RoadPatternShiftU = m_BuiltShiftU / 100f;
                    RoadPatternShiftV = m_BuiltShiftV / 100f;
                }
                var pixels = build.Views[0];
                var atlas = build.Read(cached);
                var tile = detail != null ? build.Read(detail) : build.Own(new NativeArray<Color32>(1, Allocator.Persistent));
                JobHandle handle = new CopyColorBlocksJob { From = atlas, To = pixels }
                    .Schedule(CopyColorBlocksJob.Blocks(pixels.Length), 1);
                if ((diagnostic || detail != null) && top > bottom)
                    handle = new SidewalkStripRowsJob
                    {
                        Pixels = pixels,
                        Tile = tile,
                        Diagnostic = diagnostic,
                        AlleyShoulder = alleyShoulder,
                        Linear = linear,
                        Width = width,
                        Height = height,
                        Bottom = bottom,
                        Left = left,
                        Right = right,
                        TileWidth = detail != null ? detail.width : 1,
                        TileHeight = detail != null ? detail.height : 1,
                        OriginU = alleyShoulder ? 0f : X0 / 1024f,
                        ShiftU = alleyShoulder ? 0f : m_BuiltShiftU / 100f,
                        ShiftV = alleyShoulder ? 0f : m_BuiltShiftV / 100f,
                        StripFraction = stripFraction,
                        VerticalRepeats = verticalRepeats
                    }.Schedule(top - bottom, 8, handle);
                if (UsesSidewalkShift && !diagnostic && CurbTexture.TryCreatePaintJob(pixels, atlas, width, height, 273, X0, 1024, linear,
                        SidewalkJunctionMeshSystem.RoadVPerMetre, build.Arrays, out var curb))
                    handle = curb.Schedule(height, 8, handle);
                if (UsesSidewalkShift && !diagnostic && !linear && !alleyShoulder && TextureColorFilter.IsActive(m_BuiltTint, m_BuiltTintOpacity))
                    handle = new TintColumnsRowsJob
                    {
                        Pixels = pixels,
                        Width = width,
                        Right = Mathf.Clamp(Mathf.RoundToInt(width * (AsphaltRight / 1024f)), 0, width),
                        Color = m_BuiltTint,
                        Opacity = m_BuiltTintOpacity
                    }.Schedule(height, 8, handle);
                if (build.MipJobs) handle = TexturePerformance.ScheduleMips(build.Views, width, height, handle);
                build.Scheduled(handle);
                string surface = alleyShoulder ? "Alley Sidewalk" : "RoadEU Sidewalk";
                string name = diagnostic ? "Advanced Graphics " + surface + " Diagnostic" :
                    "Advanced Graphics " + surface + " " + (linear ? "Normal" : "Color");
                var wrap = source.wrapMode;
                build.Finish = b =>
                {
                    b.Texture.name = name;
                    b.Texture.wrapMode = wrap;
                };
                timer.Mark("schedule");
                return build;
            }
            catch
            {
                build.Release();
                throw;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Advanced_Graphics
{
    // Full rebuilds run as scheduled jobs; the main thread only prepares, polls and uploads. The old textures stay visible meanwhile.
    public abstract partial class RoadSurfaceSystemBase
    {
        protected virtual bool SupportsAsyncBuild => false;
        protected virtual int NormalReliefUvSize(int uvSize) => uvSize;

        protected enum NormalEncoding { None, Stabilize, GameChannels }
        // Job version of EncodeNormalPixels.
        protected virtual NormalEncoding AsyncNormalEncoding => NormalEncoding.None;

        // What BuildSurfaceNormal does: transform a linear normal texture, or derive the relief from the colour.
        protected struct NormalPlan
        {
            internal Texture2D Source;
            internal float Strength;
            internal int Resolution, Depth, UvSize;
            internal string Name;
            internal bool KeepReadable;

            internal static NormalPlan FromTexture(Texture2D source, float strength, int resolution, string name, bool keepReadable) =>
                new NormalPlan { Source = source, Strength = strength, Resolution = resolution, Name = name, KeepReadable = keepReadable };

            internal static NormalPlan FromColor(int depth, int uvSize, string name, bool keepReadable) =>
                new NormalPlan { Depth = depth, UvSize = uvSize, Name = name, KeepReadable = keepReadable };
        }

        // Async counterpart of BuildSurfaceNormal; false keeps the build synchronous.
        protected virtual bool PlanSurfaceNormal(int colorSize, out NormalPlan plan)
        {
            plan = NormalPlan.FromColor(m_Depth, NormalReliefUvSize(m_UvSize), "Advanced Graphics Road Asphalt Normal", KeepTileReadable);
            return true;
        }

        // Same choice as BuildSelectedNormal.
        private bool PlanNormal(int colorSize, out NormalPlan plan)
        {
            var custom = CurrentLevel == 2 ? LoadCustomNormal() : null;
            if (custom == null) return PlanSurfaceNormal(colorSize, out plan);
            plan = NormalPlan.FromTexture(custom, CustomNormalStrength, colorSize, "Advanced Graphics " + SurfaceName + " Custom Normal", KeepTileReadable);
            return true;
        }

        protected virtual bool TryGetIntrinsicFilter(out int color, out int opacityPercent)
        {
            color = 0xffffff;
            opacityPercent = 0;
            return false;
        }

        // Job version of ApplyIntrinsicColor for surface-specific shading (runs after the normal map).
        protected virtual JobHandle ScheduleSurfaceShading(NativeArray<Color32> pixels, int size, JobHandle dependency) => dependency;

        private static bool s_AsyncFailed;

        private sealed class AsyncBuild
        {
            internal JobHandle Handle;
            internal int Version, Stage, Frames;
            internal Texture2D Color, Normal, Source;
            internal bool ColorMipJobs, NormalMipJobs, NormalOnly, NormalReadable;
            internal NativeArray<Color32> SourceCopy, NormalSourceCopy, ColorCopy, BeforeCracks, BeforeFilter, PatternNormals, StampedNormals;
            internal NativeArray<byte> Mask, Dummy, Pattern;
            internal NativeArray<float4> Geometry;
            internal Color32[] BeforeFilterPixels;
            internal TexturePerformance.Timer Timer;

            internal void Schedule(JobHandle handle) => Handle = JobHandle.CombineDependencies(Handle, handle);

            internal void Release()
            {
                TexturePerformance.CompleteJobs(Handle, "retired surface jobs");
                Dispose(ref SourceCopy);
                Dispose(ref NormalSourceCopy);
                Dispose(ref ColorCopy);
                Dispose(ref BeforeCracks);
                Dispose(ref BeforeFilter);
                Dispose(ref PatternNormals);
                Dispose(ref StampedNormals);
                Dispose(ref Mask);
                Dispose(ref Dummy);
                Dispose(ref Pattern);
                if (Geometry.IsCreated) Geometry.Dispose();
                TexturePool.Release(Color, false);
                TexturePool.Release(Normal, true);
                if (Source != null) UnityEngine.Object.Destroy(Source);
                Color = Normal = Source = null;
                BeforeFilterPixels = null;
            }

            private static void Dispose<T>(ref NativeArray<T> array) where T : struct
            {
                if (array.IsCreated) array.Dispose();
                array = default;
            }
        }

        private AsyncBuild m_Async;
        private readonly List<AsyncBuild> m_RetiredAsync = new List<AsyncBuild>();

        private bool CanBuildAsync => SupportsAsyncBuild && !s_AsyncFailed && TexturePerformance.CanSchedule;

        private bool StartAsyncBuild(Texture2D source, TexturePerformance.Timer timer)
        {
            if (!CanBuildAsync) return false;
            TexturePerformance.EnsureProbed();
            if (!TexturePerformance.CanSchedule) return false;
            int size = source.width;
            int outputSize = Math.Min(size, MaximumTileResolution);
            bool hasNormal = ShouldBuildSurfaceNormal;
            var plan = default(NormalPlan);
            if (hasNormal && !PlanNormal(outputSize, out plan)) return false;
            var build = new AsyncBuild { Version = m_TextureVersion, Timer = timer };
            try
            {
                if (size != source.height) throw new InvalidDataException("Road asphalt detail texture must be square.");
                int pixels = outputSize * outputSize;
                NativeArray<Color32> input;
                if (PixelBuffer.CanView(source)) input = source.GetPixelData<Color32>(0);
                else input = build.SourceCopy = new NativeArray<Color32>(source.GetPixels32(), Allocator.Persistent);

                build.Color = NewTile(outputSize, false, "Advanced Graphics Road Asphalt Color", KeepTileReadable);
                // All texture views are taken before any job writes into them.
                var colorMips = TexturePerformance.MipViews(build.Color, out build.ColorMipJobs);
                var color = colorMips[0];
                timer.Mark("textures");

                JobHandle colorReady = CreateTransformJob(input, color, size, outputSize, false, AuthoredNormalStrength).Schedule(outputSize, 8);
                build.Schedule(colorReady);

                bool stamped = false;
                if (m_CrackCount > 0 && m_CrackOpacity > 0)
                {
                    build.Mask = new NativeArray<byte>(pixels, Allocator.Persistent);
                    JobHandle maskReady = ScheduleCrackMask(build, outputSize, out stamped);
                    build.Schedule(maskReady);
                    timer.Mark("crack layout");
                    if (HasIndependentCrackControls || stamped)
                    {
                        build.BeforeCracks = new NativeArray<Color32>(pixels, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                        colorReady = new CopyColorBlocksJob { From = color, To = build.BeforeCracks }
                            .Schedule(CopyColorBlocksJob.Blocks(pixels), 1, colorReady);
                        build.Schedule(colorReady);
                    }
                    colorReady = new CrackShadeBlocksJob
                    {
                        Pixels = color,
                        Mask = build.Mask,
                        Strength = GetType() == typeof(RoadAsphaltSystem) ? RoadCrackStrength(m_CrackOpacity) : m_CrackOpacity / 100f
                    }.Schedule(CrackShadeBlocksJob.Blocks(pixels), 1, JobHandle.CombineDependencies(colorReady, maskReady));
                    build.Schedule(colorReady);
                }

                JobHandle normalReady = colorReady;
                if (hasNormal)
                {
                    normalReady = ScheduleNormal(build, plan, build.BeforeCracks.IsCreated ? build.BeforeCracks : color, outputSize, colorReady, stamped);
                    timer.Mark("normal jobs");
                }

                // The normal map reads the colour, so colour post-processing waits for it.
                JobHandle colorDone = ScheduleSurfaceShading(color, outputSize, normalReady);
                if (TryGetIntrinsicFilter(out int intrinsicColor, out int intrinsicOpacity) && TextureColorFilter.IsActive(intrinsicColor, intrinsicOpacity))
                    colorDone = ScheduleFilter(color, intrinsicColor, intrinsicOpacity, colorDone);
                if (TexturePerformance.FilterOnlyRebuild)
                {
                    build.BeforeFilter = new NativeArray<Color32>(pixels, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                    colorDone = new CopyColorBlocksJob { From = color, To = build.BeforeFilter }.Schedule(CopyColorBlocksJob.Blocks(pixels), 1, colorDone);
                }
                if (TextureColorFilter.IsActive(m_FilterColor, m_FilterOpacityPercent))
                    colorDone = ScheduleFilter(color, m_FilterColor, m_FilterOpacityPercent, colorDone);
                if (build.ColorMipJobs) colorDone = TexturePerformance.ScheduleMips(colorMips, outputSize, outputSize, colorDone);
                build.Schedule(colorDone);
                JobHandle.ScheduleBatchedJobs();

                if (!CacheSourceColor) build.Source = source;
                m_Async = build;
                timer.Mark("schedule");
                return true;
            }
            catch (Exception ex)
            {
                build.Release();
                s_AsyncFailed = true;
                Mod.log.Error(ex, SurfaceName + ": texture jobs could not be scheduled; building synchronously for this session.");
                return false;
            }
        }

        // Depth-only change: only the normal map is rebuilt from the current colour or the normal source.
        private bool StartAsyncNormalOnly(TexturePerformance.Timer timer)
        {
            if (!CanBuildAsync || m_Color == null || !ShouldBuildSurfaceNormal) return false;
            TexturePerformance.EnsureProbed();
            if (!TexturePerformance.CanSchedule || !PlanNormal(m_Color.width, out var plan)) return false;
            var build = new AsyncBuild { Version = m_TextureVersion, Timer = timer, NormalOnly = true };
            try
            {
                if (plan.Source == null)
                {
                    // Own copy: the colour can be replaced while the jobs run.
                    var readable = m_Color.isReadable ? null : SidewalkRoadAtlasSystem.Readback(m_Color, false);
                    try
                    {
                        var colors = readable ?? m_Color;
                        build.ColorCopy = PixelBuffer.CanView(colors)
                            ? new NativeArray<Color32>(colors.GetPixelData<Color32>(0), Allocator.Persistent)
                            : new NativeArray<Color32>(colors.GetPixels32(), Allocator.Persistent);
                    }
                    finally { if (readable != null) UnityEngine.Object.Destroy(readable); }
                }
                timer.Mark("colour copy");
                build.Schedule(ScheduleNormal(build, plan, build.ColorCopy, m_Color.width, default, false));
                JobHandle.ScheduleBatchedJobs();
                m_Async = build;
                timer.Mark("schedule");
                return true;
            }
            catch (Exception ex)
            {
                build.Release();
                s_AsyncFailed = true;
                Mod.log.Error(ex, SurfaceName + ": texture jobs could not be scheduled; building synchronously for this session.");
                return false;
            }
        }

        // Normal map jobs; returns the handle after which the colour may be changed again.
        private JobHandle ScheduleNormal(AsyncBuild build, NormalPlan plan, NativeArray<Color32> reliefColors, int colorSize,
            JobHandle colorReady, bool stamped)
        {
            int size = plan.Source != null ? Math.Min(plan.Resolution, MaximumTileResolution) : colorSize;
            int pixels = size * size;
            build.Normal = NewTile(size, true, plan.Name, plan.KeepReadable);
            build.NormalReadable = plan.KeepReadable;
            var views = TexturePerformance.MipViews(build.Normal, out build.NormalMipJobs);
            var normal = views[0];
            bool sameSize = size == colorSize;
            JobHandle handle;
            if (plan.Source != null)
            {
                var source = plan.Source;
                if (source.width != source.height) throw new InvalidDataException(SurfaceName + " normal source must be square.");
                var input = PixelBuffer.CanView(source) ? source.GetPixelData<Color32>(0)
                    : build.NormalSourceCopy = new NativeArray<Color32>(source.GetPixels32(), Allocator.Persistent);
                handle = CreateTransformJob(input, normal, source.width, size, true, plan.Strength).Schedule(size, 8);
                build.Schedule(handle);
                // Keeps the relief of the crack overlay on a transformed normal map.
                if (build.Mask.IsCreated && !stamped && CrackDepth > 0 && sameSize)
                {
                    handle = new CrackReliefRowsJob { Pixels = normal, Mask = build.Mask, Width = size, Height = size, Strength = 0.008f * CrackDepth / 100f }
                        .Schedule(size, 8, JobHandle.CombineDependencies(handle, colorReady));
                    build.Schedule(handle);
                }
            }
            else
            {
                bool useMask = build.Mask.IsCreated && !stamped;
                build.Dummy = new NativeArray<byte>(1, Allocator.Persistent);
                handle = new NormalFromColorRowsJob
                {
                    Colors = reliefColors,
                    CrackMask = useMask ? build.Mask : build.Dummy,
                    Normals = normal,
                    Width = size,
                    Height = size,
                    Relief = 0.025f * plan.Depth / 100f * plan.UvSize / 100f,
                    CrackRelief = 0.008f * CrackDepth / 100f,
                    UseCrackMask = useMask
                }.Schedule(size, 8, colorReady);
                build.Schedule(handle);
            }
            if (stamped && CrackDepth != 0 && sameSize)
            {
                handle = new AuthoredCrackNormalBlocksJob { Pixels = normal, Mask = build.Mask, Stamped = build.StampedNormals, Depth = CrackDepth }
                    .Schedule(AuthoredCrackNormalBlocksJob.Blocks(pixels), 1, JobHandle.CombineDependencies(handle, colorReady));
                build.Schedule(handle);
            }
            switch (AsyncNormalEncoding)
            {
                case NormalEncoding.Stabilize:
                    handle = new StabilizeNormalBlocksJob { Pixels = normal }.Schedule(StabilizeNormalBlocksJob.Blocks(pixels), 1, handle);
                    break;
                case NormalEncoding.GameChannels:
                    handle = new GameChannelNormalBlocksJob { Pixels = normal }.Schedule(GameChannelNormalBlocksJob.Blocks(pixels), 1, handle);
                    break;
            }
            build.Schedule(handle);
            if (build.NormalMipJobs) build.Schedule(TexturePerformance.ScheduleMips(views, size, size, handle));
            return JobHandle.CombineDependencies(handle, colorReady);
        }

        // Polls the running build; uploads the colour in one frame and the normal map in the next.
        private bool FinishAsyncBuild()
        {
            var build = m_Async;
            build.Frames++;
            if (!build.Handle.IsCompleted || !ClaimTextureFrame()) return false;
            build.Handle.Complete();
            var timer = build.Timer;
            if (build.NormalOnly)
            {
                timer.Mark("jobs + other work");
                build.Normal.Apply(!build.NormalMipJobs, !build.NormalReadable);
                timer.Mark("normal upload");
                m_Async = null;
                var normalOnly = build.Normal;
                build.Normal = null;
                build.Release();
                RestoreMaterials();
                TexturePool.Release(m_Normal, true);
                m_Normal = normalOnly;
                NormalRevision++;
                m_NormalOnly = false;
                timer.Log("depth only, async " + build.Frames + " frames");
                return true;
            }
            if (build.Stage == 0)
            {
                // Time between scheduling and this poll; other systems run in between.
                timer.Mark("jobs + other work");
                if (build.BeforeFilter.IsCreated) build.BeforeFilterPixels = build.BeforeFilter.ToArray();
                build.Color.Apply(!build.ColorMipJobs, !KeepTileReadable);
                timer.Mark("colour upload");
                build.Stage = 1;
                if (build.Normal != null) return false;
            }
            if (build.Normal != null)
            {
                timer.Mark("next frame");
                build.Normal.Apply(!build.NormalMipJobs, !build.NormalReadable);
                timer.Mark("normal upload");
            }
            m_Async = null;
            var color = build.Color;
            var normal = build.Normal;
            var beforeFilter = build.BeforeFilterPixels;
            build.Color = build.Normal = null;
            build.Release();

            RestoreMaterials();
            DestroyTextures();
            m_Color = color;
            m_Normal = normal;
            m_ColorBeforeFilter = beforeFilter;
            ColorRevision++;
            NormalRevision++;
            timer.Log(color.width + "px, async " + build.Frames + " frames");
            return true;
        }

        // A newer setting replaces the running build; it is released as soon as its jobs are done.
        private void RetireAsyncBuild()
        {
            if (m_Async == null) return;
            m_RetiredAsync.Add(m_Async);
            m_Async = null;
        }

        private void ReleaseRetiredAsyncBuilds(bool wait)
        {
            for (int i = m_RetiredAsync.Count - 1; i >= 0; i--)
            {
                var build = m_RetiredAsync[i];
                if (!wait && !build.Handle.IsCompleted) continue;
                build.Release();
                m_RetiredAsync.RemoveAt(i);
            }
        }

        private void WaitForAsyncSourceReaders()
        {
            m_Async?.Handle.Complete();
            ReleaseRetiredAsyncBuilds(true);
        }

        private void CancelAsyncBuilds()
        {
            RetireAsyncBuild();
            ReleaseRetiredAsyncBuilds(true);
        }

        protected override void OnDestroy()
        {
            CancelAsyncBuilds();
            DropOriginalReadback();
            DropSourceDecode();
            base.OnDestroy();
        }

        // Tiles that stay readable come from the pool and go back to it when replaced.
        private static Texture2D NewTile(int size, bool linear, string name, bool pooled)
        {
            var texture = pooled ? TexturePool.Get(size, size, linear) : TexturePerformance.NewTexture(size, size, linear);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Repeat;
            SurfaceTextureSampling.Apply(texture);
            return texture;
        }

        private static JobHandle ScheduleFilter(NativeArray<Color32> pixels, int color, int opacityPercent, JobHandle dependency) =>
            new ColorFilterBlocksJob
            {
                Pixels = pixels,
                R = (color >> 16) & 255,
                G = (color >> 8) & 255,
                B = color & 255,
                OpacityPercent = opacityPercent
            }.Schedule(ColorFilterBlocksJob.Blocks(pixels.Length), 1, dependency);

        // Same crack layout and random sequence as AddCrackOverlay; only the painting moves into a job.
        private JobHandle ScheduleCrackMask(AsyncBuild build, int size, out bool stamped)
        {
            stamped = false;
            var random = new System.Random(73129 + m_CrackRandomness * 97);
            var customMask = m_CustomCracks ? LoadCrackMask() : null;
            bool custom = customMask != null;
            float density = custom ? (m_Tiling <= 1f ? m_Tiling * 0.25f : 0.25f + (m_Tiling - 1f) * 0.05f) : m_Tiling;
            int limit = GetType() == typeof(RoadAsphaltSystem) ? Setting.MaxRoadCrackCount * 2 : 800;
            int count = Math.Min(limit, Mathf.RoundToInt(m_CrackCount * density));
            if (custom && m_CrackCount > 0) count = Math.Max(1, count);
            if (count == 0) return default;
            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / columns);
            float cellWidth = (float)size / columns;
            float cellHeight = (float)size / rows;
            float jitter = m_CrackRandomness / 100f;
            float scale = m_CrackSize / 100f;
            float radius = Math.Max(0.25f, scale * m_CrackWidth / 100f);
            if (custom && m_CustomCrackNormals != null) stamped = true;
            else if (custom) customMask = GetCrackWidthMask();
            int crackShiftX = Mathf.RoundToInt(size * m_CrackOffsetX / 100f);
            int crackShiftY = Mathf.RoundToInt(size * m_CrackOffsetY / 100f);
            float customAngleOffset = custom ? (float)(random.NextDouble() * Math.PI * 2.0) : 0f;
            var geometry = new List<float4>(custom ? count : count * 13);
            for (int i = 0; i < count; i++)
            {
                float x = ((i % columns) + 0.5f + ((float)random.NextDouble() - 0.5f) * jitter) * cellWidth + crackShiftX;
                float y = ((i / columns) + 0.5f + ((float)random.NextDouble() - 0.5f) * jitter) * cellHeight + crackShiftY;
                float angle = (float)(random.NextDouble() * Math.PI * 2.0) + m_CrackRotation * Mathf.Deg2Rad;
                if (custom)
                {
                    angle = customAngleOffset + m_CrackRotation * Mathf.Deg2Rad + (i * 137.50776f + (float)random.NextDouble() * 45f * jitter) * Mathf.Deg2Rad;
                    float variation = 1f + ((float)random.NextDouble() - 0.5f) * 0.4f * jitter;
                    bool mirror = random.Next(2) == 0;
                    geometry.Add(new float4(x, y, angle, (mirror ? -1f : 1f) * scale * variation));
                    continue;
                }
                int segments = 8 + random.Next(6);
                for (int segment = 0; segment < segments; segment++)
                {
                    angle += ((float)random.NextDouble() - 0.5f) * (0.3f + 2f * jitter);
                    float length = (5f + (float)random.NextDouble() * 7f) * scale;
                    float nextX = x + Mathf.Cos(angle) * length;
                    float nextY = y + Mathf.Sin(angle) * length;
                    geometry.Add(new float4(x, y, nextX, nextY));
                    x = nextX;
                    y = nextY;
                }
            }
            build.Geometry = new NativeArray<float4>(geometry.ToArray(), Allocator.Persistent);
            if (!custom)
                return new CrackPaintJob { Mask = build.Mask, Segments = build.Geometry, Size = size, Radius = radius }.Schedule();

            build.Pattern = new NativeArray<byte>(customMask, Allocator.Persistent);
            if (stamped)
            {
                build.PatternNormals = new NativeArray<Color32>(m_CustomCrackNormals, Allocator.Persistent);
                build.StampedNormals = new NativeArray<Color32>(size * size, Allocator.Persistent);
            }
            else
            {
                build.PatternNormals = new NativeArray<Color32>(1, Allocator.Persistent);
                build.StampedNormals = new NativeArray<Color32>(1, Allocator.Persistent);
            }
            return new CrackStampJob
            {
                Mask = build.Mask,
                Stamps = build.Geometry,
                Pattern = build.Pattern,
                PatternNormals = build.PatternNormals,
                StampedNormals = build.StampedNormals,
                WriteNormals = stamped,
                Size = size,
                PatternSize = CrackMaskSize,
                Aspect = m_CustomCrackAspect,
                WidthScale = Mathf.Max(0.01f, m_CrackWidth / 100f)
            }.Schedule();
        }
    }
}

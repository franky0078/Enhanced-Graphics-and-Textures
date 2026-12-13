using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Advanced_Graphics
{
    // Depth above 200 % darkens the gaps between the stones (cavity shading), because the normal map alone saturates.
    public partial class RailGravelSystem
    {
        private const int CavityStartDepth = 200;
        private const float CavityDepthRange = 1300f, CavityMaxStrength = 1.6f;

        internal static float CavityStrength(int depth) =>
            Mathf.Clamp((depth - CavityStartDepth) / CavityDepthRange, 0f, CavityMaxStrength);

        private static int CavityRadius(int size) => Mathf.Max(2, size / 170);

        protected override void ApplyIntrinsicColor(Texture2D color)
        {
            float strength = CavityStrength(CurrentDepth);
            if (strength <= 0f || color == null || color.width != color.height) return;
            var buffer = PixelBuffer.Read(color);
            var work = new CavityBuffers(buffer.Length, Allocator.TempJob);
            try
            {
                int size = color.width, radius = CavityRadius(size);
                TexturePerformance.Run(new CavityLuminanceJob { Pixels = buffer.Pixels, Luminance = work.A }, CavityLuminanceJob.Blocks(buffer.Length));
                RunBlur(work.A, work.B, work.Smooth, size, 2);
                RunBlur(work.Smooth, work.B, work.A, size, radius);
                RunBlur(work.A, work.B, work.Blurred, size, radius);
                TexturePerformance.Run(new CavityShadeJob
                {
                    Pixels = buffer.Pixels, Smooth = work.Smooth, Blurred = work.Blurred, Strength = strength
                }, CavityShadeJob.Blocks(buffer.Length));
                if (!buffer.IsView) color.SetPixels32(buffer.Pixels.ToArray());
            }
            finally
            {
                work.Dispose();
                buffer.Dispose();
            }
        }

        protected override JobHandle ScheduleSurfaceShading(NativeArray<Color32> pixels, int size, JobHandle dependency)
        {
            float strength = CavityStrength(CurrentDepth);
            if (strength <= 0f || pixels.Length != size * size) return dependency;
            var work = new CavityBuffers(pixels.Length, Allocator.Persistent);
            int radius = CavityRadius(size);
            var handle = new CavityLuminanceJob { Pixels = pixels, Luminance = work.A }
                .Schedule(CavityLuminanceJob.Blocks(pixels.Length), 1, dependency);
            handle = ScheduleBlur(work.A, work.B, work.Smooth, size, 2, handle);
            handle = ScheduleBlur(work.Smooth, work.B, work.A, size, radius, handle);
            handle = ScheduleBlur(work.A, work.B, work.Blurred, size, radius, handle);
            handle = new CavityShadeJob { Pixels = pixels, Smooth = work.Smooth, Blurred = work.Blurred, Strength = strength }
                .Schedule(CavityShadeJob.Blocks(pixels.Length), 1, handle);
            return work.Dispose(handle);
        }

        private static void RunBlur(NativeArray<float> input, NativeArray<float> temp, NativeArray<float> output, int size, int radius)
        {
            TexturePerformance.Run(new CavityBlurRowsJob { Input = input, Output = temp, Size = size, Radius = radius }, size);
            TexturePerformance.Run(new CavityBlurColumnsJob { Input = temp, Output = output, Size = size, Radius = radius }, size);
        }

        private static JobHandle ScheduleBlur(NativeArray<float> input, NativeArray<float> temp, NativeArray<float> output,
            int size, int radius, JobHandle dependency)
        {
            var rows = new CavityBlurRowsJob { Input = input, Output = temp, Size = size, Radius = radius }.Schedule(size, 8, dependency);
            return new CavityBlurColumnsJob { Input = temp, Output = output, Size = size, Radius = radius }.Schedule(size, 8, rows);
        }

        private struct CavityBuffers
        {
            internal NativeArray<float> A, B, Smooth, Blurred;

            internal CavityBuffers(int length, Allocator allocator)
            {
                A = new NativeArray<float>(length, allocator, NativeArrayOptions.UninitializedMemory);
                B = new NativeArray<float>(length, allocator, NativeArrayOptions.UninitializedMemory);
                Smooth = new NativeArray<float>(length, allocator, NativeArrayOptions.UninitializedMemory);
                Blurred = new NativeArray<float>(length, allocator, NativeArrayOptions.UninitializedMemory);
            }

            internal void Dispose()
            {
                if (A.IsCreated) A.Dispose();
                if (B.IsCreated) B.Dispose();
                if (Smooth.IsCreated) Smooth.Dispose();
                if (Blurred.IsCreated) Blurred.Dispose();
            }

            internal JobHandle Dispose(JobHandle dependency) => JobHandle.CombineDependencies(
                JobHandle.CombineDependencies(A.Dispose(dependency), B.Dispose(dependency)),
                JobHandle.CombineDependencies(Smooth.Dispose(dependency), Blurred.Dispose(dependency)));
        }
    }

    [BurstCompile]
    internal struct CavityLuminanceJob : IJobParallelFor
    {
        internal const int BlockSize = 16384;
        [ReadOnly] public NativeArray<Color32> Pixels;
        [NativeDisableParallelForRestriction] public NativeArray<float> Luminance;

        public void Execute(int block)
        {
            int start = block * BlockSize, end = math.min(Pixels.Length, start + BlockSize);
            for (int i = start; i < end; i++)
            {
                var p = Pixels[i];
                Luminance[i] = p.r * 0.2126f + p.g * 0.7152f + p.b * 0.0722f;
            }
        }

        internal static int Blocks(int length) => (length + BlockSize - 1) / BlockSize;
    }

    // Box blur along one row, wrapping at the tile edge (the textures are seamless).
    [BurstCompile]
    internal struct CavityBlurRowsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Input;
        [NativeDisableParallelForRestriction] public NativeArray<float> Output;
        public int Size, Radius;

        public void Execute(int y)
        {
            int size = Size, radius = math.min(Radius, size / 2 - 1), row = y * size;
            float scale = 1f / (2 * radius + 1), sum = 0f;
            for (int dx = -radius; dx <= radius; dx++) sum += Input[row + ((dx % size) + size) % size];
            for (int x = 0; x < size; x++)
            {
                Output[row + x] = sum * scale;
                sum += Input[row + (x + radius + 1) % size] - Input[row + ((x - radius) % size + size) % size];
            }
        }
    }

    [BurstCompile]
    internal struct CavityBlurColumnsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Input;
        [NativeDisableParallelForRestriction] public NativeArray<float> Output;
        public int Size, Radius;

        public void Execute(int x)
        {
            int size = Size, radius = math.min(Radius, size / 2 - 1);
            float scale = 1f / (2 * radius + 1), sum = 0f;
            for (int dy = -radius; dy <= radius; dy++) sum += Input[((dy % size) + size) % size * size + x];
            for (int y = 0; y < size; y++)
            {
                Output[y * size + x] = sum * scale;
                sum += Input[(y + radius + 1) % size * size + x] - Input[((y - radius) % size + size) % size * size + x];
            }
        }
    }

    // Darker than the surroundings = gap between stones: darkened strongly; tops are lifted slightly.
    [BurstCompile]
    internal struct CavityShadeJob : IJobParallelFor
    {
        internal const int BlockSize = 16384;
        [NativeDisableParallelForRestriction] public NativeArray<Color32> Pixels;
        [ReadOnly] public NativeArray<float> Smooth, Blurred;
        public float Strength;

        public void Execute(int block)
        {
            int start = block * BlockSize, end = math.min(Pixels.Length, start + BlockSize);
            for (int i = start; i < end; i++)
            {
                float around = Blurred[i];
                float d = (Smooth[i] - around) / math.max(around, 16f);
                float factor = math.clamp(d < 0f ? 1f + Strength * 1.6f * d : 1f + Strength * 0.3f * d, 0.12f, 1.5f);
                var p = Pixels[i];
                p.r = (byte)math.min(255f, p.r * factor);
                p.g = (byte)math.min(255f, p.g * factor);
                p.b = (byte)math.min(255f, p.b * factor);
                Pixels[i] = p;
            }
        }

        internal static int Blocks(int length) => (length + BlockSize - 1) / BlockSize;
    }
}

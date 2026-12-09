using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Advanced_Graphics
{
    // RoadSurfaceSystemBase.PaintCrack for all generated crack segments (x0, y0, x1, y1) of one build.
    [BurstCompile]
    internal struct CrackPaintJob : IJob
    {
        public NativeArray<byte> Mask;
        [ReadOnly] public NativeArray<float4> Segments;
        public int Size;
        public float Radius;

        public void Execute()
        {
            int size = Size;
            float radius = Radius, radius2 = Radius * Radius;
            int reach = (int)math.ceil(radius);
            for (int s = 0; s < Segments.Length; s++)
            {
                float4 segment = Segments[s];
                int steps = math.max(1, (int)math.ceil(math.max(math.abs(segment.z - segment.x), math.abs(segment.w - segment.y))));
                for (int step = 0; step <= steps; step++)
                {
                    float t = (float)step / steps;
                    int cx = (int)math.round(math.lerp(segment.x, segment.z, t));
                    int cy = (int)math.round(math.lerp(segment.y, segment.w, t));
                    for (int dy = -reach; dy <= reach; dy++)
                        for (int dx = -reach; dx <= reach; dx++)
                        {
                            int distance = dx * dx + dy * dy;
                            if (distance > radius2) continue;
                            int px = ((cx + dx) % size + size) % size;
                            int py = ((cy + dy) % size + size) % size;
                            byte opacity = (byte)(distance == 0 ? 225 : 100);
                            int index = py * size + px;
                            if (Mask[index] < opacity) Mask[index] = opacity;
                        }
                }
            }
        }
    }

    // RoadSurfaceSystemBase.StampCrack for all custom crack stamps (x, y, angle, scale; negative scale = mirrored).
    [BurstCompile]
    internal struct CrackStampJob : IJob
    {
        public NativeArray<byte> Mask;
        [ReadOnly] public NativeArray<float4> Stamps;
        [ReadOnly] public NativeArray<byte> Pattern;
        [ReadOnly] public NativeArray<Color32> PatternNormals;
        public NativeArray<Color32> StampedNormals;
        public bool WriteNormals;
        public int Size, PatternSize;
        public float Aspect, WidthScale;

        public void Execute()
        {
            int size = Size, patternSize = PatternSize;
            for (int s = 0; s < Stamps.Length; s++)
            {
                float4 stamp = Stamps[s];
                bool mirror = stamp.w < 0f;
                float scale = math.abs(stamp.w);
                float height = math.clamp(96f * scale * size / 1024f, 4f, size * 2f);
                float width = height * Aspect;
                if (WriteNormals) width *= WidthScale;
                float fit = math.min(1f, size * 2f / math.max(width, height));
                height *= fit;
                width *= fit;
                float cosine = math.cos(stamp.z), sine = math.sin(stamp.z);
                int extentX = (int)math.ceil((math.abs(cosine) * width + math.abs(sine) * height) * 0.5f);
                int extentY = (int)math.ceil((math.abs(sine) * width + math.abs(cosine) * height) * 0.5f);
                int centerX = (int)math.round(stamp.x), centerY = (int)math.round(stamp.y);
                for (int dy = -extentY; dy <= extentY; dy++)
                    for (int dx = -extentX; dx <= extentX; dx++)
                    {
                        float u = (cosine * dx + sine * dy) / width + 0.5f;
                        float v = (-sine * dx + cosine * dy) / height + 0.5f;
                        if (u < 0f || u >= 1f || v < 0f || v >= 1f) continue;
                        if (mirror) u = 1f - u;
                        int sx = math.min(patternSize - 1, (int)(u * patternSize));
                        int sy = math.min(patternSize - 1, (int)(v * patternSize));
                        byte value = Pattern[sy * patternSize + sx];
                        if (value == 0) continue;
                        int px = ((centerX + dx) % size + size) % size;
                        int py = ((centerY + dy) % size + size) % size;
                        int index = py * size + px;
                        if (value <= Mask[index]) continue;
                        Mask[index] = value;
                        if (!WriteNormals) continue;
                        var p = PatternNormals[sy * patternSize + sx];
                        float nx = (p.r / 127.5f - 1f) * (mirror ? -1f : 1f);
                        float ny = p.g / 127.5f - 1f;
                        float x = nx * cosine - ny * sine, y = nx * sine + ny * cosine, z = math.max(0.001f, p.b / 127.5f - 1f);
                        TextureMath.Normalize(ref x, ref y, ref z);
                        StampedNormals[index] = NormalMath.Encode(x, y, z);
                    }
            }
        }
    }

    // RoadSurfaceSystemBase.ApplyAuthoredCrackNormals: adds the stamped crack normals to the surface relief.
    [BurstCompile]
    internal struct AuthoredCrackNormalBlocksJob : IJobParallelFor
    {
        internal const int BlockSize = 16384;
        [NativeDisableParallelForRestriction] public NativeArray<Color32> Pixels;
        [ReadOnly] public NativeArray<byte> Mask;
        [ReadOnly] public NativeArray<Color32> Stamped;
        public int Depth;

        public void Execute(int block)
        {
            int start = block * BlockSize;
            int end = math.min(Pixels.Length, start + BlockSize);
            for (int i = start; i < end; i++)
            {
                if (Mask[i] == 0) continue;
                var crack = Stamped[i];
                if (crack.a == 0) continue;
                var p = Pixels[i];
                float baseZ = math.max(0.001f, p.b / 127.5f - 1f);
                float crackZ = math.max(0.001f, crack.b / 127.5f - 1f);
                float gain = Depth / 100f * Mask[i] / 255f;
                float x = (p.r / 127.5f - 1f) / baseZ + (crack.r / 127.5f - 1f) / crackZ * gain;
                float y = (p.g / 127.5f - 1f) / baseZ + (crack.g / 127.5f - 1f) / crackZ * gain;
                float z = 1f;
                TextureMath.Normalize(ref x, ref y, ref z);
                Pixels[i] = NormalMath.Encode(x, y, z);
            }
        }

        internal static int Blocks(int length) => (length + BlockSize - 1) / BlockSize;
    }

    // RoadNormalEncoding.Stabilize over a whole normal map.
    [BurstCompile]
    internal struct StabilizeNormalBlocksJob : IJobParallelFor
    {
        internal const int BlockSize = 16384;
        [NativeDisableParallelForRestriction] public NativeArray<Color32> Pixels;

        public void Execute(int block)
        {
            int start = block * BlockSize;
            int end = math.min(Pixels.Length, start + BlockSize);
            for (int i = start; i < end; i++) Pixels[i] = TextureMath.StabilizeNormal(Pixels[i]);
        }

        internal static int Blocks(int length) => (length + BlockSize - 1) / BlockSize;
    }

    [BurstCompile]
    internal struct CopyColorBlocksJob : IJobParallelFor
    {
        internal const int BlockSize = 65536;
        [ReadOnly] public NativeArray<Color32> From;
        [NativeDisableParallelForRestriction] public NativeArray<Color32> To;

        public void Execute(int block)
        {
            int start = block * BlockSize;
            int end = math.min(From.Length, start + BlockSize);
            for (int i = start; i < end; i++) To[i] = From[i];
        }

        internal static int Blocks(int length) => (length + BlockSize - 1) / BlockSize;
    }

    // Game normal maps store X in alpha and Y in green; rebuilds an RGB normal (DecodeGameNormal).
    [BurstCompile]
    internal struct DecodeGameNormalBlocksJob : IJobParallelFor
    {
        internal const int BlockSize = 16384;
        [NativeDisableParallelForRestriction] public NativeArray<Color32> Pixels;

        public void Execute(int block)
        {
            int start = block * BlockSize;
            int end = math.min(Pixels.Length, start + BlockSize);
            for (int i = start; i < end; i++)
            {
                var p = Pixels[i];
                float x = p.a / 255f * 2f - 1f, y = p.g / 255f * 2f - 1f;
                float z = math.sqrt(math.max(0.001f, 1f - x * x - y * y));
                Pixels[i] = new Color32(p.a, p.g, (byte)(int)math.round(z * 127.5f + 127.5f), 255);
            }
        }

        internal static int Blocks(int length) => (length + BlockSize - 1) / BlockSize;
    }

    // EncodeNormalPixels of grass, footpath, gravel and rail: X to alpha, Y to green and blue, red 255.
    [BurstCompile]
    internal struct GameChannelNormalBlocksJob : IJobParallelFor
    {
        internal const int BlockSize = 16384;
        [NativeDisableParallelForRestriction] public NativeArray<Color32> Pixels;

        public void Execute(int block)
        {
            int start = block * BlockSize;
            int end = math.min(Pixels.Length, start + BlockSize);
            for (int i = start; i < end; i++)
            {
                var p = Pixels[i];
                p.a = p.r;
                p.r = 255;
                p.b = p.g;
                Pixels[i] = p;
            }
        }

        internal static int Blocks(int length) => (length + BlockSize - 1) / BlockSize;
    }

    // RoadSurfaceSystemBase.NormalizeCustomNormal: removes the average tilt; Tilt[0..1] returns the mean slope.
    [BurstCompile]
    internal struct NormalizeCustomNormalJob : IJob
    {
        public NativeArray<Color32> Pixels;
        public NativeArray<float> Tilt;

        public void Execute()
        {
            double sumX = 0, sumY = 0;
            for (int i = 0; i < Pixels.Length; i++)
            {
                var p = Pixels[i];
                float z = math.max(0.001f, p.b / 127.5f - 1f);
                sumX += math.clamp((p.r / 127.5f - 1f) / z, -20f, 20f);
                sumY += math.clamp((p.g / 127.5f - 1f) / z, -20f, 20f);
            }
            float meanX = Pixels.Length > 0 ? (float)(sumX / Pixels.Length) : 0f;
            float meanY = Pixels.Length > 0 ? (float)(sumY / Pixels.Length) : 0f;
            for (int i = 0; i < Pixels.Length; i++)
            {
                var p = Pixels[i];
                float z = math.max(0.001f, p.b / 127.5f - 1f);
                float x = (p.r / 127.5f - 1f) / z - meanX, y = (p.g / 127.5f - 1f) / z - meanY, w = 1f;
                TextureMath.Normalize(ref x, ref y, ref w);
                Pixels[i] = NormalMath.Encode(x, y, w);
            }
            Tilt[0] = meanX;
            Tilt[1] = meanY;
        }
    }

    internal static class NormalMath
    {
        // Same as RoadSurfaceSystemBase.EncodeCrackNormal.
        internal static Color32 Encode(float x, float y, float z) => new Color32(
            (byte)math.clamp((x + 1f) * 127.5f, 0f, 255f),
            (byte)math.clamp((y + 1f) * 127.5f, 0f, 255f),
            (byte)math.clamp((z + 1f) * 127.5f, 0f, 255f), 255);
    }
}

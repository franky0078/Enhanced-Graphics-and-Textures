using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Advanced_Graphics
{
    // CurbTexture.Paint: curb tile into the curb strip of a road atlas, one atlas row per index.
    [BurstCompile]
    internal struct CurbPaintRowsJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<Color32> Atlas;
        [ReadOnly] public NativeArray<Color32> Source, Tile, NormalTile;
        public bool Original, Normal, HasNormalTile;
        public int Width, Height, Left, Span, TileWidth, TileHeight, Repeats, Joints, NormalWidth, NormalHeight, Tint, Opacity;
        public float Cos, Sin, Scale, Strength, JointWeight, HalfWidth, OffsetU, OffsetV;

        public void Execute(int y)
        {
            int w = Width, h = Height, tw = TileWidth, th = TileHeight;
            float shade = 1f, jointSlope = 0f;
            if (Joints > 0)
            {
                float phase = (y + 0.5f) * Joints / h;
                float distance = (phase - math.round(phase)) * h / Joints;
                float t = math.clamp(math.abs(distance) / HalfWidth, 0f, 1f);
                float s = t * t * (3f - 2f * t), dark = 1f - 0.40f * JointWeight;
                shade = dark + (1f - dark) * s;
                jointSlope = -(distance >= 0f ? 1f : -1f) * 3.6f * JointWeight * t * (1f - t);
            }
            float v = ((y + 0.5f) * Repeats / h - 0.5f) * th * Scale;
            for (int x = 0; x < Span; x++)
            {
                float u = ((x + 0.5f) / Span - 0.5f) * tw * Scale;
                float tileX = Cos * u + Sin * v + (0.5f + OffsetU) * tw;
                float tileY = -Sin * u + Cos * v + (0.5f + OffsetV) * th;
                int tx = Wrap((int)math.floor(tileX), tw);
                int ty = Wrap((int)math.floor(tileY), th);
                int i = y * w + Left + x;
                var dest = Atlas[i];
                var sample = Original ? Source[ty * w + Left + tx] : Tile[ty * tw + tx];
                if (!Normal)
                {
                    sample = TextureColorFilter.Apply(sample, Tint, Opacity);
                    if (shade < 1f)
                    {
                        sample.r = (byte)(int)math.round(sample.r * shade);
                        sample.g = (byte)(int)math.round(sample.g * shade);
                        sample.b = (byte)(int)math.round(sample.b * shade);
                    }
                    sample.a = dest.a;
                    Atlas[i] = sample;
                    continue;
                }
                float nx, ny, nz;
                if (Original)
                {
                    nx = sample.a / 127.5f - 1f;
                    ny = sample.g / 127.5f - 1f;
                    nz = math.sqrt(math.max(0.0001f, 1f - nx * nx - ny * ny));
                }
                else if (HasNormalTile)
                {
                    int normalX = Wrap((int)math.floor(tileX / tw * NormalWidth), NormalWidth);
                    int normalY = Wrap((int)math.floor(tileY / th * NormalHeight), NormalHeight);
                    var n = NormalTile[normalY * NormalWidth + normalX];
                    nx = n.r / 127.5f - 1f;
                    ny = n.g / 127.5f - 1f;
                    nz = math.max(0.001f, n.b / 127.5f - 1f);
                }
                else
                {
                    nx = Luminance(Tile[ty * tw + Wrap(tx - 1, tw)]) - Luminance(Tile[ty * tw + Wrap(tx + 1, tw)]);
                    ny = Luminance(Tile[Wrap(ty - 1, th) * tw + tx]) - Luminance(Tile[Wrap(ty + 1, th) * tw + tx]);
                    nz = 1f;
                }
                float dx = Cos * nx - Sin * ny;
                float dy = Sin * nx + Cos * ny + jointSlope * nz;
                float k = Strength / math.sqrt((dx * dx + dy * dy) * Strength * Strength + nz * nz);
                dest.a = Encode(dx * k);
                dest.g = Encode(dy * k);
                Atlas[i] = dest;
            }
        }

        private static int Wrap(int i, int length)
        {
            int r = i % length;
            return r < 0 ? r + length : r;
        }

        private static float Luminance(Color32 p) => (p.r * 0.299f + p.g * 0.587f + p.b * 0.114f) / 255f;

        private static byte Encode(float component) => (byte)math.clamp((int)math.round((component + 1f) * 127.5f), 0, 255);
    }

    // Colour filter on the columns 0..Right of each row (RoadEU asphalt columns).
    [BurstCompile]
    internal struct TintColumnsRowsJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<Color32> Pixels;
        public int Width, Right, Color, Opacity;

        public void Execute(int y)
        {
            int row = y * Width;
            for (int x = 0; x < Right; x++) Pixels[row + x] = TextureColorFilter.Apply(Pixels[row + x], Color, Opacity);
        }
    }
}

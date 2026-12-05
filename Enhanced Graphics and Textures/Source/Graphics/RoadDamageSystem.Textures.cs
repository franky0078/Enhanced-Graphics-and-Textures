using System;
using UnityEngine;

namespace Advanced_Graphics
{
    public partial class RoadDamageSystem
    {
        internal const int Variants = 12;
        private const int CrackVariants = 4, PotholeVariants = 4;

        internal const int Crack = 0, Pothole = 1, Patch = 2, Kinds = 3;

        private static int KindOf(int variant) => variant < CrackVariants ? Crack : variant < CrackVariants + PotholeVariants ? Pothole : Patch;
        private static bool IsCrack(int variant) => KindOf(variant) == Crack;
        private static bool IsPothole(int variant) => KindOf(variant) == Pothole;

        private sealed class Painted
        {
            internal int Size, Shape, ColorUsed, GlossUsed;
            internal byte[] Shade, Alpha;
            internal Color32[] Normal, ColorPixels, MaskPixels;
        }

        private sealed class Canvas
        {
            internal readonly int Size;
            internal readonly byte[] Shade, Alpha, Relief;

            internal Canvas(int size)
            {
                Size = size;
                Shade = new byte[size * size];
                Alpha = new byte[size * size];
                Relief = new byte[size * size];
            }

            internal void Put(int x, int y, float factor, float alpha, float relief)
            {
                if (x < 0 || y < 0 || x >= Size || y >= Size) return;
                int i = y * Size + x;
                byte a = (byte)Mathf.Clamp(alpha, 0f, 255f);
                if (a > Alpha[i])
                {
                    Alpha[i] = a;
                    Shade[i] = (byte)Mathf.Clamp(factor * 127.5f, 0f, 255f);
                }
                byte r = (byte)Mathf.Clamp(relief, 0f, 255f);
                if (r > Relief[i]) Relief[i] = r;
            }
        }

        private static Painted[] PaintAll(int crackDepth, int potholeDepth, int patchDepth, float crackWidth, int[] colors, int[] glosses)
        {
            var result = new Painted[Variants];
            for (int v = 0; v < Variants; v++)
            {
                var canvas = new Canvas(IsCrack(v) ? 512 : 256);
                var random = new System.Random(7919 * (v + 1));
                if (IsCrack(v))
                {
                    if (v == CrackVariants - 1) PaintAlligator(canvas, random, crackWidth);
                    else PaintCrackLine(canvas, random, v == 1, crackWidth);
                }
                else if (IsPothole(v)) PaintPothole(canvas, random);
                else PaintPatch(canvas, random);
                result[v] = IsCrack(v) ? Finish(canvas, crackDepth, 2) :
                    IsPothole(v) ? Finish(canvas, potholeDepth, 1) : Finish(canvas, patchDepth, 1);
                int kind = KindOf(v);
                var painted = result[v];
                painted.Shape = IsCrack(v) ? Mathf.RoundToInt(crackWidth * 100f) : 0;
                painted.ColorUsed = colors[kind];
                painted.GlossUsed = glosses[kind];
                painted.ColorPixels = Colorize(painted, Natural[kind], colors[kind]);
                painted.MaskPixels = Masked(painted, glosses[kind]);
            }
            return result;
        }

        // Depth = steepest slope (100 % = 42°, 400 % = 85°).
        private static Painted Finish(Canvas canvas, int depthPercent, int blur)
        {
            int s = canvas.Size;
            var painted = new Painted { Size = s, Shade = canvas.Shade, Alpha = canvas.Alpha, Normal = new Color32[s * s] };
            var depth = Blur(canvas.Relief, s, blur);
            var gx = new float[s * s];
            var gy = new float[s * s];
            float peak = 1e-6f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int i = y * s + x;
                // Height = minus depth, so cracks and holes read as hollows.
                gx[i] = depth[y * s + Math.Min(s - 1, x + 1)] - depth[y * s + Math.Max(0, x - 1)];
                gy[i] = depth[Math.Min(s - 1, y + 1) * s + x] - depth[Math.Max(0, y - 1) * s + x];
                peak = Mathf.Max(peak, Mathf.Sqrt(gx[i] * gx[i] + gy[i] * gy[i]));
            }
            float maxTilt = Mathf.Deg2Rad * 85f * Mathf.Sqrt(Mathf.Clamp01(depthPercent / 400f));
            float shape = 0.5f - 0.3f * Mathf.Clamp01((depthPercent - 400) / 200f);
            for (int i = 0; i < gx.Length; i++)
            {
                float length = Mathf.Sqrt(gx[i] * gx[i] + gy[i] * gy[i]);
                float nx = 0f, ny = 0f;
                if (length > 1e-6f)
                {
                    float tilt = Mathf.Sin(maxTilt * Mathf.Pow(length / peak, shape)) / length;
                    nx = gx[i] * tilt;
                    ny = gy[i] * tilt;
                }
                byte px = (byte)Mathf.RoundToInt((nx + 1f) * 127.5f);
                byte py = (byte)Mathf.RoundToInt((ny + 1f) * 127.5f);
                painted.Normal[i] = new Color32(255, py, py, px);
            }
            return painted;
        }

        private static float[] Blur(byte[] relief, int s, int radius)
        {
            var a = new float[s * s];
            for (int i = 0; i < a.Length; i++) a[i] = relief[i] / 255f;
            if (radius <= 0) return a;
            var b = new float[s * s];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++) sum += a[y * s + Mathf.Clamp(x + k, 0, s - 1)];
                    b[y * s + x] = sum / (2 * radius + 1);
                }
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++) sum += b[Mathf.Clamp(y + k, 0, s - 1) * s + x];
                    a[y * s + x] = sum / (2 * radius + 1);
                }
            }
            return a;
        }

        private static void PaintCrackLine(Canvas canvas, System.Random random, bool forked, float width)
        {
            int s = canvas.Size;
            float x = s * 0.06f, y = s * (0.4f + (float)random.NextDouble() * 0.2f), heading = 0f;
            float radius = s / 120f * (0.85f + (float)random.NextDouble() * 0.4f) * width;
            int segments = 14 + random.Next(6);
            float step = s * 0.88f / segments;
            for (int i = 0; i < segments; i++)
            {
                heading = Mathf.Clamp(heading + ((float)random.NextDouble() - 0.5f) * 0.35f, -0.5f, 0.5f);
                float pull = (s * 0.5f - y) / s * 1.2f;
                float direction = heading + pull + ((float)random.NextDouble() - 0.5f) * 0.9f;
                float nextX = x + Mathf.Cos(direction) * step, nextY = y + Mathf.Sin(direction) * step;
                float taper = 0.45f + 0.55f * Mathf.Sin(Mathf.PI * (i + 0.5f) / segments);
                Line(canvas, x, y, nextX, nextY, radius * taper);
                if (random.NextDouble() < (forked ? 0.45 : 0.22))
                    Branch(canvas, random, nextX, nextY, direction, step * (forked ? 3f : 1.6f), radius * taper * 0.65f);
                x = nextX;
                y = nextY;
            }
        }

        private static void Branch(Canvas canvas, System.Random random, float x, float y, float direction, float length, float radius)
        {
            float angle = direction + (random.Next(2) == 0 ? 1f : -1f) * (0.5f + (float)random.NextDouble() * 0.7f);
            int parts = 3 + random.Next(3);
            for (int i = 0; i < parts; i++)
            {
                angle += ((float)random.NextDouble() - 0.5f) * 0.6f;
                float nextX = x + Mathf.Cos(angle) * length / parts, nextY = y + Mathf.Sin(angle) * length / parts;
                Line(canvas, x, y, nextX, nextY, radius * (1f - 0.6f * i / parts));
                x = nextX;
                y = nextY;
            }
        }

        private static void PaintAlligator(Canvas canvas, System.Random random, float width)
        {
            int s = canvas.Size, cells = 6;
            var points = new Vector2[(cells + 1) * (cells + 1)];
            for (int j = 0; j <= cells; j++)
            for (int i = 0; i <= cells; i++)
                points[j * (cells + 1) + i] = new Vector2(
                    s * (0.12f + 0.76f * (i + ((float)random.NextDouble() - 0.5f) * 0.6f) / cells),
                    s * (0.22f + 0.56f * (j + ((float)random.NextDouble() - 0.5f) * 0.6f) / cells));
            float radius = s / 190f * width;
            bool Inside(Vector2 p) => Mathf.Pow((p.x / s - 0.5f) / 0.42f, 2f) + Mathf.Pow((p.y / s - 0.5f) / 0.3f, 2f) < 1f;
            for (int j = 0; j <= cells; j++)
            for (int i = 0; i <= cells; i++)
            {
                var p = points[j * (cells + 1) + i];
                if (!Inside(p)) continue;
                if (i < cells && Inside(points[j * (cells + 1) + i + 1]) && random.NextDouble() < 0.85)
                    Wobbly(canvas, random, p, points[j * (cells + 1) + i + 1], radius);
                if (j < cells && Inside(points[(j + 1) * (cells + 1) + i]) && random.NextDouble() < 0.85)
                    Wobbly(canvas, random, p, points[(j + 1) * (cells + 1) + i], radius);
            }
        }

        private static void Wobbly(Canvas canvas, System.Random random, Vector2 a, Vector2 b, float radius)
        {
            var middle = (a + b) * 0.5f + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * (b - a).magnitude * 0.25f;
            float width = radius * (0.7f + (float)random.NextDouble() * 0.6f);
            Line(canvas, a.x, a.y, middle.x, middle.y, width);
            Line(canvas, middle.x, middle.y, b.x, b.y, width);
        }

        private static void Line(Canvas canvas, float x0, float y0, float x1, float y1, float radius)
        {
            radius = Mathf.Max(0.75f, radius);
            int steps = Math.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))));
            int reach = Mathf.CeilToInt(radius + 1f);
            for (int step = 0; step <= steps; step++)
            {
                float t = (float)step / steps;
                float cx = Mathf.Lerp(x0, x1, t), cy = Mathf.Lerp(y0, y1, t);
                int ix = Mathf.RoundToInt(cx), iy = Mathf.RoundToInt(cy);
                for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    float distance = Mathf.Sqrt((ix + dx - cx) * (ix + dx - cx) + (iy + dy - cy) * (iy + dy - cy));
                    float cover = Mathf.Clamp01(radius + 0.5f - distance);
                    if (cover <= 0f) continue;
                    float core = Mathf.Clamp01(1.2f - distance / (radius + 0.5f));
                    canvas.Put(ix + dx, iy + dy, 1f - 0.2f * core, 255f * cover, 255f * cover * core);
                }
            }
        }

        private static void PaintPothole(Canvas canvas, System.Random random)
        {
            int s = canvas.Size, seed = random.Next();
            float radius = s * 0.3f, phase = (float)random.NextDouble() * 6.283f, phase2 = (float)random.NextDouble() * 6.283f;
            float stretch = 0.7f + (float)random.NextDouble() * 0.3f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x - s * 0.5f, v = (y - s * 0.5f) / stretch;
                float angle = Mathf.Atan2(v, u);
                float edge = radius * (1f + 0.2f * Mathf.Sin(3f * angle + phase) + 0.1f * Mathf.Sin(5f * angle + phase2));
                float d = Mathf.Sqrt(u * u + v * v) / edge + (Noise(x / 2, y / 2, seed) - 0.5f) * 0.1f;
                if (d >= 1.4f) continue;
                if (d < 1f)
                {
                    float grain = 0.85f + Noise(x, y, seed + 1) * 0.3f;
                    canvas.Put(x, y, grain, 255f * Mathf.Clamp01((1f - d) / 0.05f + 0.6f),
                        255f * Mathf.Clamp01(0.75f + 0.35f * (1f - d * d) + (Noise(x / 3, y / 3, seed + 2) - 0.5f) * 0.3f));
                }
                else canvas.Put(x, y, 1.55f, 200f * (1.4f - d) / 0.4f, 40f * (1.4f - d) / 0.4f);
            }
        }

        private static void PaintPatch(Canvas canvas, System.Random random)
        {
            int s = canvas.Size, seed = random.Next();
            float halfX = s * 0.44f, halfY = halfX * (0.5f + (float)random.NextDouble() * 0.45f);
            float tone = 0.95f + (float)random.NextDouble() * 0.1f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x - s * 0.5f) / halfX, v = (y - s * 0.5f) / halfY;
                float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f) + (Noise(x / 3, y / 3, seed) - 0.5f) * 0.08f;
                if (d >= 1f) continue;
                float edge = Mathf.Clamp01((1f - d) / 0.06f);
                float grain = 0.92f + Noise(x, y, seed + 1) * 0.16f;
                // Fully opaque so cracks underneath are covered.
                canvas.Put(x, y, tone * grain, 255f * edge, edge < 1f ? 150f * (1f - edge) + 25f : 25f);
            }
        }

        private static float Noise(int x, int y, int seed)
        {
            uint n = unchecked((uint)(x * 374761393 + y * 668265263 + seed * 144269));
            n = unchecked((n ^ (n >> 13)) * 1274126177u);
            return ((n ^ (n >> 16)) & 0xffff) / 65535f;
        }

        private static Color32[] Masked(Painted painted, int gloss)
        {
            byte smooth = (byte)Mathf.RoundToInt(Mathf.Clamp(gloss, 0, 100) * 2.55f);
            var pixels = new Color32[painted.Alpha.Length];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 255, painted.Alpha[i], smooth);
            return pixels;
        }

        private static Color32[] Colorize(Painted painted, int natural, int filter)
        {
            // Own tone × filter × painted factor (127 = 1); a white filter changes nothing.
            int r = ((natural >> 16) & 255) * ((filter >> 16) & 255) / 255;
            int g = ((natural >> 8) & 255) * ((filter >> 8) & 255) / 255;
            int b = (natural & 255) * (filter & 255) / 255;
            var pixels = new Color32[painted.Shade.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                int f = painted.Shade[i];
                pixels[i] = new Color32((byte)Math.Min(255, r * f / 127), (byte)Math.Min(255, g * f / 127), (byte)Math.Min(255, b * f / 127), painted.Alpha[i]);
            }
            return pixels;
        }

        private static Texture2D Upload(Color32[] pixels, int size, bool linear, string name)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
            {
                name = "EGT Road damage " + name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}

using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
using UnityEngine;

namespace Advanced_Graphics
{
    public partial class RoadTireTrackSystem
    {
        private const int CurveSamples = 24, MaxBentDecals = 384;
        private readonly Dictionary<ulong, BentMaterial> bentMaterials = new Dictionary<ulong, BentMaterial>();

        private sealed class CurveDecal
        {
            internal Matrix4x4 Matrix;
            internal Bounds Bounds;
            internal float2[] Left, Right;
            internal float[] Along;
            internal ulong Key;
            internal int SizeX, SizeY, Scan;
        }

        private readonly Dictionary<ulong, CurveDecal> curveDecals = new Dictionary<ulong, CurveDecal>();
        private readonly List<ulong> curveKeys = new List<ulong>();
        private int curveScan;

        // Curves stay for the next scan, so a resting camera creates no new curve arrays.
        private CurveDecal GetCurveDecal(Bezier4x3 curve, float from, float to, float lateral, float width, uint variant)
        {
            ulong key = CurveKey(curve, from, to, lateral, width, variant);
            if (curveDecals.TryGetValue(key, out var cached))
            {
                cached.Scan = curveScan;
                return cached;
            }
            var decal = CreateCurveDecal(curve, from, to, lateral, width, key);
            if (decal != null)
            {
                decal.Scan = curveScan;
                curveDecals.Add(key, decal);
            }
            return decal;
        }

        private void PruneCurveDecals()
        {
            curveKeys.Clear();
            foreach (var pair in curveDecals)
                if (pair.Value.Scan != curveScan) curveKeys.Add(pair.Key);
            foreach (var key in curveKeys) curveDecals.Remove(key);
        }

        private static ulong CurveKey(Bezier4x3 curve, float from, float to, float lateral, float width, uint variant)
        {
            uint shape = math.hash(new uint4(PositionHash(curve.a), PositionHash(curve.b), PositionHash(curve.c), PositionHash(curve.d)));
            uint settings = math.hash(new uint4(math.hash(new float4(from, to, lateral, width)), variant, 251u, 991u));
            return ((ulong)shape << 32) | settings;
        }

        private sealed class BentMaterial
        {
            internal Material Material;
            internal Texture2D Texture, Normal;
            internal int LastFrame;
        }

        private static CurveDecal CreateCurveDecal(Bezier4x3 curve, float from, float to, float lateral, float width, ulong key)
        {
            var start = LanePosition(curve, from, lateral);
            var end = LanePosition(curve, to, lateral);
            var xAxis = math.normalizesafe(end.xz - start.xz);
            if (math.lengthsq(xAxis) < 0.5f)
                xAxis = math.normalizesafe(MathUtils.Tangent(curve, (from + to) * 0.5f).xz);
            if (math.lengthsq(xAxis) < 0.5f) return null;
            var zAxis = new float2(-xAxis.y, xAxis.x);
            var left = new float2[CurveSamples + 1];
            var right = new float2[CurveSamples + 1];
            var along = new float[CurveSamples + 1];
            var min = new float2(float.PositiveInfinity);
            var max = new float2(float.NegativeInfinity);
            float minY = start.y, maxY = start.y;
            float3 last = start;

            for (int i = 0; i <= CurveSamples; i++)
            {
                float t = math.lerp(from, to, i / (float)CurveSamples);
                var center = LanePosition(curve, t, lateral);
                var tangent = math.normalizesafe(MathUtils.Tangent(curve, t).xz, xAxis);
                var side = new float2(-tangent.y, tangent.x) * (width * 0.5f);
                var delta = center.xz - start.xz;
                var low = delta - side;
                var high = delta + side;
                left[i] = new float2(math.dot(low, xAxis), math.dot(low, zAxis));
                right[i] = new float2(math.dot(high, xAxis), math.dot(high, zAxis));
                min = math.min(min, math.min(left[i], right[i]));
                max = math.max(max, math.max(left[i], right[i]));
                minY = math.min(minY, center.y);
                maxY = math.max(maxY, center.y);
                if (i > 0) along[i] = along[i - 1] + math.distance(last, center);
                last = center;
            }
            if (along[CurveSamples] < 1f) return null;

            var padding = new float2(0.12f);
            min -= padding;
            max += padding;
            var size = max - min;
            var middle = (max + min) * 0.5f;
            float ySize = maxY - minY + 1.2f;
            var world = start.xz + xAxis * middle.x + zAxis * middle.y;
            var center3 = new Vector3(world.x, (minY + maxY) * 0.5f, world.y);
            var rotation = Quaternion.LookRotation(new Vector3(zAxis.x, 0f, zAxis.y), Vector3.up);
            var matrix = Matrix4x4.TRS(center3, rotation, new Vector3(size.x, ySize, size.y));
            float arcLength = along[CurveSamples];
            for (int i = 0; i <= CurveSamples; i++)
            {
                left[i] = (left[i] - min) / size;
                right[i] = (right[i] - min) / size;
                along[i] /= arcLength;
            }

            return new CurveDecal
            {
                Matrix = matrix,
                Bounds = new Bounds(center3, new Vector3(math.abs(xAxis.x) * size.x + math.abs(zAxis.x) * size.y,
                    ySize, math.abs(xAxis.y) * size.x + math.abs(zAxis.y) * size.y)),
                Left = left,
                Right = right,
                Along = along,
                Key = key,
                SizeX = Mathf.Clamp(Mathf.CeilToInt(size.x * 17f), 48, 256),
                SizeY = Mathf.Clamp(Mathf.CeilToInt(size.y * 17f), 48, 256)
            };
        }

        private Material GetBentMaterial(CurveDecal curve, TrackStyle style, ref int buildsRemaining)
        {
            int frame = UnityEngine.Time.frameCount;
            if (bentMaterials.TryGetValue(curve.Key, out var cached))
            {
                cached.LastFrame = frame;
                return cached.Material;
            }
            if (buildsRemaining == 0) return null;
            buildsRemaining--;

            int width = curve.SizeX, height = curve.SizeY;
            var pixels = Grow(ref pixelBuffer, width * height);
            Array.Clear(pixels, 0, width * height);
            for (int i = 0; i < CurveSamples; i++)
            {
                var a = curve.Left[i];
                var b = curve.Right[i];
                var c = curve.Left[i + 1];
                var d = curve.Right[i + 1];
                float start = curve.Along[i], end = curve.Along[i + 1];
                RasterizeBand(a, b, c, new float2(start, 0f), new float2(start, 1f), new float2(end, 0f),
                    style, pixels, width, height);
                RasterizeBand(b, d, c, new float2(start, 1f), new float2(end, 1f), new float2(end, 0f),
                    style, pixels, width, height);
            }
            Texture2D texture = null, normal = null;
            Material material = null;
            try
            {
                texture = NewTexture(width, height, "EGT Curved tire track");
                Upload(texture, pixels, width * height);
                material = new Material(style.Material) { name = "EGT Curved tire track" };
                material.SetTexture("_BaseColorMap", texture);
                normal = TrackNormal(pixels, width, height, "EGT Curved tire track");
                if (material.HasProperty("_NormalMap")) material.SetTexture("_NormalMap", normal);
                if (normal == flatNormal) normal = null;
                if (bentMaterials.Count >= MaxBentDecals) EvictBentMaterial();
                bentMaterials.Add(curve.Key, new BentMaterial { Texture = texture, Normal = normal, Material = material, LastFrame = frame });
                return material;
            }
            catch (Exception ex)
            {
                if (material != null) UnityEngine.Object.Destroy(material);
                if (texture != null) UnityEngine.Object.Destroy(texture);
                if (normal != null && normal != flatNormal) UnityEngine.Object.Destroy(normal);
                // Keep a failed upload from being attempted again every frame.
                if (bentMaterials.Count >= MaxBentDecals) EvictBentMaterial();
                bentMaterials.Add(curve.Key, new BentMaterial { LastFrame = frame });
                Mod.ErrorLater(ex, "Curved tire track decal could not be uploaded.");
                return null;
            }
        }

        private static void RasterizeBand(float2 a, float2 b, float2 c, float2 uvA, float2 uvB, float2 uvC,
            TrackStyle style, Color32[] output, int width, int height)
        {
            var resolution = new float2(width, height);
            a *= resolution; b *= resolution; c *= resolution;
            var ab = b - a;
            var ac = c - a;
            float cross = Cross(ab, ac);
            if (math.abs(cross) < 0.0001f) return;
            float inverse = 1f / cross;
            var min = math.max(new int2(0), (int2)math.floor(math.min(a, math.min(b, c))));
            var max = math.min(new int2(width - 1, height - 1), (int2)math.ceil(math.max(a, math.max(b, c))));
            for (int y = min.y; y <= max.y; y++)
            for (int x = min.x; x <= max.x; x++)
            {
                var point = new float2(x + 0.5f, y + 0.5f) - a;
                float u = Cross(point, ac) * inverse;
                float v = Cross(ab, point) * inverse;
                if (u < -0.0001f || v < -0.0001f || u + v > 1.0001f) continue;
                var uv = uvA + (uvB - uvA) * u + (uvC - uvA) * v;
                var sample = SampleTrack(style, uv);
                int index = y * width + x;
                if (sample.a > output[index].a) output[index] = sample;
            }
        }

        private static float Cross(float2 a, float2 b) => a.x * b.y - a.y * b.x;

        private static Color32 SampleTrack(TrackStyle style, float2 uv)
        {
            var size = new int2(style.Width, style.Height);
            var p = math.clamp(uv * new float2(size.x, size.y) - 0.5f, new float2(0f), new float2(size.x - 1, size.y - 1));
            var a = (int2)math.floor(p);
            var b = math.min(a + 1, size - 1);
            var t = p - new float2(a.x, a.y);
            var bottom = Color.Lerp(style.Pixels[a.y * style.Width + a.x], style.Pixels[a.y * style.Width + b.x], t.x);
            var top = Color.Lerp(style.Pixels[b.y * style.Width + a.x], style.Pixels[b.y * style.Width + b.x], t.x);
            return Color.Lerp(bottom, top, t.y);
        }

        private void EvictBentMaterial()
        {
            ulong oldest = 0;
            int frame = int.MaxValue;
            foreach (var entry in bentMaterials)
            {
                if (entry.Value.LastFrame >= frame) continue;
                frame = entry.Value.LastFrame;
                oldest = entry.Key;
            }
            var value = bentMaterials[oldest];
            UnityEngine.Object.Destroy(value.Material);
            UnityEngine.Object.Destroy(value.Texture);
            if (value.Normal != null) UnityEngine.Object.Destroy(value.Normal);
            bentMaterials.Remove(oldest);
        }

        private void ClearBentMaterials()
        {
            foreach (var value in bentMaterials.Values)
            {
                UnityEngine.Object.Destroy(value.Material);
                UnityEngine.Object.Destroy(value.Texture);
                if (value.Normal != null) UnityEngine.Object.Destroy(value.Normal);
            }
            bentMaterials.Clear();
            curveDecals.Clear();
        }
    }
}

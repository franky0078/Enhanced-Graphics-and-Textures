using System;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Advanced_Graphics
{
    internal static class CurbTexture
    {
        internal static string Folder => Path.Combine(TextureStorage.Sidewalk, "Curb");
        private static Color32[] pixels, normalPixels;
        private static int normalWidth, normalHeight;
        private static bool useCustomNormal;
        private static int width, height, currentMode;
        internal static int Revision { get; private set; }
        private static int size = 100, depth = 100, rotation, offsetX, offsetY, tint = 0xffffff, opacity = 100;
        private static int jointSpacingCm, jointOpacity = 100;
        private static bool Transformed => size != 100 || rotation != 0 || offsetX != 0 || offsetY != 0;
        internal static bool NeedsNormal => pixels != null || Transformed || depth != 100 || (jointSpacingCm > 0 && jointOpacity > 0);
        internal static bool Active => pixels != null || (currentMode == 0 &&
            (NeedsNormal || TextureColorFilter.IsActive(tint, opacity)));

        internal static void Configure(int mode, Setting settings = null, bool reload = false)
        {
            mode = settings == null ? 0 : Mathf.Clamp(mode, 0, 2);
            int newSize = Mathf.Clamp(settings?.CurbSize ?? 100, 10, 3000);
            int newDepth = Mathf.Clamp(settings?.CurbDepth ?? 100, 0, 3000);
            int newRotation = Mathf.Clamp(settings?.CurbRotation ?? 0, 0, 360) % 360;
            int newX = Mathf.Clamp(settings?.CurbOffsetX ?? 0, -100, 100);
            int newY = Mathf.Clamp(settings?.CurbOffsetY ?? 0, -100, 100);
            int newTint = Mathf.Clamp(settings?.CurbColor ?? 0xffffff, 0, 0xffffff);
            int newOpacity = Mathf.Clamp(settings?.CurbOpacity ?? 100, 0, 100);
            bool nextNormal = mode == 2 && settings.UseCurbNormalMap;
            int newSpacing = Mathf.Clamp(settings?.CurbJointSpacing ?? 0, 0, 500);
            int newJointOpacity = Mathf.Clamp(settings?.CurbJointOpacity ?? 100, 0, 100);
            bool loadTile = mode != currentMode || (mode == 1 && (newSpacing == 0) != (jointSpacingCm == 0)) || (mode == 2 && (reload || nextNormal != useCustomNormal));
            if (!loadTile && newSize == size && newDepth == depth && newRotation == rotation &&
                newX == offsetX && newY == offsetY && newTint == tint && newOpacity == opacity && newSpacing == jointSpacingCm && newJointOpacity == jointOpacity) return;
            jointSpacingCm = newSpacing;
            jointOpacity = newJointOpacity;
            size = newSize;
            depth = newDepth;
            rotation = newRotation;
            offsetX = newX;
            offsetY = newY;
            tint = newTint;
            opacity = newOpacity;
            currentMode = mode;
            useCustomNormal = nextNormal;
            Revision++;
            if (!loadTile) return;
            pixels = null;
            normalPixels = null;
            if (mode == 1)
            {
                width = 64;
                height = 256;
                pixels = new Color32[width * height];
                var random = new System.Random(5483);
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int joint = Math.Min(y, height - 1 - y);
                    int shade = 158 + random.Next(-14, 15) + (int)(8 * Mathf.PerlinNoise(x / 13f, y / 18f));
                    if (jointSpacingCm == 0 && joint < 3) shade -= (3 - joint) * 15;
                    if (x < 3) shade += 5 - x;
                    pixels[y * width + x] = new Color32((byte)(shade + 2), (byte)shade, (byte)(shade - 3), 255);
                }
            }
            else if (mode == 2)
            {
                pixels = CachedPng("Curb_BaseColor.png", false, reload, out width, out height);
                if (pixels != null && useCustomNormal)
                    normalPixels = CachedPng("Curb_Normal.png", true, reload, out normalWidth, out normalHeight);
            }
        }

        // Decoded curb PNGs stay cached while the file is unchanged, so profile switches do not decode them again.
        private sealed class CachedTile
        {
            internal string Path;
            internal DateTime Written;
            internal long Length;
            internal Color32[] Pixels;
            internal int Width, Height;
        }

        private static readonly CachedTile[] s_Cache = new CachedTile[2];

        private static Color32[] CachedPng(string name, bool normal, bool reload, out int w, out int h)
        {
            string path = Path.Combine(Folder, name);
            var file = new FileInfo(path);
            var cached = s_Cache[normal ? 1 : 0];
            if (!reload && cached != null && file.Exists && cached.Path == path &&
                cached.Written == file.LastWriteTimeUtc && cached.Length == file.Length)
            {
                w = cached.Width;
                h = cached.Height;
                return cached.Pixels;
            }
            var result = ReadPng(name, normal, out w, out h);
            if (result != null && normal) RoadSurfaceSystemBase.NormalizeCustomNormal(result);
            s_Cache[normal ? 1 : 0] = result == null ? null : new CachedTile
            {
                Path = path,
                Written = file.Exists ? file.LastWriteTimeUtc : default,
                Length = file.Exists ? file.Length : 0,
                Pixels = result,
                Width = w,
                Height = h
            };
            return result;
        }

        private static Color32[] ReadPng(string name, bool normal, out int w, out int h)
        {
            w = h = 0;
            Texture2D image = null;
            try
            {
                var file = new FileInfo(Path.Combine(Folder, name));
                if (normal && !file.Exists) return null;
                if (!file.Exists || file.Length > 32 * 1024 * 1024)
                    throw new InvalidDataException("Missing or oversized " + name);
                var bytes = File.ReadAllBytes(file.FullName);
                if (bytes.Length < 24 || bytes[0] != 137 || bytes[1] != 80 || bytes[2] != 78 || bytes[3] != 71 ||
                    !ValidDimension(bytes, 16) || !ValidDimension(bytes, 20))
                    throw new InvalidDataException("Expected PNG up to 4096 x 4096.");
                image = new Texture2D(2, 2, TextureFormat.RGBA32, false, normal);
                if (!image.LoadImage(bytes)) throw new InvalidDataException("Invalid PNG.");
                w = image.width;
                h = image.height;
                return image.GetPixels32();
            }
            catch (Exception ex)
            {
                Mod.log.Warn(name + ": " + ex.Message);
                return null;
            }
            finally { if (image != null) UnityEngine.Object.Destroy(image); }
        }

        private static bool ValidDimension(byte[] data, int index)
        {
            int size = (data[index + 2] << 8) | data[index + 3];
            return data[index] == 0 && data[index + 1] == 0 && size > 0 && size <= 4096;
        }

        private static int Wrap(int i, int length)
        {
            int r = i % length;
            return r < 0 ? r + length : r;
        }

        private static float Luminance(Color32 p) => (p.r * 0.299f + p.g * 0.587f + p.b * 0.114f) / 255f;

        internal static void Paint(NativeArray<Color32> atlas, NativeArray<Color32> source,
            int w, int h, int start, int end, int reference, bool normal, float vPerMetre)
        {
            var owned = new System.Collections.Generic.List<NativeArray<Color32>>();
            try
            {
                if (TryCreatePaintJob(atlas, source, w, h, start, end, reference, normal, vPerMetre, owned, out var job))
                    TexturePerformance.Run(job, h);
            }
            finally { foreach (var array in owned) array.Dispose(); }
        }

        // The tile arrays are copied into owned arrays, so a later Configure cannot change them under a running job.
        internal static bool TryCreatePaintJob(NativeArray<Color32> atlas, NativeArray<Color32> source,
            int w, int h, int start, int end, int reference, bool normal, float vPerMetre,
            System.Collections.Generic.List<NativeArray<Color32>> owned, out CurbPaintRowsJob job)
        {
            job = default;
            if (!Active || (normal && !NeedsNormal)) return false;
            int left = Mathf.RoundToInt(w * (start / (float)reference));
            int span = Mathf.RoundToInt(w * (end / (float)reference)) - left;
            if (span <= 0) return false;
            bool original = currentMode == 0;
            int tw = original ? span : width;
            int th = original ? h : height;
            int repeats = original ? 1 : Mathf.Max(1, Mathf.RoundToInt(h * (tw / (float)th) / span));
            float angle = rotation * Mathf.Deg2Rad;
            var tile = new NativeArray<Color32>(!original && pixels != null ? pixels : new Color32[1], Allocator.Persistent);
            owned.Add(tile);
            bool hasNormalTile = !original && normalPixels != null;
            var normalTile = new NativeArray<Color32>(hasNormalTile ? normalPixels : new Color32[1], Allocator.Persistent);
            owned.Add(normalTile);
            float jointWeight = jointOpacity / 100f;
            job = new CurbPaintRowsJob
            {
                Atlas = atlas,
                Source = source,
                Tile = tile,
                NormalTile = normalTile,
                Original = original,
                Normal = normal,
                HasNormalTile = hasNormalTile,
                Width = w,
                Height = h,
                Left = left,
                Span = span,
                TileWidth = tw,
                TileHeight = th,
                Repeats = repeats,
                // Whole repeats keep the groove continuous across the atlas wrap.
                Joints = jointSpacingCm > 0 && jointOpacity > 0 ? Mathf.Max(1, Mathf.RoundToInt(100f / (jointSpacingCm * vPerMetre))) : 0,
                NormalWidth = hasNormalTile ? normalWidth : 1,
                NormalHeight = hasNormalTile ? normalHeight : 1,
                Tint = tint,
                Opacity = opacity,
                Cos = Mathf.Cos(angle),
                Sin = Mathf.Sin(angle),
                Scale = 100f / size,
                Strength = depth / 100f,
                JointWeight = jointWeight,
                HalfWidth = Mathf.Max(1.5f, 0.014f * h * vPerMetre),
                OffsetU = offsetX / 100f,
                OffsetV = offsetY / 100f
            };
            return true;
        }

        private static byte Encode(float component) =>
            (byte)Mathf.Clamp(Mathf.RoundToInt((component + 1f) * 127.5f), 0, 255);
    }
}

using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Advanced_Graphics
{
    // Managed PNG decoder for worker threads; rows come out bottom-up like Texture2D.LoadImage. Interlaced files are not decoded.
    internal static class PngDecoder
    {
        internal sealed class Image
        {
            internal int Width, Height;
            internal Color32[] Pixels;
        }

        private const int MaxSize = 4096;

        internal static Image Decode(byte[] data)
        {
            if (data == null || data.Length < 33 || data[0] != 137 || data[1] != 80 || data[2] != 78 || data[3] != 71 ||
                data[4] != 13 || data[5] != 10 || data[6] != 26 || data[7] != 10) return null;
            int width = 0, height = 0, bitDepth = 0, colorType = -1;
            byte[] palette = null, paletteAlpha = null, transparent = null;
            var compressed = new MemoryStream();
            int position = 8;
            while (position + 12 <= data.Length)
            {
                int length = ReadInt(data, position);
                if (length < 0 || position + 12 + length > data.Length) return null;
                int type = ReadInt(data, position + 4);
                int start = position + 8;
                switch (type)
                {
                    case 0x49484452: // IHDR
                        width = ReadInt(data, start);
                        height = ReadInt(data, start + 4);
                        bitDepth = data[start + 8];
                        colorType = data[start + 9];
                        if (data[start + 10] != 0 || data[start + 11] != 0 || data[start + 12] != 0) return null;
                        break;
                    case 0x504C5445: // PLTE
                        palette = new byte[length];
                        Buffer.BlockCopy(data, start, palette, 0, length);
                        break;
                    case 0x74524E53: // tRNS
                        if (colorType == 3) paletteAlpha = Slice(data, start, length);
                        else transparent = Slice(data, start, length);
                        break;
                    case 0x49444154: // IDAT
                        compressed.Write(data, start, length);
                        break;
                }
                if (type == 0x49454E44) break; // IEND
                position = start + length + 4;
            }
            int channels = colorType == 0 ? 1 : colorType == 2 ? 3 : colorType == 3 ? 1 : colorType == 4 ? 2 : colorType == 6 ? 4 : 0;
            bool validDepth = bitDepth == 8 || (bitDepth == 16 && colorType != 3) || ((colorType == 0 || colorType == 3) && (bitDepth == 1 || bitDepth == 2 || bitDepth == 4));
            if (channels == 0 || !validDepth || width <= 0 || height <= 0 || width > MaxSize || height > MaxSize ||
                (colorType == 3 && palette == null) || compressed.Length < 2) return null;

            int stride = (width * channels * bitDepth + 7) / 8;
            int filterStep = Math.Max(1, channels * bitDepth / 8);
            var pixels = new Color32[width * height];
            var row = new byte[stride];
            var previous = new byte[stride];
            var line = new Color32[width];
            compressed.Position = 2; // zlib header
            using (var inflate = new DeflateStream(compressed, CompressionMode.Decompress))
            {
                var filter = new byte[1];
                for (int y = 0; y < height; y++)
                {
                    if (!ReadFully(inflate, filter, 1) || !ReadFully(inflate, row, stride)) return null;
                    if (!Unfilter(filter[0], row, previous, filterStep)) return null;
                    ConvertRow(row, line, width, colorType, bitDepth, palette, paletteAlpha, transparent);
                    Array.Copy(line, 0, pixels, (height - 1 - y) * width, width);
                    var swap = previous;
                    previous = row;
                    row = swap;
                }
            }
            return new Image { Width = width, Height = height, Pixels = pixels };
        }

        private static int ReadInt(byte[] data, int index) =>
            (data[index] << 24) | (data[index + 1] << 16) | (data[index + 2] << 8) | data[index + 3];

        private static byte[] Slice(byte[] data, int start, int length)
        {
            var result = new byte[length];
            Buffer.BlockCopy(data, start, result, 0, length);
            return result;
        }

        private static bool ReadFully(Stream stream, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        private static bool Unfilter(byte type, byte[] row, byte[] previous, int step)
        {
            int length = row.Length;
            switch (type)
            {
                case 0: return true;
                case 1:
                    for (int i = step; i < length; i++) row[i] = (byte)(row[i] + row[i - step]);
                    return true;
                case 2:
                    for (int i = 0; i < length; i++) row[i] = (byte)(row[i] + previous[i]);
                    return true;
                case 3:
                    for (int i = 0; i < length; i++)
                        row[i] = (byte)(row[i] + (((i >= step ? row[i - step] : 0) + previous[i]) >> 1));
                    return true;
                case 4:
                    for (int i = 0; i < length; i++)
                    {
                        int a = i >= step ? row[i - step] : 0, b = previous[i], c = i >= step ? previous[i - step] : 0;
                        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                        row[i] = (byte)(row[i] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c));
                    }
                    return true;
                default: return false;
            }
        }

        private static void ConvertRow(byte[] row, Color32[] line, int width, int colorType, int bitDepth,
            byte[] palette, byte[] paletteAlpha, byte[] transparent)
        {
            int bytes = bitDepth == 16 ? 2 : 1;
            for (int x = 0; x < width; x++)
            {
                switch (colorType)
                {
                    case 0:
                    {
                        int raw = Sample(row, x, bitDepth);
                        byte gray = Scale(raw, bitDepth);
                        bool clear = transparent != null && transparent.Length >= 2 && raw == RawKey(transparent, 0, bitDepth);
                        line[x] = new Color32(gray, gray, gray, clear ? (byte)0 : (byte)255);
                        break;
                    }
                    case 2:
                    {
                        int i = x * 3 * bytes;
                        bool clear = transparent != null && transparent.Length >= 6 &&
                            Raw(row, i, bytes) == RawKey(transparent, 0, bitDepth) &&
                            Raw(row, i + bytes, bytes) == RawKey(transparent, 2, bitDepth) &&
                            Raw(row, i + 2 * bytes, bytes) == RawKey(transparent, 4, bitDepth);
                        line[x] = new Color32(row[i], row[i + bytes], row[i + 2 * bytes], clear ? (byte)0 : (byte)255);
                        break;
                    }
                    case 3:
                    {
                        int index = Sample(row, x, bitDepth);
                        int p = index * 3;
                        if (p + 2 >= palette.Length) { line[x] = new Color32(0, 0, 0, 255); break; }
                        byte alpha = paletteAlpha != null && index < paletteAlpha.Length ? paletteAlpha[index] : (byte)255;
                        line[x] = new Color32(palette[p], palette[p + 1], palette[p + 2], alpha);
                        break;
                    }
                    case 4:
                    {
                        int i = x * 2 * bytes;
                        line[x] = new Color32(row[i], row[i], row[i], row[i + bytes]);
                        break;
                    }
                    default:
                    {
                        int i = x * 4 * bytes;
                        line[x] = new Color32(row[i], row[i + bytes], row[i + 2 * bytes], row[i + 3 * bytes]);
                        break;
                    }
                }
            }
        }

        // One channel of grey or palette rows; 16-bit values keep their high byte like LoadImage.
        private static int Sample(byte[] row, int x, int bitDepth)
        {
            if (bitDepth == 8) return row[x];
            if (bitDepth == 16) return (row[x * 2] << 8) | row[x * 2 + 1];
            int bit = x * bitDepth;
            return (row[bit >> 3] >> (8 - bitDepth - (bit & 7))) & ((1 << bitDepth) - 1);
        }

        private static byte Scale(int raw, int bitDepth) =>
            bitDepth == 8 ? (byte)raw : bitDepth == 16 ? (byte)(raw >> 8) : (byte)(raw * 255 / ((1 << bitDepth) - 1));

        private static int Raw(byte[] row, int index, int bytes) => bytes == 2 ? (row[index] << 8) | row[index + 1] : row[index];

        private static int RawKey(byte[] key, int index, int bitDepth) =>
            bitDepth == 16 ? (key[index] << 8) | key[index + 1] : key[index + 1];
    }
}

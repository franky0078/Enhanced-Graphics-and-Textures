using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Advanced_Graphics
{
    // PNG sources of level 1 and 2 are read and decoded on a worker thread; the build continues once the pixels are ready.
    public abstract partial class RoadSurfaceSystemBase
    {
        // Embedded PNG used as level 1 source, or null when level 1 is generated in code.
        protected virtual string NeutralSourceResource => null;

        private sealed class SourceDecode
        {
            internal Task<PngDecoder.Image> Task;
            internal int Version, Level, Frames;
        }

        private SourceDecode m_SourceDecode;

        private bool SourceDecodePending => m_SourceDecode != null;

        // False keeps the synchronous loaders (generated level 1, or nothing to read).
        private bool TryStartSourceDecode()
        {
            Func<byte[]> read = null;
            if (m_Level == 2)
            {
                string path = CustomTexturePath;
                read = () =>
                {
                    var file = new FileInfo(path);
                    return file.Exists && file.Length <= 32 * 1024 * 1024 ? File.ReadAllBytes(path) : null;
                };
            }
            else if (m_Level == 1 && NeutralSourceResource != null)
            {
                var assembly = GetType().Assembly;
                string resource = NeutralSourceResource;
                read = () =>
                {
                    using (var stream = assembly.GetManifestResourceStream(resource))
                    {
                        if (stream == null) return null;
                        using (var buffer = new MemoryStream())
                        {
                            stream.CopyTo(buffer);
                            return buffer.ToArray();
                        }
                    }
                };
            }
            if (read == null) return false;
            m_SourceDecode = new SourceDecode
            {
                Version = m_TextureVersion,
                Level = m_Level,
                Task = Task.Run(() =>
                {
                    try { return PngDecoder.Decode(read()); }
                    catch (Exception) { return null; }
                })
            };
            m_Dirty = true;
            return true;
        }

        // True while the decode still runs; a changed setting drops it.
        private bool PollSourceDecode()
        {
            if (m_SourceDecode == null) return false;
            if (m_SourceDecode.Version != m_TextureVersion || m_SourceDecode.Level != m_Level)
            {
                DropSourceDecode();
                return false;
            }
            if (m_SourceDecode.Task.IsCompleted) return false;
            m_SourceDecode.Frames++;
            m_Dirty = true;
            return true;
        }

        // Readable RGBA32 texture without mips like the synchronous loaders; null lets them run and report the error.
        private Texture2D TakeDecodedSource(out int frames)
        {
            var decode = m_SourceDecode;
            m_SourceDecode = null;
            frames = decode?.Frames ?? 0;
            var image = decode != null && decode.Task.Status == TaskStatus.RanToCompletion ? decode.Task.Result : null;
            if (image == null || image.Width != image.Height || image.Width > 4096) return null;
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false, false)
                {
                    name = "Advanced Graphics " + SurfaceName + " Source",
                    wrapMode = TextureWrapMode.Repeat
                };
                texture.SetPixelData(image.Pixels, 0);
                return texture;
            }
            catch (Exception ex)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                Mod.log.Warn(SurfaceName + ": background PNG could not be used (" + ex.Message + ").");
                return null;
            }
        }

        private void DropSourceDecode() => m_SourceDecode = null;
    }
}

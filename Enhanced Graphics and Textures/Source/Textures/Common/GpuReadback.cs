using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Advanced_Graphics
{
    // Copies a region of a GPU texture into a readable RGBA32 texture without stalling the main thread.
    internal sealed class GpuReadback : IDisposable
    {
        private enum Layout { Unknown, BottomUp, TopDown, Unsupported }

        private static readonly Color32 ProbeBottom = new Color32(200, 100, 50, 255);
        private static readonly Color32 ProbeTop = new Color32(20, 220, 140, 255);
        private static Layout s_Layout;
        private static bool s_Probing;
        private static RenderTexture s_ProbeTarget;
        private static AsyncGPUReadbackRequest s_ProbeRequest;

        private RenderTexture m_Target;
        private AsyncGPUReadbackRequest m_Request;
        private RectInt m_Region;

        internal int Version, Frames;
        internal Texture2D Result;
        internal bool Failed;

        internal static bool Available => s_Layout != Layout.Unsupported && SystemInfo.supportsAsyncGPUReadback;

        internal static GpuReadback Start(Texture source, RectInt region)
        {
            if (!Available || source == null || region.width <= 0 || region.height <= 0 ||
                region.xMax > source.width || region.yMax > source.height) return null;
            EnsureProbe();
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                UnityEngine.Graphics.Blit(source, target);
                return new GpuReadback
                {
                    m_Target = target,
                    m_Request = AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32),
                    m_Region = region
                };
            }
            catch
            {
                RenderTexture.ReleaseTemporary(target);
                throw;
            }
        }

        // True once the pixels are copied into Result or the readback failed; the data is only valid in the frame it completes.
        internal bool Poll()
        {
            if (Result != null || Failed) return true;
            Frames++;
            if (!m_Request.done || !ProbeFinished()) return false;
            try
            {
                int width = m_Target.width, height = m_Target.height;
                var data = m_Request.hasError || s_Layout == Layout.Unsupported ? default : m_Request.GetData<Color32>();
                if (!data.IsCreated || data.Length != width * height)
                {
                    Failed = true;
                    return true;
                }
                var texture = new Texture2D(m_Region.width, m_Region.height, TextureFormat.RGBA32, false, false);
                var pixels = texture.GetPixelData<Color32>(0);
                for (int y = 0; y < m_Region.height; y++)
                {
                    int row = m_Region.y + y;
                    if (s_Layout == Layout.TopDown) row = height - 1 - row;
                    NativeArray<Color32>.Copy(data, row * width + m_Region.x, pixels, y * m_Region.width, m_Region.width);
                }
                Result = texture;
                return true;
            }
            catch (Exception ex)
            {
                Mod.log.Warn("GPU readback could not be copied: " + ex.Message);
                Failed = true;
                return true;
            }
            finally { ReleaseTarget(); }
        }

        public void Dispose()
        {
            ReleaseTarget();
            if (Result != null) UnityEngine.Object.Destroy(Result);
            Result = null;
        }

        private void ReleaseTarget()
        {
            if (m_Target == null) return;
            RenderTexture.ReleaseTemporary(m_Target);
            m_Target = null;
        }

        // Row order and colour handling of async readback differ between graphics APIs; a 1x2 texture tells them apart once.
        private static void EnsureProbe()
        {
            if (s_Layout != Layout.Unknown || s_Probing) return;
            var probe = new Texture2D(1, 2, TextureFormat.RGBA32, false, false) { filterMode = FilterMode.Point };
            try
            {
                probe.SetPixels32(new[] { ProbeBottom, ProbeTop });
                probe.Apply(false, false);
                s_ProbeTarget = RenderTexture.GetTemporary(1, 2, 0, RenderTextureFormat.ARGB32);
                UnityEngine.Graphics.Blit(probe, s_ProbeTarget);
                s_ProbeRequest = AsyncGPUReadback.Request(s_ProbeTarget, 0, TextureFormat.RGBA32);
                s_Probing = true;
            }
            finally { UnityEngine.Object.Destroy(probe); }
        }

        private static bool ProbeFinished()
        {
            if (!s_Probing) return s_Layout != Layout.Unknown;
            if (!s_ProbeRequest.done) return false;
            s_Probing = false;
            var layout = Layout.Unsupported;
            if (!s_ProbeRequest.hasError)
            {
                var data = s_ProbeRequest.GetData<Color32>();
                if (data.Length == 2)
                {
                    if (Near(data[0], ProbeBottom) && Near(data[1], ProbeTop)) layout = Layout.BottomUp;
                    else if (Near(data[0], ProbeTop) && Near(data[1], ProbeBottom)) layout = Layout.TopDown;
                }
            }
            RenderTexture.ReleaseTemporary(s_ProbeTarget);
            s_ProbeTarget = null;
            s_Layout = layout;
            if (layout == Layout.Unsupported)
                Mod.log.Warn("Asynchronous GPU readback returned unexpected pixels; original textures are read synchronously.");
            return true;
        }

        private static bool Near(Color32 a, Color32 b) =>
            Math.Abs(a.r - b.r) <= 3 && Math.Abs(a.g - b.g) <= 3 && Math.Abs(a.b - b.b) <= 3;
    }
}

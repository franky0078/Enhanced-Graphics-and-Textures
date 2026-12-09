using System;
using System.IO;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Advanced_Graphics
{
    public abstract partial class RoadSurfaceSystemBase
    {
        private Texture2D m_CustomNormal;
        private bool m_CustomNormalLoaded;
        internal bool HasCustomNormal => m_UseCustomNormal && CurrentLevel == 2 && m_CustomNormal != null;
        protected virtual float CustomNormalStrength => CurrentDepth / 100f;
        private bool ShouldBuildSurfaceNormal => CurrentDepth > 0 ||
            (m_CrackCount > 0 && m_CrackOpacity > 0 && CrackDepth > 0) || AlwaysBuildSurfaceNormal ||
            (CurrentLevel == 1 && NeedsNormalAtZeroDepth) ||
            (CurrentLevel == 2 && LoadCustomNormal() != null);

        private void ClearCustomNormal()
        {
            // Running builds may still read the custom normal.
            if (m_CustomNormal != null) WaitForAsyncSourceReaders();
            if (m_CustomNormal != null) UnityEngine.Object.Destroy(m_CustomNormal);
            m_CustomNormal = null;
            m_CustomNormalLoaded = false;
        }

        // Optional, unpacked RGB tangent-space normal (OpenGL/+Y), loaded as linear data.
        private Texture2D LoadCustomNormal()
        {
            if (!m_UseCustomNormal) return null;
            if (m_CustomNormalLoaded) return m_CustomNormal;
            m_CustomNormalLoaded = true;
            string path = Path.Combine(TextureFolder, TextureFileName.Replace("_BaseColor.png", "_Normal.png"));
            if (!File.Exists(path)) return null;
            Texture2D loaded = null;
            try
            {
                if (new FileInfo(path).Length > 32 * 1024 * 1024)
                    throw new InvalidDataException("Custom normal PNG exceeds 32 MB.");
                loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                if (!loaded.LoadImage(File.ReadAllBytes(path), false) ||
                    loaded.width != loaded.height || loaded.width > 4096)
                    throw new InvalidDataException("Custom normal must be a square PNG, at most 4096 pixels wide.");
                var pixels = loaded.GetPixels32();
                float tilt = NormalizeCustomNormal(pixels);
                if (tilt >= 1f) Mod.log.Info(SurfaceName + " custom normal: average tilt of " + tilt.ToString("0.0") + " degrees removed.");
                loaded.SetPixels32(pixels);
                loaded.Apply(false, false);
                m_CustomNormal = loaded;
                return loaded;
            }
            catch (Exception ex)
            {
                if (loaded != null) UnityEngine.Object.Destroy(loaded);
                Mod.log.Error(ex, SurfaceName + " custom normal could not be loaded; using the previous relief calculation.");
                return null;
            }
        }


        // Normalizes a custom normal map and removes its average tilt; returns that tilt in degrees.
        internal static float NormalizeCustomNormal(Color32[] pixels)
        {
            var buffer = new NativeArray<Color32>(pixels, Allocator.TempJob);
            var tilt = new NativeArray<float>(2, Allocator.TempJob);
            try
            {
                new NormalizeCustomNormalJob { Pixels = buffer, Tilt = tilt }.Run();
                buffer.CopyTo(pixels);
                return Mathf.Atan(Mathf.Sqrt(tilt[0] * tilt[0] + tilt[1] * tilt[1])) * Mathf.Rad2Deg;
            }
            finally
            {
                buffer.Dispose();
                tilt.Dispose();
            }
        }

        // Decodes a game normal map (X in alpha, Y in green) into a readable RGB normal texture.
        protected static Texture2D DecodeGameNormal(Texture source)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            Texture2D decoded = null;
            try
            {
                UnityEngine.Graphics.Blit(source, target);
                RenderTexture.active = target;
                decoded = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
                decoded.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                if (PixelBuffer.TryWrite(decoded, out var view))
                    TexturePerformance.Run(new DecodeGameNormalBlocksJob { Pixels = view }, DecodeGameNormalBlocksJob.Blocks(view.Length));
                else
                {
                    var buffer = new NativeArray<Color32>(decoded.GetPixels32(), Allocator.TempJob);
                    try
                    {
                        TexturePerformance.Run(new DecodeGameNormalBlocksJob { Pixels = buffer }, DecodeGameNormalBlocksJob.Blocks(buffer.Length));
                        decoded.SetPixels32(buffer.ToArray());
                    }
                    finally { buffer.Dispose(); }
                }
                decoded.Apply(false, false);
                return decoded;
            }
            catch
            {
                if (decoded != null) UnityEngine.Object.Destroy(decoded);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // Select the optional map before calling surface-specific fallback calculations.
        private Texture2D BuildSelectedNormal(Texture2D color, int depth, int uvSize, byte[] crackMask)
        {
            var source = CurrentLevel == 2 ? LoadCustomNormal() : null;
            if (source == null) return BuildSurfaceNormal(color, depth, uvSize, crackMask);
            Texture2D normal = null;
            try
            {
                normal = Transform(source, true, true, CustomNormalStrength, color.width);
                var pixels = normal.GetPixels32();
                // Preserve the additional relief of the existing crack overlay.
                if (crackMask != null && CrackDepth > 0 && m_StampedCrackNormals == null && crackMask.Length == pixels.Length)
                {
                    var buffer = new NativeArray<Color32>(pixels, Allocator.TempJob);
                    var mask = new NativeArray<byte>(crackMask, Allocator.TempJob);
                    try
                    {
                        TexturePerformance.Run(new CrackReliefRowsJob
                        {
                            Pixels = buffer, Mask = mask, Width = normal.width, Height = normal.height,
                            Strength = 0.008f * CrackDepth / 100f
                        }, normal.height);
                        buffer.CopyTo(pixels);
                    }
                    finally { buffer.Dispose(); mask.Dispose(); }
                }
                ApplyAuthoredCrackNormals(pixels, crackMask, CrackDepth);
                EncodeNormalPixels(pixels);
                normal.SetPixels32(pixels);
                TexturePerformance.ApplyWithMips(normal, !KeepTileReadable);
                normal.name = "Advanced Graphics " + SurfaceName + " Custom Normal";
                return normal;
            }
            catch
            {
                if (normal != null) UnityEngine.Object.Destroy(normal);
                throw;
            }
        }
    }
}

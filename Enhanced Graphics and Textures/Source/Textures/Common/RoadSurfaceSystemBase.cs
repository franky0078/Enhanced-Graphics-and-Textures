using System;
using System.Collections.Generic;
using System.IO;
using Game;
using Unity.Collections;
using UnityEngine;

namespace Advanced_Graphics
{
    // Shared surface texture implementation; never registered as an ECS system.
    public abstract partial class RoadSurfaceSystemBase : GameSystemBase
    {
        private const string RoadShader = "BH/NetCompositionMeshLitShader";
        public static string CustomTextureFolder => TextureStorage.Road;
        protected virtual string TextureFolder => CustomTextureFolder;
        protected virtual string TextureFileName => "Road_BaseColor.png";
        protected virtual string SurfaceName => "Road asphalt";
        protected virtual bool MatchesColor(Texture texture) => texture != null &&
            SurfaceNames.StartsWithAny(texture.name, SurfaceNames.AsphaltColor);
        protected virtual bool MatchesNormal(Texture texture) => texture != null &&
            SurfaceNames.StartsWithAny(texture.name, SurfaceNames.AsphaltNormal);
        protected virtual bool MatchesShader(Material material) => material.shader != null && material.shader.name == RoadShader;

        protected virtual bool ApplyToSourceMaterials => true;
        protected virtual bool TryGetOriginal(Material material, out string colorSlot, out string normalSlot,
            out Texture color, out Texture normal)
        {
            colorSlot = "_WorldspaceAlbedo";
            normalSlot = "_WorldspaceNormalMap";
            color = material.GetTexture(ColorSlot);
            normal = material.GetTexture(NormalSlot);
            return MatchesColor(color) && MatchesNormal(normal);
        }
        private string CustomTexturePath => Path.Combine(TextureFolder, TextureFileName);
        private static readonly int ColorSlot = Shader.PropertyToID("_WorldspaceAlbedo");
        private static readonly int NormalSlot = Shader.PropertyToID("_WorldspaceNormalMap");

        private struct Original
        {
            public Texture Color;
            public Texture Normal;
            public string ColorSlot;
            public string NormalSlot;
            public Vector2 ColorScale;
            public Vector2 NormalScale;
            public bool HasUvScale;
            public float UvScale;
            public bool HasBlendParameters;
            public Vector4 BlendParameters;
        }
        private const string UvScaleSlot = "_WorldspaceUVScale";
        private const string BlendParametersSlot = "_SurfaceBlendParameters";

        private readonly Dictionary<Material, Original> m_Original = new Dictionary<Material, Original>();
        // Game 1.7 blends neighbouring surfaces at node slices; these slots reference the original worldspace textures.
        private const string BlendColorSlot = "_SurfaceBlendAlbedo";
        private const string BlendNormalSlot = "_SurfaceBlendNormalMap";
        private readonly Dictionary<Material, Original> m_Blend = new Dictionary<Material, Original>();
        private Texture2D m_Color, m_Normal;
        private Texture2D m_CachedSourceColor;
        private int m_CachedSourceLevel = -1;
        internal Texture2D ActiveColorTexture => m_Enabled ? m_Color : null;
        // Colour filter baked into the active tile (white = none).
        internal int ActiveFilterColor => m_Enabled && m_Color != null ? m_FilterColor : 0xffffff;
        internal int ActiveFilterOpacity => m_Enabled && m_Color != null ? m_FilterOpacityPercent : 0;
        internal Texture2D ActiveNormalTexture => m_Enabled ? m_Normal : null;
        // Pooled tiles can come back as the same object, so readers compare these as well.
        internal int ColorRevision { get; private set; }
        internal int NormalRevision { get; private set; }
        private int m_Level, m_UvSize = 100, m_Depth = 100, m_OffsetX, m_OffsetY, m_Rotation;
        private float m_Tiling = 1f;
        private int m_FilterColor = 0xffffff, m_FilterOpacityPercent = 100;
        private int m_CrackDepth = 100, m_CrackRotation, m_CrackOffsetX, m_CrackOffsetY;
        private bool HasIndependentCrackControls => GetType() == typeof(RoadAsphaltSystem) || this is SidewalkSurfaceSystem;
        private int CrackDepth => HasIndependentCrackControls ? m_CrackDepth : m_Depth;
        private int m_CrackCount, m_CrackSize = 100, m_CrackWidth = 100, m_CrackOpacity = 100, m_CrackRandomness = 50;
        private Setting.RoadTextureSource m_Source;
        private int m_Frames;
        private const int PollFrames = 120;
        private readonly MaterialScanGate m_ScanGate = new MaterialScanGate();
        private bool m_Dirty;
        private bool m_TextureDirty;
        // Full rebuilds run over two frames.
        private sealed class StagedBuild
        {
            internal Texture2D Color, Source;
            internal byte[] CrackMask;
            internal TexturePerformance.Timer Timer;
            internal int Version;
        }
        private StagedBuild m_Staged;
        private int m_TextureVersion;
        private bool m_NormalOnly;
        private Color32[] m_ColorBeforeFilter;
        private bool m_FilterOnly;
        private bool m_UseCustomNormal;
        private bool m_Enabled;
        private bool m_HasLoggedRoadConfiguration;
        protected int CurrentUvSize => m_UvSize;
        protected int CurrentLevel => m_Level;
        protected int CurrentDepth => m_Depth;
        protected int CurrentOffsetX => m_OffsetX;
        protected int CurrentOffsetY => m_OffsetY;
        protected int CurrentRotation => m_Rotation;
        protected virtual bool BakeUvSizeIntoTexture => true;
        protected virtual int MinimumUvSize => 10;
        protected virtual float UvSizeMultiplier => 1f;
        protected virtual int SeamBlendDivisor => 8;
        protected virtual bool BlendTextureSeams => true;
        protected virtual float TextureSampleOffset => 0.5f;
        protected virtual int TextureRotation => m_Rotation;
        protected virtual bool NeedsNormalAtZeroDepth => false;
        protected virtual bool AlwaysBuildSurfaceNormal => false;
        protected virtual bool ReuseColorForDepthChanges => false;
        protected virtual float AuthoredNormalStrength => m_Depth / 100f;

        public virtual void ReloadCustomTexture()
        {
            ClearSourceCache();
            ClearCrackCache();
            ClearCustomNormal();
            m_NormalOnly = false;
            m_FilterOnly = false;
            m_ColorBeforeFilter = null;
            m_TextureDirty = true;
            m_TextureVersion++;
            m_Dirty = true;
        }

        public void Configure(bool enabled, int level, Setting.RoadTextureSource source, int uvSize, int depth, float tiling,
            int offsetX, int offsetY, int rotation, int crackCount, int crackSize, int crackWidth,
            int crackOpacity, int crackRandomness, int filterColor = 0xffffff, int filterOpacityPercent = 100, bool customCracks = false, int crackDepth = 100, int crackRotation = 0, int crackOffsetX = 0, int crackOffsetY = 0)
        {
            bool useNormal = Mod.ActiveSetting?.GetCustomNormalEnabled(TextureFileName) == true;
            if (m_UseCustomNormal != useNormal)
            {
                m_UseCustomNormal = useNormal;
                ReloadCustomTexture();
            }
            if (m_CustomCracks != customCracks)
            {
                m_CustomCracks = customCracks;
                m_TextureDirty = true;
                m_TextureVersion++;
                m_NormalOnly = false;
                m_Dirty = true;
            }
            filterOpacityPercent = Math.Max(0, Math.Min(100, filterOpacityPercent));
            filterColor = Math.Max(0, Math.Min(0xffffff, filterColor));
            level = Math.Max(0, Math.Min(2, level));
            uvSize = Math.Max(MinimumUvSize, Math.Min(Setting.MaxTextureUvSize, uvSize));
            depth = Math.Max(0, Math.Min(Setting.MaxTextureDepthStrength, depth));
            bool road = GetType() == typeof(RoadAsphaltSystem);
            crackDepth = Math.Max(0, Math.Min(Setting.MaxTextureDepthStrength, crackDepth));
            crackOffsetX = HasIndependentCrackControls ? Math.Max(0, Math.Min(Setting.MaxTextureUvOffset, crackOffsetX)) % 100 : 0;
            crackOffsetY = HasIndependentCrackControls ? Math.Max(0, Math.Min(Setting.MaxTextureUvOffset, crackOffsetY)) % 100 : 0;
            crackRotation = HasIndependentCrackControls ? Math.Max(0, Math.Min(360, crackRotation)) % 360 : 0;
            tiling = Mathf.Clamp(Mathf.Round(tiling * 20f) / 20f, 0.1f, 8f);
            offsetX = Math.Max(0, Math.Min(Setting.MaxTextureUvOffset, offsetX));
            offsetY = Math.Max(0, Math.Min(Setting.MaxTextureUvOffset, offsetY));
            rotation = Math.Max(0, Math.Min(360, rotation));
            if (rotation == 360) rotation = 0;
            crackCount = Math.Max(0, Math.Min(road ? Setting.MaxRoadCrackCount : 400, crackCount));
            crackSize = Math.Max(25, Math.Min(road ? Setting.MaxRoadCrackSize : 600, crackSize));
            crackWidth = Math.Max(25, Math.Min(road ? Setting.MaxRoadCrackWidth : 400, crackWidth));
            crackOpacity = Math.Max(0, Math.Min(road ? Setting.MaxRoadCrackOpacity : 200, crackOpacity));
            crackRandomness = Math.Max(0, Math.Min(100, crackRandomness));
            if (GetType() == typeof(RoadAsphaltSystem) && (!m_HasLoggedRoadConfiguration || m_Enabled != enabled))
            {
                Mod.log.Info($"Road asphalt configuration: enabled {enabled}, level {level}, custom PNG present {File.Exists(CustomTexturePath)}");
                m_HasLoggedRoadConfiguration = true;
            }
            if (m_Enabled == enabled && m_Level == level && m_Source == source && m_UvSize == uvSize && m_Depth == depth && m_CrackDepth == crackDepth && m_CrackRotation == crackRotation && m_CrackOffsetX == crackOffsetX && m_CrackOffsetY == crackOffsetY && m_Tiling == tiling && m_OffsetX == offsetX &&
                m_OffsetY == offsetY && m_Rotation == rotation && m_CrackCount == crackCount &&
                m_CrackSize == crackSize && m_CrackWidth == crackWidth && m_CrackOpacity == crackOpacity &&
                m_CrackRandomness == crackRandomness && m_FilterColor == filterColor && m_FilterOpacityPercent == filterOpacityPercent) return;
            bool depthOnly = !TextureColorFilter.IsActive(m_FilterColor, m_FilterOpacityPercent) && !TextureColorFilter.IsActive(filterColor, filterOpacityPercent) && ReuseColorForDepthChanges && m_Color != null && (!m_TextureDirty || m_NormalOnly) &&
                m_Enabled == enabled && m_Level == level && m_Source == source && m_UvSize == uvSize &&
                m_Tiling == tiling && m_OffsetX == offsetX && m_OffsetY == offsetY && m_Rotation == rotation &&
                m_CrackCount == crackCount && m_CrackSize == crackSize && m_CrackWidth == crackWidth &&
                m_CrackOpacity == crackOpacity && m_CrackRandomness == crackRandomness && m_CrackRotation == crackRotation && m_CrackOffsetX == crackOffsetX && m_CrackOffsetY == crackOffsetY;
            // Only the color filter changed.
            bool filterOnly = TexturePerformance.FilterOnlyRebuild && m_ColorBeforeFilter != null && m_Color != null &&
                (!m_TextureDirty || m_FilterOnly) &&
                (m_FilterColor != filterColor || m_FilterOpacityPercent != filterOpacityPercent) &&
                m_Enabled == enabled && m_Level == level && m_Source == source && m_UvSize == uvSize &&
                m_Depth == depth && m_CrackDepth == crackDepth && m_Tiling == tiling &&
                m_OffsetX == offsetX && m_OffsetY == offsetY && m_Rotation == rotation &&
                m_CrackCount == crackCount && m_CrackSize == crackSize && m_CrackWidth == crackWidth &&
                m_CrackOpacity == crackOpacity && m_CrackRandomness == crackRandomness && m_CrackRotation == crackRotation &&
                m_CrackOffsetX == crackOffsetX && m_CrackOffsetY == crackOffsetY;
            if (m_FilterOpacityPercent != filterOpacityPercent || m_FilterColor != filterColor || m_Enabled != enabled || m_Level != level || m_Source != source ||
                (BakeUvSizeIntoTexture && m_UvSize != uvSize) || m_Depth != depth || m_CrackDepth != crackDepth || m_CrackRotation != crackRotation || m_CrackOffsetX != crackOffsetX || m_CrackOffsetY != crackOffsetY ||
                m_OffsetX != offsetX || m_OffsetY != offsetY || m_Rotation != rotation ||
                m_Tiling != tiling || m_CrackCount != crackCount || m_CrackSize != crackSize ||
                m_CrackWidth != crackWidth || m_CrackOpacity != crackOpacity || m_CrackRandomness != crackRandomness)
            {
                m_TextureDirty = true;
                m_TextureVersion++;
                m_NormalOnly = depthOnly && !filterOnly;
                m_FilterOnly = filterOnly;
            }
            m_FilterOpacityPercent = filterOpacityPercent;
            m_FilterColor = filterColor;
            m_Enabled = enabled;
            m_Level = level;
            m_Source = source;
            m_UvSize = uvSize;
            m_Depth = depth;
            m_CrackDepth = crackDepth;
            m_CrackRotation = crackRotation;
            m_CrackOffsetX = crackOffsetX;
            m_CrackOffsetY = crackOffsetY;
            m_Tiling = tiling;
            m_OffsetX = offsetX;
            m_OffsetY = offsetY;
            m_Rotation = rotation;
            m_CrackCount = crackCount;
            m_CrackSize = crackSize;
            m_CrackWidth = crackWidth;
            m_CrackOpacity = crackOpacity;
            m_CrackRandomness = crackRandomness;
            m_Dirty = true;
        }

        internal virtual void UpdateTextureSampling()
        {
            SurfaceTextureSampling.Apply(m_Color);
            SurfaceTextureSampling.Apply(m_Normal);
        }

        protected override void OnUpdate()
        {
            using var ownTime = TexturePerformance.MeasureSystem(SurfaceName);
            ReleaseRetiredAsyncBuilds(false);
            if (Mod.ActiveSetting?.HasPendingApply == true) return;
            if (!m_Dirty && (!m_Enabled || ++m_Frames < PollFrames)) return;
            m_Frames = 0;
            if (!m_Dirty && !m_TextureDirty && m_Enabled && !m_ScanGate.ShouldScan(World, false)) return;
            if (!m_Enabled)
            {
                RestoreNow();
                m_Dirty = false;
                return;
            }

            try
            {
                if (m_TextureDirty && !BuildTextures()) return;
                if (m_Color == null || (ShouldBuildSurfaceNormal && m_Normal == null))
                {
                    m_TextureDirty = true;
                    m_Dirty = false;
                    return;
                }
                m_TextureDirty = false;
                if (!ApplyToSourceMaterials)
                {
                    RestoreMaterials();
                    m_ScanGate.Passed(World, false);
                    m_Dirty = false;
                    return;
                }
                int added = 0;
                var missing = new List<Material>();
                foreach (var pair in m_Original)
                    if (pair.Key == null) missing.Add(pair.Key);
                foreach (var material in missing) m_Original.Remove(material);
                var allMaterials = Resources.FindObjectsOfTypeAll<Material>();
                foreach (var material in allMaterials)
                {
                    if (material == null || !MatchesShader(material))
                        continue;
                    if (!m_Original.TryGetValue(material, out var original))
                    {
                        if (!TryGetOriginal(material, out string colorSlot, out string normalSlot,
                            out Texture color, out Texture normal))
                            continue;
                        original = new Original
                        {
                            Color = color,
                            Normal = normal,
                            ColorSlot = colorSlot,
                            NormalSlot = normalSlot,
                            ColorScale = material.GetTextureScale(colorSlot),
                            NormalScale = normalSlot != null ? material.GetTextureScale(normalSlot) : Vector2.one
                        };
                        // UV size via the material scale when it is not baked into the texture.
                        if (!BakeUvSizeIntoTexture && colorSlot == "_WorldspaceAlbedo" && material.HasProperty(UvScaleSlot))
                        {
                            original.HasUvScale = true;
                            original.UvScale = material.GetFloat(UvScaleSlot);
                        }
                        m_Original.Add(material, original);
                        added++;
                    }
                    var currentColor = material.GetTexture(original.ColorSlot);
                    var currentNormal = original.NormalSlot != null ? material.GetTexture(original.NormalSlot) : null;
                    if (currentColor != original.Color && currentColor != m_Color)
                        continue;
                    if (currentNormal != original.Normal && currentNormal != m_Normal)
                        continue;
                    material.SetTexture(original.ColorSlot, m_Color);
                    if (original.NormalSlot != null)
                        material.SetTexture(original.NormalSlot, m_Normal != null ? m_Normal : original.Normal);

                    material.SetTextureScale(original.ColorSlot, original.ColorScale);
                    if (original.NormalSlot != null)
                        material.SetTextureScale(original.NormalSlot, original.NormalScale);
                    if (original.HasUvScale)
                        material.SetFloat(UvScaleSlot, original.UvScale * 100f / m_UvSize);
                    OnSurfaceMaterialApplied(material);
                }
                ApplySurfaceBlends(allMaterials);
                RefreshDependentWorldspaceBindings();
                if (m_Dirty || added > 0)
                    Mod.log.Info($"{SurfaceName}: source {m_Source}, level {m_Level}, UV size {m_UvSize}%, tiling {m_Tiling:0.0}x, " +
                        $"UV {m_OffsetX}/{m_OffsetY}% rotation {m_Rotation}°, depth {m_Depth}%, " +
                        $"cracks {m_CrackCount}/{m_CrackSize}%/{m_CrackWidth}%/{m_CrackOpacity}%/{m_CrackRandomness}%, " +
                        $"{m_Original.Count} materials ({added} new)");
                m_ScanGate.Passed(World, m_Original.Count == 0 || added > 0);
                m_Dirty = false;
            }
            catch (Exception ex)
            {
                m_Dirty = false;
                m_ScanGate.Reset();
                Mod.log.Error(ex, SurfaceName + " could not be applied.");
            }
        }

        private static int s_TextureFrame = -1;

        // One texture start or upload per frame across all surfaces, so a profile switch is spread over several frames.
        private bool ClaimTextureFrame()
        {
            int frame = UnityEngine.Time.frameCount;
            if (s_TextureFrame == frame)
            {
                m_Dirty = true;
                return false;
            }
            s_TextureFrame = frame;
            return true;
        }

        private bool BuildTextures()
        {
            if (m_Async != null)
            {
                if (m_Async.Version == m_TextureVersion) return FinishAsyncBuild();
                RetireAsyncBuild();
            }
            if (m_Staged != null)
            {
                if (m_Staged.Version == m_TextureVersion) return ClaimTextureFrame() && FinishStagedBuild();
                DiscardStaged();
            }
            if (m_OriginalReadback != null)
            {
                if (m_OriginalReadback.Version != m_TextureVersion || m_Level != 0) DropOriginalReadback();
                else if (!m_OriginalReadback.Poll())
                {
                    m_Dirty = true;
                    return false;
                }
            }
            if (PollSourceDecode()) return false;
            if (!ClaimTextureFrame()) return false;
            var timer = TexturePerformance.StartTimer(SurfaceName);
            m_ColorBeforeCracks = m_StampedCrackNormals = null;
            if (m_FilterOnly && m_Color != null && m_ColorBeforeFilter != null)
            {
                // Re-applies only the filter; the normal map stays.
                m_FilterOnly = false;
                m_NormalOnly = false;
                var filtered = BuildFilteredColor();
                if (filtered != null)
                {
                    RestoreMaterials();
                    TexturePool.Release(m_Color, false);
                    m_Color = filtered;
                    ColorRevision++;
                    timer.Mark("filter+upload");
                    timer.Log("filter only, " + filtered.width + "px");
                    return true;
                }
            }
            m_FilterOnly = false;
            if (m_NormalOnly && m_Color != null)
            {
                if (StartAsyncNormalOnly(timer)) return false;
                Texture2D normalOnly = null;
                if (ShouldBuildSurfaceNormal)
                {
                    // The uploaded colour is GPU-only unless the surface keeps it readable; read it back for the relief.
                    var readable = m_Color.isReadable ? null : SidewalkRoadAtlasSystem.Readback(m_Color, false);
                    try { normalOnly = BuildSelectedNormal(readable ?? m_Color, m_Depth, m_UvSize, null); }
                    finally { if (readable != null) UnityEngine.Object.Destroy(readable); }
                }
                RestoreMaterials();
                TexturePool.Release(m_Normal, true);
                m_Normal = normalOnly;
                NormalRevision++;
                m_NormalOnly = false;
                timer.Mark("normal");
                timer.Log("depth only");
                return true;
            }

            var sourceColor = CacheSourceColor && m_CachedSourceLevel == m_Level ? m_CachedSourceColor : null;
            string sourceMark = sourceColor != null ? "source (cached)" : "source";
            if (sourceColor == null && m_Level == 0 && m_OriginalReadback != null)
            {
                sourceColor = m_OriginalReadback.Result;
                sourceMark = sourceColor != null ? "source (GPU readback, " + m_OriginalReadback.Frames + " frames)" : "source (readback failed)";
                m_OriginalReadback.Result = null;
                DropOriginalReadback();
            }
            else if (sourceColor == null && m_Level == 0 && TryStartOriginalReadback()) return false;
            if (sourceColor == null && m_Level != 0 && m_SourceDecode != null)
            {
                sourceColor = TakeDecodedSource(out int frames);
                sourceMark = sourceColor != null ? "source (background PNG, " + frames + " frames)" : "source (background PNG failed)";
            }
            else if (sourceColor == null && m_Level != 0 && TryStartSourceDecode()) return false;
            if (sourceColor == null) sourceColor = m_Level == 0 ? LoadOriginalColor() :
                m_Level == 2 ? LoadCustomTexture() : GenerateNeutralAsphalt();
            timer.Mark(sourceMark);
            if (sourceColor == null)
            {
                RestoreMaterials();
                DestroyTextures();
                return true;
            }
            Texture2D color = null;
            if (CacheSourceColor && m_CachedSourceColor != sourceColor)
            {
                ClearSourceCache();
                m_CachedSourceColor = sourceColor;
                m_CachedSourceLevel = m_Level;
            }
            if (StartAsyncBuild(sourceColor, timer)) return false;
            try
            {
                // Uploaded once at the end, after all CPU steps.
                color = TransformCore(sourceColor, false, true, null, null, false);
                timer.Mark("transform");
                PostprocessSurfaceColor(color, sourceColor);
                byte[] crackMask = m_CrackCount > 0 && m_CrackOpacity > 0 ? AddCrackOverlay(color) : null;
                if (crackMask != null) timer.Mark("cracks");
                m_Staged = new StagedBuild
                {
                    Color = color,
                    Source = CacheSourceColor ? null : sourceColor,
                    CrackMask = crackMask,
                    Timer = timer,
                    Version = m_TextureVersion
                };
                return false;
            }
            catch
            {
                if (color != null) UnityEngine.Object.Destroy(color);
                m_ColorBeforeCracks = m_StampedCrackNormals = null;
                if (!CacheSourceColor && sourceColor != null) UnityEngine.Object.Destroy(sourceColor);
                throw;
            }
        }

        private void DiscardStaged()
        {
            var staged = m_Staged;
            m_Staged = null;
            if (staged == null) return;
            if (staged.Color != null) UnityEngine.Object.Destroy(staged.Color);
            if (staged.Source != null) UnityEngine.Object.Destroy(staged.Source);
            m_ColorBeforeCracks = m_StampedCrackNormals = null;
        }

        private bool FinishStagedBuild()
        {
            var staged = m_Staged;
            m_Staged = null;
            var timer = staged.Timer;
            var color = staged.Color;
            var crackMask = staged.CrackMask;
            Texture2D normal = null;
            Color32[] beforeFilter = null;
            try
            {
                if (ShouldBuildSurfaceNormal)
                {
                    normal = BuildSelectedNormal(color, m_Depth, m_UvSize, crackMask);
                    timer.Mark("normal");
                }
                ApplyIntrinsicColor(color);
                if (TexturePerformance.FilterOnlyRebuild && color.isReadable)
                {
                    var buffer = PixelBuffer.Read(color);
                    try { beforeFilter = buffer.Pixels.ToArray(); }
                    finally { buffer.Dispose(); }
                }
                TextureColorFilter.Apply(color, m_FilterColor, m_FilterOpacityPercent);
                timer.Mark("filter");
                TexturePerformance.ApplyWithMips(color, !KeepTileReadable, timer);
                timer.Mark("upload");
            }
            catch
            {
                if (color != null) UnityEngine.Object.Destroy(color);
                if (normal != null) UnityEngine.Object.Destroy(normal);
                throw;
            }
            finally
            {
                m_ColorBeforeCracks = m_StampedCrackNormals = null;
                if (staged.Source != null) UnityEngine.Object.Destroy(staged.Source);
            }

            RestoreMaterials();
            DestroyTextures();
            m_Color = color;
            m_Normal = normal;
            m_ColorBeforeFilter = beforeFilter;
            ColorRevision++;
            NormalRevision++;
            timer.Log(color.width + "px, two frames");
            return true;
        }

        private Texture2D BuildFilteredColor()
        {
            var previous = m_Color;
            var result = new Texture2D(previous.width, previous.height, TextureFormat.RGBA32, true, false);
            try
            {
                if (!PixelBuffer.TryWrite(result, out var view) || view.Length != m_ColorBeforeFilter.Length)
                {
                    UnityEngine.Object.Destroy(result);
                    return null;
                }
                view.CopyFrom(m_ColorBeforeFilter);
                TextureColorFilter.Apply(result, m_FilterColor, m_FilterOpacityPercent);
                TexturePerformance.ApplyWithMips(result, !KeepTileReadable);
                result.name = previous.name;
                result.wrapMode = previous.wrapMode;
                SurfaceTextureSampling.Apply(result);
                return result;
            }
            catch
            {
                UnityEngine.Object.Destroy(result);
                throw;
            }
        }

        private Texture FindOriginalColor()
        {
            foreach (var original in m_Original.Values)
                if (original.Color != null) return original.Color;
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material == null || !MatchesShader(material)) continue;
                if (TryGetOriginal(material, out string colorSlot, out string normalSlot,
                    out Texture candidate, out Texture candidateNormal)) return candidate;
            }
            return null;
        }

        // Texture and pixel region of the original colour for the GPU readback; null keeps LoadOriginalColor.
        protected virtual Texture OriginalColorSource(out RectInt region)
        {
            var source = FindOriginalColor();
            region = source != null ? new RectInt(0, 0, source.width, source.height) : default;
            return source != null && source.width == source.height && source.width <= 4096 ? source : null;
        }

        private GpuReadback m_OriginalReadback;

        private bool TryStartOriginalReadback()
        {
            if (!GpuReadback.Available) return false;
            try
            {
                var source = OriginalColorSource(out var region);
                m_OriginalReadback = source != null ? GpuReadback.Start(source, region) : null;
            }
            catch (Exception ex)
            {
                Mod.log.Warn(SurfaceName + ": GPU readback could not be started: " + ex.Message);
                m_OriginalReadback = null;
            }
            if (m_OriginalReadback == null) return false;
            m_OriginalReadback.Version = m_TextureVersion;
            m_Dirty = true;
            return true;
        }

        private void DropOriginalReadback()
        {
            m_OriginalReadback?.Dispose();
            m_OriginalReadback = null;
        }

        // A texture build is queued or running; atlases made from this surface wait for it.
        internal bool TextureBuildPending => m_Enabled && (m_TextureDirty || m_Async != null || m_Staged != null || m_OriginalReadback != null || SourceDecodePending);

        protected virtual Texture2D LoadOriginalColor()
        {
            var source = FindOriginalColor();
            if (source == null || source.width != source.height || source.width > 4096) return null;

            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                UnityEngine.Graphics.Blit(source, target);
                RenderTexture.active = target;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true, false);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                copy.Apply(false, false);
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        protected virtual Texture2D GenerateNeutralAsphalt()
        {
            const int size = 1024;
            var colors = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    byte shade = (byte)Mathf.Clamp(NeutralAsphaltShade(x, y), 0f, 255f);
                    colors[y * size + x] = new Color32(shade, (byte)(shade + 1), (byte)(shade + 2), 255);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            texture.SetPixels32(colors);
            texture.Apply(false, false);
            return texture;
        }

        internal static float NeutralAsphaltShade(int x, int y)
        {
            float grain = (Hash(x, y, 17) - 0.5f) * 5f;
            float soft = (Hash(x / 4, y / 4, 29) - 0.5f) * 2f;
            return 84f + grain + soft;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint value = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                value = (value ^ (value >> 13)) * 1274126177u;
                return ((value ^ (value >> 16)) & 65535u) / 65535f;
            }
        }

        private Texture2D LoadCustomTexture()
        {
            if (!File.Exists(CustomTexturePath))
            {
                Mod.log.Info("Custom surface texture missing: copy " + TextureFileName + " into " + TextureFolder);
                return null;
            }
            try
            {
                var file = new FileInfo(CustomTexturePath);
                if (file.Length > 32 * 1024 * 1024) throw new InvalidDataException("Road PNG exceeds 32 MB.");
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
                if (texture.LoadImage(File.ReadAllBytes(CustomTexturePath), false))
                {
                    if (texture.width == texture.height && texture.width <= 4096) return texture;
                    UnityEngine.Object.Destroy(texture);
                    throw new InvalidDataException(TextureFileName + " must be square and at most 4096 pixels wide.");
                }
                UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException(TextureFileName + " is not a valid PNG.");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Custom road texture could not be loaded.");
                return null;
            }
        }

        protected virtual int MaximumTileResolution => 4096;
        protected virtual bool KeepTileReadable => false;
        protected virtual bool CacheSourceColor => false;

        protected virtual void EncodeNormalPixels(Color32[] pixels) { }

        protected virtual void PostprocessSurfaceColor(Texture2D color, Texture2D source) { }

        protected virtual void ApplyIntrinsicColor(Texture2D color) { }

        protected virtual void OnSurfaceMaterialApplied(Material material) { }
        protected virtual void OnSurfaceMaterialRestored(Material material) { }
        protected virtual void OnSurfaceReset() { }

        protected virtual Texture2D BuildSurfaceNormal(Texture2D color, int depth, int uvSize, byte[] crackMask) =>
            CreateNormalFromColor(color, depth, uvSize, crackMask);

        private Texture2D CreateNormalFromColor(Texture2D source, int depth, int uvSize, byte[] crackMask)
        {
            int width = source.width, height = source.height;
            var colors = m_ColorBeforeCracks != null ? PixelBuffer.Copy(m_ColorBeforeCracks) : PixelBuffer.Read(source);
            bool useCrackMask = crackMask != null && m_StampedCrackNormals == null;
            var mask = useCrackMask ? new NativeArray<byte>(crackMask, Allocator.TempJob) : new NativeArray<byte>(1, Allocator.TempJob);
            var output = PixelBuffer.Allocate(colors.Length);
            Color32[] normals;
            try
            {
                TexturePerformance.Run(new NormalFromColorRowsJob
                {
                    Colors = colors.Pixels,
                    CrackMask = mask,
                    Normals = output.Pixels,
                    Width = width,
                    Height = height,
                    Relief = 0.025f * depth / 100f * uvSize / 100f,
                    CrackRelief = 0.008f * CrackDepth / 100f,
                    UseCrackMask = useCrackMask
                }, height);
                normals = output.Pixels.ToArray();
            }
            finally
            {
                colors.Dispose();
                mask.Dispose();
                output.Dispose();
            }
            ApplyAuthoredCrackNormals(normals, crackMask, CrackDepth);
            EncodeNormalPixels(normals);
            var result = new Texture2D(width, height, TextureFormat.RGBA32, true, true);
            result.SetPixels32(normals);
            TexturePerformance.ApplyWithMips(result, !KeepTileReadable);
            result.name = "Advanced Graphics Road Asphalt Normal";
            result.wrapMode = TextureWrapMode.Repeat;
            SurfaceTextureSampling.Apply(result);
            return result;
        }

        private byte[] AddCrackOverlay(Texture2D source)
        {
            int size = source.width;
            if (size != source.height)
                throw new InvalidDataException("Road asphalt detail texture must be square.");
            var pixels = PixelBuffer.Read(source);
            try
            {
                if (HasIndependentCrackControls) m_ColorBeforeCracks = pixels.Pixels.ToArray();
                var mask = new byte[pixels.Length];
                var random = new System.Random(73129 + m_CrackRandomness * 97);
                var customMask = m_CustomCracks ? LoadCrackMask() : null;
                bool custom = customMask != null;
                float density = custom ? (m_Tiling <= 1f ? m_Tiling * 0.25f : 0.25f + (m_Tiling - 1f) * 0.05f) : m_Tiling;
                int limit = GetType() == typeof(RoadAsphaltSystem) ? Setting.MaxRoadCrackCount * 2 : 800;
                int count = Math.Min(limit, Mathf.RoundToInt(m_CrackCount * density));
                if (custom && m_CrackCount > 0) count = Math.Max(1, count);
                if (count == 0) return mask;
                int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
                int rows = Mathf.CeilToInt((float)count / columns);
                float cellWidth = (float)size / columns;
                float cellHeight = (float)size / rows;
                float jitter = m_CrackRandomness / 100f;
                float scale = m_CrackSize / 100f;
                float radius = Math.Max(0.25f, scale * m_CrackWidth / 100f);
                if (custom && m_CustomCrackNormals != null)
                {
                    if (m_ColorBeforeCracks == null) m_ColorBeforeCracks = pixels.Pixels.ToArray();
                    m_StampedCrackNormals = new Color32[pixels.Length];
                }
                else if (custom) customMask = GetCrackWidthMask();
                int crackShiftX = Mathf.RoundToInt(size * m_CrackOffsetX / 100f);
                int crackShiftY = Mathf.RoundToInt(size * m_CrackOffsetY / 100f);
                float customAngleOffset = custom ? (float)(random.NextDouble() * Math.PI * 2.0) : 0f;
                for (int i = 0; i < count; i++)
                {
                    float x = ((i % columns) + 0.5f + ((float)random.NextDouble() - 0.5f) * jitter) * cellWidth + crackShiftX;
                    float y = ((i / columns) + 0.5f + ((float)random.NextDouble() - 0.5f) * jitter) * cellHeight + crackShiftY;
                    float angle = (float)(random.NextDouble() * Math.PI * 2.0) + m_CrackRotation * Mathf.Deg2Rad;
                    if (customMask != null)
                    {
                        // Stratify orientations so even a small number of patterns differ visibly.
                        angle = customAngleOffset + m_CrackRotation * Mathf.Deg2Rad + (i * 137.50776f + (float)random.NextDouble() * 45f * jitter) * Mathf.Deg2Rad;
                        float variation = 1f + ((float)random.NextDouble() - 0.5f) * 0.4f * jitter;
                        StampCrack(mask, size, customMask, x, y, angle, scale * variation, random.Next(2) == 0);
                        continue;
                    }
                    int segments = 8 + random.Next(6);
                    for (int segment = 0; segment < segments; segment++)
                    {
                        angle += ((float)random.NextDouble() - 0.5f) * (0.3f + 2f * jitter);
                        float length = (5f + (float)random.NextDouble() * 7f) * scale;
                        float nextX = x + Mathf.Cos(angle) * length;
                        float nextY = y + Mathf.Sin(angle) * length;
                        PaintCrack(mask, size, x, y, nextX, nextY, radius);
                        x = nextX;
                        y = nextY;
                    }
                }
                var nativeMask = new NativeArray<byte>(mask, Allocator.TempJob);
                try
                {
                    TexturePerformance.Run(new CrackShadeBlocksJob
                    {
                        Pixels = pixels.Pixels,
                        Mask = nativeMask,
                        Strength = GetType() == typeof(RoadAsphaltSystem) ? RoadCrackStrength(m_CrackOpacity) : m_CrackOpacity / 100f
                    }, CrackShadeBlocksJob.Blocks(pixels.Length));
                    nativeMask.CopyTo(mask);
                }
                finally { nativeMask.Dispose(); }
                // A view already wrote into the texture; BuildTextures uploads once at the end.
                if (!pixels.IsView) source.SetPixels32(pixels.Pixels.ToArray());
                return mask;
            }
            finally { pixels.Dispose(); }
        }

        private static float RoadCrackStrength(int opacity) => 1.5f * Mathf.Pow(opacity / 600f, 1.5f);

        private static void PaintCrack(byte[] mask, int size, float x0, float y0, float x1, float y1, float radius)
        {
            int steps = Math.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))));
            for (int step = 0; step <= steps; step++)
            {
                float t = (float)step / steps;
                int cx = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int cy = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                int reach = Mathf.CeilToInt(radius);
                for (int dy = -reach; dy <= reach; dy++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int distance = dx * dx + dy * dy;
                        if (distance > radius * radius) continue;
                        int px = ((cx + dx) % size + size) % size;
                        int py = ((cy + dy) % size + size) % size;
                        byte opacity = (byte)(distance == 0 ? 225 : 100);
                        int index = py * size + px;
                        if (mask[index] < opacity) mask[index] = opacity;
                    }
            }
        }

        protected Texture2D Transform(Texture2D source, bool linear, bool keepReadable,
            float? strengthOverride = null, int? resolutionOverride = null) =>
            TransformCore(source, linear, keepReadable, strengthOverride, resolutionOverride, true);

        // apply = false leaves the upload to the caller, so an edited texture is uploaded once.
        private Texture2D TransformCore(Texture2D source, bool linear, bool keepReadable,
            float? strengthOverride, int? resolutionOverride, bool apply)
        {
            float normalStrength = strengthOverride ?? AuthoredNormalStrength;
            int size = source.width;
            int outputSize = Math.Min(resolutionOverride ?? size, MaximumTileResolution);
            if (size != source.height) throw new InvalidDataException("Road asphalt detail texture must be square.");
            var texture = new Texture2D(outputSize, outputSize, TextureFormat.RGBA32, true, linear);
            try
            {
                var input = PixelBuffer.Read(source);
                var fallback = default(PixelBuffer);
                try
                {
                    bool direct = PixelBuffer.TryWrite(texture, out var output);
                    if (!direct)
                    {
                        fallback = PixelBuffer.Allocate(outputSize * outputSize);
                        output = fallback.Pixels;
                    }
                    TexturePerformance.Run(CreateTransformJob(input.Pixels, output, size, outputSize, linear, normalStrength), outputSize);
                    if (!direct) texture.SetPixels32(output.ToArray());
                }
                finally
                {
                    input.Dispose();
                    fallback.Dispose();
                }
                if (apply) TexturePerformance.ApplyWithMips(texture, !keepReadable);
                texture.name = "Advanced Graphics Road Asphalt " + (linear ? "Normal" : "Color");
                texture.wrapMode = TextureWrapMode.Repeat;
                SurfaceTextureSampling.Apply(texture);
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        private TransformRowsJob CreateTransformJob(NativeArray<Color32> input, NativeArray<Color32> output,
            int size, int outputSize, bool linear, float normalStrength)
        {
            float tiling = 1f;
            int rotation = TextureRotation;
            float angle = rotation * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
            if (!BlendTextureSeams && rotation % 90 == 0)
            {
                cosine = Mathf.Round(cosine);
                sine = Mathf.Round(sine);
            }
            return new TransformRowsJob
            {
                Input = input,
                Output = output,
                Size = size,
                OutputSize = outputSize,
                Rotation = rotation,
                ShiftX = m_OffsetX * size / 100f,
                ShiftY = m_OffsetY * size / 100f,
                Period = size * tiling * 100f / (BakeUvSizeIntoTexture ? m_UvSize * UvSizeMultiplier : 100f),
                SeamWidth = BlendTextureSeams ? outputSize / (float)Mathf.Max(1, SeamBlendDivisor) : 0f,
                SampleOffset = TextureSampleOffset,
                Cosine = cosine,
                Sine = sine,
                NormalStrength = normalStrength,
                Linear = linear
            };
        }

        private void RestoreMaterials()
        {
            foreach (var pair in m_Original)
            {
                var material = pair.Key;
                if (material == null) continue;
                if (material.GetTexture(pair.Value.ColorSlot) == m_Color)
                {
                    material.SetTexture(pair.Value.ColorSlot, pair.Value.Color);
                    material.SetTextureScale(pair.Value.ColorSlot, pair.Value.ColorScale);
                }
                if (pair.Value.NormalSlot != null && material.GetTexture(pair.Value.NormalSlot) == m_Normal)
                {
                    material.SetTexture(pair.Value.NormalSlot, pair.Value.Normal);
                    material.SetTextureScale(pair.Value.NormalSlot, pair.Value.NormalScale);
                }
                if (pair.Value.HasUvScale)
                    material.SetFloat(UvScaleSlot, pair.Value.UvScale);
                OnSurfaceMaterialRestored(material);
            }
            foreach (var pair in m_Blend)
            {
                var material = pair.Key;
                if (material == null) continue;
                if (pair.Value.Color != null && material.GetTexture(BlendColorSlot) == m_Color)
                    material.SetTexture(BlendColorSlot, pair.Value.Color);
                if (pair.Value.Normal != null && m_Normal != null && material.GetTexture(BlendNormalSlot) == m_Normal)
                    material.SetTexture(BlendNormalSlot, pair.Value.Normal);
                if (pair.Value.HasBlendParameters)
                    material.SetVector(BlendParametersSlot, pair.Value.BlendParameters);
            }
            RefreshDependentWorldspaceBindings();
        }

        // Replaces this surface's original textures where other net materials blend it in (game 1.7+).
        private void ApplySurfaceBlends(Material[] materials)
        {
            if (m_Original.Count == 0 || m_Color == null) return;
            var colors = new HashSet<Texture>();
            var normals = new HashSet<Texture>();
            foreach (var pair in m_Original)
            {
                if (pair.Value.ColorSlot != "_WorldspaceAlbedo") continue;
                if (pair.Value.Color != null) colors.Add(pair.Value.Color);
                if (pair.Value.Normal != null) normals.Add(pair.Value.Normal);
            }
            if (colors.Count == 0) return;
            var stale = new List<Material>();
            foreach (var pair in m_Blend)
                if (pair.Key == null) stale.Add(pair.Key);
            foreach (var material in stale) m_Blend.Remove(material);
            foreach (var material in materials)
            {
                if (material == null || material.shader == null || material.shader.name != "BH/NetCompositionMeshLitShader" ||
                    !material.HasProperty(BlendColorSlot)) continue;
                var color = material.GetTexture(BlendColorSlot);
                if (color == null) continue;
                bool known = m_Blend.TryGetValue(material, out var original);
                if (!colors.Contains(color) && !(known && color == m_Color)) continue;
                if (!known || original.Color != color && color != m_Color)
                {
                    var normal = material.HasProperty(BlendNormalSlot) ? material.GetTexture(BlendNormalSlot) : null;
                    original = new Original { Color = color, Normal = normals.Contains(normal) ? normal : null };
                    // y = UV scale of the blended surface (read by AddSurfaceBlend from _WorldspaceUVScale).
                    if (!BakeUvSizeIntoTexture && material.HasProperty(BlendParametersSlot))
                    {
                        original.HasBlendParameters = true;
                        original.BlendParameters = material.GetVector(BlendParametersSlot);
                    }
                    m_Blend[material] = original;
                }
                material.SetTexture(BlendColorSlot, m_Color);
                if (original.Normal != null)
                    material.SetTexture(BlendNormalSlot, m_Normal != null ? m_Normal : original.Normal);
                if (original.HasBlendParameters)
                {
                    var parameters = original.BlendParameters;
                    parameters.y = parameters.y * 100f / m_UvSize;
                    material.SetVector(BlendParametersSlot, parameters);
                }
            }
        }

        private void RefreshDependentWorldspaceBindings()
        {
            if (GetType() != typeof(RoadAsphaltSystem)) return;
            Mod.SidewalkAtlas?.RefreshWorldspaceBindings();
            Mod.AlleySidewalkAtlas?.RefreshWorldspaceBindings();
            Mod.ParkingRoadAtlas?.RefreshWorldspaceBindings();
        }

        private void DestroyTextures()
        {
            TexturePool.Release(m_Color, false);
            TexturePool.Release(m_Normal, true);
            m_Color = m_Normal = null;
            ColorRevision++;
            NormalRevision++;
            m_ColorBeforeFilter = null;
            m_FilterOnly = false;
        }

        public void RestoreNow()
        {
            CancelAsyncBuilds();
            DiscardStaged();
            m_NormalOnly = false;
            RestoreMaterials();
            m_Original.Clear();
            DestroyTextures();
            ClearSourceCache();
            DropOriginalReadback();
            DropSourceDecode();
            ClearCrackCache();
            ClearCustomNormal();
            m_ScanGate.Reset();
            OnSurfaceReset();
        }

        private void ClearSourceCache()
        {
            // Running builds may still read the cached source.
            if (m_CachedSourceColor != null) WaitForAsyncSourceReaders();
            if (m_CachedSourceColor != null) UnityEngine.Object.Destroy(m_CachedSourceColor);
            m_CachedSourceColor = null;
            m_CachedSourceLevel = -1;
        }
    }
}
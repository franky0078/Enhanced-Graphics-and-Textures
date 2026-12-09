using System;
using System.Collections.Generic;
using System.IO;
using Game;
using UnityEngine;

namespace Advanced_Graphics
{

    public partial class SidewalkRoadAtlasSystem : GameSystemBase
    {
        private const string ShaderName = "BH/NetCompositionMeshLitShader";
        private const string ColorSlot = "_BaseColorMap";
        private const string NormalSlot = "_NormalMap";
        private const string AlleyColorPrefix = "ParkingLane7_BaseColor_";
        private const string AlleyNormalPrefix = "ParkingLane7_Normal_";
        private const int X0 = 318, X1 = 759, Y0 = 0, Y1 = 2048;
        internal static bool RoadPatternValid;
        internal static float RoadPatternRepeatsV, RoadPatternShiftU, RoadPatternShiftV;
        protected virtual SidewalkSurfaceSystem Surface => Mod.Sidewalk;
        protected virtual bool IsAlleyAtlas => false;
        private string SurfaceLabel => IsAlleyAtlas ? "Alley sidewalk" : "RoadEU sidewalk";
        private readonly Dictionary<Texture, Texture2D> m_Readbacks = new Dictionary<Texture, Texture2D>();

        private struct Original
        {
            public Texture Color;
            public Texture Normal;
            public bool VirtualTexturing;
            public bool AlleyShoulder;
        }

        private readonly Dictionary<Material, Original> m_Materials = new Dictionary<Material, Original>();
        private readonly Dictionary<Texture, Texture2D> m_ColorCopies = new Dictionary<Texture, Texture2D>();
        private readonly Dictionary<(Texture, Texture), Texture2D> m_NormalCopies = new Dictionary<(Texture, Texture), Texture2D>();
        private Texture2D m_SourceColor, m_SourceNormal;
        private int m_SourceColorRevision, m_SourceNormalRevision;
        private bool m_Enabled, m_Diagnostic, m_BuiltDiagnostic, m_BuiltCustom, m_Dirty;
        private bool m_LoggedMissing;
        private int m_BuiltShiftU, m_BuiltShiftV;
        private bool UsesSidewalkShift => !IsAlleyAtlas && !(this is ParkingRoadAtlasSystem);
        // RoadEU asphalt columns (diagnostic red); lane seams show this base colour through the world-space asphalt.
        private const int AsphaltRight = 273;
        private int m_BuiltTint = 0xffffff, m_BuiltTintOpacity;
        private int CurrentShiftU => UsesSidewalkShift ? Mod.ActiveSetting?.SidewalkShiftU ?? 0 : 0;
        private int CurrentShiftV => UsesSidewalkShift ? Mod.ActiveSetting?.SidewalkShiftV ?? 0 : 0;
        private int m_CurbRevision;
        private int m_Frames;
        private readonly Dictionary<(Texture, Texture), Texture2D> m_KeptNormals = new Dictionary<(Texture, Texture), Texture2D>();
        private bool m_ChangeWaited;
        private bool m_AtlasResume;
        private bool m_RoadEuAtlasChanged;
        private readonly List<(Texture2D Texture, bool Linear)> m_RetiredAtlases = new List<(Texture2D Texture, bool Linear)>();
        private readonly HashSet<Texture> m_RetiredSet = new HashSet<Texture>();

        internal bool IsEnabled => m_Enabled;
        internal void NotifyRoadEuAtlasChanged() => m_RoadEuAtlasChanged = true;

        protected bool KeepOwnAtlasReadable => TexturePerformance.KeepAtlasReadable &&
            (EndcapScaleActive || (!IsAlleyAtlas && !(this is ParkingRoadAtlasSystem) &&
                Mod.AlleySidewalkAtlas != null && Mod.AlleySidewalkAtlas.IsEnabled));

        private void NotifyAlleyAtlas()
        {
            if (!IsAlleyAtlas && !(this is ParkingRoadAtlasSystem)) Mod.AlleySidewalkAtlas?.NotifyRoadEuAtlasChanged();
        }

        internal bool OwnsAppliedAtlas(Texture texture, bool normal)
        {
            if (texture == null) return false;
            if (normal)
            {
                foreach (var copy in m_NormalCopies.Values) if (copy == texture) return true;
            }
            else
            {
                foreach (var copy in m_ColorCopies.Values) if (copy == texture) return true;
            }
            return false;
        }

        internal Texture FindOriginalColorAtlas()
        {
            foreach (var entry in m_Materials.Values)
                if (entry.Color != null) return entry.Color;
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material == null || material.shader == null || material.shader.name != ShaderName ||
                    !material.HasProperty(ColorSlot)) continue;
                var color = material.GetTexture(ColorSlot);
                if (color != null && (IsAlleyAtlas
                    ? material.name != null && material.name.StartsWith("Batch (", StringComparison.Ordinal) &&
                        color.name.StartsWith(AlleyColorPrefix, StringComparison.Ordinal)
                    : SurfaceNames.StartsWithAny(color.name, SurfaceNames.RoadAtlasColor))) return color;
            }
            return null;
        }

        public void Configure(bool enabled, bool diagnostic)
        {
            diagnostic = diagnostic && Mod.DebugBackendEnabled;
            if (m_Enabled == enabled && m_Diagnostic == diagnostic) return;
            m_Enabled = enabled;
            m_Diagnostic = diagnostic;
            m_Dirty = true;
        }

        internal virtual void UpdateTextureSampling()
        {
            foreach (var texture in m_ColorCopies.Values) SurfaceTextureSampling.Apply(texture);
            foreach (var texture in m_NormalCopies.Values) SurfaceTextureSampling.Apply(texture);
            foreach (var texture in m_EndcapTextures.Values) SurfaceTextureSampling.Apply(texture);
        }

        protected override void OnUpdate()
        {
            using var ownTime = TexturePerformance.MeasureSystem(IsAlleyAtlas ? "Alley sidewalk atlas" : "RoadEU sidewalk atlas");
            TexturePool.Trim();
            ReleaseRetiredBuilds(false);
            TrackNetChanges();
            if (Mod.ActiveSetting?.HasPendingApply == true) return;
            bool scaleChanged = RefreshEndcapScale();
            bool curb = UsesSidewalkShift && CurbTexture.Active;
            bool curbChanged = UsesSidewalkShift && m_CurbRevision != CurbTexture.Revision;
            var color = m_Enabled ? Surface?.ActiveColorTexture : null;
            var normal = m_Enabled ? Surface?.ActiveNormalTexture : null;
            int colorRevision = Surface?.ColorRevision ?? 0, normalRevision = Surface?.NormalRevision ?? 0;
            bool colorSame = m_SourceColor == color && (color == null || m_SourceColorRevision == colorRevision);
            bool normalSame = m_SourceNormal == normal && (normal == null || m_SourceNormalRevision == normalRevision);
            int tint = UsesSidewalkShift ? Mod.RoadAsphalt?.ActiveFilterColor ?? 0xffffff : 0xffffff;
            int tintOpacity = UsesSidewalkShift ? Mod.RoadAsphalt?.ActiveFilterOpacity ?? 0 : 0;
            bool tintActive = TextureColorFilter.IsActive(tint, tintOpacity);
            if (!tintActive) { tint = 0xffffff; tintOpacity = 0; }
            bool tintChanged = tint != m_BuiltTint || tintOpacity != m_BuiltTintOpacity;
            bool tileChanged = curbChanged || tintChanged || !colorSame || !normalSame ||
                m_BuiltShiftU != CurrentShiftU || m_BuiltShiftV != CurrentShiftV;
            bool roadEuChanged = IsAlleyAtlas && m_RoadEuAtlasChanged;
            if (tileChanged && WaitForSourceBuilds(Surface)) return;
            if (tileChanged && !m_ChangeWaited) { m_ChangeWaited = true; return; }
            m_ChangeWaited = false;
            bool resume = m_AtlasResume;
            m_AtlasResume = false;
            if (resume && AtlasJobsRunning && !m_Dirty && !tileChanged && !scaleChanged && !roadEuChanged)
            {
                m_AtlasResume = true;
                return;
            }
            if (!m_Dirty && !tileChanged && !scaleChanged && !roadEuChanged && !resume && ++m_Frames < 120) return;
            m_Frames = 0;
            if (!ShouldRunPass(m_Dirty || tileChanged || scaleChanged || roadEuChanged || resume)) return;
            m_Dirty = false;
            m_RoadEuAtlasChanged = false;
            m_CurbRevision = CurbTexture.Revision;
            if (!m_Enabled && !curb && !tintActive)
            {
                m_BuiltTint = 0xffffff;
                m_BuiltTintOpacity = 0;
                RestoreNow();
                PassFinished(false);
                return;
            }


            bool customTexture = Surface?.UsesCustomTexture == true;
            if (color == null && !curb && !tintActive)
            {
                m_BuiltTint = 0xffffff;
                m_BuiltTintOpacity = 0;
                if (m_Materials.Count > 0) RestoreNow();
                PassFinished(false);
                return;
            }

            try
            {
                if (scaleChanged) RestoreIsolatedAlleyBatches();
                int shiftU = CurrentShiftU, shiftV = CurrentShiftV;
                if (curbChanged || tintChanged || !colorSame || !normalSame ||
                    m_BuiltDiagnostic != m_Diagnostic || m_BuiltCustom != customTexture ||
                    m_BuiltShiftU != shiftU || m_BuiltShiftV != shiftV || roadEuChanged)
                {
                    // The old colour may already be destroyed; Unity's != null would read it as never set.
                    bool hadSource = !ReferenceEquals(m_SourceColor, null);
                    bool colorOnly = m_NormalCopies.Count > 0 && hadSource && normalSame && !curbChanged &&
                        m_BuiltDiagnostic == m_Diagnostic && m_BuiltCustom == customTexture &&
                        m_BuiltShiftU == shiftU && m_BuiltShiftV == shiftV && !roadEuChanged;
                    bool soft = hadSource && m_BuiltDiagnostic == m_Diagnostic && !roadEuChanged;
                    if (TexturePerformance.LogTimings)
                        Mod.LogLater("[Timing] " + SurfaceLabel + " atlas refresh: colour only " + colorOnly + ", soft " + soft + " (normal source same " + normalSame +
                            ", curb changed " + curbChanged + ", shift same " + (m_BuiltShiftU == shiftU && m_BuiltShiftV == shiftV) + ", source set " + hadSource +
                            ", custom same " + (m_BuiltCustom == customTexture) + ", diagnostic same " + (m_BuiltDiagnostic == m_Diagnostic) + ", " + m_NormalCopies.Count + " normal atlases).");
                    if (soft) RetireAtlases(colorOnly);
                    else RestoreNow(false, colorOnly);
                    m_BuiltShiftU = shiftU;
                    m_BuiltShiftV = shiftV;
                    m_SourceColor = color;
                    m_SourceNormal = normal;
                    m_SourceColorRevision = colorRevision;
                    m_SourceNormalRevision = normalRevision;
                    m_BuiltDiagnostic = m_Diagnostic;
                    m_BuiltCustom = customTexture;
                    m_BuiltTint = tint;
                    m_BuiltTintOpacity = tintOpacity;
                    m_LoggedMissing = false;
                }

                int added = 0;
                int applied = 0;
                int virtualMaterials = 0;
                bool built = false;
                m_AlleyCurrentMaterialSources.Clear();
                foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (material == null || material.shader == null || material.shader.name != ShaderName ||
                        !material.HasProperty(ColorSlot)) continue;
                    if (material.name.StartsWith("Enhanced Graphics and Textures", StringComparison.Ordinal)) continue;
                    if (IsAlleyAtlas && m_Materials.TryGetValue(material, out var previous) &&
                        (material.GetTexture(ColorSlot) != previous.Color ||
                         (material.HasProperty(NormalSlot) && material.GetTexture(NormalSlot) != previous.Normal)))
                        m_Materials.Remove(material);
                    if (!m_Materials.TryGetValue(material, out var original))
                    {
                        Texture baseColor = material.GetTexture(ColorSlot);
                        if (baseColor == null) continue;
                        bool alleyShoulder = material.name != null &&
                            material.name.StartsWith("Batch (", StringComparison.Ordinal) &&
                            baseColor.name.StartsWith(AlleyColorPrefix, StringComparison.Ordinal);
                        bool roadEndAtlas = SurfaceNames.StartsWithAny(baseColor.name, SurfaceNames.RoadAtlasColor) ||
                            (IsAlleyAtlas && Mod.SidewalkAtlas?.OwnsAppliedAtlas(baseColor, false) == true);
                        if (IsAlleyAtlas ? !(alleyShoulder || roadEndAtlas) : !roadEndAtlas) continue;
                        Texture baseNormal = material.HasProperty(NormalSlot) ? material.GetTexture(NormalSlot) : null;
                        original = new Original
                        {
                            Color = baseColor,
                            AlleyShoulder = alleyShoulder,
                            VirtualTexturing = material.IsKeywordEnabled("ENABLE_VT"),
                            Normal = baseNormal != null && ((alleyShoulder
                                ? baseNormal.name.StartsWith(AlleyNormalPrefix, StringComparison.Ordinal)
                                : SurfaceNames.StartsWithAny(baseNormal.name, SurfaceNames.RoadAtlasNormal)) ||
                                (IsAlleyAtlas && Mod.SidewalkAtlas?.OwnsAppliedAtlas(baseNormal, true) == true))
                                ? baseNormal : null
                        };
                        m_Materials.Add(material, original);
                        added++;
                        if (alleyShoulder)
                            Mod.LogLater("Alley sidewalk matched: " + material.name + " | " + baseColor.name);
                    }

                    var entry = original;
                    if (!m_ColorCopies.TryGetValue(original.Color, out var colorCopy))
                    {
                        colorCopy = TakeAtlas((entry.Color, (Texture)null), built,
                            () => ScheduleAtlas(entry.Color, color, false, m_Diagnostic, customTexture, entry.AlleyShoulder, entry.Color),
                            () => BuildAtlas(entry.Color, color, false, m_Diagnostic, customTexture, entry.AlleyShoulder, entry.Color));
                        if (colorCopy == null) { m_AtlasResume = true; break; }
                        m_ColorCopies.Add(original.Color, colorCopy);
                        built = true;
                    }
                    Texture2D normalCopy = null;
                    if (!m_Diagnostic && (normal != null || (curb && CurbTexture.NeedsNormal)) && original.Normal != null)
                    {
                        if (!m_NormalCopies.TryGetValue((original.Normal, original.Color), out normalCopy))
                        {
                            if (m_KeptNormals.TryGetValue((original.Normal, original.Color), out normalCopy))
                                m_KeptNormals.Remove((original.Normal, original.Color));
                            else
                            {
                                normalCopy = TakeAtlas((entry.Normal, entry.Color), built,
                                    () => ScheduleAtlas(entry.Normal, normal, true, false, customTexture, entry.AlleyShoulder, entry.Color),
                                    () => BuildAtlas(entry.Normal, normal, true, false, customTexture, entry.AlleyShoulder, entry.Color));
                                if (normalCopy == null) { m_AtlasResume = true; break; }
                                built = true;
                            }
                            m_NormalCopies.Add((original.Normal, original.Color), normalCopy);
                        }
                    }
                    var currentColor = material.GetTexture(ColorSlot);
                    if (currentColor != original.Color && currentColor != colorCopy && !m_RetiredSet.Contains(currentColor)) continue;
                    var currentNormal = normalCopy != null ? material.GetTexture(NormalSlot) : null;
                    if (normalCopy != null && currentNormal != original.Normal && currentNormal != normalCopy &&
                        !m_RetiredSet.Contains(currentNormal)) continue;
                    if (IsAlleyAtlas)
                    {
                        PrepareIsolatedAlleyMaterial(material, colorCopy, normalCopy, original.VirtualTexturing);
                        continue;
                    }
                    if (EndcapScaleActive) PrepareIsolatedAlleyMaterial(material, colorCopy, normalCopy, original.VirtualTexturing);
                    material.SetTexture(ColorSlot, colorCopy);
                    if (normalCopy != null) material.SetTexture(NormalSlot, normalCopy);
                    if (original.VirtualTexturing) { material.DisableKeyword("ENABLE_VT"); virtualMaterials++; }
                    applied++;
                }
                if (m_AtlasResume) return;
                RetirePendingAtlas();
                ReleaseKeptNormals();
                if (IsAlleyAtlas) applied = ApplyIsolatedAlleyBatches();
                else if (EndcapScaleActive) ApplyIsolatedAlleyBatches(nodesOnly: true);
                ReleaseRetiredAtlases();
                string region = m_Diagnostic ? "color regions red/yellow/blue/cyan/magenta/green"
                    : (IsAlleyAtlas ? "ParkingLane7 atlas on isolated Alley batches" : "sidewalk region x=318..758");
                if (added > 0) NotifyAlleyAtlas();
                if (added > 0) Mod.LogLater($"{SurfaceLabel} atlas: {m_Materials.Count} matched materials ({added} new), {applied} applied, {virtualMaterials} switched from ENABLE_VT; {region}; source tile {color?.width ?? 0}x{color?.height ?? 0}.");
                if (m_Materials.Count == 0 && !m_LoggedMissing)
                {
                    m_LoggedMissing = true;
                    Mod.LogLater("RoadEU atlas diagnostic: 0 matching materials. Load a city and retry.");
                }
                PassFinished(m_Materials.Count == 0 || added > 0);
            }
            catch (Exception ex)
            {
                ResetScanGate();
                Mod.log.Error(ex, "RoadEU sidewalk atlas could not be applied.");
            }
        }

        private Texture2D BuildAtlas(Texture source, Texture overlay, bool linear, bool diagnostic,
            bool customTexture, bool alleyShoulder = false, Texture referenceColor = null)
        {
            if (source.width > 4096 || source.height > 4096)
                throw new InvalidOperationException("RoadEU atlas exceeds 4096 pixels per side.");

            var timer = TexturePerformance.StartTimer(SurfaceLabel + " atlas " + (linear ? "normal" : "color"));
            Texture2D cached;
            if (IsDirectlyReadable(source)) cached = (Texture2D)source;
            else if (!m_Readbacks.TryGetValue(source, out cached))
            {
                cached = Readback(source, linear);
                m_Readbacks.Add(source, cached);
                timer.Mark("atlas readback");
            }
            var detail = diagnostic ? null : overlay as Texture2D;
            bool destroyDetail = false;
            if (overlay != null && !diagnostic && (detail == null || !detail.isReadable))
            {
                detail = Readback(overlay, linear);
                destroyDetail = true;
                timer.Mark("tile readback");
            }
            var original = TexturePool.Get(cached.width, cached.height, linear, out bool reused);
            timer.Mark(reused ? "texture reused" : "texture new");
            try
            {
                int width = original.width, height = original.height;
                int left = diagnostic || alleyShoulder ? 0 : Mathf.RoundToInt(width * (X0 / 1024f));
                int right = diagnostic || alleyShoulder ? width : Mathf.RoundToInt(width * (X1 / 1024f));
                int bottom = diagnostic ? 0 : Mathf.RoundToInt(height * (1f - Y1 / 2048f));
                int top = diagnostic ? height : Mathf.RoundToInt(height * (1f - Y0 / 2048f));
                float referenceAspect = referenceColor != null
                    ? referenceColor.height / (float)referenceColor.width : 2f;
                float stripFraction = alleyShoulder ? 1f / 8f : (X1 - X0) / 1024f;
                float verticalRepeats = referenceAspect / stripFraction;
                if (customTexture && !diagnostic)
                    verticalRepeats = Mathf.Max(1, Mathf.RoundToInt(verticalRepeats));
                if (UsesSidewalkShift && !alleyShoulder && !linear)
                {
                    RoadPatternValid = !diagnostic && overlay != null;
                    RoadPatternRepeatsV = verticalRepeats;
                    RoadPatternShiftU = m_BuiltShiftU / 100f;
                    RoadPatternShiftV = m_BuiltShiftV / 100f;
                }
                var atlas = PixelBuffer.Read(cached);
                var tile = detail != null ? PixelBuffer.Read(detail) : PixelBuffer.Allocate(1);
                var copy = default(PixelBuffer);
                try
                {
                    bool direct = PixelBuffer.TryWrite(original, out var pixels);
                    if (!direct)
                    {
                        copy = PixelBuffer.Allocate(atlas.Length);
                        pixels = copy.Pixels;
                    }
                    pixels.CopyFrom(atlas.Pixels);
                    if (diagnostic || detail != null) TexturePerformance.Run(new SidewalkStripRowsJob
                    {
                        Pixels = pixels,
                        Tile = tile.Pixels,
                        Diagnostic = diagnostic,
                        AlleyShoulder = alleyShoulder,
                        Linear = linear,
                        Width = width,
                        Height = height,
                        Bottom = bottom,
                        Left = left,
                        Right = right,
                        TileWidth = detail != null ? detail.width : 1,
                        TileHeight = detail != null ? detail.height : 1,
                        OriginU = alleyShoulder ? 0f : X0 / 1024f,
                        ShiftU = alleyShoulder ? 0f : m_BuiltShiftU / 100f,
                        ShiftV = alleyShoulder ? 0f : m_BuiltShiftV / 100f,
                        StripFraction = stripFraction,
                        VerticalRepeats = verticalRepeats
                    }, Math.Max(0, top - bottom));
                    if (UsesSidewalkShift && !diagnostic)
                        CurbTexture.Paint(pixels, atlas.Pixels, width, height, 273, X0, 1024, linear, SidewalkJunctionMeshSystem.RoadVPerMetre);
                    if (UsesSidewalkShift && !diagnostic && !linear && !alleyShoulder && TextureColorFilter.IsActive(m_BuiltTint, m_BuiltTintOpacity))
                        TintAsphaltColumns(pixels, width, height, Mathf.RoundToInt(width * (AsphaltRight / 1024f)), m_BuiltTint, m_BuiltTintOpacity);
                    if (!direct) original.SetPixels32(pixels.ToArray());
                }
                finally
                {
                    atlas.Dispose();
                    tile.Dispose();
                    copy.Dispose();
                }
                timer.Mark("strip");
                TexturePerformance.ApplyWithMips(original, !KeepOwnAtlasReadable && !TexturePerformance.ReuseTextures, timer);
                timer.Mark("upload");
                string surface = alleyShoulder ? "Alley Sidewalk" : "RoadEU Sidewalk";
                original.name = diagnostic ? "Advanced Graphics " + surface + " Diagnostic" :
                    "Advanced Graphics " + surface + " " + (linear ? "Normal" : "Color");
                original.wrapMode = source.wrapMode;
                SurfaceTextureSampling.Apply(original);
                timer.Log(width + "x" + height);
                return original;
            }
            catch
            {
                UnityEngine.Object.Destroy(original);
                throw;
            }
            finally
            {
                if (destroyDetail && detail != null) UnityEngine.Object.Destroy(detail);
            }
        }

        // Same multiply as the asphalt tile, so lane seams keep the road colour.
        private static void TintAsphaltColumns(Unity.Collections.NativeArray<Color32> pixels, int width, int height, int right, int color, int opacity)
        {
            right = Mathf.Clamp(right, 0, width);
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < right; x++)
                    pixels[row + x] = TextureColorFilter.Apply(pixels[row + x], color, opacity);
            }
        }

        internal static Texture2D Readback(Texture source, bool linear, int maximumSize = 4096)
        {
            float scale = Mathf.Min(1f, maximumSize / (float)Mathf.Max(source.width, source.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            var target = RenderTexture.GetTemporary(width, height, 0,
                RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                UnityEngine.Graphics.Blit(source, target);
                RenderTexture.active = target;
                var copy = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                copy.Apply();
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        public void ExportAppliedAtlases(string folder)
        {
            if (!Mod.DebugBackendEnabled) return;
            var tile = Surface?.ActiveColorTexture;
            if (tile != null) SaveTexture(tile, Path.Combine(folder, "Sidewalk_ActiveTile.png"));
            var normalTile = Surface?.ActiveNormalTexture;
            if (normalTile != null) SaveTexture(normalTile, Path.Combine(folder, "Sidewalk_ActiveNormal.png"), true);
            foreach (var pair in m_Materials)
            {

                if (pair.Key == null || !m_ColorCopies.TryGetValue(pair.Value.Color, out var copy) ||
                    pair.Key.GetTexture(ColorSlot) != copy) continue;
                SaveTexture(copy, Path.Combine(folder, "RoadEU_AppliedSidewalk_Atlas.png"));
                if (pair.Value.Normal != null && m_NormalCopies.TryGetValue((pair.Value.Normal, pair.Value.Color), out var normalCopy) &&
                    pair.Key.GetTexture(NormalSlot) == normalCopy)
                {
                    SaveTexture(pair.Value.Normal, Path.Combine(folder, "RoadEU_OriginalNormal_Atlas.png"), true);
                    SaveTexture(normalCopy, Path.Combine(folder, "RoadEU_AppliedNormal_Atlas.png"), true);
                }
                Mod.log.Info("Sidewalk diagnostic: active tiles and applied RoadEU atlases exported to " + folder);
                return;
            }
            Mod.log.Info("Sidewalk diagnostic: active tile exported; no applied RoadEU atlas is currently bound to a material.");
        }

        private static void SaveTexture(Texture source, string path, bool linear = false)
        {
            var copy = Readback(source, linear);
            try { File.WriteAllBytes(path, copy.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(copy); }
        }

        private void ReleaseKeptNormals()
        {
            foreach (var copy in m_KeptNormals.Values) TexturePool.Release(copy, true);
            m_KeptNormals.Clear();
        }

        // Texture-only change: materials keep the old atlases until the new ones are set.
        private void RetireAtlases(bool keepNormals)
        {
            RetirePendingAtlas();
            ReleaseKeptNormals();
            foreach (var copy in m_ColorCopies.Values) Retire(copy, false);
            m_ColorCopies.Clear();
            if (!keepNormals)
            {
                foreach (var copy in m_NormalCopies.Values) Retire(copy, true);
                m_NormalCopies.Clear();
            }
            m_SourceColor = m_SourceNormal = null;
            PurgeStaleReadbacks();
            if (m_Materials.Count > 0) NotifyAlleyAtlas();
        }

        private void Retire(Texture2D texture, bool linear)
        {
            if (texture == null || !m_RetiredSet.Add(texture)) return;
            m_RetiredAtlases.Add((texture, linear));
        }

        private void ReleaseRetiredAtlases()
        {
            foreach (var item in m_RetiredAtlases) TexturePool.Release(item.Texture, item.Linear);
            m_RetiredAtlases.Clear();
            m_RetiredSet.Clear();
        }

        public void RestoreNow(bool releaseSources = true, bool keepNormals = false)
        {
            bool hadMaterials = m_Materials.Count > 0;
            RetirePendingAtlas();
            ReleaseKeptNormals();
            ResetScanGate();
            RestoreIsolatedAlleyBatches();
            foreach (var pair in m_Materials)
            {
                var material = pair.Key;
                if (material == null) continue;
                var appliedColor = material.GetTexture(ColorSlot);
                if ((m_ColorCopies.TryGetValue(pair.Value.Color, out var colorCopy) && appliedColor == colorCopy) ||
                    (appliedColor != null && m_RetiredSet.Contains(appliedColor)))
                {
                    material.SetTexture(ColorSlot, pair.Value.Color);
                    if (pair.Value.VirtualTexturing) material.EnableKeyword("ENABLE_VT");
                }
                var appliedNormal = pair.Value.Normal != null ? material.GetTexture(NormalSlot) : null;
                if (pair.Value.Normal != null && ((m_NormalCopies.TryGetValue((pair.Value.Normal, pair.Value.Color), out var normalCopy) &&
                    appliedNormal == normalCopy) || (appliedNormal != null && m_RetiredSet.Contains(appliedNormal))))
                    material.SetTexture(NormalSlot, pair.Value.Normal);
            }
            m_Materials.Clear();
            foreach (var copy in m_ColorCopies.Values) TexturePool.Release(copy, false);
            foreach (var pair in m_NormalCopies)
                if (keepNormals) m_KeptNormals[pair.Key] = pair.Value;
                else TexturePool.Release(pair.Value, true);
            m_ColorCopies.Clear();
            m_NormalCopies.Clear();
            ReleaseRetiredAtlases();
            m_SourceColor = m_SourceNormal = null;
            if (releaseSources)
            {
                CancelAtlasBuilds();
                foreach (var copy in m_Readbacks.Values) if (copy != null) UnityEngine.Object.Destroy(copy);
                m_Readbacks.Clear();
            }
            else PurgeStaleReadbacks();
            if (hadMaterials) NotifyAlleyAtlas();
        }

        private void PurgeStaleReadbacks()
        {
            List<Texture> stale = null;
            foreach (var pair in m_Readbacks)
            {
                if (pair.Key != null) continue;
                if (stale == null) stale = new List<Texture>();
                stale.Add(pair.Key);
            }
            if (stale == null) return;
            CancelAtlasBuilds();
            foreach (var key in stale)
            {
                var copy = m_Readbacks[key];
                if (copy != null) UnityEngine.Object.Destroy(copy);
                m_Readbacks.Remove(key);
            }
        }
    }
}
using System;
using System.Globalization;
using Game.Settings;

namespace Advanced_Graphics
{
    public sealed partial class Setting
    {
        // Each road surface mode owns both generated and custom crack settings.
        [SettingsUIHidden]
        public string RoadCrackModeProfiles { get; set; } = "";

        private bool m_UseCustomRoadCracks;
        private double[][] m_RoadCrackProfiles;

        private double[] ReadRoadCrackSliders() => new double[] {
            RoadCrackCount, RoadCrackSizePercent, RoadCrackWidthPercent,
            RoadCrackOpacityPercent, RoadCrackRandomnessPercent, RoadTextureTiling, RoadCrackDepthStrengthPercent, RoadCrackRotation, RoadCrackOffsetX, RoadCrackOffsetY };

        private void WriteRoadCrackSliders(double[] values)
        {
            RoadCrackCount = (int)values[0];
            RoadCrackSizePercent = (int)values[1];
            RoadCrackWidthPercent = (int)values[2];
            RoadCrackOpacityPercent = (int)values[3];
            RoadCrackRandomnessPercent = (int)values[4];
            RoadTextureTiling = (float)values[5];
            RoadCrackDepthStrengthPercent = (int)values[6];
            RoadCrackRotation = (int)values[7];
            RoadCrackOffsetX = (int)values[8];
            RoadCrackOffsetY = (int)values[9];
        }

        private void EnsureRoadCrackProfiles()
        {
            if (m_RoadCrackProfiles != null) return;
            var encoded = (RoadCrackModeProfiles ?? "").Split(';');
            var profiles = new double[6][];
            for (int mode = 0; mode < 3; mode++)
            for (int source = 0; source < 2; source++)
            {
                int slot = mode * 2 + source;
                var values = new double[] { 0, 100, 100, 100, 50, 1, 100, 0, 0, 0 };
                // Seed generated cracks from existing surface-mode profiles on upgrade.
                if (source == 0 && m_TextureModeProfiles[0] != null)
                    Array.Copy(m_TextureModeProfiles[0][mode], 5, values, 0, 6);
                if (encoded.Length == profiles.Length)
                {
                    var parts = encoded[slot].Split(',');
                    var parsed = (double[])values.Clone();
                    // Preserve older profiles; missing depth, rotation and offsets retain defaults.
                    bool valid = (parts.Length >= 6 && parts.Length <= 8) || parts.Length == parsed.Length;
                    for (int i = 0; valid && i < parts.Length; i++)
                        valid = double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed[i]) &&
                            !double.IsNaN(parsed[i]) && !double.IsInfinity(parsed[i]) &&
                            (i >= 8 ? parsed[i] >= 0 && parsed[i] <= MaxTextureUvOffset :
                             i == 7 ? parsed[i] >= 0 && parsed[i] <= 360 :
                             i == 6 ? parsed[i] >= 0 && parsed[i] <= MaxTextureDepthStrength :
                                IsValidTextureSlider(0, i + 5, parsed[i]));
                    if (valid) values = parsed;
                }
                profiles[slot] = values;
            }
            // Preserve the currently visible settings, including an already active custom PNG.
            profiles[RoadAsphaltDetail * 2 + (m_UseCustomRoadCracks ? 1 : 0)] = ReadRoadCrackSliders();
            m_RoadCrackProfiles = profiles;
        }

        private void CaptureRoadCrackProfile()
        {
            EnsureRoadCrackProfiles();
            m_RoadCrackProfiles[RoadAsphaltDetail * 2 + (m_UseCustomRoadCracks ? 1 : 0)] = ReadRoadCrackSliders();
            RoadCrackModeProfiles = SerializeTextureProfiles(m_RoadCrackProfiles);
        }

        private void SwitchRoadCrackSource(bool custom)
        {
            if (m_UseCustomRoadCracks == custom) return;
            if (m_TextureModeProfilesReady)
            {
                CaptureRoadCrackProfile();
                WriteRoadCrackSliders(m_RoadCrackProfiles[RoadAsphaltDetail * 2 + (custom ? 1 : 0)]);
            }
            m_UseCustomRoadCracks = custom;
        }

        // These strings are saved by the game's existing settings serializer.
        [SettingsUIHidden]
        public string RoadAsphaltModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public string SidewalkModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public string AlleySidewalkModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public string RoadGravelModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public string GravelShoulderModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public string RailGravelModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public string GrassModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public string FootpathModeProfiles { get; set; } = "";

        [SettingsUIHidden]
        public bool SidewalkConcretePresetApplied { get; set; }

        // Apply the new generated preset once; subsequent user changes remain authoritative.
        private void InitializeSidewalkConcretePreset()
        {
            if (SidewalkConcretePresetApplied) return;
            m_TextureModeProfiles[1][1] = DefaultTextureSliders(1, 1);
            if (SidewalkDetail != 1) return;
            WriteTextureSliders(1, m_TextureModeProfiles[1][1]);
            SidewalkConcretePresetApplied = true;
        }

        private const int CurbSurface = 8;
        private const int HarborSurface = 9;
        private const int HarborSidewalkSurface = 10;
        // Filter profiles have no curb slot, so the harbor filters use indices 8 and 9.
        private const int HarborFilter = 8;
        private const int HarborSidewalkFilter = 9;
        private static int FilterIndex(int surface) => surface == HarborSurface ? HarborFilter : surface == HarborSidewalkSurface ? HarborSidewalkFilter : surface;
        [SettingsUIHidden] public string CurbModeProfiles { get; set; } = "";

        private bool m_TextureModeProfilesReady;
        private readonly double[][][] m_TextureModeProfiles = new double[HarborSidewalkSurface + 1][][];

        // Called after LoadSettings and existing setting migrations.
        internal void InitializeTextureModeProfiles()
        {
            MigrateRailCrossingUv();
            for (int surface = 0; surface < m_TextureModeProfiles.Length; surface++) EnsureTextureModeProfiles(surface);
            EnsureRoadCrackProfiles();
            m_TextureModeProfilesReady = true;
            InitializeSidewalkConcretePreset();
            InitializeFilterModeProfiles();
            CaptureTextureModeProfiles();
        }

        private bool m_RestoringTextureMode;

        private void SwitchTextureMode(int surface, ref int currentMode, int nextMode)
        {
            nextMode = Math.Max(0, Math.Min(2, nextMode));
            if (m_RestoringTextureMode || currentMode == nextMode) return;
            CaptureFilterModeProfiles();
            if (surface == 0 && m_TextureModeProfilesReady) CaptureRoadCrackProfile();
            bool ready = m_TextureModeProfilesReady && m_TextureModeProfiles[surface] != null;
            if (ready) m_TextureModeProfiles[surface][currentMode] = ReadTextureSliders(surface);
            currentMode = nextMode;
            m_RestoringTextureMode = true;
            try
            {
                if (ready) WriteTextureSliders(surface, m_TextureModeProfiles[surface][nextMode]);
                if (surface != CurbSurface) RestoreFilterModeProfile(FilterIndex(surface), nextMode);
                if (surface == 1 && ready) InitializeSidewalkConcretePreset();
                if (surface == 0 && ready)
                    WriteRoadCrackSliders(m_RoadCrackProfiles[nextMode * 2 + (m_UseCustomRoadCracks ? 1 : 0)]);
            }
            finally { m_RestoringTextureMode = false; }
            CaptureFilterModeProfiles();
            if (ready) SetSerializedProfiles(surface, SerializeTextureProfiles(m_TextureModeProfiles[surface]));
        }

        private void CaptureTextureModeProfiles()
        {
            if (!m_TextureModeProfilesReady || m_RestoringTextureMode) return;
            CaptureFilterModeProfiles();
            CaptureRoadCrackProfile();
            for (int surface = 0; surface < m_TextureModeProfiles.Length; surface++)
            {
                EnsureTextureModeProfiles(surface);
                m_TextureModeProfiles[surface][GetTextureMode(surface)] = ReadTextureSliders(surface);
                SetSerializedProfiles(surface, SerializeTextureProfiles(m_TextureModeProfiles[surface]));
            }
        }

        private void EnsureTextureModeProfiles(int surface)
        {
            if (m_TextureModeProfiles[surface] != null) return;
            var encoded = (GetSerializedProfiles(surface) ?? "").Split(';');
            var profiles = new double[3][];
            bool savedCurrentShift = false;
            for (int mode = 0; mode < 3; mode++)
            {
                profiles[mode] = DefaultTextureSliders(surface, mode);
                if (encoded.Length != 3) continue;
                var values = encoded[mode].Split(',');
                if (values.Length != profiles[mode].Length && !(surface == 0 && (values.Length == 11 || values.Length == 12)) &&
                    !(surface == 1 && (values.Length == 11 || values.Length == 13 || values.Length == 15)) &&
                    !(surface == 2 && values.Length == 11) && !(surface == CurbSurface && (values.Length == 8 || values.Length == 9))) continue;
                var parsed = DefaultTextureSliders(surface, mode);
                bool valid = true;
                for (int i = 0; i < values.Length; i++)
                {
                    if (!double.TryParse(values[i], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed[i]) ||
                        double.IsNaN(parsed[i]) || double.IsInfinity(parsed[i]) ||
                        !IsValidTextureSlider(surface, i, parsed[i]))
                    { valid = false; break; }
                }
                if (valid)
                {
                    profiles[mode] = parsed;
                    if (surface == 1 && mode == GetTextureMode(surface) && values.Length >= 15)
                        savedCurrentShift = true;
                }
            }
            int currentMode = GetTextureMode(surface);
            var live = ReadTextureSliders(surface);
            if (savedCurrentShift)
            {
                SidewalkShiftU = (int)profiles[currentMode][13];
                SidewalkShiftV = (int)profiles[currentMode][14];
                live[13] = SidewalkShiftU;
                live[14] = SidewalkShiftV;
            }
            if (surface == CurbSurface && string.IsNullOrEmpty(CurbModeProfiles))
                for (int mode = 0; mode < 3; mode++) profiles[mode] = (double[])live.Clone();
            profiles[currentMode] = live;
            m_TextureModeProfiles[surface] = profiles;
        }

        private static bool IsValidTextureSlider(int surface, int index, double value)
        {
            if (surface == CurbSurface)
            {
                if (value != Math.Truncate(value)) return false;
                switch (index)
                {
                    case 0: return value >= 10 && value <= MaxTextureUvSize;
                    case 1: return value >= 0 && value <= MaxTextureDepthStrength;
                    case 2: case 3: return value >= -100 && value <= 100;
                    case 4: return value >= 0 && value <= 360;
                    case 5: return value >= 0 && value <= 0xffffff;
                    case 6: return value >= 0 && value <= 100;
                    case 7: return value == 0 || value == 1;
                    case 8: return value >= 0 && value <= 500;
                    case 9: return value >= 0 && value <= 100;
                    default: return false;
                }
            }
            int crackStart = surface == 1 ? 15 : surface == 2 ? 11 : -1;
            if (crackStart >= 0 && index >= crackStart)
            {
                int field = index - crackStart;
                return value >= 0 && (field == 0 ? value <= MaxTextureDepthStrength :
                    field == 1 ? value <= 360 : field <= 3 && value <= MaxTextureUvOffset);
            }
            switch (index)
            {
                case 0: return value >= (surface == 7 || surface == 1 || surface == HarborSurface || surface == HarborSidewalkSurface ? 10 : 50) && value <= MaxTextureUvSize;
                case 1: return value >= 0 && value <= MaxTextureDepthStrength;
                case 2: case 3: return value >= 0 && value <= MaxTextureUvOffset;
                case 9: return value >= 0 && value <= 100;
                case 4: return value >= 0 && value <= 360;
                case 5: return value >= 0 && value <= (surface == 0 ? MaxRoadCrackCount : 400);
                case 6: return value >= 25 && value <= (surface == 0 ? MaxRoadCrackSize : 600);
                case 7: return value >= 25 && value <= (surface == 0 ? MaxRoadCrackWidth : 400);
                case 8: return value >= 0 && value <= (surface == 0 ? MaxRoadCrackOpacity : 200);
                case 12: return (surface == 0 && value >= 0 && value <= 8) || (surface == 1 && value >= 0.1 && value <= 8);
                case 10: case 11: return value >= 0.1 && value <= 8;
                case 13: case 14: return surface == 1 && value >= 0 && value <= 100;
                default: return false;
            }
        }

        private static double[] DefaultTextureSliders(int surface, int mode) => surface == CurbSurface
            ? new double[] { 100, 100, 0, 0, 0, 0xffffff, 100, 0, 0, 100 }
            : surface == 5 && mode == 1
            ? new double[] { 150, 200, 0, 10, 53 }
            : surface == HarborSidewalkSurface && mode == 1
            ? new double[] { 100, 200, 0, 0, 0 }
            : surface == 3 || surface == 6
            ? new double[] { DefaultScaledUvSize, 0, 0, 0, 0 }
            : surface == 1 && mode == 1
            ? new double[] { 100, 200, 0, 0, 40, 0, 100, 100, 100, 50, 1, 1, 1, 0, 0, 100, 0, 0, 0 }
            : surface == 0
            ? new double[] { 100, 0, 0, 0, 0, 0, 100, 100, 100, 50, 1, 1, 1 }
            : surface == 1
            ? new double[] { 100, 0, 0, 0, 0, 0, 100, 100, 100, 50, 1, 1, 1, 0, 0, 100, 0, 0, 0 }
            : surface < 3
            ? new double[] { 100, 0, 0, 0, 0, 0, 100, 100, 100, 50, 1, 100, 0, 0, 0 }
            : new double[] { 100, 0, 0, 0, 0 };

        private static string SerializeTextureProfiles(double[][] profiles)
        {
            var modes = new string[profiles.Length];
            for (int mode = 0; mode < profiles.Length; mode++)
            {
                var values = new string[profiles[mode].Length];
                for (int i = 0; i < values.Length; i++)
                    values[i] = profiles[mode][i].ToString("R", CultureInfo.InvariantCulture);
                modes[mode] = string.Join(",", values);
            }
            return string.Join(";", modes);
        }

        private void ClearTextureModeProfiles(int surface)
        {
            if (surface != CurbSurface) ClearFilterModeProfiles(FilterIndex(surface));
            if (surface == 1) SidewalkConcretePresetApplied = false;
            if (surface == 0)
            {
                m_RoadCrackProfiles = null;
                RoadCrackModeProfiles = "";
            }
            m_TextureModeProfiles[surface] = null;
            SetSerializedProfiles(surface, "");
        }

        private void ClearAllTextureModeProfiles()
        {
            for (int surface = 0; surface < m_TextureModeProfiles.Length; surface++) ClearTextureModeProfiles(surface);
        }

        private int GetTextureMode(int surface)
        {
            switch (surface)
            {
                case 0: return RoadAsphaltDetail;
                case 1: return SidewalkDetail;
                case 2: return AlleySidewalkDetail;
                case 3: return RoadGravelDetail;
                case 4: return GravelShoulderDetail;
                case 5: return RailGravelDetail;
                case 6: return GrassDetail;
                case 7: return FootpathDetail;
                case HarborSurface: return HarborDetail;
                case HarborSidewalkSurface: return HarborSidewalkDetail;
                case CurbSurface: return CurbMode;
                default: throw new ArgumentOutOfRangeException(nameof(surface));
            }
        }

        private string GetSerializedProfiles(int surface)
        {
            switch (surface)
            {
                case 0: return RoadAsphaltModeProfiles;
                case 1: return SidewalkModeProfiles;
                case 2: return AlleySidewalkModeProfiles;
                case 3: return RoadGravelModeProfiles;
                case 4: return GravelShoulderModeProfiles;
                case 5: return RailGravelModeProfiles;
                case 6: return GrassModeProfiles;
                case 7: return FootpathModeProfiles;
                case HarborSurface: return HarborModeProfiles;
                case HarborSidewalkSurface: return HarborSidewalkModeProfiles;
                case CurbSurface: return CurbModeProfiles;
                default: throw new ArgumentOutOfRangeException(nameof(surface));
            }
        }

        private void SetSerializedProfiles(int surface, string value)
        {
            switch (surface)
            {
                case 0: RoadAsphaltModeProfiles = value; break;
                case 1: SidewalkModeProfiles = value; break;
                case 2: AlleySidewalkModeProfiles = value; break;
                case 3: RoadGravelModeProfiles = value; break;
                case 4: GravelShoulderModeProfiles = value; break;
                case 5: RailGravelModeProfiles = value; break;
                case 6: GrassModeProfiles = value; break;
                case 7: FootpathModeProfiles = value; break;
                case HarborSurface: HarborModeProfiles = value; break;
                case HarborSidewalkSurface: HarborSidewalkModeProfiles = value; break;
                case CurbSurface: CurbModeProfiles = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(surface));
            }
        }

        private double[] ReadTextureSliders(int surface)
        {
            switch (surface)
            {
                case 0: return new double[] { RoadUvSizePercent, RoadDepthStrengthPercent, RoadUvOffsetX, RoadUvOffsetY, RoadUvRotation, RoadCrackCount, RoadCrackSizePercent, RoadCrackWidthPercent, RoadCrackOpacityPercent, RoadCrackRandomnessPercent, RoadTextureTiling, ParkingTextureScaleFactor, ParkingDepthStrengthFactor };
                case 1: return new double[] { SidewalkUvSizePercent, SidewalkDepthStrengthPercent, SidewalkUvOffsetX, SidewalkUvOffsetY, SidewalkUvRotation, SidewalkCrackCount, SidewalkCrackSizePercent, SidewalkCrackWidthPercent, SidewalkCrackOpacityPercent, SidewalkCrackRandomnessPercent, SidewalkTextureTiling, ParkingSidewalkScaleU, ParkingSidewalkScaleV, SidewalkShiftU, SidewalkShiftV, SidewalkCrackDepthStrengthPercent, SidewalkCrackRotation, SidewalkCrackOffsetX, SidewalkCrackOffsetY };
                case 2: return new double[] { AlleySidewalkUvSizePercent, AlleySidewalkDepthStrengthPercent, AlleySidewalkUvOffsetX, AlleySidewalkUvOffsetY, AlleySidewalkUvRotation, AlleySidewalkCrackCount, AlleySidewalkCrackSizePercent, AlleySidewalkCrackWidthPercent, AlleySidewalkCrackOpacityPercent, AlleySidewalkCrackRandomnessPercent, AlleySidewalkTextureTiling, AlleySidewalkCrackDepthStrengthPercent, AlleySidewalkCrackRotation, AlleySidewalkCrackOffsetX, AlleySidewalkCrackOffsetY };
                case 3: return new double[] { RoadGravelUvSizePercent, RoadGravelDepthStrengthPercent, RoadGravelUvOffsetX, RoadGravelUvOffsetY, RoadGravelUvRotation };
                case 4: return new double[] { GravelShoulderUvSizePercent, GravelShoulderDepthStrengthPercent, GravelShoulderUvOffsetX, GravelShoulderUvOffsetY, GravelShoulderUvRotation };
                case 5: return new double[] { RailGravelUvSizePercent, RailGravelDepthStrengthPercent, RailGravelUvOffsetX, RailGravelUvOffsetY, RailGravelUvRotation };
                case 6: return new double[] { GrassUvSizePercent, GrassDepthStrengthPercent, GrassUvOffsetX, GrassUvOffsetY, GrassUvRotation };
                case 7: return new double[] { FootpathUvSizePercent, FootpathDepthStrengthPercent, FootpathUvOffsetX, FootpathUvOffsetY, FootpathUvRotation };
                case HarborSurface: return new double[] { HarborUvSizePercent, HarborDepthStrengthPercent, HarborUvOffsetX, HarborUvOffsetY, HarborUvRotation };
                case HarborSidewalkSurface: return new double[] { HarborSidewalkUvSizePercent, HarborSidewalkDepthStrengthPercent, HarborSidewalkUvOffsetX, HarborSidewalkUvOffsetY, HarborSidewalkUvRotation };
                case CurbSurface: return new double[] { CurbSize, CurbDepth, CurbOffsetX, CurbOffsetY, CurbRotation, CurbColor, CurbOpacity, UseCurbNormalMap ? 1 : 0, CurbJointSpacing, CurbJointOpacity };
                default: throw new ArgumentOutOfRangeException(nameof(surface));
            }
        }

        private void WriteTextureSliders(int surface, double[] values)
        {
            switch (surface)
            {
                case 0:
                    RoadUvSizePercent = (int)values[0];
                    RoadDepthStrengthPercent = (int)values[1];
                    RoadUvOffsetX = (int)values[2];
                    RoadUvOffsetY = (int)values[3];
                    RoadUvRotation = (int)values[4];
                    RoadCrackCount = (int)values[5];
                    RoadCrackSizePercent = (int)values[6];
                    RoadCrackWidthPercent = (int)values[7];
                    RoadCrackOpacityPercent = (int)values[8];
                    RoadCrackRandomnessPercent = (int)values[9];
                    RoadTextureTiling = (float)values[10];
                    ParkingTextureScaleFactor = (float)values[11];
                    ParkingDepthStrengthFactor = (float)values[12];
                    break;
                case 1:
                    SidewalkUvSizePercent = (int)values[0];
                    SidewalkDepthStrengthPercent = (int)values[1];
                    SidewalkUvOffsetX = (int)values[2];
                    SidewalkUvOffsetY = (int)values[3];
                    SidewalkUvRotation = (int)values[4];
                    SidewalkCrackCount = (int)values[5];
                    SidewalkCrackSizePercent = (int)values[6];
                    SidewalkCrackWidthPercent = (int)values[7];
                    SidewalkCrackOpacityPercent = (int)values[8];
                    SidewalkCrackRandomnessPercent = (int)values[9];
                    SidewalkTextureTiling = (float)values[10];
                    ParkingSidewalkScaleU = (float)values[11];
                    ParkingSidewalkScaleV = (float)values[12];
                    SidewalkShiftU = (int)values[13];
                    SidewalkShiftV = (int)values[14];
                    SidewalkCrackDepthStrengthPercent = (int)values[15];
                    SidewalkCrackRotation = (int)values[16];
                    SidewalkCrackOffsetX = (int)values[17];
                    SidewalkCrackOffsetY = (int)values[18];
                    break;
                case 2:
                    AlleySidewalkUvSizePercent = (int)values[0];
                    AlleySidewalkDepthStrengthPercent = (int)values[1];
                    AlleySidewalkUvOffsetX = (int)values[2];
                    AlleySidewalkUvOffsetY = (int)values[3];
                    AlleySidewalkUvRotation = (int)values[4];
                    AlleySidewalkCrackCount = (int)values[5];
                    AlleySidewalkCrackSizePercent = (int)values[6];
                    AlleySidewalkCrackWidthPercent = (int)values[7];
                    AlleySidewalkCrackOpacityPercent = (int)values[8];
                    AlleySidewalkCrackRandomnessPercent = (int)values[9];
                    AlleySidewalkTextureTiling = (float)values[10];
                    AlleySidewalkCrackDepthStrengthPercent = (int)values[11];
                    AlleySidewalkCrackRotation = (int)values[12];
                    AlleySidewalkCrackOffsetX = (int)values[13];
                    AlleySidewalkCrackOffsetY = (int)values[14];
                    break;
                case 3:
                    RoadGravelUvSizePercent = (int)values[0];
                    RoadGravelDepthStrengthPercent = (int)values[1];
                    RoadGravelUvOffsetX = (int)values[2];
                    RoadGravelUvOffsetY = (int)values[3];
                    RoadGravelUvRotation = (int)values[4];
                    break;
                case 4:
                    GravelShoulderUvSizePercent = (int)values[0];
                    GravelShoulderDepthStrengthPercent = (int)values[1];
                    GravelShoulderUvOffsetX = (int)values[2];
                    GravelShoulderUvOffsetY = (int)values[3];
                    GravelShoulderUvRotation = (int)values[4];
                    break;
                case 5:
                    RailGravelUvSizePercent = (int)values[0];
                    RailGravelDepthStrengthPercent = (int)values[1];
                    RailGravelUvOffsetX = (int)values[2];
                    RailGravelUvOffsetY = (int)values[3];
                    RailGravelUvRotation = (int)values[4];
                    break;
                case 6:
                    GrassUvSizePercent = (int)values[0];
                    GrassDepthStrengthPercent = (int)values[1];
                    GrassUvOffsetX = (int)values[2];
                    GrassUvOffsetY = (int)values[3];
                    GrassUvRotation = (int)values[4];
                    break;
                case CurbSurface:
                    CurbSize = (int)values[0];
                    CurbDepth = (int)values[1];
                    CurbOffsetX = (int)values[2];
                    CurbOffsetY = (int)values[3];
                    CurbRotation = (int)values[4];
                    CurbColor = (int)values[5];
                    CurbOpacity = (int)values[6];
                    UseCurbNormalMap = values[7] != 0;
                    CurbJointSpacing = (int)values[8];
                    CurbJointOpacity = (int)values[9];
                    break;
                case 7:
                    FootpathUvSizePercent = (int)values[0];
                    FootpathDepthStrengthPercent = (int)values[1];
                    FootpathUvOffsetX = (int)values[2];
                    FootpathUvOffsetY = (int)values[3];
                    FootpathUvRotation = (int)values[4];
                    break;
                case HarborSurface:
                    HarborUvSizePercent = (int)values[0];
                    HarborDepthStrengthPercent = (int)values[1];
                    HarborUvOffsetX = (int)values[2];
                    HarborUvOffsetY = (int)values[3];
                    HarborUvRotation = (int)values[4];
                    break;
                case HarborSidewalkSurface:
                    HarborSidewalkUvSizePercent = (int)values[0];
                    HarborSidewalkDepthStrengthPercent = (int)values[1];
                    HarborSidewalkUvOffsetX = (int)values[2];
                    HarborSidewalkUvOffsetY = (int)values[3];
                    HarborSidewalkUvRotation = (int)values[4];
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(surface));
            }
        }
    }
}






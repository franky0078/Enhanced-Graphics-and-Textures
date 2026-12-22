using System;
using System.Globalization;
using System.Text;
using Colossal.IO.AssetDatabase;
using Colossal.UI.Binding;
using Game;
using Game.UI;

namespace Advanced_Graphics
{
    public partial class GraphicsPanelUISystem : UISystemBase
    {
        private const string Group = "Advanced_Graphics";
        private const float StateInterval = 0.1f, MaxStateInterval = 1f;
        private string m_State = "{}";
        private bool m_SavePending;
        private float m_SaveAt, m_StateAt, m_Interval = StateInterval;
        // One builder for every state; the JSON is only turned into a string when it changed.
        private static readonly StringBuilder s_Json = new StringBuilder(8192);
        private static float[] s_FloatValues = new float[64];
        private static string[] s_FloatTexts = new string[64];
        private static int s_FloatIndex;

        public override GameMode gameMode => GameMode.GameOrEditor;

        protected override void OnCreate()
        {
            base.OnCreate();
            AddUpdateBinding(new GetterValueBinding<string>(Group, "graphicsSettings", () => m_State));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "luminaNumberFix",
                () => Mod.ActiveSetting?.LuminaNumberFix ?? false));
            AddBinding(new TriggerBinding<string>(Group, "setGraphicsSetting", ChangeSetting));
            AddBinding(new TriggerBinding<string>(Group, "setGraphicsWindowPosition", ChangePosition));
        }

        protected override void OnUpdate()
        {
            using var ownTime = TexturePerformance.MeasureSystem("Graphics panel UI");
            float now = UnityEngine.Time.unscaledTime;
            if (now >= m_StateAt)
            {
                var settings = Mod.ActiveSetting;
                // Refresh game values before publishing the panel state, independently of camera updates.
                if (settings?.SyncGraphicsFromGame() == true) QueueSave();
                var state = BuildState(settings, m_State);
                // An unchanged state slows polling down to 1 s; any change returns to 0.1 s.
                m_Interval = ReferenceEquals(state, m_State) ? Math.Min(MaxStateInterval, m_Interval * 2f) : StateInterval;
                m_State = state;
                m_StateAt = now + m_Interval;
            }
            base.OnUpdate();
            if (m_SavePending && UnityEngine.Time.unscaledTime >= m_SaveAt) SavePending();
        }

        protected override void OnDestroy()
        {
            if (m_SavePending) SavePending();
            base.OnDestroy();
        }

        private void SavePending()
        {
            m_SavePending = false;
            try { _ = AssetDatabase.global.SaveSettings(); }
            catch (Exception ex) { Mod.log.Error(ex, "Graphics panel settings could not be saved."); }
        }

        private void QueueSave()
        {
            m_SavePending = true;
            m_SaveAt = UnityEngine.Time.unscaledTime + 0.6f;
        }

        private void ChangePosition(string request)
        {
            var s = Mod.ActiveSetting;
            if (s == null || string.IsNullOrEmpty(request)) return;
            var parts = request.Split(':');
            if (parts.Length != 2 || !TryNumber(parts[0], out float x) || !TryNumber(parts[1], out float y) ||
                x < 0 || y < 0 || x > 100000 || y > 100000) return;
            s.GraphicsWindowX = x;
            s.GraphicsWindowY = y;
            PollSoon();
            QueueSave();
        }

        private void PollSoon()
        {
            m_Interval = StateInterval;
            m_StateAt = UnityEngine.Time.unscaledTime + StateInterval;
        }

        private void ChangeSetting(string request)
        {
            var s = Mod.ActiveSetting;
            if (s == null || string.IsNullOrEmpty(request)) return;
            int separator = request.IndexOf(':');
            if (separator <= 0) return;
            string key = request.Substring(0, separator);
            string input = request.Substring(separator + 1);
            if (key == "OpenTireTrackFolder")
            {
                s.OpenTireTrackFolder = true;
                return;
            }
            if (key == "ReloadTireTracks")
            {
                s.ReloadTireTracks = true;
                return;
            }
            if (key == "reset")
            {
                if (input == "all")
                {
                    foreach (var name in ResetKeys) ResetValue(s, name);
                }
                else if (input == "wear")
                {
                    foreach (var name in WearKeys) ResetValue(s, name);
                }
                else if (input == "gravelWear")
                {
                    foreach (var name in GravelWearKeys) ResetValue(s, name);
                }
                else if (input == "harborLane") s.ResetHarborLane();
                else if (input == "WearTireHarbor") s.ResetHarborTireTracks();
                else if (input == "crack" || input == "pothole" || input == "patch")
                {
                    // Reset one kind of damage.
                    string prefix = input == "crack" ? "WearCrack" : input == "pothole" ? "WearPothole" : "WearPatch";
                    string amount = input == "crack" ? "WearCracks" : input == "pothole" ? "WearPotholes" : "WearPatches";
                    foreach (var name in DamageKeys)
                        if (name == amount || (name.StartsWith(prefix, StringComparison.Ordinal) && !name.StartsWith(prefix + "s", StringComparison.Ordinal)))
                            ResetValue(s, name);
                }
                else if (!ResetValue(s, input)) return;
            }
            else
            {
                if (!TryNumber(input, out float value)) return;
                switch (key)
                {
                    case "WearTireTracks": s.WearTireTracks = value != 0; break;
                    case "WearTireRoadDensity": s.WearTireRoadDensity = ClampInt(value, 0, Setting.MaxTireRoadDensity); break;
                    case "WearTireJunctionChance": s.WearTireJunctionChance = ClampInt(value, 0, 100); break;
                    case "WearTireJunctionAmount": s.WearTireJunctionAmount = ClampInt(value, 1, 8); break;
                    case "WearTireJunctionMode": s.WearTireJunctionMode = (Setting.TireJunctionTracks)ClampInt(value, 0, 2); break;
                    case "WearTireOpacity": s.WearTireOpacity = ClampInt(value, 0, Setting.MaxTireOpacity); break;
                    case "WearTireDepth": s.WearTireDepth = ClampInt(value, 0, 400); break;
                    case "WearTireHarbor": s.WearTireHarbor = value != 0; break;
                    case "WearTireHarborRoadDensity": s.WearTireHarborRoadDensity = ClampInt(value, 0, Setting.MaxTireRoadDensity); break;
                    case "WearTireHarborJunctionChance": s.WearTireHarborJunctionChance = ClampInt(value, 0, 100); break;
                    case "WearTireHarborJunctionAmount": s.WearTireHarborJunctionAmount = ClampInt(value, 1, 8); break;
                    case "WearTireHarborOpacity": s.WearTireHarborOpacity = ClampInt(value, 0, Setting.MaxTireOpacity); break;
                    case "WearTireHarborWidth": s.WearTireHarborWidth = ClampInt(value, 50, 250); break;
                    case "WearTireNewRoads": s.WearTireNewRoads = ClampInt(value, 0, 100); break;
                    case "WearEnabled": s.WearEnabled = value != 0; break;
                    case "WearHidden": s.WearHidden = value != 0; break;
                    case "WearOpacity": s.WearOpacity = ClampInt(value, 0, 300); break;
                    case "WearDepth": s.WearDepth = ClampInt(value, 0, 1000); break;
                    case "WearGloss": s.WearGloss = ClampInt(value, -1, 100); break;
                    case "WearColor": s.WearColor = ClampInt(value, 0, 16777215); s.WearColorSelected = true; break;
                    case "WearColorOpacity": s.WearColorOpacity = ClampInt(value, 0, 100); break;
                    case "GravelWearEnabled": s.GravelWearEnabled = value != 0; break;
                    case "GravelWearHidden": s.GravelWearHidden = value != 0; break;
                    case "GravelWearOpacity": s.GravelWearOpacity = ClampInt(value, 0, 300); break;
                    case "GravelWearDepth": s.GravelWearDepth = ClampInt(value, 0, 1000); break;
                    case "GravelWearGloss": s.GravelWearGloss = ClampInt(value, -1, 100); break;
                    case "GravelWearColor": s.GravelWearColor = ClampInt(value, 0, 16777215); s.GravelWearColorSelected = true; break;
                    case "GravelWearColorOpacity": s.GravelWearColorOpacity = ClampInt(value, 0, 100); break;
                    case "HarborLaneEnabled": s.HarborLaneEnabled = value != 0; break;
                    case "HarborLaneDepth": s.HarborLaneDepth = ClampInt(value, 0, 400); break;
                    case "HarborLaneOpacity": s.HarborLaneOpacity = ClampInt(value, 0, 300); break;
                    case "HarborLaneGloss": s.HarborLaneGloss = ClampInt(value, -1, 100); break;
                    case "HarborLaneColor": s.HarborLaneColor = ClampInt(value, 0, 16777215); s.HarborLaneColorSelected = true; break;
                    case "HarborLaneColorOpacity": s.HarborLaneColorOpacity = ClampInt(value, 0, 100); break;
                    case "WearCracks": s.WearCracks = ClampInt(value, 0, 600); break;
                    case "WearCrackSize": s.WearCrackSize = ClampInt(value, 25, 400); break;
                    case "WearCrackWidth": s.WearCrackWidth = ClampInt(value, 25, 400); break;
                    case "WearPotholes": s.WearPotholes = ClampInt(value, 0, 300); break;
                    case "WearPatches": s.WearPatches = ClampInt(value, 0, 300); break;
                    case "WearCrackOpacity": s.WearCrackOpacity = ClampInt(value, 0, 100); break;
                    case "WearCrackDepth": s.WearCrackDepth = ClampInt(value, 0, RoadDamageSystem.MaxCrackPatchDepth); break;
                    case "WearCrackGloss": s.WearCrackGloss = ClampInt(value, -1, 100); break;
                    case "WearCrackAngle": s.WearCrackAngle = ClampInt(value, 0, 90); break;
                    case "WearCrackSpread": s.WearCrackSpread = ClampInt(value, 0, 100); break;
                    case "WearCrackRandom": s.WearCrackRandom = ClampInt(value, 0, 100); break;
                    case "WearPotholeOpacity": s.WearPotholeOpacity = ClampInt(value, 0, 100); break;
                    case "WearPatchOpacity": s.WearPatchOpacity = ClampInt(value, 0, 100); break;
                    case "WearPotholeDepth": s.WearPotholeDepth = ClampInt(value, 0, 400); break;
                    case "WearPotholeGloss": s.WearPotholeGloss = ClampInt(value, -1, 100); break;
                    case "WearPatchDepth": s.WearPatchDepth = ClampInt(value, 0, RoadDamageSystem.MaxCrackPatchDepth); break;
                    case "WearPatchGloss": s.WearPatchGloss = ClampInt(value, -1, 100); break;
                    case "WearPotholeAngle": s.WearPotholeAngle = ClampInt(value, 0, 90); break;
                    case "WearPatchAngle": s.WearPatchAngle = ClampInt(value, 0, 90); break;
                    case "WearPotholeSpread": s.WearPotholeSpread = ClampInt(value, 0, 100); break;
                    case "WearPatchSpread": s.WearPatchSpread = ClampInt(value, 0, 100); break;
                    case "WearPotholeRandom": s.WearPotholeRandom = ClampInt(value, 0, 100); break;
                    case "WearPatchRandom": s.WearPatchRandom = ClampInt(value, 0, 100); break;
                    case "WearDamageEnabled": s.WearDamageEnabled = value != 0; break;
                    case "WearCrackColor": s.WearCrackColor = ClampInt(value, 0, 16777215); break;
                    case "WearPotholeColor": s.WearPotholeColor = ClampInt(value, 0, 16777215); break;
                    case "WearPatchColor": s.WearPatchColor = ClampInt(value, 0, 16777215); break;
                    case "WearPotholeSize": s.WearPotholeSize = ClampInt(value, 25, 400); break;
                    case "WearPatchSize": s.WearPatchSize = ClampInt(value, 25, 400); break;
                    case "WearLayoutTest": RoadWearSystem.LayoutTest = Mod.DebugMode && value != 0; break;
                    case "WearCrackStart": s.WearCrackStart = ClampInt(value, 0, 100); break;
                    case "WearPotholeStart": s.WearPotholeStart = ClampInt(value, 0, 100); break;
                    case "WearPatchStart": s.WearPatchStart = ClampInt(value, 0, 100); break;
                    case "TreeLodDistance": s.TreeLodDistance = ClampInt(value, 10, 500); break;
                    case "GlobalDetailScalePercent": s.GlobalDetailScalePercent = ClampInt(value, 10, 500); break;
                    case "TerrainTessellationLevel": s.TerrainTessellationLevel = value < 0.5f ? 0 : ClampInt(value, 1, 16); break;
                    case "TerrainPatchSizeUnits": s.TerrainPatchSizeUnits = value < 0.5f ? 0 : ClampInt(value, 4, 128); break;
                    case "ShadowResolution": s.ShadowResolution = ClampInt(value, 0, 8192); break;
                    case "ShadowDistancePercent": s.ShadowDistancePercent = ClampInt(value, 25, 200); break;
                    case "SmallShadowCasterThreshold": s.SmallShadowCasterThreshold = ClampInt(value, 0, 10); break;
                    case "TaaSharpenStrength": s.TaaSharpenStrength = ClampFloat(value, 0, 2); break;
                    case "TaaStabilityEnabled": s.TaaStabilityEnabled = value != 0; break;
                    case "TaaStabilityStrength": s.TaaStabilityStrength = ClampFloat(value, 0, 1); break;
                    case "BloomMode": s.BloomMode = (Setting.BloomControl)ClampInt(value, 0, 2); break;
                    case "BloomIntensity": s.BloomIntensity = ClampFloat(value, 0, 1); break;
                    case "SunBloomStrength": s.SunBloomStrength = ClampFloat(value, 0, 5); break;
                    case "LensFlarePercent": s.LensFlarePercent = ClampInt(value, 0, Setting.MaxLensFlarePercent); break;
                    case "LensFlareSizePercent": s.LensFlareSizePercent = ClampInt(value, Setting.MinLensFlareSizePercent, Setting.MaxLensFlareSizePercent); break;
                    case "SunGlarePercent": s.SunGlarePercent = ClampInt(value, 0, Setting.MaxSunGlarePercent); break;
                    case "SkyExposure": s.SkyExposure = ClampFloat(value, -5, 5); break;
                    case "ContactShadowsEnabled": s.ContactShadowsEnabled = value != 0; break;
                    case "ContactShadowLength": s.ContactShadowLength = ClampFloat(value, 0.01f, 1); break;
                    case "ContactShadowOpacityPercent": s.ContactShadowOpacityPercent = ClampInt(value, 0, 100); break;
                    case "ContactShadowDistance": s.ContactShadowDistance = ClampInt(value, 10, 2000); break;
                    case "AmbientOcclusionStrengthPercent": s.AmbientOcclusionStrengthPercent = ClampInt(value, 0, 400); break;
                    case "AmbientOcclusionRadiusPercent": s.AmbientOcclusionRadiusPercent = ClampInt(value, 25, 400); break;
                    case "ShadowCascadeFocus": s.ShadowCascadeFocus = ClampInt(value, 0, 100); break;
                    case "LowSunShadowResolution": s.LowSunShadowResolution = value < 256 ? 0 : ClampInt(value, 512, 4096); break;
                    case "LowSunAngle": s.LowSunAngle = ClampInt(value, 5, 60); break;
                    case "ExposureCompensation": s.ExposureCompensation = ClampFloat(value, -3, 3); break;
                    case "ExposureAdaptationPercent": s.ExposureAdaptationPercent = ClampInt(value, 10, 500); break;
                    case "FogDensityPercent": s.FogDensityPercent = ClampInt(value, 0, 400); break;
                    default: return;
                }
            }
            // Tire track settings are consumed directly by their rendering system.
            if (!(key == "reset" ? input : key).StartsWith("WearTire", StringComparison.Ordinal))
                s.QueueGraphicsApply();
            m_State = BuildState(s, m_State);
            PollSoon();
            QueueSave();
        }

        // The road wear tab lives in the texture editor and has its own reset buttons.
        private static readonly string[] WearKeys = {
            "WearEnabled", "WearHidden", "WearOpacity", "WearDepth", "WearGloss", "WearColor" };
        private static readonly string[] GravelWearKeys = {
            "GravelWearEnabled", "GravelWearHidden", "GravelWearOpacity", "GravelWearDepth", "GravelWearGloss", "GravelWearColor" };
        private static readonly string[] DamageKeys = {
            "WearCrackColor", "WearPotholeColor", "WearPatchColor", "WearCracks", "WearPotholes", "WearPatches",
            "WearCrackSize", "WearCrackWidth", "WearCrackStart", "WearCrackOpacity", "WearCrackDepth", "WearCrackGloss", "WearCrackAngle", "WearCrackSpread", "WearCrackRandom",
            "WearPotholeSize", "WearPotholeStart", "WearPotholeOpacity", "WearPotholeDepth", "WearPotholeGloss", "WearPotholeAngle", "WearPotholeSpread", "WearPotholeRandom",
            "WearPatchSize", "WearPatchStart", "WearPatchOpacity", "WearPatchDepth", "WearPatchGloss", "WearPatchAngle", "WearPatchSpread", "WearPatchRandom" };

        private static readonly string[] ResetKeys = {
            "TreeLodDistance", "GlobalDetailScalePercent", "TerrainTessellationLevel", "TerrainPatchSizeUnits",
            "ShadowResolution", "ShadowDistancePercent", "SmallShadowCasterThreshold", "TaaSharpenStrength", "TaaStabilityEnabled", "TaaStabilityStrength",
            "BloomMode", "SunBloomStrength", "LensFlarePercent", "LensFlareSizePercent", "SunGlarePercent", "SkyExposure",
            "ContactShadowsEnabled", "ContactShadowLength", "ContactShadowOpacityPercent", "ContactShadowDistance",
            "AmbientOcclusionStrengthPercent", "AmbientOcclusionRadiusPercent", "ShadowCascadeFocus", "LowSunShadowResolution", "LowSunAngle",
            "ExposureCompensation", "ExposureAdaptationPercent", "FogDensityPercent"
        };

        private static bool ResetValue(Setting s, string key)
        {
            switch (key)
            {
                case "WearTireTracks": s.WearTireTracks = false; break;
                case "WearTireRoadDensity": s.WearTireRoadDensity = Setting.DefaultTireRoadDensity; break;
                case "WearTireJunctionChance": s.WearTireJunctionChance = Setting.DefaultTireJunctionChance; break;
                case "WearTireJunctionAmount": s.WearTireJunctionAmount = Setting.DefaultTireJunctionAmount; break;
                case "WearTireJunctionMode": s.WearTireJunctionMode = Setting.TireJunctionTracks.Both; break;
                case "WearTireOpacity": s.WearTireOpacity = Setting.DefaultTireOpacity; break;
                case "WearTireDepth": s.WearTireDepth = Setting.DefaultTireDepth; break;
                case "WearTireHarborRoadDensity": s.WearTireHarborRoadDensity = Setting.DefaultHarborTireRoadDensity; break;
                case "WearTireHarborJunctionChance": s.WearTireHarborJunctionChance = Setting.DefaultHarborTireJunctionChance; break;
                case "WearTireHarborJunctionAmount": s.WearTireHarborJunctionAmount = Setting.DefaultHarborTireJunctionAmount; break;
                case "WearTireHarborOpacity": s.WearTireHarborOpacity = Setting.DefaultHarborTireOpacity; break;
                case "WearTireHarborWidth": s.WearTireHarborWidth = Setting.DefaultHarborTireWidth; break;
                case "WearTireNewRoads": s.WearTireNewRoads = Setting.DefaultTireNewRoads; break;
                case "WearEnabled": s.WearEnabled = false; break;
                case "WearHidden": s.WearHidden = false; break;
                case "WearOpacity": s.WearOpacity = 100; break;
                case "WearDepth": s.WearDepth = 100; break;
                case "WearGloss": s.WearGloss = -1; break;
                case "WearColor":
                    s.WearColor = 16777215;
                    s.WearColorSelected = false;
                    s.WearColorOpacity = 100;
                    break;
                case "GravelWearEnabled": s.GravelWearEnabled = false; break;
                case "GravelWearHidden": s.GravelWearHidden = false; break;
                case "GravelWearOpacity": s.GravelWearOpacity = 100; break;
                case "GravelWearDepth": s.GravelWearDepth = 100; break;
                case "GravelWearGloss": s.GravelWearGloss = -1; break;
                case "GravelWearColor":
                    s.GravelWearColor = 16777215;
                    s.GravelWearColorSelected = false;
                    s.GravelWearColorOpacity = 100;
                    break;
                case "HarborLaneDepth": s.HarborLaneDepth = 100; break;
                case "HarborLaneOpacity": s.HarborLaneOpacity = 100; break;
                case "HarborLaneGloss": s.HarborLaneGloss = -1; break;
                case "HarborLaneColor":
                    s.HarborLaneColor = 16777215;
                    s.HarborLaneColorSelected = false;
                    s.HarborLaneColorOpacity = 100;
                    break;
                case "WearCracks": s.WearCracks = 0; break;
                case "WearCrackSize": s.WearCrackSize = 100; break;
                case "WearCrackWidth": s.WearCrackWidth = 100; break;
                case "WearPotholes": s.WearPotholes = 0; break;
                case "WearPatches": s.WearPatches = 0; break;
                case "WearCrackOpacity": s.WearCrackOpacity = 100; break;
                case "WearCrackDepth": s.WearCrackDepth = 100; break;
                case "WearCrackGloss": s.WearCrackGloss = -1; break;
                case "WearCrackAngle": s.WearCrackAngle = 0; break;
                case "WearCrackSpread": s.WearCrackSpread = Setting.DefaultWearCrackSpread; break;
                case "WearCrackRandom": s.WearCrackRandom = Setting.DefaultWearCrackRandom; break;
                case "WearPotholeOpacity": s.WearPotholeOpacity = 100; break;
                case "WearPatchOpacity": s.WearPatchOpacity = 100; break;
                case "WearPotholeDepth": s.WearPotholeDepth = 100; break;
                case "WearPotholeGloss": s.WearPotholeGloss = -1; break;
                case "WearPatchDepth": s.WearPatchDepth = 100; break;
                case "WearPatchGloss": s.WearPatchGloss = -1; break;
                case "WearPotholeAngle": s.WearPotholeAngle = 0; break;
                case "WearPatchAngle": s.WearPatchAngle = 0; break;
                case "WearPotholeSpread": s.WearPotholeSpread = Setting.DefaultWearPotholeSpread; break;
                case "WearPatchSpread": s.WearPatchSpread = Setting.DefaultWearPatchSpread; break;
                case "WearPotholeRandom": s.WearPotholeRandom = Setting.DefaultWearPotholeRandom; break;
                case "WearPatchRandom": s.WearPatchRandom = Setting.DefaultWearPatchRandom; break;
                case "WearDamageEnabled": s.WearDamageEnabled = false; break;
                case "WearCrackColor": s.WearCrackColor = Setting.DefaultWearCrackColor; break;
                case "WearPotholeColor": s.WearPotholeColor = Setting.DefaultWearPotholeColor; break;
                case "WearPatchColor": s.WearPatchColor = Setting.DefaultWearPatchColor; break;
                case "WearPotholeSize": s.WearPotholeSize = 100; break;
                case "WearPatchSize": s.WearPatchSize = 100; break;
                case "WearCrackStart": s.WearCrackStart = Setting.DefaultWearCrackStart; break;
                case "WearPotholeStart": s.WearPotholeStart = Setting.DefaultWearPotholeStart; break;
                case "WearPatchStart": s.WearPatchStart = Setting.DefaultWearPatchStart; break;
                case "TreeLodDistance": s.TreeLodDistance = 100; break;
                case "GlobalDetailScalePercent": s.GlobalDetailScalePercent = 100; break;
                case "TerrainTessellationLevel": s.TerrainTessellationLevel = Setting.DefaultTerrainTessellation; break;
                case "TerrainPatchSizeUnits": s.TerrainPatchSizeUnits = Setting.DefaultTerrainPatchSize; break;
                case "ShadowResolution": s.ShadowResolution = 0; break;
                case "ShadowDistancePercent": s.ShadowDistancePercent = 100; break;
                case "SmallShadowCasterThreshold": s.SmallShadowCasterThreshold = 0; break;
                case "TaaSharpenStrength": s.TaaSharpenStrength = 0; break;
                case "TaaStabilityEnabled": s.TaaStabilityEnabled = false; break;
                case "TaaStabilityStrength": s.TaaStabilityStrength = 0.5f; break;
                case "BloomMode":
                case "BloomIntensity": s.BloomMode = Setting.BloomControl.GameDefault; s.BloomIntensity = 0.2f; break;
                case "SunBloomStrength": s.SunBloomStrength = 1f; break;
                case "LensFlarePercent": s.LensFlarePercent = 100; break;
                case "LensFlareSizePercent": s.LensFlareSizePercent = 100; break;
                case "SunGlarePercent": s.SunGlarePercent = 100; break;
                case "SkyExposure": s.SkyExposure = 0; break;
                case "ContactShadowsEnabled": s.ContactShadowsEnabled = false; break;
                case "ContactShadowLength": s.ContactShadowLength = 0.3f; break;
                case "ContactShadowOpacityPercent": s.ContactShadowOpacityPercent = 100; break;
                case "ContactShadowDistance": s.ContactShadowDistance = 300; break;
                case "AmbientOcclusionStrengthPercent": s.AmbientOcclusionStrengthPercent = 100; break;
                case "AmbientOcclusionRadiusPercent": s.AmbientOcclusionRadiusPercent = 100; break;
                case "ShadowCascadeFocus": s.ShadowCascadeFocus = 0; break;
                case "LowSunShadowResolution": s.LowSunShadowResolution = 0; break;
                case "LowSunAngle": s.LowSunAngle = Setting.DefaultLowSunAngle; break;
                case "ExposureCompensation": s.ExposureCompensation = 0; break;
                case "ExposureAdaptationPercent": s.ExposureAdaptationPercent = 100; break;
                case "FogDensityPercent": s.FogDensityPercent = 100; break;
                default: return false;
            }
            return true;
        }

        private static bool TryNumber(string input, out float value) =>
            float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static int ClampInt(float value, int min, int max) =>
            (int)Math.Round(Math.Max(min, Math.Min(max, value)));

        private static float ClampFloat(float value, float min, float max) =>
            (float)Math.Round(Math.Max(min, Math.Min(max, value)), 2);

        // Returns current unchanged when the new JSON is identical, so nothing is allocated.
        private static string BuildState(Setting s, string current)
        {
            if (s == null) return "{}";
            var json = s_Json.Clear().Append("{\"show\":").Append(s.ShowGraphicsAppButton && s.GraphicsEnabled ? "true" : "false");
            s_FloatIndex = 0;
            Add(json, "x", s.GraphicsWindowX);
            Add(json, "y", s.GraphicsWindowY);
            Add(json, "WearTireTracks", s.WearTireTracks ? 1 : 0);
            Add(json, "WearTireRoadDensity", s.WearTireRoadDensity);
            Add(json, "WearTireJunctionChance", s.WearTireJunctionChance);
            Add(json, "WearTireJunctionAmount", s.WearTireJunctionAmount);
            Add(json, "WearTireJunctionMode", (int)s.WearTireJunctionMode);
            Add(json, "WearTireOpacity", s.WearTireOpacity);
            Add(json, "WearTireDepth", s.WearTireDepth);
            Add(json, "WearTireHarbor", s.WearTireHarbor ? 1 : 0);
            Add(json, "WearTireHarborRoadDensity", s.WearTireHarborRoadDensity);
            Add(json, "WearTireHarborJunctionChance", s.WearTireHarborJunctionChance);
            Add(json, "WearTireHarborJunctionAmount", s.WearTireHarborJunctionAmount);
            Add(json, "WearTireHarborOpacity", s.WearTireHarborOpacity);
            Add(json, "WearTireHarborWidth", s.WearTireHarborWidth);
            Add(json, "WearTireNewRoads", s.WearTireNewRoads);
            Add(json, "WearTireCustomCount", Mod.RoadTireTracks?.CustomCount ?? 0);
            Add(json, "WearEnabled", s.WearEnabled ? 1 : 0);
            Add(json, "WearHidden", s.WearHidden ? 1 : 0);
            Add(json, "WearOpacity", s.WearOpacity);
            Add(json, "WearDepth", s.WearDepth);
            Add(json, "WearGloss", s.WearGloss);
            Add(json, "WearMatches", Mod.RoadWear?.MatchCount ?? -1);
            Add(json, "WearColor", s.WearColor);
            Add(json, "WearColorOpacity", s.WearColorOpacity);
            Add(json, "GravelWearEnabled", s.GravelWearEnabled ? 1 : 0);
            Add(json, "GravelWearHidden", s.GravelWearHidden ? 1 : 0);
            Add(json, "GravelWearOpacity", s.GravelWearOpacity);
            Add(json, "GravelWearDepth", s.GravelWearDepth);
            Add(json, "GravelWearGloss", s.GravelWearGloss);
            Add(json, "GravelWearColor", s.GravelWearColor);
            Add(json, "GravelWearColorOpacity", s.GravelWearColorOpacity);
            Add(json, "GravelWearMatches", Mod.RoadWear?.GravelMatchCount ?? -1);
            Add(json, "HarborLaneAvailable", SurfaceNames.SurfaceAssets ? 1 : 0);
            Add(json, "HarborLaneEnabled", s.HarborLaneEnabled ? 1 : 0);
            Add(json, "HarborLaneDepth", s.HarborLaneDepth);
            Add(json, "HarborLaneOpacity", s.HarborLaneOpacity);
            Add(json, "HarborLaneGloss", s.HarborLaneGloss);
            Add(json, "HarborLaneColor", s.HarborLaneColor);
            Add(json, "HarborLaneColorOpacity", s.HarborLaneColorOpacity);
            Add(json, "HarborLaneMatches", Mod.HarborAtlas?.MatchCount ?? -1);
            Add(json, "WearCracks", s.WearCracks);
            Add(json, "WearCrackSize", s.WearCrackSize);
            Add(json, "WearCrackWidth", s.WearCrackWidth);
            Add(json, "WearPotholes", s.WearPotholes);
            Add(json, "WearPatches", s.WearPatches);
            Add(json, "WearCrackOpacity", s.WearCrackOpacity);
            Add(json, "WearCrackDepth", s.WearCrackDepth);
            Add(json, "WearCrackGloss", s.WearCrackGloss);
            Add(json, "WearCrackAngle", s.WearCrackAngle);
            Add(json, "WearCrackSpread", s.WearCrackSpread);
            Add(json, "WearCrackRandom", s.WearCrackRandom);
            Add(json, "WearPotholeOpacity", s.WearPotholeOpacity);
            Add(json, "WearPatchOpacity", s.WearPatchOpacity);
            Add(json, "WearPotholeDepth", s.WearPotholeDepth);
            Add(json, "WearPotholeGloss", s.WearPotholeGloss);
            Add(json, "WearPatchDepth", s.WearPatchDepth);
            Add(json, "WearPatchGloss", s.WearPatchGloss);
            Add(json, "WearPotholeAngle", s.WearPotholeAngle);
            Add(json, "WearPatchAngle", s.WearPatchAngle);
            Add(json, "WearPotholeSpread", s.WearPotholeSpread);
            Add(json, "WearPatchSpread", s.WearPatchSpread);
            Add(json, "WearPotholeRandom", s.WearPotholeRandom);
            Add(json, "WearPatchRandom", s.WearPatchRandom);
            Add(json, "WearDamageEnabled", s.WearDamageEnabled ? 1 : 0);
            Add(json, "WearCrackColor", s.WearCrackColor);
            Add(json, "WearPotholeColor", s.WearPotholeColor);
            Add(json, "WearPatchColor", s.WearPatchColor);
            Add(json, "WearPotholeSize", s.WearPotholeSize);
            Add(json, "WearPatchSize", s.WearPatchSize);
            Add(json, "WearCrackStart", s.WearCrackStart);
            Add(json, "WearPotholeStart", s.WearPotholeStart);
            Add(json, "WearPatchStart", s.WearPatchStart);
            Add(json, "TexturesEnabled", s.TexturesEnabled ? 1 : 0);
            Add(json, "Debug", Mod.DebugMode ? 1 : 0);
            Add(json, "WearLayoutTest", RoadWearSystem.LayoutTest ? 1 : 0);
            Add(json, "WearLanes", Mod.RoadWear?.WearLanes ?? -1);
            Add(json, "WearAverage", Mod.RoadWear?.WearAverage ?? 0f);
            Add(json, "WearWorn", Mod.RoadWear?.WearWorn ?? 0f);
            Add(json, "TreeLodDistance", s.TreeLodDistance);
            Add(json, "GlobalDetailScalePercent", s.GlobalDetailScalePercent);
            Add(json, "TerrainTessellationLevel", s.TerrainTessellationLevel);
            Add(json, "TerrainPatchSizeUnits", s.TerrainPatchSizeUnits);
            Add(json, "ShadowResolution", s.ShadowResolution);
            Add(json, "ShadowDistancePercent", s.ShadowDistancePercent);
            Add(json, "SmallShadowCasterThreshold", s.SmallShadowCasterThreshold);
            Add(json, "TaaSharpenStrength", s.TaaSharpenStrength);
            Add(json, "TaaStabilityEnabled", s.TaaStabilityEnabled ? 1 : 0);
            Add(json, "TaaStabilityStrength", s.TaaStabilityStrength);
            Add(json, "DefaultShadowResolution", Mod.Graphics?.DefaultShadowResolution ?? 0);
            Add(json, "GameTessellation", Mod.Graphics?.DefaultTessellation ?? 0);
            Add(json, "GamePatchSize", Mod.Graphics?.DefaultPatchSize ?? 0);
            Add(json, "BloomMode", (int)s.BloomMode);
            Add(json, "BloomIntensity", s.BloomIntensity);
            Add(json, "SunBloomStrength", s.SunBloomStrength);
            Add(json, "LensFlarePercent", s.LensFlarePercent);
            Add(json, "LensFlareSizePercent", s.LensFlareSizePercent);
            Add(json, "SunGlarePercent", s.SunGlarePercent);
            Add(json, "SkyExposure", s.SkyExposure);
            Add(json, "ContactShadowsEnabled", s.ContactShadowsEnabled ? 1 : 0);
            Add(json, "ContactShadowLength", s.ContactShadowLength);
            Add(json, "ContactShadowOpacityPercent", s.ContactShadowOpacityPercent);
            Add(json, "ContactShadowDistance", s.ContactShadowDistance);
            Add(json, "AmbientOcclusionStrengthPercent", s.AmbientOcclusionStrengthPercent);
            Add(json, "AmbientOcclusionRadiusPercent", s.AmbientOcclusionRadiusPercent);
            Add(json, "ShadowCascadeFocus", s.ShadowCascadeFocus);
            Add(json, "LowSunShadowResolution", s.LowSunShadowResolution);
            Add(json, "LowSunAngle", s.LowSunAngle);
            Add(json, "ExposureCompensation", s.ExposureCompensation);
            Add(json, "ExposureAdaptationPercent", s.ExposureAdaptationPercent);
            Add(json, "FogDensityPercent", s.FogDensityPercent);
            var effects = Mod.Graphics?.Effects;
            Add(json, "GameAoIntensity", effects?.GameAoIntensity ?? -1f);
            Add(json, "GameFogDistance", effects?.GameFogDistance ?? -1f);
            Add(json, "GameFirstCascade", effects?.GameFirstCascade ?? -1f);
            Add(json, "GameShadowDistance", effects?.GameShadowDistance ?? -1f);
            Add(json, "ShadowResolutionCap", effects?.ShadowResolutionCap ?? -1);
            Add(json, "SunElevation", effects?.SunElevation ?? -90);
            Add(json, "LowSunActive", effects != null && effects.LowSunActive ? 1 : 0);
            json.Append('}');
            return Same(json, current) ? current : json.ToString();
        }

        private static bool Same(StringBuilder json, string text)
        {
            if (text == null || json.Length != text.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (json[i] != text[i]) return false;
            return true;
        }

        // Digits are written directly; int.ToString would allocate a string per value.
        private static void Add(StringBuilder json, string key, int value)
        {
            json.Append(",\"").Append(key).Append("\":");
            long number = value;
            if (number < 0)
            {
                json.Append('-');
                number = -number;
            }
            int start = json.Length;
            do
            {
                json.Append((char)('0' + (int)(number % 10)));
                number /= 10;
            } while (number > 0);
            for (int a = start, b = json.Length - 1; a < b; a++, b--)
            {
                char c = json[a];
                json[a] = json[b];
                json[b] = c;
            }
        }

        // Float texts are cached per position, so unchanged values reuse their string.
        private static void Add(StringBuilder json, string key, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value == 0f) value = 0f;
            int index = s_FloatIndex++;
            if (index >= s_FloatValues.Length)
            {
                Array.Resize(ref s_FloatValues, index * 2);
                Array.Resize(ref s_FloatTexts, index * 2);
            }
            if (s_FloatTexts[index] == null || !s_FloatValues[index].Equals(value))
            {
                s_FloatValues[index] = value;
                s_FloatTexts[index] = value.ToString("R", CultureInfo.InvariantCulture);
            }
            json.Append(",\"").Append(key).Append("\":").Append(s_FloatTexts[index]);
        }
    }
}



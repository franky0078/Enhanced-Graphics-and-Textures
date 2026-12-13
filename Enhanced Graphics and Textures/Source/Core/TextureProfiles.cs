using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Game.Settings;

namespace Advanced_Graphics
{
    // Texture profiles: every texture, surface and road wear setting; graphics, lighting and window settings stay global.
    public sealed partial class Setting
    {
        private string m_ActiveTextureProfile = "";
        [SettingsUIHidden]
        public string ActiveTextureProfile
        {
            get => m_ActiveTextureProfile;
            set
            {
                m_ActiveTextureProfile = value ?? "";
                TextureProfileStore.UseTextures(m_ActiveTextureProfile);
            }
        }

        private static readonly string[] s_GlobalGroups = { LauncherGroup, AboutGroup, ResetGroup };
        private static readonly HashSet<string> s_GlobalNames = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(ActiveTextureProfile), nameof(ShadowDistanceMeters), nameof(TaaStability), nameof(LuminaNumberFix),
            nameof(AsphaltSource), nameof(DiagnoseRoadEUAtlas), nameof(JunctionSyncBlendMode), nameof(JunctionRecomputeTangents)
        };
        private static PropertyInfo[] s_ProfileProperties;

        internal static PropertyInfo[] TextureProfileProperties
        {
            get
            {
                if (s_ProfileProperties != null) return s_ProfileProperties;
                var list = new List<PropertyInfo>();
                foreach (var property in typeof(Setting).GetProperties(BindingFlags.Instance | BindingFlags.Public))
                    if (IsTextureProfileProperty(property)) list.Add(property);
                list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                return s_ProfileProperties = list.ToArray();
            }
        }

        private static bool IsTextureProfileProperty(PropertyInfo property)
        {
            if (property.GetIndexParameters().Length != 0 || property.GetGetMethod() == null || property.GetSetMethod() == null) return false;
            var type = property.PropertyType;
            if (type != typeof(int) && type != typeof(float) && type != typeof(double) && type != typeof(bool) &&
                type != typeof(string) && !type.IsEnum) return false;
            string name = property.Name;
            if (s_GlobalNames.Contains(name) || name.EndsWith("Version", StringComparison.Ordinal) ||
                name.EndsWith("WindowX", StringComparison.Ordinal) || name.EndsWith("WindowY", StringComparison.Ordinal) ||
                (name.StartsWith("Show", StringComparison.Ordinal) && name.EndsWith("Button", StringComparison.Ordinal))) return false;
            foreach (var data in property.GetCustomAttributesData())
            {
                if (data.AttributeType.Name != "SettingsUISectionAttribute") continue;
                foreach (var argument in data.ConstructorArguments)
                {
                    if (IsGlobalGroup(argument.Value as string)) return false;
                    if (argument.Value is System.Collections.ObjectModel.ReadOnlyCollection<CustomAttributeTypedArgument> values)
                        foreach (var value in values)
                            if (IsGlobalGroup(value.Value as string)) return false;
                }
            }
            return true;
        }

        private static bool IsGlobalGroup(string group) =>
            group != null && (Array.IndexOf(s_GraphicsGroups, group) >= 0 || Array.IndexOf(s_GlobalGroups, group) >= 0);

        internal Dictionary<string, string> CaptureTextureProfile()
        {
            CaptureTextureModeProfiles();
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in TextureProfileProperties)
            {
                try { values[property.Name] = FormatProfileValue(property.GetValue(this)); }
                catch (Exception ex) { Mod.log.Warn("Texture profile: " + property.Name + " could not be read (" + ex.Message + ")."); }
            }
            return values;
        }

        // Applies like loading the settings file: values first, then the per-mode slider profiles are rebuilt from them.
        internal int ApplyTextureProfile(IDictionary<string, string> values)
        {
            int applied = 0;
            m_TextureModeProfilesReady = false;
            m_FilterProfilesReady = false;
            for (int surface = 0; surface < m_TextureModeProfiles.Length; surface++) m_TextureModeProfiles[surface] = null;
            for (int surface = 0; surface < m_FilterProfiles.Length; surface++) m_FilterProfiles[surface] = null;
            m_RoadCrackProfiles = null;
            try
            {
                foreach (var property in TextureProfileProperties)
                {
                    if (!values.TryGetValue(property.Name, out string text) ||
                        !TryParseProfileValue(property.PropertyType, text, out object value)) continue;
                    try
                    {
                        property.SetValue(this, value);
                        applied++;
                    }
                    catch (Exception ex) { Mod.log.Warn("Texture profile: " + property.Name + " could not be set (" + ex.Message + ")."); }
                }
            }
            finally
            {
                // Profiles saved before the finer crossing UV scale are converted in InitializeTextureModeProfiles.
                if (!values.ContainsKey(nameof(RailCrossingUvFormat))) RailCrossingUvFormat = 0;
                InitializeTextureModeProfiles();
            }
            ApplyToSystem();
            return applied;
        }

        // Cheap change check for the "unsaved changes" marker.
        internal int TextureProfileSignature()
        {
            unchecked
            {
                int hash = 19;
                foreach (var property in TextureProfileProperties)
                {
                    object value;
                    try { value = property.GetValue(this); }
                    catch (Exception) { continue; }
                    hash = hash * 31 + (value is string text ? StringComparer.Ordinal.GetHashCode(text) : value?.GetHashCode() ?? 0);
                }
                return hash;
            }
        }

        private static string FormatProfileValue(object value)
        {
            switch (value)
            {
                case null: return "";
                case bool flag: return flag ? "true" : "false";
                case float number: return number.ToString("R", CultureInfo.InvariantCulture);
                case double number: return number.ToString("R", CultureInfo.InvariantCulture);
                case int number: return number.ToString(CultureInfo.InvariantCulture);
                case Enum option: return option.ToString();
                default: return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        private static bool TryParseProfileValue(Type type, string text, out object value)
        {
            value = null;
            if (text == null) return false;
            if (type == typeof(string)) { value = text; return true; }
            if (type == typeof(bool))
            {
                if (!bool.TryParse(text, out bool flag)) return false;
                value = flag;
                return true;
            }
            if (type == typeof(int))
            {
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)) return false;
                value = number;
                return true;
            }
            if (type == typeof(float))
            {
                if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) ||
                    float.IsNaN(number) || float.IsInfinity(number)) return false;
                value = number;
                return true;
            }
            if (type == typeof(double))
            {
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ||
                    double.IsNaN(number) || double.IsInfinity(number)) return false;
                value = number;
                return true;
            }
            if (type.IsEnum)
            {
                try
                {
                    value = Enum.Parse(type, text, false);
                    return Enum.IsDefined(type, value);
                }
                catch (Exception) { return false; }
            }
            return false;
        }
    }
}

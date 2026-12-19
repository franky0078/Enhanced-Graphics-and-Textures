using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Advanced_Graphics
{
    // Scales every SRP lens flare (game or other mods) relative to its own values; 100 % leaves them untouched.
    internal sealed class GraphicsFlareOverrides
    {
        private const int ScanFrames = 30;

        private sealed class Original
        {
            internal float Intensity, Scale, LastIntensity, LastScale;
            internal bool Enabled, LastEnabled;
        }

        private readonly Dictionary<LensFlareComponentSRP, Original> m_Touched = new Dictionary<LensFlareComponentSRP, Original>();
        private readonly List<LensFlareComponentSRP> m_Gone = new List<LensFlareComponentSRP>();
        private readonly List<LensFlareComponentSRP> m_Found = new List<LensFlareComponentSRP>();
        private int m_Scan, m_LoggedCount = -1;
        private bool m_Searched;

        // HDRP's own list of enabled flares; resolved by reflection because its element type differs between SRP versions.
        private static bool s_RegistryResolved;
        private static object s_RegistryOwner;
        private static MethodInfo s_GetData;
        private static FieldInfo s_CompField;

        public static bool IsActive(Setting s) =>
            s != null && s.GraphicsEnabled && (s.LensFlarePercent != 100 || s.LensFlareSizePercent != 100);

        public void Apply(Setting s)
        {
            if (!IsActive(s))
            {
                Restore();
                return;
            }
            if (--m_Scan <= 0) Scan();
            float intensity = s.LensFlarePercent / 100f;
            float scale = s.LensFlareSizePercent / 100f;
            foreach (var flare in m_Found)
            {
                if (flare == null) continue;
                if (!m_Touched.TryGetValue(flare, out var original))
                {
                    original = new Original { Intensity = flare.intensity, Scale = flare.scale, Enabled = flare.enabled };
                    m_Touched.Add(flare, original);
                }
                else
                {
                    // Changed by the game or another mod since the last write: that becomes the new base.
                    if (!Mathf.Approximately(flare.intensity, original.LastIntensity)) original.Intensity = flare.intensity;
                    if (!Mathf.Approximately(flare.scale, original.LastScale)) original.Scale = flare.scale;
                    if (flare.enabled != original.LastEnabled) original.Enabled = flare.enabled;
                }
                // 0 % switches the component off, so HDRP skips the flare completely.
                bool on = original.Enabled && intensity > 0f;
                if (flare.enabled != on) flare.enabled = on;
                if (on)
                {
                    float wantIntensity = original.Intensity * intensity;
                    float wantScale = original.Scale * scale;
                    if (!Mathf.Approximately(flare.intensity, wantIntensity)) flare.intensity = wantIntensity;
                    if (!Mathf.Approximately(flare.scale, wantScale)) flare.scale = wantScale;
                }
                original.LastIntensity = flare.intensity;
                original.LastScale = flare.scale;
                original.LastEnabled = flare.enabled;
            }
        }

        // Reads HDRP's flare list; FindObjectsOfType (~80 ms in a loaded city) runs only once as fallback.
        private void Scan()
        {
            m_Scan = ScanFrames;
            if (!ReadRegistry(m_Found) && !m_Searched)
            {
                m_Searched = true;
                m_Found.Clear();
                try { m_Found.AddRange(UnityEngine.Object.FindObjectsOfType<LensFlareComponentSRP>()); }
                catch (Exception) { }
            }
            m_Gone.Clear();
            foreach (var flare in m_Touched.Keys)
            {
                if (flare == null) m_Gone.Add(flare);
                else if (!m_Found.Contains(flare)) m_Found.Add(flare);
            }
            foreach (var flare in m_Gone) m_Touched.Remove(flare);
            m_Found.RemoveAll(flare => flare == null);
            if (m_Found.Count == m_LoggedCount) return;
            m_LoggedCount = m_Found.Count;
            var names = new StringBuilder();
            foreach (var flare in m_Found)
            {
                if (flare == null) continue;
                if (names.Length > 0) names.Append(", ");
                names.Append(flare.gameObject.name).Append(" [")
                    .Append(flare.lensFlareData != null ? flare.lensFlareData.name : "-").Append(']');
            }
            Mod.LogLater("Lens flares found: " + m_Found.Count + (names.Length > 0 ? " (" + names + ")" : "") +
                (s_GetData != null ? "" : " | HDRP list unavailable, searched once"));
        }

        private static bool ReadRegistry(List<LensFlareComponentSRP> into)
        {
            if (!s_RegistryResolved) ResolveRegistry();
            if (s_GetData == null) return false;
            IList list;
            try { list = s_GetData.Invoke(s_GetData.IsStatic ? null : s_RegistryOwner, null) as IList; }
            catch (Exception) { s_GetData = null; return false; }
            if (list == null) return false;
            into.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                var flare = item as LensFlareComponentSRP;
                if (flare == null && item != null)
                {
                    if (s_CompField == null) s_CompField = item.GetType().GetField("comp", BindingFlags.Public | BindingFlags.Instance);
                    flare = s_CompField?.GetValue(item) as LensFlareComponentSRP;
                }
                if (flare != null) into.Add(flare);
            }
            return true;
        }

        private static void ResolveRegistry()
        {
            s_RegistryResolved = true;
            try
            {
                var type = typeof(LensFlareComponentSRP).Assembly.GetType("UnityEngine.Rendering.LensFlareCommonSRP");
                if (type == null) return;
                s_RegistryOwner = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                var getData = type.GetMethod("GetData", BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (getData != null && typeof(IList).IsAssignableFrom(getData.ReturnType) && (getData.IsStatic || s_RegistryOwner != null))
                    s_GetData = getData;
            }
            catch (Exception) { s_GetData = null; }
        }

        public void Restore()
        {
            if (m_Touched.Count == 0) return;
            foreach (var pair in m_Touched)
            {
                var flare = pair.Key;
                var original = pair.Value;
                if (flare == null) continue;
                // Values changed by someone else in the meantime stay as they are.
                if (Mathf.Approximately(flare.intensity, original.LastIntensity)) flare.intensity = original.Intensity;
                if (Mathf.Approximately(flare.scale, original.LastScale)) flare.scale = original.Scale;
                if (flare.enabled == original.LastEnabled) flare.enabled = original.Enabled;
            }
            m_Touched.Clear();
            m_Found.Clear();
            m_Searched = false;
            m_Scan = 0;
            m_LoggedCount = -1;
        }
    }
}

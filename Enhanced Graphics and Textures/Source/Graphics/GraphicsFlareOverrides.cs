using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Advanced_Graphics
{
    // Scales every SRP lens flare (game or other mods) relative to its own values; 100 % leaves them untouched.
    internal sealed class GraphicsFlareOverrides
    {
        private const int ScanFrames = 300;

        private sealed class Original
        {
            internal float Intensity, Scale, LastIntensity, LastScale;
            internal bool Enabled, LastEnabled;
        }

        private readonly Dictionary<LensFlareComponentSRP, Original> m_Touched = new Dictionary<LensFlareComponentSRP, Original>();
        private readonly List<LensFlareComponentSRP> m_Gone = new List<LensFlareComponentSRP>();
        private LensFlareComponentSRP[] m_Found = Array.Empty<LensFlareComponentSRP>();
        private int m_Scan, m_LoggedCount = -1;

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

        // Rare search; components on inactive objects are skipped by Unity anyway.
        private void Scan()
        {
            m_Scan = ScanFrames;
            try { m_Found = UnityEngine.Object.FindObjectsOfType<LensFlareComponentSRP>(); }
            catch (Exception) { m_Found = Array.Empty<LensFlareComponentSRP>(); }
            m_Gone.Clear();
            foreach (var flare in m_Touched.Keys)
                if (flare == null) m_Gone.Add(flare);
            foreach (var flare in m_Gone) m_Touched.Remove(flare);
            if (m_Found.Length == m_LoggedCount) return;
            m_LoggedCount = m_Found.Length;
            var names = new StringBuilder();
            foreach (var flare in m_Found)
            {
                if (flare == null) continue;
                if (names.Length > 0) names.Append(", ");
                names.Append(flare.gameObject.name).Append(" [")
                    .Append(flare.lensFlareData != null ? flare.lensFlareData.name : "-").Append(']');
            }
            // Shows where the flares come from (game, Lumina, ...); 0 means none to scale.
            Mod.LogLater("Lens flares found: " + m_Found.Length + (names.Length > 0 ? " (" + names + ")" : ""));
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
            m_Found = Array.Empty<LensFlareComponentSRP>();
            m_Scan = 0;
            m_LoggedCount = -1;
        }
    }
}

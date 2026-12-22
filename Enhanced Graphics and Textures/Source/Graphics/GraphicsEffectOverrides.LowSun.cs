using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Advanced_Graphics
{
    // Smaller sun shadow map while the sun is low: long shadows make the full resolution expensive.
    internal sealed partial class GraphicsEffectOverrides
    {
        private const float LowSunHysteresis = 3f;
        private const float LowSunDelay = 0.5f;

        private HDAdditionalLightData m_LowSun;
        private bool m_LowBaseOverride;
        private int m_LowBase;
        private int m_LowRequested, m_LowApplied;
        private float m_LowSince;
        private bool m_BelowAngle;

        public int SunElevation { get; private set; } = -90;
        public bool LowSunActive => m_LowSun != null;

        // Resolution wanted for the current sun height; 0 = normal resolution.
        private int LowSunResolution(Setting s, HDAdditionalLightData sun)
        {
            float elevation = Mathf.Asin(Mathf.Clamp(-sun.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            SunElevation = Mathf.RoundToInt(elevation);
            int angle = Mathf.Clamp(s.LowSunAngle, 5, 60);
            m_BelowAngle = elevation < (m_BelowAngle ? angle + LowSunHysteresis : angle);
            int wanted = s.LowSunShadowResolution > 0 && m_BelowAngle ? Mathf.Clamp(s.LowSunShadowResolution, 512, 4096) : 0;
            // Every switch rebuilds the shadow map (visible hitch), so wait until the value is stable.
            if (wanted != m_LowRequested)
            {
                m_LowRequested = wanted;
                m_LowSince = Time.unscaledTime;
            }
            if (m_LowApplied != wanted && Time.unscaledTime - m_LowSince >= LowSunDelay) m_LowApplied = wanted;
            return m_LowApplied;
        }

        // Remembers the game's own resolution, including changes made while the reduction is active.
        private void TrackLowSunBase(HDAdditionalLightData sun, IntScalableSettingValue value, int normal)
        {
            if (normal > 0)
            {
                m_LowBase = 0;
                return;
            }
            if (m_LowBase > 0 && sun == m_LowSun && value.useOverride && value.@override == m_LastResolution) return;
            m_LowBaseOverride = value.useOverride;
            m_LowBase = value.useOverride ? value.@override : int.MaxValue;
        }

        private void RestoreLowSun()
        {
            if (m_LowSun != null && m_LowBase > 0)
            {
                if (m_LowBaseOverride) m_LowSun.SetShadowResolution(m_LowBase);
                m_LowSun.SetShadowResolutionOverride(m_LowBaseOverride);
                Mod.LogLater("Graphics sun shadow map back to the game value.");
            }
            m_LowSun = null;
            m_LowBase = 0;
        }
    }
}

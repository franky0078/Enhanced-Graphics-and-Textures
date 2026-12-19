using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Advanced_Graphics
{
    // Own only the requested parameters. Removing the volume releases all overrides.
    internal sealed class GraphicsLightingOverrides
    {
        private GameObject m_Holder;
        private Volume m_Volume;
        private VolumeProfile m_Profile;
        private Bloom m_Bloom;
        private PhysicallyBasedSky m_Sky;
        private Volume m_GameLightingVolume;
        private int m_LightingLookupFrames;
        private HDAdditionalLightData m_Sun;
        private Color m_BaseFlareTint, m_LastFlareTint;
        private float m_BaseFlareSize, m_LastFlareSize;
        private float m_BaseFlareFalloff, m_LastFlareFalloff;
        private bool m_TouchedSun;
        // 0 = sun not in view, 1 = looking straight at it; smoothed like an eye adapting.
        private float m_GlareWeight;
        private readonly List<Volume> m_GameVolumes = new List<Volume>();
        private int m_VolumeRefresh;

        public void ApplyVolume(Setting options)
        {
            if (options == null) return;
            bool bloom = options.BloomMode != Setting.BloomControl.GameDefault ||
                !Mathf.Approximately(options.BloomIntensity, 0.2f);
            bool sky = !Mathf.Approximately(options.SkyExposure, 0f);
            float glare = GlareFactor(options);
            bool glareOn = options.BloomMode != Setting.BloomControl.Disabled && Mathf.Abs(glare - 1f) > 0.001f;
            float baseBloom = bloom ? FiniteClamp(options.BloomIntensity, 0f, 1f, 0.2f) : -1f;
            float gameDirt = -1f;
            if (glareOn)
            {
                // Game default: glare scales the bloom the game (or Lumina) currently uses.
                if (--m_VolumeRefresh <= 0) RefreshGameVolumes();
                if (!bloom) baseBloom = GameBloom(false);
                gameDirt = GameBloom(true);
                glareOn = baseBloom >= 0f;
            }
            if (!bloom && !sky && !glareOn)
            {
                if (m_Volume != null) m_Volume.enabled = false;
                return;
            }
            if (m_Volume == null)
            {
                m_Holder = new GameObject("Enhanced Graphics lighting") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(m_Holder);
                m_Volume = m_Holder.AddComponent<Volume>();
                m_Volume.isGlobal = true;
                m_Volume.priority = 10000f;
                m_Volume.weight = 1f;
                m_Profile = ScriptableObject.CreateInstance<VolumeProfile>();
                m_Profile.hideFlags = HideFlags.HideAndDontSave;
                m_Volume.sharedProfile = m_Profile;
                m_Bloom = m_Profile.Add<Bloom>();
                m_Sky = m_Profile.Add<PhysicallyBasedSky>();
            }
            m_Bloom.active = bloom || glareOn;
            m_Bloom.intensity.Override(options.BloomMode == Setting.BloomControl.Disabled ?
                0f : Mathf.Clamp01(baseBloom * (glareOn ? glare : 1f)));
            // Lens dirt lights up when looking into the sun, so it follows the glare too.
            if (glareOn && gameDirt > 0f) m_Bloom.dirtIntensity.Override(gameDirt * glare);
            else m_Bloom.dirtIntensity.overrideState = false;

            m_Sky.active = false;
            if (sky)
            {
                if (m_GameLightingVolume == null && m_LightingLookupFrames-- <= 0)
                {
                    m_LightingLookupFrames = 60;
                    var holder = GameObject.Find("LightingPostProcessVolume");
                    m_GameLightingVolume = holder != null ? holder.GetComponent<Volume>() : null;
                }
             
                var profile = m_GameLightingVolume == null ? null :
                    m_GameLightingVolume.HasInstantiatedProfile() ? m_GameLightingVolume.profile : m_GameLightingVolume.sharedProfile;
                if (profile != null && profile.TryGet<PhysicallyBasedSky>(out var original))
                {
                    m_Sky.exposure.Override(original.exposure.value +
                        FiniteClamp(options.SkyExposure, -5f, 5f, 0f));
                    m_Sky.active = true;
                }
            }
            m_Volume.enabled = m_Bloom.active || m_Sky.active;
        }

        // Per frame before ApplyVolume: how directly the camera looks at the sun.
        public void UpdateGlare(Setting options, HDAdditionalLightData sun)
        {
            float target = 0f;
            if (options != null && options.SunGlarePercent != 100 && sun != null)
            {
                var camera = Camera.main;
                var toSun = -sun.transform.forward;
                if (camera != null && toSun.y > 0f)
                {
                    var view = camera.WorldToViewportPoint(camera.transform.position + toSun * 1000f);
                    if (view.z > 0f)
                    {
                        // Full inside the inner screen, fading out a little beyond the edges; none at night.
                        float edge = Mathf.Max(Mathf.Abs(view.x - 0.5f), Mathf.Abs(view.y - 0.5f));
                        target = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, edge))) * Mathf.Clamp01(toSun.y * 10f);
                    }
                }
            }
            float step = 1f - Mathf.Exp(-4f * Mathf.Min(Time.unscaledDeltaTime, 0.25f));
            m_GlareWeight = Mathf.Abs(target - m_GlareWeight) < 0.001f ? target : m_GlareWeight + (target - m_GlareWeight) * step;
        }

        private float GlareFactor(Setting options) =>
            Mathf.Lerp(1f, Mathf.Clamp(options.SunGlarePercent, 0, Setting.MaxSunGlarePercent) / 100f, m_GlareWeight);

        // The mod's own volumes are left out, so the value always comes from the game or another mod.
        private void RefreshGameVolumes()
        {
            m_VolumeRefresh = 120;
            m_GameVolumes.Clear();
            Volume[] volumes;
            try { volumes = VolumeManager.instance.GetVolumes(~0); }
            catch (Exception) { return; }
            foreach (var volume in volumes)
            {
                if (volume == null || !volume.isGlobal) continue;
                var name = volume.gameObject.name;
                if (name.StartsWith("Enhanced Graphics", StringComparison.Ordinal) ||
                    name.StartsWith("Advanced Graphics", StringComparison.Ordinal)) continue;
                m_GameVolumes.Add(volume);
            }
        }

        // Highest-priority active value; -1 = no volume sets it.
        private float GameBloom(bool dirt)
        {
            for (int i = m_GameVolumes.Count - 1; i >= 0; i--)
            {
                var volume = m_GameVolumes[i];
                if (volume == null || !volume.enabled || volume.weight <= 0f || !volume.gameObject.activeInHierarchy) continue;
                var profile = volume.HasInstantiatedProfile() ? volume.profile : volume.sharedProfile;
                if (profile == null || !profile.TryGet<Bloom>(out var bloom) || bloom == null || !bloom.active) continue;
                if (dirt ? bloom.dirtIntensity.overrideState : bloom.intensity.overrideState)
                    return dirt ? bloom.dirtIntensity.value : bloom.intensity.value;
            }
            return -1f;
        }

        public void ApplySun(Setting options, HDAdditionalLightData sun)
        {
            if (sun != m_Sun)
            {
                RestoreSun();
                m_Sun = sun;
                if (sun != null)
                {
                    m_BaseFlareTint = sun.flareTint;
                    m_BaseFlareSize = sun.flareSize;
                    m_BaseFlareFalloff = sun.flareFalloff;
                }
            }
            if (sun == null || options == null) return;
            if (!m_TouchedSun || sun.flareTint != m_LastFlareTint)
                m_BaseFlareTint = sun.flareTint;
            if (!m_TouchedSun || !Mathf.Approximately(sun.flareSize, m_LastFlareSize))
                m_BaseFlareSize = sun.flareSize;
            if (!m_TouchedSun || !Mathf.Approximately(sun.flareFalloff, m_LastFlareFalloff))
                m_BaseFlareFalloff = sun.flareFalloff;
            var strength = FiniteClamp(options.SunBloomStrength, 0f, 5f, 1f);
            if (Mathf.Approximately(strength, 1f))
            {
                RestoreSun();
                return;
            }
            var radius = m_BaseFlareSize > 0f ? m_BaseFlareSize : 2f;
            // A large exponent can confine the entire halo to the sun disk.
            var size = Mathf.Clamp(Mathf.Max(radius * strength, 2f * (strength - 1f)), 0f, 90f);
            var falloff = strength > 0f ? Mathf.Clamp(
                FiniteClamp(m_BaseFlareFalloff, 1f, 64f, 4f) / (strength * strength), 1f, 64f) : 4f;
            var tint = m_BaseFlareTint;
            if (Mathf.Max(tint.r, Mathf.Max(tint.g, tint.b)) <= 0.0001f)
                tint = Color.white;
            var gain = strength > 1f ? strength * strength : strength;
            tint.r *= gain;
            tint.g *= gain;
            tint.b *= gain;
            if (sun.flareTint != tint) sun.flareTint = tint;
            if (!Mathf.Approximately(sun.flareSize, size)) sun.flareSize = size;
            if (!Mathf.Approximately(sun.flareFalloff, falloff)) sun.flareFalloff = falloff;
            m_LastFlareFalloff = sun.flareFalloff;
            m_LastFlareTint = sun.flareTint;
            m_LastFlareSize = sun.flareSize;
            m_TouchedSun = true;
        }

        private static float FiniteClamp(float value, float min, float max, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
        }

        private void RestoreSun()
        {
            if (m_Sun != null && m_TouchedSun && m_Sun.flareTint == m_LastFlareTint)
                m_Sun.flareTint = m_BaseFlareTint;
            if (m_Sun != null && m_TouchedSun && Mathf.Approximately(m_Sun.flareSize, m_LastFlareSize))
                m_Sun.flareSize = m_BaseFlareSize;
            if (m_Sun != null && m_TouchedSun && Mathf.Approximately(m_Sun.flareFalloff, m_LastFlareFalloff))
                m_Sun.flareFalloff = m_BaseFlareFalloff;
            m_TouchedSun = false;
        }

        public void Restore()
        {
            RestoreSun();
            m_Sun = null;
            if (m_Holder != null) UnityEngine.Object.Destroy(m_Holder);
            if (m_Profile != null)
            {
                foreach (var component in m_Profile.components)
                    if (component != null) UnityEngine.Object.Destroy(component);
                UnityEngine.Object.Destroy(m_Profile);
            }
            m_Holder = null;
            m_Volume = null;
            m_Profile = null;
            m_Bloom = null;
            m_Sky = null;
            m_GameLightingVolume = null;
            m_LightingLookupFrames = 0;
            m_GlareWeight = 0f;
            m_GameVolumes.Clear();
            m_VolumeRefresh = 0;
        }
    }
}

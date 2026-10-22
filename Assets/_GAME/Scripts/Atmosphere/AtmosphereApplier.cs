using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vesper.Atmosphere
{
    public static class AtmosphereApplier
    {
        private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int StarDensityId = Shader.PropertyToID("_StarDensity");
        private static readonly int StarBrightnessId = Shader.PropertyToID("_StarBrightness");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int MoonSizeId = Shader.PropertyToID("_MoonSize");
        private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");

        private static readonly int GroundFogColorId = Shader.PropertyToID("_VesperGroundFogColor");
        private static readonly int GroundFogId = Shader.PropertyToID("_VesperGroundFog");
        private static readonly int MoonRimId = Shader.PropertyToID("_VesperMoonRim");

        private static readonly Dictionary<object, float> FogSources = new Dictionary<object, float>();
        private static readonly object DefaultFogSource = new object();
        private static float fogBaseDensity;
        private static float fogMultiplier = 1f;

        public static float FogMultiplier => fogMultiplier;

        public static void SetFogMultiplier(float multiplier) => SetFogMultiplier(DefaultFogSource, multiplier);

        // Несколько источников (поводок, петля метро…) — берётся самый густой.
        public static void SetFogMultiplier(object source, float multiplier)
        {
            if (source == null)
                return;
            if (multiplier <= 1f)
                FogSources.Remove(source);
            else
                FogSources[source] = multiplier;

            var combined = 1f;
            foreach (var value in FogSources.Values)
                combined = Mathf.Max(combined, value);
            if (Mathf.Approximately(combined, fogMultiplier))
                return;
            fogMultiplier = combined;
            if (Application.isPlaying)
                RenderSettings.fogDensity = fogBaseDensity * fogMultiplier;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            FogSources.Clear();
            fogMultiplier = 1f;
        }

        public static void ApplyGlobals(in AtmosphereValues v)
        {
            var mist = v.fogColor * 1.7f + v.ambientSky * 0.25f;
            mist.a = 1f;
            Shader.SetGlobalColor(GroundFogColorId, mist);
            Shader.SetGlobalFloat(GroundFogId, v.groundFog);
            Shader.SetGlobalFloat(MoonRimId, v.moonRim);
        }

        public static void ApplyRender(in AtmosphereValues v, Material sky, Light moon, Texture reflection)
        {
            ApplyGlobals(v);
            RenderSettings.fog = v.fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = v.fogColor;
            fogBaseDensity = v.fogDensity;
            RenderSettings.fogDensity = v.fogDensity * (Application.isPlaying ? fogMultiplier : 1f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = v.ambientSky;
            RenderSettings.ambientEquatorColor = v.ambientEquator;
            RenderSettings.ambientGroundColor = v.ambientGround;

            if (reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = reflection;
            }

            RenderSettings.reflectionIntensity = v.reflectionIntensity;

            var rotation = Quaternion.Euler(v.lightPitch, v.lightYaw, 0f);
            if (sky != null)
            {
                sky.SetColor(ZenithId, v.skyZenith);
                sky.SetColor(HorizonId, v.skyHorizon);
                sky.SetColor(GroundId, v.skyGround);
                sky.SetFloat(ExposureId, v.skyExposure);
                sky.SetFloat(StarDensityId, v.starDensity);
                sky.SetFloat(StarBrightnessId, v.starBrightness);
                sky.SetColor(MoonColorId, v.moonColor);
                sky.SetFloat(MoonSizeId, v.moonSize);
                sky.SetVector(MoonDirectionId, rotation * Vector3.back);
                RenderSettings.skybox = sky;
            }

            if (moon != null)
            {
                moon.transform.rotation = rotation;
                moon.color = v.lightColor;
                moon.intensity = v.lightIntensity;
                moon.shadowStrength = v.shadowStrength;
                moon.enabled = v.lightIntensity > 0.001f;
                RenderSettings.sun = moon;
            }
        }

        public static VolumeProfile CreateProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Atmosphere";
            FillProfile(profile);
            return profile;
        }

        public static void FillProfile(VolumeProfile profile)
        {
            Ensure<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            Ensure<ColorAdjustments>(profile);
            Ensure<WhiteBalance>(profile);
            Ensure<Vignette>(profile).smoothness.Override(0.45f);
            var grain = Ensure<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Medium2);
            grain.response.Override(0.6f);
            var bloom = Ensure<Bloom>(profile);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Half);
            bloom.maxIterations.Override(5);
            bloom.scatter.Override(0.65f);
        }

        public static void ApplyProfile(VolumeProfile profile, in AtmosphereValues v)
        {
            if (profile == null)
                return;

            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(v.postExposure);
                color.contrast.Override(v.contrast);
                color.saturation.Override(v.saturation);
                color.colorFilter.Override(v.colorFilter);
            }

            if (profile.TryGet(out WhiteBalance balance))
            {
                balance.temperature.Override(v.temperature);
                balance.tint.Override(v.tint);
            }

            if (profile.TryGet(out Vignette vignette))
                vignette.intensity.Override(v.vignette);

            if (profile.TryGet(out FilmGrain grain))
                grain.intensity.Override(v.grain);

            if (profile.TryGet(out Bloom bloom))
            {
                bloom.intensity.Override(v.bloomIntensity);
                bloom.threshold.Override(v.bloomThreshold);
            }
        }

        public static VolumeProfile CreateFadeProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "BlinkFade";
            Ensure<ColorAdjustments>(profile).colorFilter.Override(Color.black);
            Ensure<FilmGrain>(profile).intensity.Override(0f);
            Ensure<Bloom>(profile).intensity.Override(0f);
            return profile;
        }

        private static T Ensure<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
                return component;
            component = profile.Add<T>();
            return component;
        }
    }
}

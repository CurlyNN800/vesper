using System;
using UnityEngine;

namespace Vesper.Atmosphere
{
    [Serializable]
    public struct AtmosphereValues
    {
        [Header("Небо")]
        public Color skyZenith;
        public Color skyHorizon;
        public Color skyGround;
        [Min(0f)] public float skyExposure;
        [Range(0f, 1f)] public float starDensity;
        [Min(0f)] public float starBrightness;
        [ColorUsage(false, true)] public Color moonColor;
        [Range(0f, 0.2f)] public float moonSize;

        [Header("Луна / солнце")]
        [Range(-10f, 90f)] public float lightPitch;
        public float lightYaw;
        public Color lightColor;
        [Min(0f)] public float lightIntensity;
        [Range(0f, 1f)] public float shadowStrength;
        [Tooltip("Лунный контур силуэтов деревьев")]
        [Range(0f, 3f)] public float moonRim;

        [Header("Туман")]
        public Color fogColor;
        [Min(0f)] public float fogDensity;
        [Tooltip("Плотность низкого стелющегося тумана (слои над землёй)")]
        [Range(0f, 1f)] public float groundFog;

        [Header("Окружение")]
        [ColorUsage(false, true)] public Color ambientSky;
        [ColorUsage(false, true)] public Color ambientEquator;
        [ColorUsage(false, true)] public Color ambientGround;
        [Range(0f, 1f)] public float reflectionIntensity;

        [Header("Цветокоррекция")]
        public float postExposure;
        [Range(-100f, 100f)] public float contrast;
        [Range(-100f, 100f)] public float saturation;
        [ColorUsage(false, true)] public Color colorFilter;
        [Range(-100f, 100f)] public float temperature;
        [Range(-100f, 100f)] public float tint;

        [Header("Эффекты")]
        [Range(0f, 1f)] public float vignette;
        [Range(0f, 1f)] public float grain;
        [Min(0f)] public float bloomIntensity;
        [Min(0f)] public float bloomThreshold;

        public static AtmosphereValues Default => new AtmosphereValues
        {
            skyZenith = new Color(0.02f, 0.03f, 0.07f),
            skyHorizon = new Color(0.07f, 0.085f, 0.115f),
            skyGround = new Color(0.01f, 0.01f, 0.012f),
            skyExposure = 1f,
            starDensity = 0.4f,
            starBrightness = 1f,
            moonColor = new Color(0.8f, 0.85f, 1f),
            moonSize = 0.03f,
            lightPitch = 35f,
            lightYaw = -30f,
            lightColor = new Color(0.6f, 0.7f, 0.9f),
            lightIntensity = 0.25f,
            shadowStrength = 0.8f,
            moonRim = 1f,
            fogColor = new Color(0.06f, 0.075f, 0.1f),
            fogDensity = 0.02f,
            groundFog = 0.6f,
            ambientSky = new Color(0.2f, 0.23f, 0.32f),
            ambientEquator = new Color(0.12f, 0.14f, 0.19f),
            ambientGround = new Color(0.05f, 0.055f, 0.07f),
            reflectionIntensity = 0.2f,
            postExposure = 0f,
            contrast = 10f,
            saturation = -30f,
            colorFilter = Color.white,
            temperature = -15f,
            tint = 0f,
            vignette = 0.35f,
            grain = 0.25f,
            bloomIntensity = 0.4f,
            bloomThreshold = 1f
        };

        public static AtmosphereValues Lerp(AtmosphereValues a, AtmosphereValues b, float t)
        {
            t = Mathf.Clamp01(t);
            return new AtmosphereValues
            {
                skyZenith = Color.Lerp(a.skyZenith, b.skyZenith, t),
                skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t),
                skyGround = Color.Lerp(a.skyGround, b.skyGround, t),
                skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t),
                starDensity = Mathf.Lerp(a.starDensity, b.starDensity, t),
                starBrightness = Mathf.Lerp(a.starBrightness, b.starBrightness, t),
                moonColor = Color.Lerp(a.moonColor, b.moonColor, t),
                moonSize = Mathf.Lerp(a.moonSize, b.moonSize, t),
                lightPitch = Mathf.Lerp(a.lightPitch, b.lightPitch, t),
                lightYaw = Mathf.LerpAngle(a.lightYaw, b.lightYaw, t),
                lightColor = Color.Lerp(a.lightColor, b.lightColor, t),
                lightIntensity = Mathf.Lerp(a.lightIntensity, b.lightIntensity, t),
                shadowStrength = Mathf.Lerp(a.shadowStrength, b.shadowStrength, t),
                moonRim = Mathf.Lerp(a.moonRim, b.moonRim, t),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                groundFog = Mathf.Lerp(a.groundFog, b.groundFog, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                reflectionIntensity = Mathf.Lerp(a.reflectionIntensity, b.reflectionIntensity, t),
                postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t),
                contrast = Mathf.Lerp(a.contrast, b.contrast, t),
                saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                colorFilter = Color.Lerp(a.colorFilter, b.colorFilter, t),
                temperature = Mathf.Lerp(a.temperature, b.temperature, t),
                tint = Mathf.Lerp(a.tint, b.tint, t),
                vignette = Mathf.Lerp(a.vignette, b.vignette, t),
                grain = Mathf.Lerp(a.grain, b.grain, t),
                bloomIntensity = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, t),
                bloomThreshold = Mathf.Lerp(a.bloomThreshold, b.bloomThreshold, t)
            };
        }

        public AtmosphereValues ForLocation(LocationTuning tuning)
        {
            var result = this;
            result.skyExposure *= tuning.skyScale;
            result.lightIntensity *= tuning.lightScale;
            result.fogColor = Scale(fogColor, tuning.fogColorScale);
            result.fogDensity *= tuning.fogDensityScale;
            result.groundFog = Mathf.Clamp01(groundFog * tuning.groundFogScale);
            result.ambientSky = Scale(ambientSky, tuning.ambientScale);
            result.ambientEquator = Scale(ambientEquator, tuning.ambientScale);
            result.ambientGround = Scale(ambientGround, tuning.ambientScale);
            result.reflectionIntensity *= tuning.ambientScale;
            result.postExposure += tuning.exposureOffset;
            result.vignette = Mathf.Clamp01(vignette + tuning.vignetteOffset);
            return result;
        }

        private static Color Scale(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    }

    [Serializable]
    public struct LocationTuning
    {
        [Tooltip("Множитель яркости неба (под землёй можно 0)")]
        [Min(0f)] public float skyScale;
        [Tooltip("Множитель луны. 0 — направленный свет выключен")]
        [Min(0f)] public float lightScale;
        [Min(0f)] public float ambientScale;
        [Min(0f)] public float fogColorScale;
        [Min(0f)] public float fogDensityScale;
        public float exposureOffset;
        [Range(-1f, 1f)] public float vignetteOffset;
        [Min(0f)] public float groundFogScale;

        public static LocationTuning Outdoor => new LocationTuning
        {
            skyScale = 1f,
            lightScale = 1f,
            ambientScale = 1f,
            fogColorScale = 1f,
            fogDensityScale = 1f,
            groundFogScale = 1f
        };
    }
}

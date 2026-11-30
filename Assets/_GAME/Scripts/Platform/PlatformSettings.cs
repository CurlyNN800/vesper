using System;
using UnityEngine;

namespace Vesper.Platform
{
    public static class PlatformSettings
    {
        private const string Key = "Vesper.PlatformIntensity";
        private const string InvertPitchKey = "Vesper.PlatformInvertPitch";
        private const string InvertRollKey = "Vesper.PlatformInvertRoll";

        public const float Min = 0f;
        public const float Max = 1.5f;
        public const float Step = 0.25f;

        private static float? intensity;
        private static bool? invertPitch;
        private static bool? invertRoll;

        public static event Action<float> IntensityChanged;
        public static event Action InvertChanged;

        public static float Intensity
        {
            get
            {
                intensity ??= Mathf.Clamp(PlayerPrefs.GetFloat(Key, 0.5f), Min, Max);
                return intensity.Value;
            }
            set
            {
                var clamped = Mathf.Clamp(Mathf.Round(value / Step) * Step, Min, Max);
                if (intensity.HasValue && Mathf.Approximately(intensity.Value, clamped))
                    return;
                intensity = clamped;
                PlayerPrefs.SetFloat(Key, clamped);
                IntensityChanged?.Invoke(clamped);
            }
        }

        public static bool InvertPitch
        {
            get
            {
                invertPitch ??= PlayerPrefs.GetInt(InvertPitchKey, 0) != 0;
                return invertPitch.Value;
            }
            set
            {
                if (InvertPitch == value)
                    return;
                invertPitch = value;
                PlayerPrefs.SetInt(InvertPitchKey, value ? 1 : 0);
                InvertChanged?.Invoke();
            }
        }

        public static bool InvertRoll
        {
            get
            {
                invertRoll ??= PlayerPrefs.GetInt(InvertRollKey, 0) != 0;
                return invertRoll.Value;
            }
            set
            {
                if (InvertRoll == value)
                    return;
                invertRoll = value;
                PlayerPrefs.SetInt(InvertRollKey, value ? 1 : 0);
                InvertChanged?.Invoke();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            intensity = null;
            invertPitch = null;
            invertRoll = null;
            IntensityChanged = null;
            InvertChanged = null;
        }
    }
}

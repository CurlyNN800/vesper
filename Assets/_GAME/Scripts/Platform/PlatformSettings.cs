using System;
using UnityEngine;

namespace Vesper.Platform
{
    public static class PlatformSettings
    {
        private const string Key = "Vesper.PlatformIntensity";

        public const float Min = 0f;
        public const float Max = 1.5f;
        public const float Step = 0.25f;

        private static float? intensity;

        public static event Action<float> IntensityChanged;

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            intensity = null;
            IntensityChanged = null;
        }
    }
}

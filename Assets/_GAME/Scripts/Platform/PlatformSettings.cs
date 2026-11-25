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

        public static event Action InvertChanged;
        public static event Action<float> IntensityChanged;

        public static float Intensity
        {
            get
            {
                intensity ??= Mathf.Clamp(PlayerPrefs.GetFloat(Key, 1f), Min, Max);
                return intensity.Value;
            }
            set
            {
                var clamped = Mathf.Clamp(Mathf.Round(value / Step) * Step, Min, Max);
                if (intensity.HasValue && Mathf.Approximately(intensity.Value, clamped))
                    return;
                intensity = clamped;
                PlayerPrefs.SetFloat(Key, clamped);
                PlayerPrefs.Save();
                IntensityChanged?.Invoke(clamped);
            }
        }

        public static bool InvertPitch
        {
            get
            {
                invertPitch ??= PlayerPrefs.GetInt(InvertPitchKey, 0) == 1;
                return invertPitch.Value;
            }
            set
            {
                if (InvertPitch == value)
                    return;
                invertPitch = value;
                Store(InvertPitchKey, value);
            }
        }

        public static bool InvertRoll
        {
            get
            {
                invertRoll ??= PlayerPrefs.GetInt(InvertRollKey, 0) == 1;
                return invertRoll.Value;
            }
            set
            {
                if (InvertRoll == value)
                    return;
                invertRoll = value;
                Store(InvertRollKey, value);
            }
        }

        public static string IntensityLabel => $"Интенсивность платформы: {Intensity * 100f:0}%";

        public static string InvertPitchLabel => $"Инверсия pitch: {(InvertPitch ? "вкл" : "выкл")}";

        public static string InvertRollLabel => $"Инверсия roll: {(InvertRoll ? "вкл" : "выкл")}";

        private static void Store(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
            InvertChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            intensity = null;
            invertPitch = null;
            invertRoll = null;
            InvertChanged = null;
            IntensityChanged = null;
        }
    }
}

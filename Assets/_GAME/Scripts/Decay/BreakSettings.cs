using System;
using UnityEngine;

namespace Vesper.Decay
{
    public static class BreakSettings
    {
        public enum Frequency
        {
            Off,
            Rare,
            Normal,
            Often
        }

        public const string FrequencyKey = "Vesper.BreaksFrequency";
        public const string StrengthKey = "Vesper.BreaksStrength";
        public const float Step = 0.1f;

        private static Frequency? frequency;
        private static float? strength;

        public static event Action Changed;

        public static Frequency Rate
        {
            get
            {
                frequency ??= (Frequency)Mathf.Clamp(PlayerPrefs.GetInt(FrequencyKey, (int)Frequency.Normal), 0, 3);
                return frequency.Value;
            }
            set
            {
                if (Rate == value)
                    return;
                frequency = value;
                PlayerPrefs.SetInt(FrequencyKey, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float Strength
        {
            get
            {
                strength ??= Snap(PlayerPrefs.GetFloat(StrengthKey, 1f));
                return strength.Value;
            }
            set
            {
                var snapped = Snap(value);
                if (Mathf.Approximately(Strength, snapped))
                    return;
                strength = snapped;
                PlayerPrefs.SetFloat(StrengthKey, snapped);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static bool Enabled => Rate != Frequency.Off;

        public static float IntervalScale => Rate switch
        {
            Frequency.Rare => 2f,
            Frequency.Often => 0.5f,
            _ => 1f
        };

        public static string FrequencyLabel => $"Прорывы реальности: {Rate switch { Frequency.Off => "выкл", Frequency.Rare => "редко", Frequency.Often => "часто", _ => "норма" }}";

        public static string StrengthLabel => $"Сила прорывов: {Strength * 100f:0}%";

        public static void Next() => Rate = (Frequency)(((int)Rate + 1) % 4);

        private static float Snap(float value) => Mathf.Clamp01(Mathf.Round(value / Step) * Step);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            frequency = null;
            strength = null;
            Changed = null;
        }
    }
}

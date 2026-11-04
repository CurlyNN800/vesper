using System;
using UnityEngine;

namespace Vesper.Combat
{
    public static class HapticsSettings
    {
        private const string PrefsKey = "Vesper.HapticsStrength";

        private static readonly float[] Levels = { 0f, 0.5f, 1f };
        private static float? strength;

        public static event Action<float> Changed;

        public static float Strength
        {
            get
            {
                strength ??= Nearest(PlayerPrefs.GetFloat(PrefsKey, 1f));
                return strength.Value;
            }
            set
            {
                var level = Nearest(value);
                if (Mathf.Approximately(Strength, level))
                    return;
                strength = level;
                PlayerPrefs.SetFloat(PrefsKey, level);
                PlayerPrefs.Save();
                Changed?.Invoke(level);
            }
        }

        public static string Label => $"Вибрация контроллеров: {Strength * 100f:0}%";

        public static void Next()
        {
            var index = Array.IndexOf(Levels, Strength);
            Strength = Levels[(index + 1) % Levels.Length];
        }

        private static float Nearest(float value)
        {
            var best = Levels[0];
            foreach (var level in Levels)
            {
                if (Mathf.Abs(level - value) < Mathf.Abs(best - value))
                    best = level;
            }

            return best;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            strength = null;
            Changed = null;
        }
    }
}

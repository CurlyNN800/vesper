using System;
using UnityEngine;

namespace Vesper.Combat
{
    public static class GloveSettings
    {
        private const string EnabledKey = "Vesper.GlovesEnabled";
        private const string StrengthKey = "Vesper.GlovesStrength";

        public const float Step = 0.25f;

        private static bool? enabled;
        private static float? strength;

        public static event Action Changed;

        public static bool Enabled
        {
            get
            {
                enabled ??= PlayerPrefs.GetInt(EnabledKey, 1) == 1;
                return enabled.Value;
            }
            set
            {
                if (Enabled == value)
                    return;
                enabled = value;
                PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0);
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

        public static string EnabledLabel => $"Перчатки: {(Enabled ? "вкл" : "выкл")}";

        public static string StrengthLabel => $"Сила перчаток: {Strength * 100f:0}%";

        private static float Snap(float value) => Mathf.Clamp01(Mathf.Round(value / Step) * Step);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            enabled = null;
            strength = null;
            Changed = null;
        }
    }
}

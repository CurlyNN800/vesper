using System;
using UnityEngine;

namespace Vesper.Enemies
{
    public static class PeacefulMode
    {
        private const string PrefsKey = "Vesper.Peaceful";

        private static bool? enabled;

        public static event Action<bool> Changed;

        public static bool Enabled
        {
            get
            {
                enabled ??= PlayerPrefs.GetInt(PrefsKey, 0) == 1;
                return enabled.Value;
            }
            set
            {
                if (Enabled == value)
                    return;
                enabled = value;
                PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Debug.Log(value ? "[Peaceful] Мирный режим: монстров нет" : "[Peaceful] Мирный режим выключен");
                if (value)
                    MutantSpawner.Instance?.DespawnAll();
                Changed?.Invoke(value);
            }
        }

        public static string Label => $"Мирный режим (без монстров): {(Enabled ? "вкл" : "выкл")}";

        public static void Toggle() => Enabled = !Enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            enabled = null;
            Changed = null;
        }
    }
}

using System;
using UnityEngine;

namespace Vesper.Debugging
{
    public static class FpsSettings
    {
        private const string Key = "Vesper.FpsOverlay";

        private static bool? visible;

        public static event Action<bool> Changed;

        public static bool Visible
        {
            get
            {
                visible ??= PlayerPrefs.GetInt(Key, 0) == 1;
                return visible.Value;
            }
            set
            {
                if (Visible == value)
                    return;
                visible = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        public static string Label => $"Оверлей FPS: {(Visible ? "вкл" : "выкл")}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            visible = null;
            Changed = null;
        }
    }
}

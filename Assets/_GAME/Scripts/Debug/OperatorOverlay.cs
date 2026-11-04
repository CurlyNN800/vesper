using System;
using UnityEngine;

namespace Vesper.Debugging
{
    public static class OperatorOverlay
    {
        private const string PrefsKey = "Vesper.OperatorOverlay";

        private static bool? visible;

        public static event Action<bool> Changed;

        public static bool Visible
        {
            get
            {
                visible ??= PlayerPrefs.GetInt(PrefsKey, Application.isEditor ? 1 : 0) == 1;
                return visible.Value;
            }
            set
            {
                if (Visible == value)
                    return;
                visible = value;
                PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        public static void Toggle() => Visible = !Visible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            visible = null;
            Changed = null;
        }
    }
}

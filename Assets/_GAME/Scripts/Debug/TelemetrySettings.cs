using System;
using UnityEngine;

namespace Vesper.Debugging
{
    public static class TelemetrySettings
    {
        private const string Key = "Vesper.Telemetry";

        public const string Argument = "-telemetry";

        private static bool? enabled;
        private static bool? forced;

        public static event Action<bool> Changed;

        public static bool Forced
        {
            get
            {
                forced ??= Array.IndexOf(Environment.GetCommandLineArgs(), Argument) >= 0;
                return forced.Value;
            }
        }

        public static bool Enabled
        {
            get
            {
                enabled ??= PlayerPrefs.GetInt(Key, 0) == 1;
                return enabled.Value;
            }
            set
            {
                if (Enabled == value)
                    return;
                enabled = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        public static bool Active => Enabled || Forced;

        public static string Label => Forced ? "Телеметрия: вкл (ключ запуска)" : $"Телеметрия: {(Enabled ? "вкл" : "выкл")}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            enabled = null;
            forced = null;
            Changed = null;
        }
    }
}

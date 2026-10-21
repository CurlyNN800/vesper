using System;
using UnityEngine;

namespace Vesper.Cutscenes
{
    public static class CutsceneEvents
    {
        public static event Action<string> Started;
        public static event Action<string> Ended;
        public static event Action<string> PlatformTilt;
        public static event Action<string> Heartbeat;
        public static event Action<string> Gunshot;
        public static event Action<string> TitleShown;

        internal static void RaiseStarted(string id) => Started?.Invoke(id);
        internal static void RaiseEnded(string id) => Ended?.Invoke(id);
        internal static void RaisePlatformTilt(string id) => PlatformTilt?.Invoke(id);
        internal static void RaiseHeartbeat(string id) => Heartbeat?.Invoke(id);
        internal static void RaiseGunshot(string id) => Gunshot?.Invoke(id);
        internal static void RaiseTitleShown(string id) => TitleShown?.Invoke(id);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Started = null;
            Ended = null;
            PlatformTilt = null;
            Heartbeat = null;
            Gunshot = null;
            TitleShown = null;
        }
    }
}

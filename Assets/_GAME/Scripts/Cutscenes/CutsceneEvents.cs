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
        public static event Action<string> FinaleShot;
        public static event Action<string> Pulse;
        public static event Action<string> RadioBeep;
        public static event Action<string> Silence;
        public static event Action<string> Struggle;
        public static event Action<string> MemoryStarted;
        public static event Action<string> MemoryEnded;
        public static event Action<string> Cue;
        public static event Action<string, float> Poison;
        public static event Action<string, CutsceneMotionMark> Motion;

        internal static void RaiseStarted(string id) => Started?.Invoke(id);
        internal static void RaiseEnded(string id) => Ended?.Invoke(id);
        internal static void RaisePlatformTilt(string id) => PlatformTilt?.Invoke(id);
        internal static void RaiseHeartbeat(string id) => Heartbeat?.Invoke(id);
        internal static void RaiseGunshot(string id) => Gunshot?.Invoke(id);
        internal static void RaiseTitleShown(string id) => TitleShown?.Invoke(id);
        internal static void RaiseFinaleShot(string id) => FinaleShot?.Invoke(id);
        internal static void RaisePulse(string id) => Pulse?.Invoke(id);
        internal static void RaiseRadioBeep(string id) => RadioBeep?.Invoke(id);
        internal static void RaiseSilence(string id) => Silence?.Invoke(id);
        internal static void RaiseStruggle(string id) => Struggle?.Invoke(id);
        internal static void RaiseMemoryStarted(string id) => MemoryStarted?.Invoke(id);
        internal static void RaiseMemoryEnded(string id) => MemoryEnded?.Invoke(id);
        internal static void RaiseCue(string cue) => Cue?.Invoke(cue);
        internal static void RaisePoison(string id, float level) => Poison?.Invoke(id, level);
        internal static void RaiseMotion(string id, CutsceneMotionMark mark) => Motion?.Invoke(id, mark);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Started = null;
            Ended = null;
            PlatformTilt = null;
            Heartbeat = null;
            Gunshot = null;
            TitleShown = null;
            FinaleShot = null;
            Pulse = null;
            RadioBeep = null;
            Silence = null;
            Struggle = null;
            MemoryStarted = null;
            MemoryEnded = null;
            Cue = null;
            Poison = null;
            Motion = null;
        }
    }
}

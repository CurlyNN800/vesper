using System;
using UnityEngine;

namespace Vesper.Events
{
    public static class DarkHourEvents
    {
        public static event Action<float> Started;
        public static event Action<float> Tick;
        public static event Action Ended;

        public static bool Active { get; private set; }
        public static float Duration { get; private set; }
        public static float Remaining { get; private set; }

        internal static void RaiseStarted(float duration)
        {
            if (Active)
                return;
            Active = true;
            Duration = Mathf.Max(0f, duration);
            Remaining = Duration;
            Debug.Log($"[DarkHour] Глухой час начался ({Duration:0} с)");
            Started?.Invoke(Duration);
        }

        internal static void RaiseTick(float remaining)
        {
            if (!Active)
                return;
            Remaining = Mathf.Max(0f, remaining);
            Tick?.Invoke(Remaining);
        }

        internal static void RaiseEnded()
        {
            if (!Active)
                return;
            Active = false;
            Remaining = 0f;
            Debug.Log("[DarkHour] Глухой час закончился");
            Ended?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            Duration = 0f;
            Remaining = 0f;
            Started = null;
            Tick = null;
            Ended = null;
        }
    }
}

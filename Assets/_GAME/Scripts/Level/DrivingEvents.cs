using System;
using UnityEngine;

namespace Vesper.Level
{
    public static class DrivingEvents
    {
        public static event Action<float> LeverPushed;
        public static event Action<float> BrakeChanged;

        public static float Brake { get; private set; }

        internal static void RaiseLeverPushed(float impulse) => LeverPushed?.Invoke(impulse);

        internal static void RaiseBrakeChanged(float amount)
        {
            if (Mathf.Approximately(Brake, amount))
                return;
            Brake = amount;
            BrakeChanged?.Invoke(amount);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Brake = 0f;
            LeverPushed = null;
            BrakeChanged = null;
        }
    }
}

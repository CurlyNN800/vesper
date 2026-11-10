using System;
using UnityEngine;

namespace Vesper.Finale
{
    public static class FinaleEvents
    {
        public static event Action ArrivedAtBuffer;
        public static event Action<Transmitter> PlayerNearTransmitter;
        public static event Action<Transmitter> PlayerLeftTransmitter;
        public static event Action<Transmitter> TransmitterActivated;
        public static event Action<Transmitter> RadioDocked;
        public static event Action<Transmitter> RadioUndocked;
        public static event Action FinaleStarted;
        public static event Action Flooding;
        public static event Action FinaleEnded;

        public static bool Arrived { get; private set; }
        public static bool Started { get; private set; }

        internal static void RaiseArrived()
        {
            if (Arrived)
                return;
            Arrived = true;
            Debug.Log("[Finale] Дрезина у буфера, сход разрешён");
            ArrivedAtBuffer?.Invoke();
        }

        internal static void RaisePlayerNear(Transmitter transmitter) => PlayerNearTransmitter?.Invoke(transmitter);

        internal static void RaisePlayerLeft(Transmitter transmitter) => PlayerLeftTransmitter?.Invoke(transmitter);

        internal static void RaiseActivated(Transmitter transmitter) => TransmitterActivated?.Invoke(transmitter);

        internal static void RaiseRadioDocked(Transmitter transmitter) => RadioDocked?.Invoke(transmitter);

        internal static void RaiseRadioUndocked(Transmitter transmitter) => RadioUndocked?.Invoke(transmitter);

        internal static void RaiseStarted()
        {
            if (Started)
                return;
            Started = true;
            Debug.Log("[Finale] Развязка началась");
            FinaleStarted?.Invoke();
        }

        internal static void RaiseFlooding()
        {
            Debug.Log("[Finale] Белая вспышка");
            Flooding?.Invoke();
        }

        internal static void RaiseEnded() => FinaleEnded?.Invoke();

        internal static void ResetState()
        {
            Arrived = false;
            Started = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ResetState();
            ArrivedAtBuffer = null;
            PlayerNearTransmitter = null;
            PlayerLeftTransmitter = null;
            TransmitterActivated = null;
            RadioDocked = null;
            RadioUndocked = null;
            FinaleStarted = null;
            Flooding = null;
            FinaleEnded = null;
        }
    }
}

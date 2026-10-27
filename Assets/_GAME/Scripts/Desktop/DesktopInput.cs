using System;
using UnityEngine;

namespace Vesper.Desktop
{
    public static class DesktopInput
    {
        public static bool Enabled { get; internal set; }
        public static bool UiOpen { get; set; }
        public static bool TriggerHeld { get; internal set; }
        public static bool GrabHeld { get; internal set; }
        public static bool SecondaryHeld { get; internal set; }
        public static Ray AimRay { get; internal set; }

        public static event Action<bool> EnabledChanged;
        public static event Action RightStickClicked;
        public static event Action<bool> TriggerChanged;
        public static event Action<bool> GrabChanged;
        public static event Action<bool> SecondaryChanged;
        public static event Action TurretToggleRequested;

        internal static void SetEnabled(bool value)
        {
            if (Enabled == value)
                return;
            Enabled = value;
            EnabledChanged?.Invoke(value);
        }

        internal static void RaiseRightStickClicked() => RightStickClicked?.Invoke();

        internal static void RaiseTurretToggle() => TurretToggleRequested?.Invoke();

        internal static void SetTrigger(bool value)
        {
            if (TriggerHeld == value)
                return;
            TriggerHeld = value;
            TriggerChanged?.Invoke(value);
        }

        internal static void SetGrab(bool value)
        {
            if (GrabHeld == value)
                return;
            GrabHeld = value;
            GrabChanged?.Invoke(value);
        }

        internal static void SetSecondary(bool value)
        {
            if (SecondaryHeld == value)
                return;
            SecondaryHeld = value;
            SecondaryChanged?.Invoke(value);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Enabled = false;
            UiOpen = false;
            TriggerHeld = false;
            GrabHeld = false;
            SecondaryHeld = false;
            EnabledChanged = null;
            RightStickClicked = null;
            TriggerChanged = null;
            GrabChanged = null;
            SecondaryChanged = null;
            TurretToggleRequested = null;
        }
    }
}

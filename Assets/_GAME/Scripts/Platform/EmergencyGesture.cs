using UnityEngine;
using UnityEngine.InputSystem;

namespace Vesper.Platform
{
    public sealed class EmergencyGesture
    {
        private readonly InputAction leftGrip = Make("LeftGrip", "<XRController>{LeftHand}/{GripButton}", "<XRController>{LeftHand}/gripPressed", "<XRController>{LeftHand}/gripButton");
        private readonly InputAction rightGrip = Make("RightGrip", "<XRController>{RightHand}/{GripButton}", "<XRController>{RightHand}/gripPressed", "<XRController>{RightHand}/gripButton");
        private readonly InputAction leftMenu = Make("LeftMenu", "<XRController>{LeftHand}/{MenuButton}", "<XRController>{LeftHand}/menu", "<XRController>{LeftHand}/menuButton");
        private readonly InputAction rightMenu = Make("RightMenu", "<XRController>{RightHand}/{MenuButton}", "<XRController>{RightHand}/menu", "<XRController>{RightHand}/menuButton",
            "<XRController>{RightHand}/system", "<XRController>{RightHand}/secondaryButton");

        private bool fired;

        public float Held { get; private set; }

        private static InputAction Make(string name, params string[] paths)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (var path in paths)
                action.AddBinding(path);
            return action;
        }

        public void Enable()
        {
            leftGrip.Enable();
            rightGrip.Enable();
            leftMenu.Enable();
            rightMenu.Enable();
            Held = 0f;
            fired = false;
        }

        public void Disable()
        {
            leftGrip.Disable();
            rightGrip.Disable();
            leftMenu.Disable();
            rightMenu.Disable();
        }

        public bool Pressed => leftGrip.IsPressed() && rightGrip.IsPressed() && leftMenu.IsPressed() && rightMenu.IsPressed();

        public bool Step(float dt, float holdSeconds) => Step(Pressed, dt, holdSeconds);

        public bool Step(bool pressed, float dt, float holdSeconds)
        {
            if (!pressed)
            {
                Held = 0f;
                fired = false;
                return false;
            }

            Held += dt;
            if (fired || Held < holdSeconds)
                return false;
            fired = true;
            return true;
        }
    }
}

using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using Vesper.Debugging;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using Vesper.Level;

namespace Vesper.Desktop
{
    [DefaultExecutionOrder(-60)]
    public class DesktopMode : MonoBehaviour
    {
        public enum Setting
        {
            Auto,
            On,
            Off
        }

        [Tooltip("Auto — включается, если шлем не подключён. On — всегда. Off — никогда (VR или XR Device Simulator).")]
        [SerializeField] private Setting mode = Setting.Auto;

        [Header("Камера")]
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;
        [SerializeField] private float seatedEyeHeight = 1.15f;
        [SerializeField] private float standingEyeHeight = 1.65f;

        [Header("Правая рука")]
        [SerializeField] private Vector3 handOffset = new Vector3(0.2f, -0.22f, 0.42f);

        [Header("Клавиши")]
        [SerializeField] private Key grabKey = Key.G;
        [SerializeField] private Key stickClickKey = Key.R;
        [SerializeField] private Key turretKey = Key.F;
        [SerializeField] private Key releaseCursorKey = Key.Escape;

        [Header("Подсказка")]
        [SerializeField] private bool showHint = true;

        private readonly List<XRBaseInputInteractor> interactors = new List<XRBaseInputInteractor>();
        private readonly List<ContinuousMoveProvider> movers = new List<ContinuousMoveProvider>();
        private XROrigin origin;
        private Transform cameraTransform;
        private Transform hand;
        private DraisineSeat seat;
        private float yaw;
        private float pitch;
        private bool active;
        private bool grabbing;
        private bool triggerHeld;
        private bool lockedThisFrame;
        private Vector2 lastMove;
        private float nextSearch;
        private GUIStyle hintStyle;

        public bool IsActive => active;
        public Setting Mode => mode;

        public static bool ShouldRun(Setting setting) => setting switch
        {
            Setting.On => true,
            Setting.Off => false,
            _ => !XRSettings.isDeviceActive
        };

        private void Awake()
        {
            if (!ShouldRun(mode))
            {
                enabled = false;
                return;
            }

            active = true;
            DesktopInput.SetEnabled(true);
            DisableSimulators();
        }

        private void OnDisable()
        {
            if (!active)
                return;
            DesktopInput.SetEnabled(false);
            DesktopInput.SetTrigger(false);
            DesktopInput.SetGrab(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static void DisableSimulators()
        {
            foreach (var simulator in FindObjectsByType<XRDeviceSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                simulator.gameObject.SetActive(false);
                Debug.Log("[DesktopMode] XR Device Simulator выключен: работает режим рабочего стола.", simulator);
            }
        }

        private bool Bind()
        {
            if (origin != null && cameraTransform != null && hand != null)
                return true;
            if (Time.unscaledTime < nextSearch)
                return false;
            nextSearch = Time.unscaledTime + 0.5f;

            origin = FindFirstObjectByType<XROrigin>();
            if (origin == null || origin.Camera == null)
                return false;

            cameraTransform = origin.Camera.transform;
            foreach (var driver in cameraTransform.GetComponents<TrackedPoseDriver>())
                driver.enabled = false;

            foreach (var modality in origin.GetComponentsInChildren<XRInputModalityManager>(true))
            {
                if (modality.rightController != null)
                    hand = modality.rightController.transform;
                modality.enabled = false;
            }

            if (hand == null)
            {
                foreach (var t in origin.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Right Controller")
                    {
                        hand = t;
                        break;
                    }
                }
            }

            if (hand == null)
            {
                Debug.LogWarning("[DesktopMode] У XR Origin не найден Right Controller — руки не будет.", origin);
                hand = new GameObject("Desktop Right Hand").transform;
                hand.SetParent(cameraTransform.parent, false);
            }

            hand.gameObject.SetActive(true);
            foreach (var driver in hand.GetComponentsInChildren<TrackedPoseDriver>(true))
                driver.enabled = false;

            interactors.Clear();
            foreach (var interactor in hand.GetComponentsInChildren<XRBaseInputInteractor>(true))
            {
                interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                interactors.Add(interactor);
            }

            movers.Clear();
            foreach (var mover in origin.GetComponentsInChildren<ContinuousMoveProvider>(true))
            {
                mover.leftHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
                mover.rightHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
                movers.Add(mover);
            }

            seat = FindFirstObjectByType<DraisineSeat>();
            var euler = cameraTransform.localEulerAngles;
            yaw = euler.y;
            pitch = 0f;
            Debug.Log($"[DesktopMode] Включён: мышь — взгляд, {grabKey} — схватить/отпустить, ЛКМ — курок, {stickClickKey} — клик правого стика, {turretKey} — пулемёт. Интеракторов: {interactors.Count}.", this);
            return true;
        }

        private void Update()
        {
            if (!active || !Bind())
                return;

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            lockedThisFrame = false;
            UpdateCursor(keyboard, mouse);

            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var delta = mouse.delta.ReadValue() * mouseSensitivity;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            }

            if (keyboard != null)
            {
                if (WasPressed(keyboard, grabKey))
                    SetGrab(!grabbing);
                if (WasPressed(keyboard, stickClickKey))
                    ClickRightStick();
                if (WasPressed(keyboard, turretKey))
                    DesktopInput.RaiseTurretToggle();

                var move = Vector2.zero;
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
                move = Vector2.ClampMagnitude(move, 1f);
                if (move != lastMove)
                {
                    lastMove = move;
                    foreach (var mover in movers)
                    {
                        if (mover != null)
                            mover.leftHandMoveInput.manualValue = move;
                    }
                }
            }

            if (mouse != null && Cursor.lockState == CursorLockMode.Locked && !lockedThisFrame)
            {
                SetTrigger(mouse.leftButton.isPressed);
                DesktopInput.SetSecondary(mouse.rightButton.isPressed);
            }

            ApplyPose();
        }

        private void LateUpdate()
        {
            if (active && cameraTransform != null)
                ApplyPose();
        }

        private void ApplyPose()
        {
            var mounted = seat != null && seat.IsMounted;
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            var floorOffset = origin != null && origin.CameraFloorOffsetObject != null && cameraTransform.parent == origin.CameraFloorOffsetObject.transform
                ? origin.CameraFloorOffsetObject.transform.localPosition.y
                : 0f;
            cameraTransform.localPosition = new Vector3(0f, (mounted ? seatedEyeHeight : standingEyeHeight) - floorOffset, 0f);
            cameraTransform.localRotation = rotation;
            if (hand != null && hand.parent == cameraTransform.parent)
            {
                hand.localPosition = cameraTransform.localPosition + rotation * handOffset;
                hand.localRotation = rotation;
            }
            else if (hand != null)
            {
                hand.SetPositionAndRotation(cameraTransform.TransformPoint(handOffset), cameraTransform.rotation);
            }

            DesktopInput.AimRay = new Ray(cameraTransform.position, cameraTransform.forward);
        }

        private void UpdateCursor(Keyboard keyboard, Mouse mouse)
        {
            if (DesktopInput.UiOpen)
            {
                if (Cursor.lockState != CursorLockMode.None)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    SetTrigger(false);
                }

                lockedThisFrame = true;
                return;
            }

            if (keyboard != null && WasPressed(keyboard, releaseCursorKey))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SetTrigger(false);
            }
            else if (mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                lockedThisFrame = true;
            }
        }

        public void SetGrab(bool value)
        {
            if (!Bind())
                return;
            grabbing = value;
            foreach (var interactor in interactors)
            {
                if (interactor != null)
                    interactor.selectInput.QueueManualState(value, value ? 1f : 0f);
            }

            DesktopInput.SetGrab(value);
        }

        public void SetTrigger(bool value)
        {
            if (triggerHeld == value || !Bind())
                return;
            triggerHeld = value;
            foreach (var interactor in interactors)
            {
                if (interactor != null)
                    interactor.activateInput.QueueManualState(value, value ? 1f : 0f);
            }

            DesktopInput.SetTrigger(value);
        }

        public void ClickRightStick() => DesktopInput.RaiseRightStickClicked();

        public void ToggleTurret() => DesktopInput.RaiseTurretToggle();

        public void Look(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, -85f, 85f);
        }

        private void OnGUI()
        {
            if (!active || !showHint)
                return;

            var size = 6f;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            GUI.Box(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), GUIContent.none);
            if (!OperatorOverlay.Visible)
                return;

            hintStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 5, 5) };
            var cursor = Cursor.lockState == CursorLockMode.Locked ? $"{releaseCursorKey} — отпустить курсор" : "клик — захватить курсор";
            var text = $"Режим рабочего стола: мышь — взгляд, WASD — ходьба, {grabKey} — схватить/отпустить ({(grabbing ? "держу" : "пусто")}), " +
                       $"ЛКМ — курок, ПКМ — второй курок, {stickClickKey} — клик правого стика, {turretKey} — пулемёт, {cursor}";
            var content = new GUIContent(text);
            var height = hintStyle.CalcHeight(content, Mathf.Min(900f, Screen.width - 20f));
            GUI.Box(new Rect(10f, Screen.height - height - 10f, Mathf.Min(900f, Screen.width - 20f), height), content, hintStyle);
        }

        private static bool WasPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].wasPressedThisFrame;
    }
}

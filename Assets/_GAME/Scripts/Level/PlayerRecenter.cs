using System;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Vesper.Debugging;
using Vesper.Events;
using Vesper.UI;
using XRCommonUsages = UnityEngine.XR.CommonUsages;
using XRInputDevices = UnityEngine.XR.InputDevices;

namespace Vesper.Level
{
    public class PlayerRecenter : MonoBehaviour
    {
        [SerializeField] private Key recenterKey = Key.Digit0;
        [SerializeField] private InputAction recenterButton = new InputAction("Recenter", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
        [Tooltip("Сколько ждать трекинг шлема для автоматического recenter, с")]
        [SerializeField, Min(0f)] private float autoTimeout = 5f;

        private bool autoStarted;

        public static PlayerRecenter Instance { get; private set; }

        public static event Action Recentered;

        public bool AutoDone { get; private set; }

        private void Awake() => Instance = this;

        private void OnEnable()
        {
            recenterButton.Enable();
            GameFlow.StateChanged += OnStateChanged;
            DebugHotkeys.Register(recenterKey, "recenter: взгляд вперёд, голова на сиденье", () => Recenter());
        }

        private void OnDisable()
        {
            recenterButton.Disable();
            GameFlow.StateChanged -= OnStateChanged;
            DebugHotkeys.Unregister(recenterKey);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            if (GameFlow.Instance == null || GameFlow.Instance.Current == GameFlow.State.Playing)
                BeginAuto();
        }

        private void Update()
        {
            if (recenterButton.WasPressedThisFrame())
                Recenter();
        }

        private void OnStateChanged(GameFlow.State state)
        {
            if (state == GameFlow.State.Playing)
                BeginAuto();
        }

        private void BeginAuto()
        {
            if (autoStarted)
                return;
            autoStarted = true;
            StartCoroutine(AutoRoutine());
        }

        private IEnumerator AutoRoutine()
        {
            var end = Time.unscaledTime + autoTimeout;
            while (!Ready() && Time.unscaledTime < end)
                yield return null;

            if (Ready() && Recenter())
                AutoDone = true;
            else
                Debug.LogWarning("[Recenter] Автоматический recenter не выполнен: нет игрока или трекинга шлема.", this);
        }

        private bool Ready()
        {
            var seat = Seat();
            if (seat != null && !seat.IsMounted && !OnFoot())
                return false;
            if (!XRSettings.isDeviceActive)
                return true;
            var head = XRInputDevices.GetDeviceAtXRNode(XRNode.Head);
            return head.isValid && head.TryGetFeatureValue(XRCommonUsages.isTracked, out var tracked) && tracked;
        }

        public bool Recenter()
        {
            var seat = Seat();
            var done = seat != null && seat.IsMounted ? seat.Recenter() : TurnOnFoot();
            if (done)
                Recentered?.Invoke();
            return done;
        }

        private bool TurnOnFoot()
        {
            var draisine = Draisine();
            var origin = FindFirstObjectByType<XROrigin>();
            if (draisine == null || origin == null || origin.Camera == null)
                return false;

            var eye = origin.Camera.transform;
            var from = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
            var to = Vector3.ProjectOnPlane(draisine.forward, Vector3.up);
            if (from.sqrMagnitude < 1e-4f || to.sqrMagnitude < 1e-4f)
                return false;

            origin.transform.RotateAround(eye.position, Vector3.up, Vector3.SignedAngle(from, to, Vector3.up));
            Physics.SyncTransforms();
            return true;
        }

        private bool OnFoot()
        {
            var draisine = Draisine();
            var dismount = draisine != null ? draisine.GetComponent<DraisineDismount>() : null;
            return dismount != null && dismount.OnFoot;
        }

        private DraisineSeat Seat()
        {
            var draisine = Draisine();
            return draisine != null ? draisine.GetComponentInChildren<DraisineSeat>(true) : null;
        }

        private static Transform Draisine() => (EventDirector.Instance != null ? EventDirector.Instance.Progress as Component : null)?.transform;
    }
}

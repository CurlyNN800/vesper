using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.Desktop;
using Vesper.Turret;

namespace Vesper.Combat
{
    public enum WeaponMode
    {
        Turret,
        Pistol
    }

    public class WeaponSelector : MonoBehaviour
    {
        [SerializeField] private WeaponMode startMode = WeaponMode.Turret;
        [SerializeField] private DraisineTurret turret;
        [SerializeField] private Pistol pistol;
        [SerializeField] private XRGrabInteractable pistolGrab;
        [SerializeField] private Transform holster;
        [Tooltip("Взять пистолет из кобуры — сразу режим пистолета")]
        [SerializeField] private bool grabSelectsPistol = true;
        [SerializeField] private InputAction switchButton = new InputAction("SwitchWeapon", InputActionType.Button);

        private readonly List<XRBaseInteractable> handleList = new List<XRBaseInteractable>();
        private XRBaseInteractable[] turretHandles = Array.Empty<XRBaseInteractable>();

        public static WeaponSelector Instance { get; private set; }

        public static event Action<WeaponMode> ModeChanged;

        public WeaponMode Current { get; private set; }
        public Pistol Pistol => pistol;
        public Transform Holster => holster;
        public bool PistolHeld => pistolGrab != null && pistolGrab.isSelected;
        public int FireRequests { get; private set; }

        public void Setup(DraisineTurret turretNode, Pistol pistolNode, XRGrabInteractable grab, Transform holsterNode)
        {
            turret = turretNode;
            pistol = pistolNode;
            pistolGrab = grab;
            holster = holsterNode;
        }

        private void Awake()
        {
            Instance = this;
            if (switchButton.bindings.Count == 0)
            {
                switchButton.AddBinding("<XRController>{RightHand}/secondaryButton");
                switchButton.AddBinding("<Keyboard>/q");
            }

            if (turret != null)
                turret.GetComponentsInChildren(true, handleList);
            turretHandles = handleList.ToArray();
            handleList.Clear();
            Current = startMode;
        }


        private void Start()
        {
            ReturnToHolster();
            Apply(false);
        }

        private void OnEnable()
        {
            switchButton.Enable();
            switchButton.performed += OnSwitch;
            DesktopInput.TriggerChanged += OnDesktopTrigger;
            if (pistolGrab != null)
            {
                pistolGrab.selectEntered.AddListener(OnGrabbed);
                pistolGrab.selectExited.AddListener(OnReleased);
                pistolGrab.activated.AddListener(OnActivated);
            }
        }

        private void OnDisable()
        {
            switchButton.performed -= OnSwitch;
            switchButton.Disable();
            DesktopInput.TriggerChanged -= OnDesktopTrigger;
            if (pistolGrab != null)
            {
                pistolGrab.selectEntered.RemoveListener(OnGrabbed);
                pistolGrab.selectExited.RemoveListener(OnReleased);
                pistolGrab.activated.RemoveListener(OnActivated);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ModeChanged = null;

        private void OnSwitch(InputAction.CallbackContext context) => Toggle();

        public void Toggle() => Select(Current == WeaponMode.Turret ? WeaponMode.Pistol : WeaponMode.Turret);

        public void Select(WeaponMode mode)
        {
            if (mode == Current)
                return;
            Current = mode;
            Apply(true);
        }

        private void Apply(bool notify)
        {
            var turretMode = Current == WeaponMode.Turret;
            if (turret != null)
            {
                if (!turretMode)
                    turret.SetDesktopManned(false);
                turret.enabled = turretMode;
            }

            foreach (var handle in turretHandles)
            {
                if (handle != null)
                    handle.enabled = turretMode;
            }

            if (turretMode && PistolHeld)
            {
                pistolGrab.enabled = false;
                pistolGrab.enabled = true;
                ReturnToHolster();
            }

            if (!notify)
                return;
            Debug.Log($"[Weapon] Режим: {(turretMode ? "турель" : "пистолет")}", this);
            ModeChanged?.Invoke(Current);
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            if (grabSelectsPistol)
                Select(WeaponMode.Pistol);
        }

        private void OnReleased(SelectExitEventArgs args) => ReturnToHolster();

        private void OnActivated(ActivateEventArgs args) => RequestFire();

        private void OnDesktopTrigger(bool pressed)
        {
            if (pressed && DesktopInput.Enabled && !DesktopInput.UiOpen)
                RequestFire();
        }

        public void RequestFire()
        {
            if (Current != WeaponMode.Pistol || pistol == null)
                return;
            FireRequests++;
            pistol.Fire();
        }

        private void LateUpdate()
        {
            if (pistol != null && holster != null && !PistolHeld && pistol.transform.parent != holster)
                ReturnToHolster();
        }

        private void ReturnToHolster()
        {
            if (pistol == null || holster == null || PistolHeld)
                return;
            var t = pistol.transform;
            t.SetParent(holster, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            var body = pistol.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
                body.useGravity = false;
            }
        }
    }
}

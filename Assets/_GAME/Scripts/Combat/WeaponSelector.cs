using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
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
        [SerializeField] private Pistol pistol;
        [SerializeField] private XRGrabInteractable pistolGrab;
        [SerializeField] private Transform holster;
        [Tooltip("Взять пистолет из кобуры — сразу режим пистолета, вернуть — снова турели")]
        [SerializeField] private bool grabSelectsPistol = true;
        [SerializeField] private InputAction switchButton = new InputAction("SwitchWeapon", InputActionType.Button);

        private readonly List<DraisineTurret> turrets = new List<DraisineTurret>();
        private readonly List<XRBaseInteractable> turretHandles = new List<XRBaseInteractable>();
        private int lastFireFrame = -1;
        private Rigidbody pistolBody;
        private bool returnPending;
        private Transform personalHolster;
        private bool acquired;

        public static WeaponSelector Instance { get; private set; }

        public static event Action<WeaponMode> ModeChanged;

        public WeaponMode Current { get; private set; }
        public Pistol Pistol => pistol;
        public Transform Holster => holster;
        public XRGrabInteractable PistolGrab => pistolGrab;
        public IReadOnlyList<DraisineTurret> Turrets => turrets;
        public bool PistolAcquired => acquired || (DesktopInput.Enabled && Current == WeaponMode.Pistol);
        public bool PistolHeld => pistolGrab != null && pistolGrab.isSelected;
        public int FireRequests { get; private set; }

        public void Setup(Pistol pistolNode, XRGrabInteractable grab, Transform holsterNode)
        {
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

            if (pistolGrab != null && pistol != null)
            {
                pistolBody = pistol.GetComponent<Rigidbody>();
                pistolGrab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                pistolGrab.throwOnDetach = false;
                pistolGrab.retainTransformParent = false;
            }

            CollectTurrets();
            Current = startMode;
        }

        private void CollectTurrets()
        {
            turrets.Clear();
            turretHandles.Clear();
            GetComponentsInChildren(true, turrets);
            var found = new List<XRBaseInteractable>();
            foreach (var turret in turrets)
            {
                turret.GetComponentsInChildren(true, found);
                turretHandles.AddRange(found);
            }
        }

        private void Start()
        {
            if (turrets.Count == 0)
                CollectTurrets();
            ReturnToHolster();
            Apply(false);
            Debug.Log($"[Weapon] Турелей на дрезине: {turrets.Count}, ручек {turretHandles.Count}, пистолет {(pistolGrab != null ? "в кобуре" : "нет")}", this);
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
            foreach (var turret in turrets)
            {
                if (turret == null)
                    continue;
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
            Debug.Log($"[Weapon] Режим: {(turretMode ? "турели" : "пистолет")}", this);
            ModeChanged?.Invoke(Current);
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            acquired = true;
            returnPending = false;
            var t = pistol != null ? pistol.transform : null;
            if (t != null && t.parent == null && t.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(t.gameObject, gameObject.scene);
            var hand = args.interactorObject is Component interactor && interactor != null ? interactor.transform : null;
            Debug.Log($"[Weapon] Пистолет взят: {(hand != null ? hand.name : "?")} ({HapticsOutput.HandOf(hand)})", this);
            if (grabSelectsPistol)
                Select(WeaponMode.Pistol);
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            if (PistolHeld)
                return;
            returnPending = true;
            if (grabSelectsPistol && Current == WeaponMode.Pistol)
                Select(WeaponMode.Turret);
        }

        private void OnActivated(ActivateEventArgs args) => RequestFire();

        private void OnDesktopTrigger(bool pressed)
        {
            if (!pressed || !DesktopInput.Enabled || DesktopInput.UiOpen)
                return;
            foreach (var turret in DraisineTurret.All)
            {
                if (turret != null && turret.DesktopManned)
                    return;
            }
            RequestFire();
        }

        public void RequestFire()
        {
            if (pistol == null || Time.frameCount == lastFireFrame)
                return;
            if (Current != WeaponMode.Pistol)
            {
                if (!PistolHeld)
                    return;
                Select(WeaponMode.Pistol);
            }

            lastFireFrame = Time.frameCount;
            FireRequests++;
            pistol.Fire();
        }

        private void Update()
        {
            if (!PistolHeld || DesktopInput.Enabled || pistolGrab.interactorsSelecting.Count == 0)
                return;
            if (pistolGrab.interactorsSelecting[0] is XRBaseInputInteractor input && input.activateInput != null && input.activateInput.ReadWasPerformedThisFrame())
                RequestFire();
        }

        private void LateUpdate()
        {
            if (pistol == null || holster == null || PistolHeld)
                return;
            var t = pistol.transform;
            if (returnPending || t.parent != Destination() || t.localPosition.sqrMagnitude > 1e-6f)
            {
                returnPending = false;
                ReturnToHolster();
            }
        }

        private Transform Destination()
        {
            if (!acquired)
                return holster;
            if (personalHolster != null)
                return personalHolster;
            var rig = FindFirstObjectByType<XROrigin>();
            if (rig == null || rig.Camera == null || DesktopInput.Enabled)
                return holster;
            personalHolster = new GameObject("PersonalHolster").transform;
            personalHolster.SetParent(rig.transform, false);
            var eye = rig.transform.InverseTransformPoint(rig.Camera.transform.position);
            personalHolster.localPosition = new Vector3(eye.x + 0.25f, eye.y - 0.60f, eye.z + 0.19f);
            personalHolster.localRotation = Quaternion.Euler(80f, 0f, 0f);
            AddHolsterVisual(rig.transform, eye);
            return personalHolster;
        }

        private void AddHolsterVisual(Transform rig, Vector3 eye)
        {
            var model = holster.parent != null ? holster.parent.Find("Holster_Model") : null;
            if (model == null)
                return;
            var shell = Instantiate(model, personalHolster, false);
            foreach (var collider in shell.GetComponentsInChildren<Collider>())
                collider.enabled = false;

            var belt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            belt.name = "HolsterBelt";
            belt.GetComponent<Collider>().enabled = false;
            belt.transform.SetParent(rig, false);
            belt.transform.localPosition = new Vector3(eye.x, eye.y - 0.56f, eye.z + 0.13f);
            belt.transform.localScale = new Vector3(0.52f, 0.047f, 0.055f);
            var finish = shell.GetComponentInChildren<Renderer>();
            if (finish != null)
                belt.GetComponent<Renderer>().sharedMaterial = finish.sharedMaterial;
        }

        private void ReturnToHolster()
        {
            if (pistol == null || holster == null || PistolHeld)
                return;
            var t = pistol.transform;
            t.SetParent(Destination(), false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            if (pistolBody != null)
            {
                pistolBody.isKinematic = true;
                pistolBody.useGravity = false;
            }
        }
    }
}

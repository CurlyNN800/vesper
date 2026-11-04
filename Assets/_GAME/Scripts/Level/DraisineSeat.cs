using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace Vesper.Level
{
    [DefaultExecutionOrder(-50)]
    public class DraisineSeat : MonoBehaviour
    {
        [SerializeField] private bool mountOnStart = true;

        [Tooltip("Камера на случай, если в сцене нет XR Origin.")]
        [SerializeField] private GameObject fallbackCamera;

        [Tooltip("Насколько голова может уйти от сиденья по горизонтали, м. 0 — без ограничения.")]
        [SerializeField, Min(0f)] private float maxHeadOffset = 0.35f;

        [Tooltip("Высота глаз над этой точкой после recenter, м.")]
        [SerializeField, Min(0f)] private float seatEyeHeight = 1.15f;

        private readonly List<Behaviour> disabledBehaviours = new List<Behaviour>();
        private CharacterController disabledController;
        private XROrigin rider;
        private Vector3 cameraOffsetLocal;
        private Vector3 seatPosition;
        private Quaternion seatRotation = Quaternion.identity;
        private bool autoMount;
        private int reattachCount;

        public XROrigin Rider => rider;
        public bool IsMounted => rider != null;
        public int ReattachCount => reattachCount;
        public float SeatEyeHeight => seatEyeHeight;

        private void Awake()
        {
            if (fallbackCamera == null)
            {
                var childCamera = GetComponentInChildren<Camera>(true);
                if (childCamera != null)
                    fallbackCamera = childCamera.gameObject;
            }

            autoMount = mountOnStart;
        }

        private void OnEnable()
        {
            Application.onBeforeRender += ClampHead;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= ClampHead;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsMounted)
                DisableExtraRigs();
        }

        private void Start()
        {
            if (autoMount && !IsMounted)
                Mount();
        }

        private void LateUpdate()
        {
            if (!IsMounted)
            {
                if (autoMount && Time.frameCount % 30 == 0 && FindRider() != null)
                    Mount();
                return;
            }

            if (Time.frameCount % 30 == 0)
                DisableExtraRigs();
            KeepSeated();
            ClampHead();
        }

        public bool Mount() => Mount(null);

        public bool Mount(XROrigin origin)
        {
            if (origin == null)
                origin = FindRider();

            if (origin == null)
            {
                if (fallbackCamera != null)
                    fallbackCamera.SetActive(Camera.main == null);
                Debug.LogWarning("[DraisineSeat] XR Origin не найден — едем с запасной камерой.", this);
                return false;
            }

            if (rider == origin)
                return true;
            if (IsMounted)
                Dismount();
            autoMount = true;

            rider = origin;
            if (origin.CameraFloorOffsetObject != null)
                cameraOffsetLocal = origin.CameraFloorOffsetObject.transform.localPosition;
            DisableLocomotion(origin);
            AttachRig();
            DisableExtraRigs();

            if (fallbackCamera != null)
                fallbackCamera.SetActive(false);

            Debug.Log($"[DraisineSeat] {origin.name} сел на дрезину, локомоция выключена ({disabledBehaviours.Count} компонентов).", this);
            return true;
        }

        public void Dismount() => Dismount(null);

        public void Dismount(Transform exitPoint)
        {
            autoMount = false;
            if (!IsMounted)
                return;

            var t = rider.transform;
            var position = exitPoint != null ? exitPoint.position : t.position;
            var forward = Vector3.ProjectOnPlane((exitPoint != null ? exitPoint : t).forward, Vector3.up);
            var rotation = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
            var calibrated = exitPoint != null ? rotation * new Vector3(seatPosition.x, 0f, seatPosition.z) : Vector3.zero;

            t.SetParent(null, true);
            t.SetPositionAndRotation(position + calibrated, exitPoint != null ? rotation * seatRotation : rotation);
            if (rider.CameraFloorOffsetObject != null)
            {
                var offset = rider.CameraFloorOffsetObject.transform;
                offset.localPosition = new Vector3(cameraOffsetLocal.x, offset.localPosition.y, cameraOffsetLocal.z);
            }

            Physics.SyncTransforms();
            RestoreLocomotion();

            Debug.Log($"[DraisineSeat] {rider.name} сошёл с дрезины.", this);
            rider = null;
        }

        public bool Recenter()
        {
            if (!IsMounted || rider.Camera == null)
                return false;

            if (rider.CameraFloorOffsetObject != null)
            {
                var offset = rider.CameraFloorOffsetObject.transform;
                offset.localPosition = new Vector3(cameraOffsetLocal.x, offset.localPosition.y, cameraOffsetLocal.z);
            }

            var rig = rider.transform;
            var eye = rider.Camera.transform;
            var head = rig.InverseTransformPoint(eye.position);
            var look = Vector3.ProjectOnPlane(rig.InverseTransformDirection(eye.forward), Vector3.up);
            if (look.sqrMagnitude > 1e-4f)
                seatRotation = Quaternion.Inverse(Quaternion.LookRotation(look, Vector3.up));
            var turned = seatRotation * head;
            seatPosition = new Vector3(-turned.x, seatEyeHeight - turned.y, -turned.z);
            AttachRig();
            return true;
        }

        private XROrigin FindRider()
        {
            var origins = FindObjectsByType<XROrigin>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var candidate in origins)
            {
                if (candidate.gameObject.scene == gameObject.scene)
                    return candidate;
            }

            return origins.Length > 0 ? origins[0] : null;
        }

        private void DisableExtraRigs()
        {
            foreach (var other in FindObjectsByType<XROrigin>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (other == rider)
                    continue;
                Debug.LogWarning($"[DraisineSeat] Лишний XR Origin «{other.name}» в сцене {other.gameObject.scene.name} — выключен, игрок едет на дрезине.", other);
                other.gameObject.SetActive(false);
            }
        }

        private void AttachRig()
        {
            var t = rider.transform;
            if (t.parent != transform)
                t.SetParent(transform, false);
            t.localPosition = seatPosition;
            t.localRotation = seatRotation;
        }

        private void KeepSeated()
        {
            var t = rider.transform;
            if (t.parent != transform || (t.localPosition - seatPosition).sqrMagnitude > 1e-6f || Quaternion.Angle(t.localRotation, seatRotation) > 0.01f)
            {
                reattachCount++;
                if (reattachCount <= 5)
                    Debug.LogWarning($"[DraisineSeat] {rider.name} сдвинулся/отцепился от дрезины (родитель: {(t.parent != null ? t.parent.name : "нет")}) — возвращаю на место.", this);
                AttachRig();
            }

            if (disabledController != null && disabledController.enabled)
                disabledController.enabled = false;

            foreach (var behaviour in disabledBehaviours)
            {
                if (behaviour != null && behaviour.enabled)
                    behaviour.enabled = false;
            }
        }

        private void ClampHead()
        {
            if (!IsMounted || maxHeadOffset <= 0f || rider.Camera == null || rider.CameraFloorOffsetObject == null)
                return;

            var head = transform.InverseTransformPoint(rider.Camera.transform.position);
            var flat = new Vector2(head.x, head.z);
            if (flat.magnitude <= maxHeadOffset)
                return;

            var excess = flat - flat.normalized * maxHeadOffset;
            var offset = rider.CameraFloorOffsetObject.transform;
            offset.position -= transform.TransformVector(new Vector3(excess.x, 0f, excess.y));
        }

        private void DisableLocomotion(XROrigin origin)
        {
            disabledBehaviours.Clear();
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
                DisableBehaviour(provider);
            foreach (var body in origin.GetComponentsInChildren<XRBodyTransformer>(true))
                DisableBehaviour(body);

            disabledController = origin.GetComponent<CharacterController>();
            if (disabledController != null && disabledController.enabled)
                disabledController.enabled = false;
            else
                disabledController = null;
        }

        private void DisableBehaviour(Behaviour behaviour)
        {
            if (!behaviour.enabled)
                return;
            behaviour.enabled = false;
            disabledBehaviours.Add(behaviour);
        }

        private void RestoreLocomotion()
        {
            if (disabledController != null)
                disabledController.enabled = true;
            disabledController = null;

            foreach (var behaviour in disabledBehaviours)
            {
                if (behaviour != null)
                    behaviour.enabled = true;
            }

            disabledBehaviours.Clear();
        }
    }
}

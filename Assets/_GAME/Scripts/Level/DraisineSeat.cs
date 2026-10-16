using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace Vesper.Level
{
    /// <summary>
    /// Место на дрезине: держит XR Origin дочерним объектом и выключает его собственную локомоцию,
    /// пока игрок едет. Трекинг головы и контроллеров не трогается.
    /// </summary>
    public class DraisineSeat : MonoBehaviour
    {
        [SerializeField] private bool mountOnStart = true;

        [Tooltip("Камера на случай, если в сцене нет XR Origin.")]
        [SerializeField] private GameObject fallbackCamera;

        [Tooltip("Насколько голова может уйти от сиденья по горизонтали, м. Дальше риг сдвигается за ней обратно. 0 — без ограничения.")]
        [SerializeField, Min(0f)] private float maxHeadOffset = 0.35f;

        private readonly List<Behaviour> disabledBehaviours = new List<Behaviour>();
        private CharacterController disabledController;
        private XROrigin rider;
        private Vector3 cameraOffsetLocal;

        public XROrigin Rider => rider;
        public bool IsMounted => rider != null;

        private void Start()
        {
            if (fallbackCamera == null)
            {
                var childCamera = GetComponentInChildren<Camera>(true);
                if (childCamera != null)
                    fallbackCamera = childCamera.gameObject;
            }

            if (mountOnStart && !IsMounted)
                Mount();
        }

        private void LateUpdate()
        {
            if (!IsMounted || maxHeadOffset <= 0f || rider.Camera == null || rider.CameraFloorOffsetObject == null)
                return;

            // Голова (трекинг HMD или WASD симулятора) не уходит с сиденья: лишнее смещение гасим сдвигом Camera Offset.
            var origin = rider.transform;
            var head = origin.InverseTransformPoint(rider.Camera.transform.position);
            var flat = new Vector2(head.x, head.z);
            if (flat.magnitude <= maxHeadOffset)
                return;

            var excess = flat - flat.normalized * maxHeadOffset;
            var offset = rider.CameraFloorOffsetObject.transform;
            offset.position -= origin.TransformVector(new Vector3(excess.x, 0f, excess.y));
        }

        /// <summary>Сажает XR Origin на дрезину. Без аргумента берёт первый XR Origin в сценах.</summary>
        public bool Mount(XROrigin origin = null)
        {
            if (origin == null)
                origin = FindFirstObjectByType<XROrigin>();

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

            rider = origin;
            if (origin.CameraFloorOffsetObject != null)
                cameraOffsetLocal = origin.CameraFloorOffsetObject.transform.localPosition;
            DisableLocomotion(origin);
            origin.transform.SetParent(transform, false);
            origin.transform.localPosition = Vector3.zero;
            origin.transform.localRotation = Quaternion.identity;

            if (fallbackCamera != null)
                fallbackCamera.SetActive(false);

            Debug.Log($"[DraisineSeat] {origin.name} сел на дрезину, локомоция выключена ({disabledBehaviours.Count} компонентов).", this);
            return true;
        }

        /// <summary>
        /// Снимает игрока с дрезины и возвращает локомоцию рига.
        /// <paramref name="exitPoint"/> — куда поставить риг; без него риг остаётся на месте, выровненный по горизонту.
        /// </summary>
        public void Dismount(Transform exitPoint = null)
        {
            if (!IsMounted)
                return;

            var t = rider.transform;
            var position = exitPoint != null ? exitPoint.position : t.position;
            var forward = Vector3.ProjectOnPlane((exitPoint != null ? exitPoint : t).forward, Vector3.up);
            var rotation = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;

            t.SetParent(null, true);
            t.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
            if (rider.CameraFloorOffsetObject != null)
            {
                var offset = rider.CameraFloorOffsetObject.transform;
                offset.localPosition = new Vector3(cameraOffsetLocal.x, offset.localPosition.y, cameraOffsetLocal.z);
            }

            RestoreLocomotion();

            Debug.Log($"[DraisineSeat] {rider.name} сошёл с дрезины.", this);
            rider = null;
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

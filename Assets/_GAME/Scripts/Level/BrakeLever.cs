using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Vesper.Combat;

namespace Vesper.Level
{
    public class BrakeLever : MonoBehaviour
    {
        [SerializeField] private Transform pivot;
        [SerializeField] private float minAngle = -35f;
        [SerializeField] private float maxAngle = 5f;
        [SerializeField] private float restAngle = 0f;
        [SerializeField, Min(1f)] private float returnSpeed = 120f;
        [SerializeField, Min(0.02f)] private float hapticInterval = 0.1f;
        [SerializeField, Range(0f, 1f)] private float hapticStrength = 1f;
        [SerializeField, Range(0f, 1f)] private float hapticThreshold = 0.05f;
        [SerializeField] private float nowAngle;
        [SerializeField] private float force;
        private XRSimpleInteractable interactable;
        private ITrackDrive drive;
        private IXRSelectInteractor hand;
        private float grabAngle;
        private bool ready;
        private float nextHapticTime;

        public float Force => force;

        public bool IsHeld => hand != null;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            drive = GetComponentInParent<ITrackDrive>();
            if (pivot == null || interactable == null || drive == null)
            {
                Debug.LogError("[BrakeLever] Нужны pivot, XRSimpleInteractable на объекте и ITrackDrive в родителях.", this);
                enabled = false;
                return;
            }

            nowAngle = restAngle;
            ready = true;
        }

        private void OnGrab(SelectEnterEventArgs args)
        {
            hand = args.interactorObject;
            grabAngle = HandAngle();
            force = 0.4f;
            drive.SetBrake(force);
            nextHapticTime = 0f;
        }

        private void OnRelease(SelectExitEventArgs args)
        {
            if (hand == null)
                return;
            hand = null;
            force = 0f;
            drive.SetBrake(0f);
        }

        private void OnEnable()
        {
            if (!ready)
                return;
            interactable.selectEntered.AddListener(OnGrab);
            interactable.selectExited.AddListener(OnRelease);
        }

        private void OnDisable()
        {
            if (!ready)
                return;
            interactable.selectEntered.RemoveListener(OnGrab);
            interactable.selectExited.RemoveListener(OnRelease);
            if (hand != null)
            {
                hand = null;
                drive.SetBrake(0f);
            }

            force = 0f;
        }

        private float HandAngle()
        {
            var toHand = hand.GetAttachTransform(interactable).position - pivot.position;
            if (pivot.parent != null)
                toHand = pivot.parent.InverseTransformDirection(toHand);
            return Mathf.Atan2(toHand.z, toHand.y) * Mathf.Rad2Deg;
        }

        private void Update()
        {
            if (hand != null)
            {
                var pull = Mathf.DeltaAngle(HandAngle(), grabAngle);
                force = Mathf.Lerp(0.4f, 1f, Mathf.InverseLerp(0f, restAngle - minAngle, pull));
                nowAngle = Mathf.Lerp(restAngle, minAngle, force);
                drive.SetBrake(force);

                if (force > hapticThreshold && Time.time >= nextHapticTime)
                {
                    nextHapticTime = Time.time + hapticInterval;
                    ControllerHaptics.Instance?.Brake(force * hapticStrength);
                }
            }
            else
            {
                nowAngle = Mathf.MoveTowards(nowAngle, restAngle, returnSpeed * Time.deltaTime);
            }

            pivot.localRotation = Quaternion.Euler(nowAngle, 0f, 0f);
        }
    }
}

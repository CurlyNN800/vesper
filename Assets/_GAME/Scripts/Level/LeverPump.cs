
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.Combat;


namespace Vesper.Level
{
    public class LeverPump : MonoBehaviour
    {
        [SerializeField] private Transform pivot;
        [SerializeField] private float minAngle = -20f;
        [SerializeField] private float maxAngle = 20f;
        [SerializeField] private float nowAngle;
        [SerializeField] private Transform hand;
        private XRSimpleInteractable interactable;
        private ITrackDrive drive;
        private bool wasDown = false;
        private bool wasUp = false;
        [SerializeField] private float percent = 0.8f;
        [SerializeField] private float power = 1f;



        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            drive = GetComponentInParent<ITrackDrive>();
        }
        private void OnGrab(SelectEnterEventArgs args)
        {
            hand = args.interactorObject.transform;
        }
        private void OnRelease(SelectExitEventArgs args)
        {
            hand = null;
        }
        private void OnEnable()
        {
            interactable.selectEntered.AddListener(OnGrab);
            interactable.selectExited.AddListener(OnRelease);
        }
        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(OnGrab);
            interactable.selectExited.RemoveListener(OnRelease);
        }
        private void Update()
        {
            if (hand != null)
            {
                var toHand = hand.position - pivot.position;
                if (pivot.parent != null)
                    toHand = pivot.parent.InverseTransformDirection(toHand);
       

                nowAngle = Mathf.Atan2(toHand.y, toHand.z) * Mathf.Rad2Deg;

                nowAngle = Mathf.Clamp(nowAngle, minAngle, maxAngle);
                pivot.localRotation = Quaternion.Euler(nowAngle, 0f, 0f);

                if (nowAngle <= minAngle * percent)
                    wasDown = true;
                if (nowAngle >= maxAngle * percent)
                    wasUp = true;
                if (wasDown && wasUp)
                {
                    drive.Push(power);
                    HapticsOutput.LeverStroke(hand);
                    wasDown = false;
                    wasUp = false;
                }
            }
        }
    }
}
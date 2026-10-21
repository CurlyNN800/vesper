using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Vesper.Turret
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class TurretHandle : MonoBehaviour
    {
        [SerializeField] private DraisineTurret turret;

        private XRSimpleInteractable interactable;

        public void Setup(DraisineTurret owner) => turret = owner;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            if (turret == null)
                turret = GetComponentInParent<DraisineTurret>();
        }

        private void OnEnable()
        {
            interactable.selectEntered.AddListener(OnSelect);
            interactable.selectExited.AddListener(OnDeselect);
            interactable.activated.AddListener(OnActivate);
            interactable.deactivated.AddListener(OnDeactivate);
        }

        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(OnSelect);
            interactable.selectExited.RemoveListener(OnDeselect);
            interactable.activated.RemoveListener(OnActivate);
            interactable.deactivated.RemoveListener(OnDeactivate);
        }

        private Transform Hand(BaseInteractionEventArgs args) => args.interactorObject.GetAttachTransform(interactable);

        private void OnSelect(SelectEnterEventArgs args) => turret?.AddHand(Hand(args));

        private void OnDeselect(SelectExitEventArgs args) => turret?.RemoveHand(Hand(args));

        private void OnActivate(ActivateEventArgs args) => turret?.SetTrigger(Hand(args), true);

        private void OnDeactivate(DeactivateEventArgs args) => turret?.SetTrigger(Hand(args), false);
    }
}

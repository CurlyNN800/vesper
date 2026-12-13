using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Vesper.Events;

namespace Vesper.Finale
{
    public class Transmitter : MonoBehaviour
    {
        private static readonly List<Transmitter> All = new List<Transmitter>();

        [SerializeField] private XRSimpleInteractable lever;
        [SerializeField] private Transform leverPivot;
        [SerializeField] private Renderer lamp;
        [SerializeField] private GameObject lanternModel;
        [Tooltip("Место под рацию: сюда ставится/привязывается рация игрока")]
        [SerializeField] private Transform radioSlot;
        [Tooltip("Включать только когда рация стоит в слоте (SetRadioDocked)")]
        [SerializeField] private bool requireRadio;

        [Header("Игрок рядом")]
        [SerializeField, Min(0.5f)] private float nearRadius = 2.4f;

        [Header("Рычаг")]
        [SerializeField] private float leverOffAngle = -35f;
        [SerializeField] private float leverOnAngle = 35f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private bool near;
        private bool activated;
        private bool radioDocked;
        private float leverAngle;
        private FinaleControls controls;

        public static Transmitter Current => All.Count > 0 ? All[0] : null;

        public Transform RadioSlot => radioSlot;
        internal GameObject LanternModel => lanternModel;
        public bool PlayerNear => near;
        public bool Activated => activated;
        public bool RadioDocked => radioDocked;
        public bool RequireRadio
        {
            get => requireRadio;
            set => requireRadio = value;
        }
        public Transform Lever => lever != null ? lever.transform : transform;

        public void Setup(XRSimpleInteractable leverInteractable, Transform pivot, Renderer lampRenderer, Transform slot)
        {
            lever = leverInteractable;
            leverPivot = pivot;
            lamp = lampRenderer;
            radioSlot = slot;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            leverAngle = leverOffAngle;
            ApplyVisual(0f);
            controls = GetComponent<FinaleControls>();
            if (controls == null)
                controls = gameObject.AddComponent<FinaleControls>();
        }

        private void OnEnable()
        {
            All.Add(this);
            if (lever == null)
                return;
            lever.selectEntered.AddListener(OnLeverSelected);
            lever.selectExited.AddListener(OnLeverReleased);
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (lever != null)
            {
                lever.selectEntered.RemoveListener(OnLeverSelected);
                lever.selectExited.RemoveListener(OnLeverReleased);
            }

            if (near)
            {
                near = false;
                FinaleEvents.RaisePlayerLeft(this);
            }
        }

        private void OnLeverSelected(SelectEnterEventArgs args) => controls?.GrabTuner(args.interactorObject);

        private void OnLeverReleased(SelectExitEventArgs args) => controls?.ReleaseTuner(args.interactorObject);

        internal Vector3 GripPosition(IXRSelectInteractor hand) => hand.GetAttachTransform(lever).position;

        public void SetRadioDocked(bool docked)
        {
            if (radioDocked == docked)
                return;
            radioDocked = docked;
            Debug.Log(docked ? "[Transmitter] Рация в слоте" : "[Transmitter] Рация вынута", this);
            if (docked)
                FinaleEvents.RaiseRadioDocked(this);
            else
                FinaleEvents.RaiseRadioUndocked(this);
        }

        public bool Activate()
        {
            if (activated)
                return false;
            if (requireRadio && !radioDocked)
            {
                Debug.Log("[Transmitter] Без рации в слоте не включается", this);
                return false;
            }

            activated = true;
            Debug.Log("[Transmitter] «Веспер» включён", this);
            FinaleEvents.RaiseActivated(this);
            FinaleEvents.RaiseStarted();
            var director = EventDirector.Instance;
            if (FinaleSequence.Instance?.Running != true &&
                (director == null || !director.Trigger(TrackEventKind.Finale)))
                Debug.LogWarning("[Transmitter] Событие Finale не запущено (нет EventDirector или оно уже было).", this);
            return true;
        }

        private void Update()
        {
            var camera = Camera.main;
            if (camera != null)
            {
                var inside = Vector3.Distance(camera.transform.position, Lever.position) <= (near ? nearRadius + 0.3f : nearRadius);
                if (inside != near)
                {
                    near = inside;
                    if (near)
                    {
                        Debug.Log("[Transmitter] Игрок у передатчика", this);
                        FinaleEvents.RaisePlayerNear(this);
                    }
                    else
                    {
                        FinaleEvents.RaisePlayerLeft(this);
                    }
                }
            }

            var target = activated ? leverOnAngle : Mathf.Lerp(leverOffAngle, leverOnAngle, controls != null ? controls.Tuned : 0f);
            leverAngle = Mathf.MoveTowards(leverAngle, target, 260f * Time.deltaTime);
            var pulse = activated ? 0.6f + 0.4f * Mathf.Sin(Time.time * 7f) : (near ? 0.35f + 0.25f * Mathf.Sin(Time.time * 2.5f) : 0.15f);
            ApplyVisual(pulse);
        }

        private void ApplyVisual(float glow)
        {
            if (leverPivot != null)
                leverPivot.localRotation = Quaternion.Euler(leverAngle, 0f, 0f);
            if (lamp == null)
                return;
            lamp.GetPropertyBlock(block);
            var color = activated ? new Color(0.3f, 2.4f, 0.6f) : new Color(2.4f, 0.25f, 0.1f);
            block.SetColor(EmissionId, color * glow);
            block.SetColor(BaseColorId, activated ? new Color(0.2f, 0.6f, 0.25f) : new Color(0.55f, 0.1f, 0.08f));
            lamp.SetPropertyBlock(block);
        }

        private void OnDrawGizmos()
        {
            if (radioSlot == null)
                return;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Gizmos.matrix = radioSlot.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, 0.12f, 0f), new Vector3(0.1f, 0.24f, 0.06f));
        }
    }
}

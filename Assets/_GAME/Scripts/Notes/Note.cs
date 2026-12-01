using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Vesper.Notes
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Note : MonoBehaviour
    {
        private static readonly List<Note> All = new List<Note>();

        [SerializeField] private NoteData data;

        [Header("Панель")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [Tooltip("Без заголовка текст поднимается: отступ сверху, px панели")]
        [SerializeField, Min(0f)] private float untitledTop = 22f;
        [Tooltip("Текст, написанный на самой бумаге")]
        [SerializeField] private Text faceText;

        [Header("Чтение")]
        [Tooltip("Ближе этого к глазам — текст появляется, м")]
        [SerializeField, Min(0.1f)] private float readDistance = 0.5f;
        [SerializeField, Range(10f, 90f)] private float readAngle = 50f;
        [SerializeField] private Vector3 sideOffset = new Vector3(0.24f, 0.03f, 0f);
        [SerializeField, Min(0.2f)] private float forcedDistance = 0.65f;
        [Tooltip("Отошли от записки дальше — открытая отладочной клавишей панель закрывается, м")]
        [SerializeField, Min(1f)] private float forcedCloseDistance = 4f;

        private XRGrabInteractable grab;
        private Rigidbody body;
        private bool held;
        private bool toggled;
        private bool forced;
        private bool showing;
        private bool bodyTopCached;
        private float bodyTop;

        public static IReadOnlyList<Note> Active => All;

        public NoteData Data => data;
        public bool Showing => showing;
        public bool Held => held;

        public void Setup(NoteData noteData, GameObject panelRoot, Text title, Text bodyLabel)
        {
            data = noteData;
            panel = panelRoot;
            titleText = title;
            bodyText = bodyLabel;
            Fill();
        }

        public void SetFace(Text face)
        {
            faceText = face;
            Fill();
        }

        public Text Face => faceText;

        public void SetData(NoteData noteData)
        {
            data = noteData;
            Fill();
        }

        public static Note FindNearest(Vector3 position, float maxDistance)
        {
            Note best = null;
            var bestDistance = maxDistance;
            foreach (var note in All)
            {
                if (note == null || !note.isActiveAndEnabled)
                    continue;
                var d = Vector3.Distance(note.transform.position, position);
                if (d > bestDistance)
                    continue;
                bestDistance = d;
                best = note;
            }

            return best;
        }

        public void SetForced(bool value)
        {
            forced = value;
            if (!value)
                toggled = false;
        }

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            Fill();
            if (panel != null)
                panel.SetActive(false);
        }

        private void OnEnable()
        {
            All.Add(this);
            grab.selectEntered.AddListener(OnSelect);
            grab.selectExited.AddListener(OnDeselect);
            grab.activated.AddListener(OnActivate);
        }

        private void OnDisable()
        {
            All.Remove(this);
            grab.selectEntered.RemoveListener(OnSelect);
            grab.selectExited.RemoveListener(OnDeselect);
            grab.activated.RemoveListener(OnActivate);
            SetShowing(false);
        }

        private void Fill()
        {
            if (data == null)
                return;
            var titled = !string.IsNullOrWhiteSpace(data.title);
            if (titleText != null)
            {
                titleText.text = titled ? data.title : string.Empty;
                titleText.enabled = titled;
            }

            if (faceText != null)
                faceText.text = titled ? $"<b>{data.title}</b>\n{data.body}" : data.body;

            if (bodyText == null)
                return;
            bodyText.text = data.body;
            if (!Application.isPlaying)
                return;
            var rect = bodyText.rectTransform;
            if (!bodyTopCached)
            {
                bodyTop = rect.offsetMax.y;
                bodyTopCached = true;
            }

            rect.offsetMax = new Vector2(rect.offsetMax.x, titled ? bodyTop : -untitledTop);
        }

        private void OnSelect(SelectEnterEventArgs args) => held = true;

        private void OnDeselect(SelectExitEventArgs args)
        {
            held = false;
            toggled = false;
            if (body != null)
            {
                body.isKinematic = false;
                body.useGravity = true;
            }
        }

        private void OnActivate(ActivateEventArgs args) => toggled = !toggled;

        private void LateUpdate()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                SetShowing(false);
                return;
            }

            var eye = camera.transform;
            var toNote = transform.position - eye.position;
            var distance = toNote.magnitude;
            if (forced && distance > forcedCloseDistance)
                forced = false;

            var near = held && distance < (showing ? readDistance + 0.15f : readDistance) &&
                       Vector3.Angle(eye.forward, toNote) < readAngle;
            var inHand = held && (near || toggled);
            SetShowing(inHand || forced);
            if (!showing || panel == null)
                return;

            if (inHand)
            {
                var position = transform.position + eye.right * sideOffset.x + Vector3.up * sideOffset.y + eye.forward * sideOffset.z;
                var look = position - eye.position;
                panel.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : eye.forward, Vector3.up));
            }
            else
            {
                panel.transform.SetPositionAndRotation(eye.position + eye.forward * forcedDistance, Quaternion.LookRotation(eye.forward, eye.up));
            }
        }

        private void SetShowing(bool value)
        {
            if (showing == value)
                return;
            showing = value;
            if (panel != null)
                panel.SetActive(value);
            if (value)
                NoteEvents.RaiseRead(data);
            else
                NoteEvents.RaiseClosed(data);
        }
    }
}

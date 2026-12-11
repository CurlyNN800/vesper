using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Vesper.Notes
{
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Note : MonoBehaviour
    {
        private static readonly List<Note> All = new List<Note>();
        private static readonly RaycastHit[] SightHits = new RaycastHit[16];
        private static Note reader;
        private static Material inkOverlay;
        private static Material paperOverlay;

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
        [Tooltip("Отошли от записки дальше — открытая отладочной клавишей панель закрывается, м")]
        [SerializeField, Min(1f)] private float forcedCloseDistance = 4f;

        private XRGrabInteractable grab;
        private Rigidbody body;
        private bool held;
        private bool forced;
        private bool showing;
        private bool bodyTopCached;
        private float bodyTop;
        private Transform homeParent;
        private Vector3 homePosition;
        private Quaternion homeRotation;
        private bool restorePending;
        private int restoreFrame;
        private float gazeTime;
        private float autoHoldUntil;
        private bool dismissedWhileAimed;
        private bool aimed;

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
            if (value)
            {
                ReserveReader();
            }
            else
            {
                dismissedWhileAimed = true;
                gazeTime = 0f;
                autoHoldUntil = 0f;
            }
        }

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            homeParent = transform.parent;
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            grab.throwOnDetach = false;
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.retainTransformParent = false;
            if (TryGetComponent<BoxCollider>(out var grabBox))
                grabBox.size = new Vector3(Mathf.Max(.22f, grabBox.size.x), .065f, Mathf.Max(.30f, grabBox.size.z));
            if (panel != null)
            {
                var canvas = panel.GetComponent<Canvas>();
                if (canvas != null)
                {
                    canvas.overrideSorting = true;
                    canvas.sortingOrder = 120;
                    canvas.pixelPerfect = false;
                }
                PreparePanelOverlay();
                if (bodyText != null)
                {
                    bodyText.resizeTextMinSize = 17;
                    bodyText.resizeTextMaxSize = 26;
                }
            }
            Fill();
            if (panel != null)
                panel.SetActive(false);
        }

        private void PreparePanelOverlay()
        {
            var shader = Shader.Find("Vesper/Overlay");
            if (shader == null)
                return;
            if (inkOverlay == null)
            {
                inkOverlay = new Material(shader) { renderQueue = 4012 };
                inkOverlay.SetColor("_Color", Color.white);
                inkOverlay.SetFloat("_UseAlpha", 1f);
            }
            if (paperOverlay == null)
            {
                paperOverlay = new Material(shader) { renderQueue = 4011 };
                paperOverlay.SetColor("_Color", Color.white);
                paperOverlay.SetFloat("_UseAlpha", 0f);
            }
            if (titleText != null)
                titleText.material = inkOverlay;
            if (bodyText != null)
                bodyText.material = inkOverlay;
            var background = panel.GetComponentInChildren<Image>(true);
            if (background != null)
                background.material = paperOverlay;
        }

        private void OnEnable()
        {
            All.Add(this);
            grab.selectEntered.AddListener(OnSelect);
            grab.selectExited.AddListener(OnDeselect);
        }

        private void OnDisable()
        {
            All.Remove(this);
            grab.selectEntered.RemoveListener(OnSelect);
            grab.selectExited.RemoveListener(OnDeselect);
            held = false;
            forced = false;
            dismissedWhileAimed = false;
            gazeTime = 0f;
            autoHoldUntil = 0f;
            SetShowing(false);
            if (reader == this)
                reader = null;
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

        private void OnSelect(SelectEnterEventArgs args)
        {
            held = true;
            restorePending = false;
            ReserveReader();
        }

        private void ReserveReader()
        {
            if (reader == this)
                return;
            if (reader != null)
            {
                reader.forced = false;
                reader.autoHoldUntil = 0f;
                reader.SetShowing(false);
            }
            reader = this;
        }

        private void OnDeselect(SelectExitEventArgs args)
        {
            held = false;
            restorePending = true;
            restoreFrame = Time.frameCount + 1;
            autoHoldUntil = 0f;
        }

        private void LateUpdate()
        {
            if (restorePending && !held && Time.frameCount >= restoreFrame)
            {
                restorePending = false;
                if (body != null)
                {
                    body.isKinematic = true;
                    body.useGravity = false;
                }
                transform.SetParent(homeParent, false);
                transform.SetLocalPositionAndRotation(homePosition, homeRotation);
            }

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

            var stable = (Vesper.Events.EventDirector.Instance?.Progress?.Speed ?? 0f) < .22f;
            var canPeek = reader == null || reader == this || (!reader.held && !reader.forced);
            aimed = !held && stable && distance < 2.45f && AimTarget(eye) == this;
            if (!aimed)
                dismissedWhileAimed = false;
            if (aimed && UnityEngine.InputSystem.Keyboard.current?.eKey.wasPressedThisFrame == true)
                SetForced(!forced);
            var peek = aimed && !dismissedWhileAimed && canPeek && !Vesper.Cutscenes.SubtitleCard.Visible;
            gazeTime = peek ? gazeTime + Time.deltaTime : 0f;
            if (gazeTime >= .42f)
            {
                ReserveReader();
                autoHoldUntil = Time.time + 1.8f;
            }
            var reading = reader == this && (held || forced || (distance < 2.75f && Time.time < autoHoldUntil && !Vesper.Cutscenes.SubtitleCard.Visible));
            SetShowing(reading);
            if (!showing || panel == null)
                return;

            var offset = eye.forward * .9f - eye.up * .13f;
            if (held)
                offset += eye.right * .24f;
            panel.transform.SetPositionAndRotation(eye.position + offset, Quaternion.LookRotation(eye.forward, eye.up));
            var scale = transform.lossyScale;
            panel.transform.localScale = new Vector3(.00135f / Mathf.Max(.01f, Mathf.Abs(scale.x)),
                .00135f / Mathf.Max(.01f, Mathf.Abs(scale.y)), .00135f / Mathf.Max(.01f, Mathf.Abs(scale.z)));
        }

        private static Note AimTarget(Transform eye)
        {
            Note best = null;
            var bestScore = 30f;
            foreach (var note in All)
            {
                if (note == null || !note.isActiveAndEnabled || note.held)
                    continue;
                var delta = note.transform.position - eye.position;
                if (delta.sqrMagnitude > 6f)
                    continue;
                var score = Vector3.Angle(eye.forward, delta) + delta.magnitude * 2f;
                if (score >= bestScore)
                    continue;
                if (Blocked(eye.position, delta, note))
                    continue;
                bestScore = score;
                best = note;
            }
            return best;
        }

        private static bool Blocked(Vector3 origin, Vector3 delta, Note note)
        {
            var distance = delta.magnitude;
            var count = Physics.RaycastNonAlloc(origin, delta.normalized, SightHits, Mathf.Max(0f, distance - .24f), ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var collider = SightHits[i].collider;
                if (collider != null && !collider.transform.IsChildOf(note.transform) &&
                    collider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() == null)
                    return true;
            }
            return false;
        }

        private void OnGUI()
        {
            if (aimed && !showing && Vesper.Desktop.DesktopInput.Enabled && !Vesper.Desktop.DesktopInput.UiOpen)
                GUI.Box(new Rect(Screen.width / 2f - 115f, Screen.height * .69f, 230f, 30f), "E — прочитать записку");
        }

        private void SetShowing(bool value)
        {
            if (showing == value)
                return;
            showing = value;
            if (!value && reader == this)
                reader = null;
            if (panel != null)
                panel.SetActive(value);
            if (value)
                NoteEvents.RaiseRead(data);
            else
                NoteEvents.RaiseClosed(data);
        }
    }
}

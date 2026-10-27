using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Vesper.Desktop;
using Vesper.Finale;
using Vesper.Platform;
using Vesper.Visuals;

namespace Vesper.UI
{
    [DefaultExecutionOrder(-100)]
    public class GameFlow : MonoBehaviour
    {
        public enum State
        {
            Safety,
            Menu,
            Playing,
            Paused
        }

        [SerializeField] private bool showMenu = true;
        [SerializeField, Min(0.5f)] private float panelDistance = 1.5f;

        [Header("Клавиши")]
        [SerializeField] private Key pauseKey = Key.Backquote;
        [SerializeField] private Key confirmKey = Key.Enter;
        [SerializeField] private Key restartKey = Key.F10;
        [SerializeField] private InputAction menuButton = new InputAction("Menu", InputActionType.Button, "<XRController>{LeftHand}/menu");

        private static bool skipIntro;

        private readonly List<GameObject> pages = new List<GameObject>();
        private Canvas canvas;
        private GameObject safetyPage;
        private GameObject menuPage;
        private GameObject pausePage;
        private Text intensityLabel;
        private readonly List<Text> qualityLabels = new List<Text>();
        private Font font;
        private State state = State.Playing;

        public static GameFlow Instance { get; private set; }

        public static event Action<State> StateChanged;
        public static event Action Restarting;

        public State Current => state;

        private void Awake()
        {
            Instance = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            if (showMenu && !skipIntro)
                SetState(State.Safety);
            else
                SetState(State.Playing);
            skipIntro = false;
        }

        private void OnEnable() => menuButton.Enable();

        private void OnDisable() => menuButton.Disable();

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            DesktopInput.UiOpen = false;
        }

        public void StartGame()
        {
            if (state == State.Safety || state == State.Menu)
                SetState(State.Playing);
        }

        public void ConfirmSafety() => SetState(State.Menu);

        public void Pause()
        {
            if (state == State.Playing)
                SetState(State.Paused);
        }

        public void Resume()
        {
            if (state == State.Paused)
                SetState(State.Playing);
        }

        public void Restart()
        {
            Restarting?.Invoke();
            FinaleEvents.ResetState();
            skipIntro = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
        }

        public void Quit()
        {
            Debug.Log("[GameFlow] Выход");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetState(State next)
        {
            state = next;
            var paused = next != State.Playing;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = next == State.Paused;
            DesktopInput.UiOpen = paused;
            safetyPage.SetActive(next == State.Safety);
            menuPage.SetActive(next == State.Menu);
            pausePage.SetActive(next == State.Paused);
            canvas.gameObject.SetActive(paused);
            if (paused)
                PlaceCanvas();
            RefreshIntensity();
            Debug.Log($"[GameFlow] {next}");
            StateChanged?.Invoke(next);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var pause = menuButton.WasPressedThisFrame() || (keyboard != null && pauseKey != Key.None && keyboard[pauseKey].wasPressedThisFrame);
            if (pause)
            {
                if (state == State.Playing)
                    Pause();
                else if (state == State.Paused)
                    Resume();
            }

            if (keyboard != null && confirmKey != Key.None && keyboard[confirmKey].wasPressedThisFrame)
            {
                switch (state)
                {
                    case State.Safety:
                        ConfirmSafety();
                        break;
                    case State.Menu:
                        StartGame();
                        break;
                    case State.Paused:
                        Resume();
                        break;
                }
            }

            if (keyboard != null && restartKey != Key.None && keyboard[restartKey].wasPressedThisFrame)
                Restart();

            if (canvas.gameObject.activeSelf && canvas.worldCamera == null)
                PlaceCanvas();
        }

        private void PlaceCanvas()
        {
            var camera = Camera.main;
            if (camera == null)
                return;
            canvas.worldCamera = camera;
            var eye = camera.transform;
            var forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.forward;
            forward.Normalize();
            canvas.transform.SetPositionAndRotation(eye.position + forward * panelDistance, Quaternion.LookRotation(forward, Vector3.up));
        }

        private void ChangeIntensity(float delta)
        {
            PlatformSettings.Intensity += delta;
            RefreshIntensity();
        }

        private void RefreshIntensity()
        {
            if (intensityLabel != null)
                intensityLabel.text = $"Интенсивность платформы: {PlatformSettings.Intensity * 100f:0}%";
            foreach (var label in qualityLabels)
                label.text = GraphicsQuality.Label;
        }

        private void BuildUi()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
                es.transform.SetParent(transform, false);
            }

            var go = new GameObject("GameFlow_Canvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            go.AddComponent<GraphicRaycaster>();
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(900f, 640f);
            rect.localScale = Vector3.one * 0.0015f;
            var background = Element<Image>(go.transform, "Background", Vector2.zero, new Vector2(900f, 640f));
            background.color = new Color(0.04f, 0.04f, 0.045f, 0.94f);

            safetyPage = Page(go.transform, "Safety");
            Label(safetyPage.transform, "ВНИМАНИЕ", new Vector2(0f, 230f), 52, FontStyle.Bold, new Color(0.9f, 0.3f, 0.2f));
            Label(safetyPage.transform, "Пристегнитесь.\nУбедитесь, что платформа включена,\nа вокруг неё нет людей и предметов.", new Vector2(0f, 130f), 32, FontStyle.Normal, Color.white, 140f);
            intensityLabel = Label(safetyPage.transform, "", new Vector2(0f, 20f), 30, FontStyle.Normal, new Color(0.85f, 0.85f, 0.8f));
            Button(safetyPage.transform, "−", new Vector2(-190f, -70f), new Vector2(120f, 70f), () => ChangeIntensity(-PlatformSettings.Step));
            Button(safetyPage.transform, "+", new Vector2(190f, -70f), new Vector2(120f, 70f), () => ChangeIntensity(PlatformSettings.Step));
            QualityButton(safetyPage.transform, new Vector2(0f, -170f));
            Button(safetyPage.transform, "Я пристёгнут, платформа включена", new Vector2(0f, -262f), new Vector2(640f, 80f), ConfirmSafety);

            menuPage = Page(go.transform, "Menu");
            Label(menuPage.transform, "VESPER", new Vector2(0f, 200f), 96, FontStyle.Bold, new Color(0.6f, 0.05f, 0.05f));
            Button(menuPage.transform, "Начать", new Vector2(0f, 20f), new Vector2(420f, 100f), StartGame);
            Button(menuPage.transform, "Выход", new Vector2(0f, -120f), new Vector2(420f, 100f), Quit);

            pausePage = Page(go.transform, "Pause");
            Label(pausePage.transform, "Пауза", new Vector2(0f, 220f), 64, FontStyle.Bold, Color.white);
            Button(pausePage.transform, "Продолжить", new Vector2(0f, 110f), new Vector2(420f, 85f), Resume);
            Button(pausePage.transform, "Перезапуск", new Vector2(0f, 10f), new Vector2(420f, 85f), Restart);
            QualityButton(pausePage.transform, new Vector2(0f, -90f));
            Button(pausePage.transform, "Выход", new Vector2(0f, -190f), new Vector2(420f, 85f), Quit);
        }

        private void QualityButton(Transform parent, Vector2 position)
        {
            Button(parent, GraphicsQuality.Label, position, new Vector2(560f, 70f), () =>
            {
                GraphicsQuality.Low = !GraphicsQuality.Low;
                RefreshIntensity();
            });
            qualityLabels.Add(parent.Find("Button_" + GraphicsQuality.Label).GetComponentInChildren<Text>());
        }

        private GameObject Page(Transform parent, string name)
        {
            var page = new GameObject(name, typeof(RectTransform));
            page.transform.SetParent(parent, false);
            ((RectTransform)page.transform).sizeDelta = new Vector2(900f, 640f);
            pages.Add(page);
            return page;
        }

        private static T Element<T>(Transform parent, string name, Vector2 position, Vector2 size) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return go.AddComponent<T>();
        }

        private Text Label(Transform parent, string text, Vector2 position, int size, FontStyle style, Color color, float height = 90f)
        {
            var label = Element<Text>(parent, "Label", position, new Vector2(840f, height));
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        private void Button(Transform parent, string text, Vector2 position, Vector2 size, Action onClick)
        {
            var image = Element<Image>(parent, "Button_" + text, position, size);
            image.color = new Color(0.18f, 0.17f, 0.16f, 1f);
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(0.45f, 0.2f, 0.15f);
            colors.pressedColor = new Color(0.65f, 0.15f, 0.1f);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
            var label = Label(image.transform, text, Vector2.zero, 34, FontStyle.Normal, Color.white, size.y);
            ((RectTransform)label.transform).sizeDelta = size;
        }
    }
}

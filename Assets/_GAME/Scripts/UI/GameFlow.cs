using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Vesper.Audio;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Debugging;
using Vesper.Desktop;
using Vesper.Enemies;
using Vesper.Finale;
using Vesper.Level;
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
            Chapters,
            Playing,
            Paused,
            End
        }

        [SerializeField] private bool showMenu = true;
        [SerializeField, Min(0.5f)] private float panelDistance = 1.5f;

        [Header("Клавиши")]
        [SerializeField] private Key pauseKey = Key.Backquote;
        [SerializeField] private Key confirmKey = Key.Enter;
        [SerializeField] private Key restartKey = Key.F10;
        [SerializeField] private InputAction menuButton = new InputAction("Menu", InputActionType.Button, "<XRController>{LeftHand}/menu");

        [Header("Конец игры")]
        [Tooltip("Сколько секунд держать финальный титр, прежде чем выравнивать капсулу, с")]
        [SerializeField, Min(0f)] private float endDelay = 5f;
        [Tooltip("Сколько максимум ждать, пока капсула придёт в 0, с")]
        [SerializeField, Min(0f)] private float endLevelTimeout = 8f;
        [SerializeField, Range(0.05f, 2f)] private float endLevelTolerance = 0.3f;

        private static readonly Color ButtonColor = new Color(0.18f, 0.17f, 0.16f, 1f);
        private static readonly Color TabColor = new Color(0.36f, 0.16f, 0.12f, 1f);

        private static bool skipIntro;

        private readonly List<GameObject> pages = new List<GameObject>();
        private Canvas canvas;
        private GameObject safetyPage;
        private GameObject menuPage;
        private GameObject chapterPage;
        private GameObject pausePage;
        private GameObject settingsPage;
        private bool settingsOpen;
        private GameObject endPage;
        private Coroutine ending;
        private Text intensityLabel;
        private Text hapticsLabel;
        private Text peacefulLabel;
        private readonly List<GameObject> tabs = new List<GameObject>();
        private readonly List<Image> tabButtons = new List<Image>();
        private readonly List<(Text text, Func<string> value)> labels = new List<(Text text, Func<string> value)>();
        private Font font;
        private State state = State.Playing;

        public static GameFlow Instance { get; private set; }

        public static event Action<State> StateChanged;
        public static event Action Restarting;

        public State Current => state;
        public bool SettingsOpen => settingsOpen;
        public int SettingsTab { get; private set; }
        public int SettingsTabs => tabs.Count;

        public void ShowTab(int index)
        {
            SettingsTab = Mathf.Clamp(index, 0, tabs.Count - 1);
            for (var i = 0; i < tabs.Count; i++)
            {
                tabs[i].SetActive(i == SettingsTab);
                tabButtons[i].color = i == SettingsTab ? TabColor : ButtonColor;
            }
        }

        public void ShowSettings(bool open)
        {
            if (open && state != State.Menu && state != State.Paused)
                return;
            settingsOpen = open;
            menuPage.SetActive(state == State.Menu && !settingsOpen);
            pausePage.SetActive(state == State.Paused && !settingsOpen);
            settingsPage.SetActive(settingsOpen);
            RefreshIntensity();
        }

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

        private void OnEnable()
        {
            menuButton.Enable();
            FinaleEvents.FinaleEnded += OnFinaleEnded;
            PlayerRecenter.Recentered += OnRecentered;
            PeacefulMode.Changed += OnPeacefulChanged;
        }

        private void OnPeacefulChanged(bool value) => RefreshIntensity();

        private void OnDisable()
        {
            menuButton.Disable();
            FinaleEvents.FinaleEnded -= OnFinaleEnded;
            PlayerRecenter.Recentered -= OnRecentered;
            PeacefulMode.Changed -= OnPeacefulChanged;
        }

        private void OnRecentered()
        {
            if (canvas.gameObject.activeSelf)
                PlaceCanvas();
        }

        private void OnFinaleEnded()
        {
            if (ending == null && state != State.End)
                ending = StartCoroutine(EndRoutine());
        }

        private IEnumerator EndRoutine()
        {
            Debug.Log($"[GameFlow] Финал: титр {endDelay:0.#} с, затем выравнивание капсулы и «Конец»");
            yield return new WaitForSecondsRealtime(endDelay);
            while (CutscenePlayer.Instance != null && CutscenePlayer.Instance.Playing)
                yield return null;
            var futurift = FindFirstObjectByType<FuturiftOutput>();
            for (var waited = 0f; waited < endLevelTimeout && !CapsuleLevel(futurift); waited += Time.unscaledDeltaTime)
                yield return null;
            ending = null;
            TitleCard.HideText();
            SetState(State.End);
        }

        private bool CapsuleLevel(FuturiftOutput futurift)
        {
            if (futurift == null || !futurift.IsRunning)
                return true;
            return Mathf.Abs(futurift.SentPitch) <= endLevelTolerance && Mathf.Abs(futurift.SentRoll) <= endLevelTolerance;
        }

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
            if (state == State.Safety || state == State.Menu || state == State.Chapters)
                SetState(State.Playing);
        }

        public void ConfirmSafety() => SetState(State.Menu);

        public void ShowChapters()
        {
            if (state == State.Menu)
                SetState(State.Chapters);
        }

        public void ShowMenu()
        {
            if (state == State.Chapters)
                SetState(State.Menu);
        }

        private static void StartChapter(DemoMode.Chapter chapter)
        {
            if (DemoMode.Instance != null)
                DemoMode.Instance.StartChapter(chapter);
        }

        private static void StartShortRoute()
        {
            if (DemoMode.Instance != null)
                DemoMode.Instance.StartShortRoute();
        }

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
            if (next == State.Playing && state != State.Paused)
                MonsterGrace.Arm();
            state = next;
            settingsOpen = false;
            settingsPage.SetActive(false);
            var paused = next != State.Playing;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = next == State.Paused;
            DesktopInput.UiOpen = paused;
            safetyPage.SetActive(next == State.Safety);
            menuPage.SetActive(next == State.Menu);
            chapterPage.SetActive(next == State.Chapters);
            pausePage.SetActive(next == State.Paused);
            endPage.SetActive(next == State.End);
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
                    case State.End:
                        Restart();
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
            var lift = state == State.Safety || state == State.Menu || state == State.Chapters ? 0.67f : 0f;
            canvas.transform.SetPositionAndRotation(eye.position + forward * panelDistance + Vector3.up * lift, Quaternion.LookRotation(forward, Vector3.up));
        }

        private void ChangeIntensity(float delta)
        {
            PlatformSettings.Intensity += delta;
            RefreshIntensity();
        }

        private static FuturiftOutput Capsule => FindFirstObjectByType<FuturiftOutput>();

        private static string CapsuleLabel()
        {
            var capsule = Capsule;
            return $"Капсула в ноль: {(capsule != null && capsule.IsLeveling ? "вкл" : "выкл")}";
        }

        private static void ToggleCapsule()
        {
            var capsule = Capsule;
            if (capsule != null)
                capsule.ReturnToLevel(!capsule.IsLeveling);
        }

        private void RefreshIntensity()
        {
            if (intensityLabel != null)
                intensityLabel.text = $"Интенсивность платформы: {PlatformSettings.Intensity * 100f:0}%";
            if (hapticsLabel != null)
                hapticsLabel.text = HapticsSettings.Label;
            if (peacefulLabel != null)
                peacefulLabel.text = PeacefulMode.Label;
            foreach (var label in labels)
                label.text.text = label.value();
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
            Label(safetyPage.transform, "ВНИМАНИЕ", new Vector2(0f, 255f), 52, FontStyle.Bold, new Color(0.9f, 0.3f, 0.2f));
            Label(safetyPage.transform, "Пристегнитесь.\nУбедитесь, что платформа включена,\nа вокруг неё нет людей и предметов.", new Vector2(0f, 155f), 32, FontStyle.Normal, Color.white, 140f);
            intensityLabel = Label(safetyPage.transform, "", new Vector2(0f, 55f), 30, FontStyle.Normal, new Color(0.85f, 0.85f, 0.8f));
            Button(safetyPage.transform, "−", new Vector2(-365f, 55f), new Vector2(110f, 66f), () => ChangeIntensity(-PlatformSettings.Step));
            Button(safetyPage.transform, "+", new Vector2(365f, 55f), new Vector2(110f, 66f), () => ChangeIntensity(PlatformSettings.Step));
            hapticsLabel = Button(safetyPage.transform, HapticsSettings.Label, new Vector2(0f, -20f), new Vector2(560f, 62f), () =>
            {
                HapticsSettings.Next();
                RefreshIntensity();
            });
            QualityButton(safetyPage.transform, new Vector2(0f, -92f));
            peacefulLabel = Button(safetyPage.transform, PeacefulMode.Label, new Vector2(0f, -164f), new Vector2(560f, 62f), () =>
            {
                PeacefulMode.Toggle();
                RefreshIntensity();
            });
            Button(safetyPage.transform, "Я пристёгнут, платформа включена", new Vector2(0f, -258f), new Vector2(640f, 76f), ConfirmSafety);

            menuPage = Page(go.transform, "Menu");
            Label(menuPage.transform, "VESPER", new Vector2(0f, 200f), 96, FontStyle.Bold, new Color(0.6f, 0.05f, 0.05f));
            Button(menuPage.transform, "Начать", new Vector2(0f, 75f), new Vector2(420f, 84f), StartGame);
            Button(menuPage.transform, "Выбор главы", new Vector2(0f, -22f), new Vector2(420f, 84f), ShowChapters);
            Button(menuPage.transform, "Настройки", new Vector2(0f, -119f), new Vector2(420f, 84f), () => ShowSettings(true));
            Button(menuPage.transform, "Выход", new Vector2(0f, -216f), new Vector2(420f, 84f), Quit);

            chapterPage = Page(go.transform, "Chapters");
            Label(chapterPage.transform, "Выбор главы", new Vector2(0f, 255f), 56, FontStyle.Bold, Color.white);
            Button(chapterPage.transform, "Лес", new Vector2(0f, 165f), new Vector2(520f, 72f), () => StartChapter(DemoMode.Chapter.Forest));
            Button(chapterPage.transform, "Метро", new Vector2(0f, 85f), new Vector2(520f, 72f), () => StartChapter(DemoMode.Chapter.Metro));
            Button(chapterPage.transform, "База", new Vector2(0f, 5f), new Vector2(520f, 72f), () => StartChapter(DemoMode.Chapter.Base));
            Button(chapterPage.transform, "Финал", new Vector2(0f, -75f), new Vector2(520f, 72f), () => StartChapter(DemoMode.Chapter.Finale));
            Button(chapterPage.transform, "Короткий маршрут", new Vector2(0f, -170f), new Vector2(520f, 72f), StartShortRoute);
            Button(chapterPage.transform, "Назад", new Vector2(0f, -258f), new Vector2(300f, 66f), ShowMenu);

            pausePage = Page(go.transform, "Pause");
            Label(pausePage.transform, "Пауза", new Vector2(0f, 220f), 64, FontStyle.Bold, Color.white);
            Button(pausePage.transform, "Продолжить", new Vector2(0f, 125f), new Vector2(420f, 78f), Resume);
            Button(pausePage.transform, "Перезапуск", new Vector2(0f, 37f), new Vector2(420f, 78f), Restart);
            Button(pausePage.transform, "Настройки", new Vector2(0f, -51f), new Vector2(420f, 78f), () => ShowSettings(true));
            QualityButton(pausePage.transform, new Vector2(0f, -139f));
            Button(pausePage.transform, "Выход", new Vector2(0f, -227f), new Vector2(420f, 78f), Quit);

            settingsPage = Page(go.transform, "Settings");
            Label(settingsPage.transform, "Настройки", new Vector2(0f, 276f), 44, FontStyle.Bold, Color.white);
            var capsuleTab = Tab("Капсула");
            Stepper(capsuleTab, 0, () => PlatformSettings.IntensityLabel, () => PlatformSettings.Intensity -= PlatformSettings.Step, () => PlatformSettings.Intensity += PlatformSettings.Step);
            Toggle(capsuleTab, 1, () => PlatformSettings.InvertPitchLabel, () => PlatformSettings.InvertPitch = !PlatformSettings.InvertPitch);
            Toggle(capsuleTab, 2, () => PlatformSettings.InvertRollLabel, () => PlatformSettings.InvertRoll = !PlatformSettings.InvertRoll);
            Toggle(capsuleTab, 3, CapsuleLabel, ToggleCapsule);
            var gameTab = Tab("Игра");
            Stepper(gameTab, 0, () => VolumeSettings.Label, () => VolumeSettings.Value -= VolumeSettings.Step, () => VolumeSettings.Value += VolumeSettings.Step);
            Toggle(gameTab, 1, () => PeacefulMode.Label, PeacefulMode.Toggle);
            Toggle(gameTab, 2, () => FpsSettings.Label, () => FpsSettings.Visible = !FpsSettings.Visible);
            Toggle(gameTab, 3, () => TelemetrySettings.Label, () => TelemetrySettings.Enabled = !TelemetrySettings.Enabled);
            var hapticsTab = Tab("Вибрация");
            Toggle(hapticsTab, 0, () => HapticsSettings.Label, HapticsSettings.Next);
            Toggle(hapticsTab, 1, () => GloveSettings.EnabledLabel, () => GloveSettings.Enabled = !GloveSettings.Enabled);
            Stepper(hapticsTab, 2, () => GloveSettings.StrengthLabel, () => GloveSettings.Strength -= GloveSettings.Step, () => GloveSettings.Strength += GloveSettings.Step);
            var graphicsTab = Tab("Графика");
            Toggle(graphicsTab, 0, () => GraphicsQuality.Label, () => GraphicsQuality.Low = !GraphicsQuality.Low);
            for (var i = 0; i < GraphicsQuality.FeatureCount; i++)
            {
                var feature = (GraphicsQuality.Feature)i;
                Toggle(graphicsTab, i + 1, () => GraphicsQuality.LabelOf(feature), () => GraphicsQuality.Set(feature, !GraphicsQuality.Get(feature)));
            }

            ShowTab(0);
            Button(settingsPage.transform, "Назад", new Vector2(0f, -270f), new Vector2(300f, 60f), () => ShowSettings(false));
            settingsPage.SetActive(false);

            endPage = Page(go.transform, "End");
            var backdrop = Element<Image>(endPage.transform, "Backdrop", Vector2.zero, new Vector2(900f, 640f));
            backdrop.color = new Color(0.02f, 0.02f, 0.022f, 1f);
            Label(endPage.transform, "Конец", new Vector2(0f, 190f), 96, FontStyle.Bold, new Color(0.6f, 0.05f, 0.05f), 130f);
            Button(endPage.transform, "Начать заново", new Vector2(0f, 10f), new Vector2(460f, 100f), Restart);
            Button(endPage.transform, "Выход", new Vector2(0f, -130f), new Vector2(460f, 100f), Quit);
            OnTop(endPage);
        }

        private static void OnTop(GameObject page)
        {
            var shader = Shader.Find("Vesper/Overlay");
            if (shader == null)
                return;
            Material Make(bool alpha, int queue)
            {
                var material = new Material(shader) { renderQueue = queue };
                material.SetColor("_Color", Color.white);
                material.SetFloat("_UseAlpha", alpha ? 1f : 0f);
                return material;
            }

            var backdrop = Make(false, 4002);
            var panel = Make(false, 4003);
            var text = Make(true, 4004);
            foreach (var graphic in page.GetComponentsInChildren<Graphic>(true))
                graphic.material = graphic is Text ? text : graphic.name == "Backdrop" ? backdrop : panel;
        }

        private void QualityButton(Transform parent, Vector2 position)
        {
            var label = Button(parent, GraphicsQuality.Label, position, new Vector2(560f, 70f), () =>
            {
                GraphicsQuality.Low = !GraphicsQuality.Low;
                RefreshIntensity();
            });
            labels.Add((label, () => GraphicsQuality.Label));
        }

        private Transform Tab(string title)
        {
            var index = tabs.Count;
            var page = new GameObject("Tab_" + title, typeof(RectTransform));
            page.transform.SetParent(settingsPage.transform, false);
            ((RectTransform)page.transform).sizeDelta = new Vector2(900f, 640f);
            tabs.Add(page);
            var label = Button(settingsPage.transform, title, new Vector2(-315f + index * 210f, 205f), new Vector2(200f, 60f), () => ShowTab(index));
            label.fontSize = 30;
            tabButtons.Add(label.transform.parent.GetComponent<Image>());
            return page.transform;
        }

        private static Vector2 Row(int index) => new Vector2(0f, 128f - index * 66f);

        private void Toggle(Transform tab, int row, Func<string> value, Action change)
        {
            var label = Button(tab, value(), Row(row), new Vector2(680f, 58f), () =>
            {
                change();
                RefreshIntensity();
            });
            label.fontSize = 30;
            labels.Add((label, value));
        }

        private void Stepper(Transform tab, int row, Func<string> value, Action less, Action more)
        {
            var label = Label(tab, value(), Row(row), 30, FontStyle.Normal, new Color(0.85f, 0.85f, 0.8f), 58f);
            Button(tab, "−", Row(row) + new Vector2(-365f, 0f), new Vector2(110f, 58f), () =>
            {
                less();
                RefreshIntensity();
            });
            Button(tab, "+", Row(row) + new Vector2(365f, 0f), new Vector2(110f, 58f), () =>
            {
                more();
                RefreshIntensity();
            });
            labels.Add((label, value));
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

        private Text Button(Transform parent, string text, Vector2 position, Vector2 size, Action onClick)
        {
            var image = Element<Image>(parent, "Button_" + text, position, size);
            image.color = ButtonColor;
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(0.45f, 0.2f, 0.15f);
            colors.pressedColor = new Color(0.65f, 0.15f, 0.1f);
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
            var label = Label(image.transform, text, Vector2.zero, 34, FontStyle.Normal, Color.white, size.y);
            ((RectTransform)label.transform).sizeDelta = size;
            return label;
        }
    }
}

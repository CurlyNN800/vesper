using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Futurift;
using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;
using Vesper.Cutscenes;
using Vesper.Debugging;
using Vesper.UI;
using UnityEngine.InputSystem;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Vesper.Platform
{
    public class FuturiftOutput : MonoBehaviour, IPlatformOutput
    {
        public const float OfficialPitchMin = -15f;
        public const float OfficialPitchMax = 21f;
        public const float OfficialRollLimit = 18f;

        [Header("Подключение (UDP)")]
        [SerializeField] private string ip = "127.0.0.1";
        [SerializeField, Range(1, 65535)] private int port = 6065;
        [Tooltip("Период отправки пакетов, мс. Официально 100")]
        [SerializeField, Range(20, 1000)] private int intervalMs = 100;

        [Header("Пределы на платформе, градусы (не шире официальных)")]
        [SerializeField, Range(OfficialPitchMin, 0f)] private float pitchMin = OfficialPitchMin;
        [SerializeField, Range(0f, OfficialPitchMax)] private float pitchMax = OfficialPitchMax;
        [SerializeField, Range(0f, OfficialRollLimit)] private float rollLimit = OfficialRollLimit;

        [Header("Динамика")]
        [Tooltip("Максимальная скорость изменения наклона, °/с")]
        [SerializeField, Min(0.5f)] private float maxRate = 20f;
        [Tooltip("Скорость возврата в ноль при выключении и аварийном выравнивании, °/с")]
        [SerializeField, Min(0.5f)] private float returnRate = 10f;
        [Tooltip("Сколько секунд слать 0/0 после возврата, прежде чем остановить отправку")]
        [SerializeField, Min(0f)] private float zeroHoldSeconds = 1f;

        [Header("Направление (игра: + нос вверх, + крен вправо)")]
        [Tooltip("По SimpleController из плагина: у FutuRift + тангаж = вперёд (нос вниз). Проверить тестовым свипом")]
        [SerializeField] private bool invertPitch = true;
        [Tooltip("По SimpleController из плагина: у FutuRift + крен = влево. Проверить тестовым свипом")]
        [SerializeField] private bool invertRoll = true;

        [Header("Аварийное выравнивание")]
        [Tooltip("Нажатие — плавно в 0/0 и игнорировать игру. Повторное нажатие — вернуть управление")]
        [SerializeField] private Key levelKey = Key.Home;
        [Tooltip("То же с контроллеров: оба грипа + меню на левом + B на правом, держать")]
        [SerializeField] private InputAction leftGrip = new InputAction("LevelLeftGrip", InputActionType.Button, "<XRController>{LeftHand}/gripPressed");
        [SerializeField] private InputAction rightGrip = new InputAction("LevelRightGrip", InputActionType.Button, "<XRController>{RightHand}/gripPressed");
        [SerializeField] private InputAction leftMenu = new InputAction("LevelLeftMenu", InputActionType.Button, "<XRController>{LeftHand}/menu");
        [SerializeField] private InputAction rightButton = new InputAction("LevelRightB", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
        [SerializeField, Min(0.2f)] private float comboHold = 1f;

        [Header("Безопасность")]
        [Tooltip("Выравнивать при потере фокуса окна игры")]
        [SerializeField] private bool levelOnFocusLoss = true;
        [Tooltip("Если кадров нет дольше, капсула выравнивается из потока отправки, с")]
        [SerializeField, Range(0.2f, 2f)] private float hitchSeconds = 0.5f;
        [Tooltip("Плавный вход наклонов после старта, катсцен и выравнивания, с")]
        [SerializeField, Min(0.1f)] private float rampSeconds = 2f;

        [Header("Тестовый свип")]
        [SerializeField, Range(0.5f, 6f)] private float sweepAmplitude = 3f;
        [SerializeField, Range(0.5f, 10f)] private float sweepRate = 2f;
        [SerializeField, Min(0f)] private float sweepHold = 1.5f;

        [Header("Индикатор")]
        [SerializeField] private bool showOverlay = true;

        private sealed class Shutdown
        {
            public readonly object gate = new object();
            public FutuRiftController controller;
            public string endpoint;
            public float pitch;
            public float roll;
            public bool cancelled;
            public bool finished;
        }

        private static Shutdown pending;
        private static bool latched;

        private FutuRiftController controller;
        private float requestedPitch;
        private float requestedRoll;
        private float sentPitch;
        private float sentRoll;
        private bool leveling;
        private bool quitting;
        private Coroutine sweep;
        private string sweepStep;
        private string status = "выключен";
        private GUIStyle style;

        private readonly object gate = new object();
        private bool watching;
        private long lastFrameTicks;
        private long stallStartTicks;
        private volatile bool stalled;
        private float stallPitch;
        private float stallRoll;

        private bool paused;
        private bool appPaused;
        private bool unfocused;
        private string lastHold;
        private GameFlow.State lastState;
        private float fade;
        private Vector2 rampFrom;
        private Vector2 gameTarget;
        private float comboTime;
        private bool comboArmed = true;

        public static FuturiftOutput Instance { get; private set; }

        public bool IsRunning => controller != null;
        public bool IsLeveling => leveling;
        public float SentPitch => sentPitch;
        public float SentRoll => sentRoll;
        public bool Leveling => leveling || stalled || HoldReason != null;
        public Vector2 GameTarget => gameTarget;

        public Vector2 LastSent
        {
            get
            {
                var current = controller;
                return current != null ? new Vector2(current.Pitch, current.Roll) : new Vector2(sentPitch, sentRoll);
            }
        }

        private string HoldReason => paused ? "пауза" : appPaused ? "приложение свёрнуто" : levelOnFocusLoss && unfocused ? "окно без фокуса" : null;

        public void SetTargetTilt(float pitchDegrees, float rollDegrees)
        {
            if (!float.IsFinite(pitchDegrees) || !float.IsFinite(rollDegrees))
                return;
            requestedPitch = PlatformSettings.InvertPitch ? -pitchDegrees : pitchDegrees;
            requestedRoll = PlatformSettings.InvertRoll ? -rollDegrees : rollDegrees;
        }

        public void ReturnToLevel(bool level)
        {
            leveling = level;
            latched = level;
            if (level && sweep != null)
                StopSweep();
            Debug.Log(level ? "[Futurift] Аварийное выравнивание: плавно в 0/0, команды игры игнорируются." : "[Futurift] Управление возвращено игре.", this);
        }

        [ContextMenu("Test Sweep (lab)")]
        public void StartTestSweep()
        {
            if (!Application.isPlaying || !IsRunning)
            {
                Debug.LogWarning("[Futurift] Тестовый свип работает только в Play при включённом FuturiftOutput.", this);
                return;
            }

            leveling = false;
            latched = false;
            if (sweep != null)
                StopCoroutine(sweep);
            sweep = StartCoroutine(SweepRoutine());
        }

        [ContextMenu("Stop Test Sweep")]
        public void StopTestSweep() => StopSweep();

        private void StopSweep()
        {
            if (sweep != null)
                StopCoroutine(sweep);
            sweep = null;
            sweepStep = null;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnEnable()
        {
            quitting = false;
            leveling = latched;
            if (leveling)
                Debug.Log($"[Futurift] Аварийное выравнивание сохранено после перезапуска — {levelKey}, чтобы вернуть управление игре.", this);
            Application.quitting += OnQuitting;
            CutsceneEvents.Ended += OnCutsceneEnded;
            PlatformSettings.InvertChanged += OnInvertChanged;
            leftGrip.Enable();
            rightGrip.Enable();
            leftMenu.Enable();
            rightButton.Enable();
            comboTime = 0f;
            comboArmed = true;
            fade = 0f;
            rampFrom = Vector2.zero;
            gameTarget = Vector2.zero;
            unfocused = !Application.isFocused;
            lastState = GameFlow.Instance != null ? GameFlow.Instance.Current : GameFlow.State.Playing;
            try
            {
                var sender = new UdpPortSender(new UdpOptions { ip = ip, port = port });
                controller = new FutuRiftController(sender, new FutuRiftOptions { interval = intervalMs });
                var start = TakeOverShutdown(Endpoint);
                controller.Pitch = start.x;
                controller.Roll = start.y;
                sentPitch = start.x;
                sentRoll = start.y;
                controller.Start();
                StartWatchdog();
                status = $"UDP {ip}:{port}, {intervalMs} мс";
                Debug.Log($"[Futurift] Отправка запущена: {status}, старт с {start.x:0.0}°/{start.y:0.0}°. Аварийное выравнивание — {levelKey} или с контроллеров.", this);
            }
            catch (Exception e)
            {
                controller = null;
                status = "ошибка: " + e.Message;
                Debug.LogError($"[Futurift] Не удалось запустить отправку на {ip}:{port}: {e.Message}", this);
                enabled = false;
            }
        }

        private void OnDisable()
        {
            Application.quitting -= OnQuitting;
            CutsceneEvents.Ended -= OnCutsceneEnded;
            PlatformSettings.InvertChanged -= OnInvertChanged;
            leftGrip.Disable();
            rightGrip.Disable();
            leftMenu.Disable();
            rightButton.Disable();
            StopSweep();
            StopWatchdog();
            if (controller == null)
                return;

            var blocking = quitting && !Application.isEditor;
            ShutDown(controller, Endpoint, sentPitch, sentRoll, returnRate, zeroHoldSeconds, blocking);
            controller = null;
            status = "выключен";
        }

        private void OnApplicationQuit() => quitting = true;

        private void OnQuitting() => quitting = true;

        private void OnApplicationFocus(bool focus) => unfocused = !focus;

        private void OnApplicationPause(bool pause) => appPaused = pause;

        private void OnCutsceneEnded(string id) => StartRamp(gameTarget);

        private void OnInvertChanged() => StartRamp(gameTarget);

        private void StartRamp(Vector2 from)
        {
            rampFrom = from;
            fade = 0f;
        }

        private void PollCombo()
        {
            var held = leftGrip.IsPressed() && rightGrip.IsPressed() && leftMenu.IsPressed() && rightButton.IsPressed();
            if (!held)
            {
                comboTime = 0f;
                comboArmed = true;
                return;
            }

            if (!comboArmed)
                return;
            comboTime += Time.unscaledDeltaTime;
            if (comboTime < comboHold)
                return;
            comboArmed = false;
            ReturnToLevel(!leveling);
        }

        private void PollGameState()
        {
            var flow = GameFlow.Instance;
            var state = flow != null ? flow.Current : GameFlow.State.Playing;
            paused = state == GameFlow.State.Paused;
            if (state == GameFlow.State.Playing && lastState != GameFlow.State.Playing && lastState != GameFlow.State.Paused)
                StartRamp(gameTarget);
            lastState = state;

            var hold = HoldReason;
            if (hold != lastHold)
                Debug.Log(hold != null ? $"[Futurift] Выравнивание: {hold}." : $"[Futurift] Выравнивание снято ({lastHold}), плавный вход {rampSeconds:0.#} с.", this);
            lastHold = hold;
        }

        private void Update()
        {
            CountFrame();
            var keyboard = Keyboard.current;
            if (keyboard != null && levelKey != Key.None && keyboard[levelKey].wasPressedThisFrame)
                ReturnToLevel(!leveling);
            PollCombo();
            PollGameState();

            if (controller == null)
                return;

            var stall = TouchFrame();
            if (stall > 0f)
            {
                Debug.LogWarning($"[Futurift] Кадров не было {stall:0.00} с — капсула выравнивалась из потока отправки. Плавный вход {rampSeconds:0.#} с.", this);
                StartRamp(FromPlatform(sentPitch, sentRoll));
            }

            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float targetPitch;
            float targetRoll;
            float rate;
            if (leveling || HoldReason != null)
            {
                fade = 0f;
                rampFrom = Vector2.zero;
                targetPitch = 0f;
                targetRoll = 0f;
                rate = returnRate;
            }
            else if (sweep != null)
            {
                targetPitch = sweepPitch;
                targetRoll = sweepRoll;
                rate = Mathf.Min(maxRate, sweepRate);
            }
            else
            {
                fade = Mathf.MoveTowards(fade, 1f, dt / rampSeconds);
                var blended = Vector2.Lerp(rampFrom, new Vector2(requestedPitch, requestedRoll), Mathf.SmoothStep(0f, 1f, fade));
                targetPitch = blended.x;
                targetRoll = blended.y;
                rate = maxRate;
            }

            gameTarget = new Vector2(targetPitch, targetRoll);
            var platform = ToPlatform(targetPitch, targetRoll);
            var step = rate * dt;
            lock (gate)
            {
                if (stalled)
                    return;
                sentPitch = Mathf.MoveTowards(sentPitch, platform.x, step);
                sentRoll = Mathf.MoveTowards(sentRoll, platform.y, step);
                controller.Pitch = sentPitch;
                controller.Roll = sentRoll;
            }
        }

        private float TouchFrame()
        {
            lock (gate)
            {
                lastFrameTicks = Stopwatch.GetTimestamp();
                if (!stalled)
                    return 0f;
                stalled = false;
                sentPitch = stallPitch;
                sentRoll = stallRoll;
                return (float)(lastFrameTicks - stallStartTicks) / Stopwatch.Frequency;
            }
        }

        private void StartWatchdog()
        {
            lock (gate)
            {
                watching = true;
                stalled = false;
                lastFrameTicks = Stopwatch.GetTimestamp();
            }

            var target = controller;
            var rate = returnRate;
            var limit = (long)(hitchSeconds * Stopwatch.Frequency);
            new Thread(() => Watch(target, rate, limit)) { IsBackground = true, Name = "Futurift watchdog" }.Start();
        }

        private void StopWatchdog()
        {
            lock (gate)
            {
                watching = false;
                if (stalled)
                {
                    stalled = false;
                    sentPitch = stallPitch;
                    sentRoll = stallRoll;
                }
            }
        }

        private void Watch(FutuRiftController target, float rate, long limit)
        {
            const int stepMs = 20;
            var step = rate * stepMs / 1000f;
            while (true)
            {
                lock (gate)
                {
                    if (!watching)
                        return;
                    if (Stopwatch.GetTimestamp() - lastFrameTicks > limit)
                    {
                        if (!stalled)
                        {
                            stalled = true;
                            stallStartTicks = lastFrameTicks;
                            stallPitch = sentPitch;
                            stallRoll = sentRoll;
                        }

                        stallPitch = Mathf.MoveTowards(stallPitch, 0f, step);
                        stallRoll = Mathf.MoveTowards(stallRoll, 0f, step);
                        target.Pitch = stallPitch;
                        target.Roll = stallRoll;
                    }
                }

                Thread.Sleep(stepMs);
            }
        }

        private Vector2 FromPlatform(float platformPitch, float platformRoll) => new Vector2(invertPitch ? -platformPitch : platformPitch, invertRoll ? -platformRoll : platformRoll);

        private Vector2 ToPlatform(float gamePitch, float gameRoll)
        {
            var pitch = Mathf.Clamp(invertPitch ? -gamePitch : gamePitch, Mathf.Max(pitchMin, OfficialPitchMin), Mathf.Min(pitchMax, OfficialPitchMax));
            var limit = Mathf.Min(rollLimit, OfficialRollLimit);
            var roll = Mathf.Clamp(invertRoll ? -gameRoll : gameRoll, -limit, limit);
            return new Vector2(pitch, roll);
        }

        private float sweepPitch;
        private float sweepRoll;

        private IEnumerator SweepRoutine()
        {
            var a = sweepAmplitude;
            var steps = new[]
            {
                ("тангаж вперёд (нос вниз)", -a, 0f),
                ("тангаж в ноль", 0f, 0f),
                ("крен влево", 0f, -a),
                ("крен вправо", 0f, a),
                ("крен в ноль", 0f, 0f)
            };

            Debug.Log($"[Futurift] Тестовый свип: ±{a:0.#}°, {sweepRate:0.#}°/с. Аварийная остановка — {levelKey}.", this);
            foreach (var (label, pitch, roll) in steps)
            {
                sweepStep = label;
                sweepPitch = pitch;
                sweepRoll = roll;
                var expected = ToPlatform(pitch, roll);
                var expectedPitch = expected.x;
                var expectedRoll = expected.y;
                Debug.Log($"[Futurift] Свип: {label} — в игре pitch {pitch:+0.0;-0.0;0.0}° roll {roll:+0.0;-0.0;0.0}°, на платформу pitch {expectedPitch:+0.0;-0.0;0.0}° roll {expectedRoll:+0.0;-0.0;0.0}°", this);

                while (!Mathf.Approximately(sentPitch, expectedPitch) || !Mathf.Approximately(sentRoll, expectedRoll))
                    yield return null;
                yield return new WaitForSecondsRealtime(sweepHold);
            }

            Debug.Log("[Futurift] Тестовый свип завершён.", this);
            sweep = null;
            sweepStep = null;
        }

        private string Endpoint => $"{ip}:{port}";

        private static Vector2 TakeOverShutdown(string endpoint)
        {
            var previous = pending;
            if (previous == null)
                return Vector2.zero;

            Vector2 start;
            lock (previous.gate)
            {
                if (previous.finished || previous.endpoint != endpoint)
                    return Vector2.zero;
                previous.cancelled = true;
                previous.controller.Stop();
                start = new Vector2(previous.pitch, previous.roll);
            }

            Interlocked.CompareExchange(ref pending, null, previous);
            Debug.Log($"[Futurift] Перехват незавершённого возврата в 0 с {start.x:0.0}°/{start.y:0.0}°: старая отправка остановлена, продолжаем с того же угла.");
            return start;
        }

        private static void ShutDown(FutuRiftController target, string endpoint, float pitch, float roll, float rate, float hold, bool blocking)
        {
            var state = new Shutdown { controller = target, endpoint = endpoint, pitch = pitch, roll = roll };
            pending = state;

            void Run()
            {
                const int stepMs = 20;
                var step = rate * stepMs / 1000f;
                try
                {
                    while (true)
                    {
                        lock (state.gate)
                        {
                            if (state.cancelled)
                                return;
                            if (Mathf.Abs(state.pitch) <= 0.001f && Mathf.Abs(state.roll) <= 0.001f)
                                break;
                            state.pitch = Mathf.MoveTowards(state.pitch, 0f, step);
                            state.roll = Mathf.MoveTowards(state.roll, 0f, step);
                            target.Pitch = state.pitch;
                            target.Roll = state.roll;
                        }

                        Thread.Sleep(stepMs);
                    }

                    lock (state.gate)
                    {
                        if (state.cancelled)
                            return;
                        state.pitch = 0f;
                        state.roll = 0f;
                        target.Pitch = 0f;
                        target.Roll = 0f;
                    }

                    var holdMs = Mathf.RoundToInt(hold * 1000f);
                    for (var waited = 0; waited < holdMs; waited += stepMs)
                    {
                        lock (state.gate)
                        {
                            if (state.cancelled)
                                return;
                        }

                        Thread.Sleep(stepMs);
                    }
                }
                finally
                {
                    lock (state.gate)
                    {
                        state.finished = true;
                        if (!state.cancelled)
                            target.Stop();
                    }

                    Interlocked.CompareExchange(ref pending, null, state);
                }
            }

            Debug.Log($"[Futurift] Возврат в 0/0 с {pitch:0.0}°/{roll:0.0}°, затем {hold:0.#} с нулей и остановка{(blocking ? " (блокирующе, выход из приложения)" : "")}.");
            if (blocking)
                Run();
            else
                Task.Run(Run);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            latched = false;
            Instance = null;
        }

        private const float FpsWindow = 0.5f;
        private float fpsTime;
        private int fpsFrames;
        private float fpsWorst;
        private string fpsText = "— FPS";

        public float Fps { get; private set; }
        public float FpsLow { get; private set; }

        private void CountFrame()
        {
            var dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
                return;
            fpsTime += dt;
            fpsFrames++;
            fpsWorst = Mathf.Max(fpsWorst, dt);
            if (fpsTime < FpsWindow)
                return;
            Fps = fpsFrames / fpsTime;
            FpsLow = 1f / fpsWorst;
            fpsText = $"{Fps:0} FPS (мин {FpsLow:0})";
            fpsTime = 0f;
            fpsFrames = 0;
            fpsWorst = 0f;
        }

        private void OnGUI()
        {
            if (!showOverlay || Event.current.type != EventType.Repaint)
                return;

            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 12, wordWrap = false };
            var hold = HoldReason;
            var mode = leveling ? "ВЫРАВНИВАНИЕ" : stalled ? "ЗАВИСАНИЕ: выравнивание" : hold != null ? $"выравнивание: {hold}" : sweepStep != null ? $"свип: {sweepStep}" : fade < 1f ? $"плавный вход {fade * 100f:0}%" : "игра";
            var angles = $"pitch {sentPitch:+0.0;-0.0;0.0}°  roll {sentRoll:+0.0;-0.0;0.0}°";
            var text = OperatorOverlay.Visible
                ? $"FutuRift: {status}\nрежим: {mode}\nна платформу: {angles}\n{fpsText}\n{levelKey} или грипы + меню + B ({comboHold:0.#} с) — выровнять / вернуть"
                : $"FutuRift: {status} · {mode} · {angles} · {fpsText}";
            var size = style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(Screen.width - size.x - 10f, Screen.height - size.y - 10f, size.x, size.y), text, style);
        }
    }
}

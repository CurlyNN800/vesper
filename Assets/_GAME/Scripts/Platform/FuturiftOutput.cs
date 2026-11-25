using System;
using System.Collections;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Futurift;
using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;
using Vesper.Debugging;
using Vesper.UI;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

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
        [Tooltip("Контроллеры: обе рукоятки + обе кнопки меню, сколько удерживать, с")]
        [SerializeField, Min(0.1f)] private float gestureSeconds = 1f;

        [Header("Безопасность")]
        [Tooltip("Выравнивать на экране паузы")]
        [SerializeField] private bool levelWhenPaused = true;
        [Tooltip("Выравнивать, когда окно игры потеряло фокус")]
        [SerializeField] private bool levelWhenUnfocused = true;
        [Tooltip("Нет кадров дольше — выравнивать из отдельного потока, с")]
        [SerializeField, Min(0.1f)] private float stallSeconds = 0.5f;
        [Tooltip("Плавный выход на наклоны после старта и после любого выравнивания, с")]
        [SerializeField, Min(0f)] private float softStartSeconds = 3f;

        [Header("Тестовый свип")]
        [SerializeField, Range(0.5f, 6f)] private float sweepAmplitude = 3f;
        [SerializeField, Range(0.5f, 10f)] private float sweepRate = 2f;
        [SerializeField, Min(0f)] private float sweepHold = 1.5f;

        [Header("Индикатор")]
        [SerializeField] private bool showOverlay = true;

        [Flags]
        public enum Hold
        {
            None = 0,
            Emergency = 1,
            Paused = 2,
            Unfocused = 4,
            Stalled = 8
        }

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
        private readonly EmergencyGesture gesture = new EmergencyGesture();
        private Watch watch;
        private bool unfocused;
        private bool stalled;
        private float blend;
        private Vector2 blendFrom;
        private Hold hold;

        private sealed class Watch
        {
            public volatile bool stop;
            public long lastFrame;
        }

        public static event Action<Hold> HoldChanged;

        public Hold Holds => hold;
        public float SoftStart => blend;
        public float TargetPitch => requestedPitch;
        public float TargetRoll => requestedRoll;
        public Vector2 PlatformTarget => ToPlatform(requestedPitch, requestedRoll);
        public int Stalls { get; private set; }
        public EmergencyGesture Gesture => gesture;

        public bool IsRunning => controller != null;
        public bool IsLeveling => leveling;
        public float SentPitch => sentPitch;
        public float SentRoll => sentRoll;

        public void SetTargetTilt(float pitchDegrees, float rollDegrees)
        {
            if (!float.IsFinite(pitchDegrees) || !float.IsFinite(rollDegrees))
                return;
            requestedPitch = pitchDegrees;
            requestedRoll = rollDegrees;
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

        private void OnEnable()
        {
            quitting = false;
            leveling = latched;
            unfocused = false;
            stalled = false;
            blend = 0f;
            gesture.Enable();
            GameFlow.StateChanged += OnState;
            PlatformSettings.InvertChanged += RestartBlend;
            if (leveling)
                Debug.Log($"[Futurift] Аварийное выравнивание сохранено после перезапуска — {levelKey}, чтобы вернуть управление игре.", this);
            Application.quitting += OnQuitting;
            try
            {
                var sender = new UdpPortSender(new UdpOptions { ip = ip, port = port });
                controller = new FutuRiftController(sender, new FutuRiftOptions { interval = intervalMs });
                var start = TakeOverShutdown(Endpoint);
                controller.Pitch = start.x;
                controller.Roll = start.y;
                sentPitch = start.x;
                sentRoll = start.y;
                blendFrom = start;
                controller.Start();
                StartWatch();
                status = $"UDP {ip}:{port}, {intervalMs} мс";
                Debug.Log($"[Futurift] Отправка запущена: {status}, старт с {start.x:0.0}°/{start.y:0.0}°. Аварийное выравнивание — {levelKey}.", this);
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
            GameFlow.StateChanged -= OnState;
            PlatformSettings.InvertChanged -= RestartBlend;
            gesture.Disable();
            StopSweep();
            StopWatch();
            if (controller == null)
                return;

            var blocking = quitting && !Application.isEditor;
            ShutDown(controller, Endpoint, sentPitch, sentRoll, returnRate, zeroHoldSeconds, blocking);
            controller = null;
            status = "выключен";
        }

        private void OnApplicationQuit() => quitting = true;

        private void OnQuitting() => quitting = true;

        private void OnState(GameFlow.State state)
        {
            if (state == GameFlow.State.Playing)
                RestartBlend();
        }

        private void RestartBlend()
        {
            blend = 0f;
            blendFrom = new Vector2(sentPitch, sentRoll);
        }

        private void OnApplicationFocus(bool focus) => SetUnfocused(!focus);

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                SetUnfocused(true);
            else if (Application.isFocused)
                SetUnfocused(false);
        }

        public void SetUnfocused(bool value) => unfocused = value;

        private void StartWatch()
        {
            StopWatch();
            var state = new Watch { lastFrame = Stopwatch.GetTimestamp() };
            watch = state;
            var thread = new Thread(() => WatchLoop(state)) { IsBackground = true, Name = "FuturiftWatch" };
            thread.Start();
        }

        private void StopWatch()
        {
            lock (gate)
            {
                if (watch != null)
                    watch.stop = true;
                watch = null;
            }
        }

        private void WatchLoop(Watch state)
        {
            const int stepMs = 20;
            var last = Stopwatch.GetTimestamp();
            while (!state.stop)
            {
                Thread.Sleep(stepMs);
                lock (gate)
                {
                    var now = Stopwatch.GetTimestamp();
                    var dt = Mathf.Min((float)((double)(now - last) / Stopwatch.Frequency), 0.1f);
                    last = now;
                    if (state.stop || controller == null)
                        return;
                    if ((double)(now - state.lastFrame) / Stopwatch.Frequency < stallSeconds)
                        continue;
                    stalled = true;
                    sentPitch = Mathf.MoveTowards(sentPitch, 0f, returnRate * dt);
                    sentRoll = Mathf.MoveTowards(sentRoll, 0f, returnRate * dt);
                    controller.Pitch = sentPitch;
                    controller.Roll = sentRoll;
                }
            }
        }

        private Hold Evaluate(bool wasStalled)
        {
            var result = Hold.None;
            if (leveling)
                result |= Hold.Emergency;
            if (levelWhenPaused && GameFlow.Instance != null && GameFlow.Instance.Current == GameFlow.State.Paused)
                result |= Hold.Paused;
            if (levelWhenUnfocused && unfocused && !(sweep != null && Application.isEditor))
                result |= Hold.Unfocused;
            if (wasStalled)
                result |= Hold.Stalled;
            return result;
        }

        private void ReportHold(Hold next)
        {
            if (next == hold)
                return;
            hold = next;
            Debug.Log(next == Hold.None ? $"[Futurift] Выравнивание снято, плавный выход за {softStartSeconds:0.#} с." : $"[Futurift] Плавное выравнивание в 0: {next}.", this);
            HoldChanged?.Invoke(next);
        }

        private bool TakeStall()
        {
            lock (gate)
            {
                var value = stalled;
                stalled = false;
                if (watch != null)
                    watch.lastFrame = Stopwatch.GetTimestamp();
                return value;
            }
        }

        private void Update()
        {
            CountFrame();
            if (gesture.Step(Time.unscaledDeltaTime, gestureSeconds) && !leveling)
                ReturnToLevel(true);
            var keyboard = Keyboard.current;
            if (keyboard != null && levelKey != Key.None && keyboard[levelKey].wasPressedThisFrame)
                ReturnToLevel(!leveling);

            if (controller == null)
                return;

            var wasStalled = TakeStall();
            if (wasStalled)
                Stalls++;
            var holds = Evaluate(wasStalled);
            ReportHold(holds);
            if ((holds & Hold.Paused) != 0 && sweep != null)
                StopSweep();

            float targetPitch;
            float targetRoll;
            float rate;
            if (holds != Hold.None)
            {
                targetPitch = 0f;
                targetRoll = 0f;
                rate = returnRate;
                RestartBlend();
            }
            else if (sweep != null)
            {
                targetPitch = sweepPitch;
                targetRoll = sweepRoll;
                rate = Mathf.Min(maxRate, sweepRate);
            }
            else
            {
                targetPitch = requestedPitch;
                targetRoll = requestedRoll;
                rate = maxRate;
            }

            var platform = ToPlatform(targetPitch, targetRoll);
            if (holds == Hold.None && sweep == null && blend < 1f)
            {
                blend = softStartSeconds > 0f ? Mathf.MoveTowards(blend, 1f, Mathf.Min(Time.unscaledDeltaTime, 0.1f) / softStartSeconds) : 1f;
                platform = Vector2.Lerp(blendFrom, platform, Mathf.SmoothStep(0f, 1f, blend));
            }

            var step = rate * Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            lock (gate)
            {
                sentPitch = Mathf.MoveTowards(sentPitch, platform.x, step);
                sentRoll = Mathf.MoveTowards(sentRoll, platform.y, step);
                controller.Pitch = sentPitch;
                controller.Roll = sentRoll;
            }
        }

        private Vector2 ToPlatform(float gamePitch, float gameRoll)
        {
            var pitch = Mathf.Clamp(invertPitch != PlatformSettings.InvertPitch ? -gamePitch : gamePitch, Mathf.Max(pitchMin, OfficialPitchMin), Mathf.Min(pitchMax, OfficialPitchMax));
            var limit = Mathf.Min(rollLimit, OfficialRollLimit);
            var roll = Mathf.Clamp(invertRoll != PlatformSettings.InvertRoll ? -gameRoll : gameRoll, -limit, limit);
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
            HoldChanged = null;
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
            var mode = hold != Hold.None ? $"ВЫРАВНИВАНИЕ ({hold})" : sweepStep != null ? $"свип: {sweepStep}" : "игра";
            var angles = $"pitch {sentPitch:+0.0;-0.0;0.0}°  roll {sentRoll:+0.0;-0.0;0.0}°";
            var text = OperatorOverlay.Visible
                ? $"FutuRift: {status}\nрежим: {mode}\nна платформу: {angles}\n{fpsText}\n{levelKey} — выровнять / вернуть"
                : $"FutuRift: {status} · {mode} · {angles} · {fpsText}";
            var size = style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(Screen.width - size.x - 10f, Screen.height - size.y - 10f, size.x, size.y), text, style);
        }
    }
}

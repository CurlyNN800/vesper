using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.Turret;

namespace Vesper.Combat
{
    public enum GloveHand
    {
        Left,
        Right,
        Both
    }

    public class HapticsOutput : MonoBehaviour
    {
        public enum Kind
        {
            TurretShot,
            PistolShot,
            MutantHit,
            PlayerHit,
            Grab,
            Heartbeat,
            DarkHour,
            LeverStroke
        }

        public const int Motors = 8;
        private const int KindCount = 8;

        [Header("bHaptics")]
        [Tooltip("ID приложения с developer.bhaptics.com")]
        [SerializeField] private string appId = "";
        [Tooltip("Ключ API с developer.bhaptics.com")]
        [SerializeField] private string apiKey = "";

        [Header("Сила паттернов")]
        [SerializeField, Range(0f, 1f)] private float turretShot = 0.55f;
        [SerializeField, Range(0f, 1f)] private float pistolShot = 0.9f;
        [SerializeField, Range(0f, 1f)] private float mutantHit = 0.8f;
        [SerializeField, Range(0f, 1f)] private float playerHit = 1f;
        [SerializeField, Range(0f, 1f)] private float grab = 0.35f;
        [SerializeField, Range(0f, 1f)] private float heartbeat = 0.4f;
        [SerializeField, Range(0f, 1f)] private float darkHour = 0.6f;
        [SerializeField, Range(0f, 1f)] private float leverStroke = 0.6f;

        [Header("Глухой час")]
        [SerializeField, Min(0.1f)] private float darkHourInterval = 0.45f;

        private struct Frame
        {
            public int delay;
            public int length;
            public float[] motors;

            public Frame(int delay, int length, params float[] motors)
            {
                this.delay = delay;
                this.length = length;
                this.motors = motors;
            }
        }

        private struct Queued
        {
            public bool left;
            public float time;
            public int length;
            public int[] motors;
        }

        private static readonly Frame[] TurretLeft = { new Frame(0, 60, 0.5f, 0.8f, 0.8f, 0.8f, 0.7f, 1f) };
        private static readonly Frame[] TurretRight = { new Frame(0, 60, 0.6f, 1f, 0.8f, 0.7f, 0.6f, 1f) };
        private static readonly Frame[] PistolLeft = { new Frame(0, 60, 0.9f, 1f, 0.5f, 0.4f, 0.4f, 0.8f), new Frame(60, 120, 0.3f, 0.2f, 0.4f, 0.4f, 0.4f, 1f) };
        private static readonly Frame[] PistolRight = { new Frame(0, 60, 0.8f, 1f, 0.6f, 0.5f, 0.4f, 0.9f), new Frame(60, 120, 0.3f, 0.2f, 0.4f, 0.4f, 0.4f, 1f) };
        private static readonly Frame[] MutantLeft = { new Frame(0, 80, 0f, 0.2f, 0.4f, 0.7f, 1f, 0.6f), new Frame(80, 90, 0.2f, 0.6f, 0.8f, 0.5f, 0.2f, 1f), new Frame(170, 80, 0.6f, 0.3f, 0.1f, 0f, 0f, 0.5f) };
        private static readonly Frame[] MutantRight = { new Frame(0, 80, 1f, 0.7f, 0.4f, 0.2f, 0f, 0.6f), new Frame(80, 90, 0.2f, 0.5f, 0.8f, 0.6f, 0.2f, 1f), new Frame(170, 80, 0f, 0f, 0.1f, 0.3f, 0.6f, 0.5f) };
        private static readonly Frame[] HitLeft = { new Frame(0, 120, 0.7f, 0.8f, 0.9f, 1f, 1f, 1f), new Frame(120, 180, 0.2f, 0.3f, 0.3f, 0.4f, 0.4f, 0.6f) };
        private static readonly Frame[] HitRight = { new Frame(0, 120, 1f, 1f, 0.9f, 0.8f, 0.7f, 1f), new Frame(120, 180, 0.4f, 0.4f, 0.3f, 0.3f, 0.2f, 0.6f) };
        private static readonly Frame[] GrabLeft = { new Frame(0, 40, 0f, 0f, 0.5f, 0.8f, 1f, 0f), new Frame(40, 60, 1f, 1f, 0.6f, 0.4f, 0.3f, 0.3f) };
        private static readonly Frame[] GrabRight = { new Frame(0, 40, 1f, 0.8f, 0.5f, 0f, 0f, 0f), new Frame(40, 60, 0.4f, 0.6f, 0.8f, 1f, 1f, 0.3f) };
        private static readonly Frame[] BeatLeft = { new Frame(0, 70, 0.2f, 0.2f, 0.2f, 0.2f, 0.2f, 1f), new Frame(190, 60, 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0.6f) };
        private static readonly Frame[] BeatRight = { new Frame(20, 70, 0.1f, 0.1f, 0.1f, 0.1f, 0.1f, 0.5f), new Frame(210, 60, 0f, 0f, 0f, 0f, 0f, 0.3f) };
        private static readonly Frame[] DarkLeft = { new Frame(0, 150, 0.2f, 0.4f, 0.6f, 0.8f, 1f, 0.9f), new Frame(160, 180, 0.5f, 0.3f, 0.2f, 0.3f, 0.5f, 0.6f) };
        private static readonly Frame[] DarkRight = { new Frame(70, 150, 1f, 0.8f, 0.6f, 0.4f, 0.2f, 0.9f), new Frame(230, 180, 0.5f, 0.3f, 0.2f, 0.3f, 0.5f, 0.6f) };
        private static readonly Frame[] LeverLeft = { new Frame(0, 70, 0.4f, 0.5f, 0.6f, 0.7f, 0.7f, 0.5f), new Frame(70, 90, 0.6f, 0.8f, 0.9f, 0.9f, 0.9f, 1f) };
        private static readonly Frame[] LeverRight = { new Frame(0, 70, 0.7f, 0.7f, 0.6f, 0.5f, 0.4f, 0.5f), new Frame(70, 90, 0.9f, 0.9f, 0.9f, 0.8f, 0.6f, 1f) };

        private static IGloveBackend backend;

        private readonly List<Queued> queue = new List<Queued>();
        private readonly int[,] counts = new int[KindCount, 2];
        private readonly List<XRBaseInteractor> hooked = new List<XRBaseInteractor>();
        private readonly Dictionary<XRBaseInteractor, IXRSelectInteractable> held = new Dictionary<XRBaseInteractor, IXRSelectInteractable>();
        private DraisineDismount dismount;
        private float nextDark;
        private float nextLookup;

        public static HapticsOutput Instance { get; private set; }

        public static event Action<GloveHand> LeverStroked;

        public static IGloveBackend Backend
        {
            get => backend;
            set => backend = value;
        }

        public string Status => backend != null ? backend.Status : "нет";

        public int CountOf(Kind kind) => counts[(int)kind, 0] + counts[(int)kind, 1];

        public int CountOf(Kind kind, bool left) => counts[(int)kind, left ? 0 : 1];

        public static void LeverStroke(GloveHand hand = GloveHand.Both)
        {
            LeverStroked?.Invoke(hand);
            if (Instance != null)
                Instance.Play(Kind.LeverStroke, hand, 1f);
        }

        public static void LeverStroke(Transform hand) => LeverStroke(HandOf(hand));

        public static GloveHand HandOf(Transform hand)
        {
            for (var t = hand; t != null; t = t.parent)
            {
                var interactor = t.GetComponent<XRBaseInteractor>();
                if (interactor != null && interactor.handedness == InteractorHandedness.Left)
                    return GloveHand.Left;
                if (interactor != null && interactor.handedness == InteractorHandedness.Right)
                    return GloveHand.Right;
                if (t.name.StartsWith("Left", StringComparison.OrdinalIgnoreCase))
                    return GloveHand.Left;
                if (t.name.StartsWith("Right", StringComparison.OrdinalIgnoreCase))
                    return GloveHand.Right;
            }

            return GloveHand.Both;
        }

        private void Awake()
        {
            Instance = this;
            backend ??= new BhapticsBackend(appId, apiKey);
            if (GetComponent<VestFeedback>() == null) gameObject.AddComponent<VestFeedback>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnEnable()
        {
            DraisineTurret.TurretFired += OnTurretFired;
            Mutant.HitDraisine += OnMutantHit;
            PlayerHealth.PlayerHit += OnPlayerHit;
            CutsceneEvents.Heartbeat += OnHeartbeat;
            Pistol.PistolFired += OnPistolFired;
            GloveSettings.Changed += OnSettings;
        }

        private void OnDisable()
        {
            DraisineTurret.TurretFired -= OnTurretFired;
            Mutant.HitDraisine -= OnMutantHit;
            PlayerHealth.PlayerHit -= OnPlayerHit;
            CutsceneEvents.Heartbeat -= OnHeartbeat;
            Pistol.PistolFired -= OnPistolFired;
            GloveSettings.Changed -= OnSettings;
            foreach (var interactor in hooked)
            {
                if (interactor == null)
                    continue;
                interactor.selectEntered.RemoveListener(OnSelect);
                interactor.selectExited.RemoveListener(OnDeselect);
            }

            hooked.Clear();
            held.Clear();
            queue.Clear();
        }

        private void OnSettings()
        {
            if (GloveSettings.Enabled && GloveSettings.Strength > 0f)
                return;
            queue.Clear();
            backend?.StopAll();
        }

        private void Update()
        {
            backend?.Tick(GloveSettings.Enabled || VestFeedback.Enabled);
            if (Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 1f;
                HookHands();
            }

            UpdateDarkHour();
            Flush();
        }

        private void HookHands()
        {
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin == null)
                return;
            foreach (var interactor in origin.GetComponentsInChildren<XRBaseInteractor>(true))
            {
                if (hooked.Contains(interactor) || HandOf(interactor.transform) == GloveHand.Both)
                    continue;
                hooked.Add(interactor);
                interactor.selectEntered.AddListener(OnSelect);
                interactor.selectExited.AddListener(OnDeselect);
            }
        }

        private void OnSelect(SelectEnterEventArgs args)
        {
            if (!(args.interactorObject is XRBaseInteractor interactor))
                return;
            held[interactor] = args.interactableObject;
            Play(Kind.Grab, HandOf(interactor.transform), 1f);
        }

        private void OnDeselect(SelectExitEventArgs args)
        {
            if (args.interactorObject is XRBaseInteractor interactor)
                held.Remove(interactor);
        }

        private bool Holding<T>(out GloveHand hand) where T : Component
        {
            var left = false;
            var right = false;
            foreach (var pair in held)
            {
                if (pair.Key == null || !(pair.Value is Component component) || component == null || component.GetComponentInParent<T>() == null)
                    continue;
                if (HandOf(pair.Key.transform) == GloveHand.Left)
                    left = true;
                else
                    right = true;
            }

            hand = left && right ? GloveHand.Both : left ? GloveHand.Left : GloveHand.Right;
            return left || right;
        }

        private void OnTurretFired(TurretShot shot)
        {
            if (!Holding<TurretHandle>(out var hand))
                hand = GloveHand.Both;
            Play(Kind.TurretShot, hand, 1f);
        }

        private void OnPistolFired(PistolShot shot) => Play(Kind.PistolShot, shot.hand, 1f);

        private void OnMutantHit(DraisineHitInfo hit)
        {
            if (dismount == null && EventDirector.Instance != null && EventDirector.Instance.Progress is Component source)
                dismount = source.GetComponent<DraisineDismount>();
            if (dismount != null && dismount.OnFoot)
                return;
            Sided(Kind.MutantHit, hit.side, 1f);
        }

        private void OnPlayerHit(PlayerHitInfo hit) => Sided(Kind.PlayerHit, hit.side, Mathf.Lerp(0.5f, 1f, hit.strength));

        private void Sided(Kind kind, float side, float scale)
        {
            Play(kind, GloveHand.Left, side < 0f ? scale : scale * 0.5f);
            Play(kind, GloveHand.Right, side < 0f ? scale * 0.5f : scale);
        }

        private void OnHeartbeat(string id)
        {
            var finale = FinaleSequence.Instance;
            if (finale != null && finale.Current == FinaleSequence.Stage.Video)
                Play(Kind.Heartbeat, GloveHand.Both, 1f);
        }

        private void UpdateDarkHour()
        {
            if (!DarkHourEvents.Active || Time.timeScale <= 0f || Time.time < nextDark)
                return;
            nextDark = Time.time + darkHourInterval;
            var elapsed = DarkHourEvents.Duration - DarkHourEvents.Remaining;
            var envelope = Mathf.Min(Mathf.SmoothStep(0f, 1f, elapsed / 1.5f), Mathf.SmoothStep(0f, 1f, DarkHourEvents.Remaining / 3f));
            if (envelope > 0.05f)
                Play(Kind.DarkHour, GloveHand.Both, envelope * UnityEngine.Random.Range(0.6f, 1f));
        }

        private float StrengthOf(Kind kind) => kind switch
        {
            Kind.TurretShot => turretShot,
            Kind.PistolShot => pistolShot,
            Kind.MutantHit => mutantHit,
            Kind.PlayerHit => playerHit,
            Kind.Grab => grab,
            Kind.Heartbeat => heartbeat,
            Kind.DarkHour => darkHour,
            _ => leverStroke
        };

        private static Frame[] PatternOf(Kind kind, bool left) => kind switch
        {
            Kind.TurretShot => left ? TurretLeft : TurretRight,
            Kind.PistolShot => left ? PistolLeft : PistolRight,
            Kind.MutantHit => left ? MutantLeft : MutantRight,
            Kind.PlayerHit => left ? HitLeft : HitRight,
            Kind.Grab => left ? GrabLeft : GrabRight,
            Kind.Heartbeat => left ? BeatLeft : BeatRight,
            Kind.DarkHour => left ? DarkLeft : DarkRight,
            _ => left ? LeverLeft : LeverRight
        };

        public void Play(Kind kind, GloveHand hand, float scale)
        {
            if (hand != GloveHand.Right)
                PlayHand(kind, true, scale);
            if (hand != GloveHand.Left)
                PlayHand(kind, false, scale);
        }

        private void PlayHand(Kind kind, bool left, float scale)
        {
            if (!GloveSettings.Enabled)
                return;
            var strength = Mathf.Clamp01(StrengthOf(kind) * scale * GloveSettings.Strength);
            if (strength <= 0f)
                return;
            counts[(int)kind, left ? 0 : 1]++;
            if (backend == null || !backend.Connected)
                return;
            foreach (var frame in PatternOf(kind, left))
            {
                var motors = new int[Motors];
                for (var i = 0; i < frame.motors.Length; i++)
                    motors[i] = Mathf.RoundToInt(Mathf.Clamp01(frame.motors[i] * strength) * 100f);
                queue.Add(new Queued { left = left, time = Time.unscaledTime + frame.delay * 0.001f, length = frame.length, motors = motors });
            }
        }

        private void Flush()
        {
            for (var i = 0; i < queue.Count; i++)
            {
                var q = queue[i];
                if (Time.unscaledTime < q.time)
                    continue;
                backend?.Play(q.left, q.motors, q.length);
                queue.RemoveAt(i--);
            }
        }

        private static void OnQuit()
        {
            backend?.Shutdown();
            backend = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            backend = null;
            LeverStroked = null;
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
        }
    }
}

namespace Vesper.Combat
{
    public sealed class VestFeedback : MonoBehaviour
    {
        public static bool Enabled = true;
        private float until, nextPrickle, nextRecoil, nextRide, nextPump, nextBrake;
        private bool wasConnected;
        private string lastStatus;
        private readonly LocalVestPlayer localPlayer = new LocalVestPlayer();
        private bool heartbeatPlayed;
        private float nextSceneCue;
        private string last = "Ready";
        private int[] dots = new int[8];
        private bool front;
        private EventDirector director;
        private void OnEnable()
        {
            PlayerHealth.PlayerHit += Hit;
            CutsceneEvents.Started += SceneStarted;
            Vesper.Level.DrivingEvents.LeverPushed += Pump;
            Vesper.Level.DrivingEvents.BrakeChanged += Brake;
            Vesper.Notes.NoteEvents.Read += ReadNote;
            CutsceneEvents.Heartbeat += Beat;
            CutsceneEvents.MemoryStarted += Memory;
            CutsceneEvents.FinaleShot += Finale;
            CutsceneEvents.Motion += SceneMotion;
            CutsceneEvents.RadioBeep += SceneRadio;
            CutsceneEvents.MemoryEnded += MemoryEnd;
            Vesper.Finale.FinaleEvents.Flooding += SceneFlood;
            Pistol.PistolFired += OnVestPistol;
            DraisineTurret.TurretFired += Turret;
        }
        private void OnDisable()
        {
            PlayerHealth.PlayerHit -= Hit;
            CutsceneEvents.Started -= SceneStarted;
            Vesper.Level.DrivingEvents.LeverPushed -= Pump;
            Vesper.Level.DrivingEvents.BrakeChanged -= Brake;
            Vesper.Notes.NoteEvents.Read -= ReadNote;
            CutsceneEvents.Heartbeat -= Beat;
            CutsceneEvents.MemoryStarted -= Memory;
            CutsceneEvents.FinaleShot -= Finale;
            CutsceneEvents.Motion -= SceneMotion;
            CutsceneEvents.RadioBeep -= SceneRadio;
            CutsceneEvents.MemoryEnded -= MemoryEnd;
            Vesper.Finale.FinaleEvents.Flooding -= SceneFlood;
            StopAllCoroutines();
            localPlayer.Dispose();
            Pistol.PistolFired -= OnVestPistol;
            DraisineTurret.TurretFired -= Turret;
            if (director != null) director.Entered -= Enter;
            director = null;
        }
        private void Update()
        {
            if (director != EventDirector.Instance)
            {
                if (director != null) director.Entered -= Enter;
                director = EventDirector.Instance;
                if (director != null) director.Entered += Enter;
            }
            var backend = HapticsOutput.Backend as BhapticsBackend;
            if (Enabled && backend?.VestConnected != true)
                localPlayer.Tick(Time.unscaledTime);
            var connectionStatus = VestStatus(backend);
            var connected = backend != null && backend.VestConnected;
            if (connectionStatus != lastStatus)
            {
                lastStatus = connectionStatus;
                Debug.Log("[Vest] " + lastStatus);
            }
            if (UnityEngine.InputSystem.Keyboard.current?.vKey.wasPressedThisFrame == true)
            {
                var result = Send("Тест жилета", true, new[] { 40, 45, 45, 40, 28, 35, 35, 28 }, 380);
                Debug.Log($"[Vest] Тест: {connectionStatus}, {result}");
            }
            if (connected != wasConnected)
            {
                wasConnected = connected;
                Debug.Log(connected ? "[Vest] TactSuit подключён." : "[Vest] TactSuit отключён.");
            }

            var now = Time.unscaledTime;
            if (Time.timeScale > 0 && VideoCutscene.Active == null &&
                Vesper.UI.GameFlow.Instance?.Current == Vesper.UI.GameFlow.State.Playing &&
                director?.Progress?.Speed > 0.6f && now >= nextRide && now >= until)
            {
                nextRide = now + 1.55f;
                Send("Ход дрезины", false, new[] { 0, 0, 0, 0, 12, 19, 19, 12 }, 155);
            }

            if (DarkHourEvents.Active && Time.timeScale > 0 && Time.unscaledTime >= nextPrickle)
            {
                nextPrickle = Time.unscaledTime + UnityEngine.Random.Range(2f, 4f);
                var m = new int[8]; m[UnityEngine.Random.Range(0,8)] = 22;
                Send("Hallucination", UnityEngine.Random.value > .5f, m, 110);
            }
        }
        private void Pump(float amount)
        {
            if (Time.unscaledTime < nextPump || amount <= 0f)
                return;
            nextPump = Time.unscaledTime + 0.34f;
            Send("Рычаг", false, new[] { 0, 0, 0, 0, 12, 24, 24, 12 }, 125);
        }

        private void Brake(float force)
        {
            if (force < 0.35f || Time.unscaledTime < nextBrake)
                return;
            nextBrake = Time.unscaledTime + 0.5f;
            Send("Торможение", true, new[] { 10, 21, 21, 10, 0, 0, 0, 0 }, 135);
        }

        private void ReadNote(Vesper.Notes.NoteData data)
        {
            if (data != null && Time.unscaledTime >= until)
                Send("Записка", true, new[] { 0, 12, 12, 0, 0, 0, 0, 0 }, 100);
        }

        private void Enter(TrackEvent e)
        {
            if (e.kind == TrackEventKind.DeadEnd) Send("Impact", true, new[]{65,65,75,75,50,50,30,30}, 180);
        }
        private void Hit(PlayerHitInfo hit)
        {
            var m = new int[8];
            int v = Mathf.RoundToInt(Mathf.Lerp(25,75,hit.strength));
            var hitFront = hit.localDirection.z <= 0f;
            for (var i = 0; i < m.Length; i++)
            {
                var left = hitFront ? i % 4 < 2 : i % 4 >= 2;
                m[i] = Mathf.Abs(hit.side) < .2f || left == (hit.side < 0f) ? v : v / 4;
            }
            Send("Mutant contact", hit.localDirection.z <= 0, m, 160);
        }
        private void SceneStarted(string id)
        {
            heartbeatPlayed = false;
            if (id == VideoCutscene.PrologueId)
                Beat(id);
            else if (id == VideoCutscene.FinaleId)
                Send("Финал", true, new[] { 10, 18, 18, 10, 0, 0, 0, 0 }, 180);
        }

        private void Memory(string id) => Send("Воспоминание", false, new[] { 22, 32, 32, 22, 0, 0, 0, 0 }, 200);
        private void Finale(string id)
        {
            Send("Финальный импульс", true, new[] { 22, 38, 38, 22, 12, 22, 22, 12 }, 155);
        }

        private void SceneMotion(string id, CutsceneMotionMark mark)
        {
            if (Time.unscaledTime < nextSceneCue || mark.strength < .12f)
                return;
            if (mark.kind != CutsceneMotionKind.Jolt && mark.kind != CutsceneMotionKind.Shake && mark.kind != CutsceneMotionKind.Fall)
                return;
            nextSceneCue = Time.unscaledTime + .42f;
            var value = Mathf.RoundToInt(Mathf.Lerp(13f, 34f, mark.strength));
            Send("Движение в катсцене", mark.pitch < 0f, new[] { value / 2, value, value, value / 2, 0, 0, 0, 0 }, 170);
        }

        private void SceneRadio(string id) => Send("Сигнал передатчика", true, new[] { 8, 24, 24, 8, 0, 0, 0, 0 }, 130);

        private void MemoryEnd(string id) => Send("Возвращение из воспоминания", true, new[] { 0, 16, 16, 0, 0, 0, 0, 0 }, 170);

        private void SceneFlood() => Send("Финальная вспышка", true, new[] { 14, 26, 26, 14, 0, 0, 0, 0 }, 255);

        private void Beat(string id)
        {
            if (heartbeatPlayed)
                return;
            heartbeatPlayed = true;
            StartCoroutine(DoubleBeat());
        }
        private System.Collections.IEnumerator DoubleBeat()
        {
            Send("Heartbeat", true, new[] { 0, 22, 22, 0, 0, 0, 0, 0 }, 110);
            yield return new WaitForSecondsRealtime(.22f);
            Send("Heartbeat", true, new[] { 0, 16, 16, 0, 0, 0, 0, 0 }, 100);
        }
        private void OnVestPistol(PistolShot shot) { Recoil("Pistol", 24); }
        private void Turret(TurretShot shot) { Recoil("Turret", 16); }
        private void Recoil(string name, int v)
        {
            if (Time.unscaledTime < nextRecoil) return;
            nextRecoil = Time.unscaledTime + .22f;
            Send(name, true, new[] { v / 2, v, v, v / 2, 0, 0, 0, 0 }, 110);
        }
        private string VestStatus(BhapticsBackend backend) =>
            backend?.VestConnected == true ? backend.Status : localPlayer.Status;

        private string Send(string name, bool isFront, int[] m, int ms)
        {
            if (!Enabled) return "жилет выключен в игре";
            last=name; front=isFront; dots=m; until=Time.unscaledTime+ms/1000f;
            var backend = HapticsOutput.Backend as BhapticsBackend;
            if (backend?.VestConnected != true && localPlayer.Play(isFront, m, ms))
                return "кадр передан в локальный канал";
            var request = backend?.PlayVest(front, m, ms) ?? -1;
            if (request < 0 && backend?.VestConnected == true && localPlayer.Play(isFront, m, ms))
                return "кадр передан в локальный канал";
            return $"SDK request={request}";
        }
        private void OnGUI()
        {
            if (UnityEngine.XR.XRSettings.isDeviceActive) return;
            var b=HapticsOutput.Backend as BhapticsBackend;
            GUILayout.BeginArea(new Rect(Screen.width-245, 12, 235, 155), GUI.skin.box);
            GUILayout.Label(VestStatus(b));
            GUILayout.Label("V — тест жилета");
            Enabled=GUILayout.Toggle(Enabled,"Vest enabled");
            GUILayout.Label(last + (front ? " / front" : " / back"));
            for (var row = 0; row < 2; row++)
            {
                var i = row * 4;
                GUILayout.Label(Time.unscaledTime < until
                    ? $"{dots[i]}   {dots[i + 1]}   {dots[i + 2]}   {dots[i + 3]}"
                    : "0   0   0   0");
            }
            GUILayout.EndArea();
        }
    }
}

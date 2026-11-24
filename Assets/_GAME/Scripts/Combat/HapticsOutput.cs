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
        private WeaponSelector selector;
        private int fireRequests;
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
            GloveSettings.Changed += OnSettings;
        }

        private void OnDisable()
        {
            DraisineTurret.TurretFired -= OnTurretFired;
            Mutant.HitDraisine -= OnMutantHit;
            PlayerHealth.PlayerHit -= OnPlayerHit;
            CutsceneEvents.Heartbeat -= OnHeartbeat;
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
            backend?.Tick(GloveSettings.Enabled);
            if (Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 1f;
                HookHands();
            }

            UpdatePistol();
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

        private void UpdatePistol()
        {
            var current = WeaponSelector.Instance;
            if (current != selector)
            {
                selector = current;
                fireRequests = selector != null ? selector.FireRequests : 0;
                return;
            }

            if (selector == null || selector.FireRequests == fireRequests)
                return;
            var fired = selector.FireRequests > fireRequests;
            fireRequests = selector.FireRequests;
            if (!fired)
                return;
            if (!Holding<Pistol>(out var hand))
                hand = GloveHand.Right;
            Play(Kind.PistolShot, hand, 1f);
        }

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

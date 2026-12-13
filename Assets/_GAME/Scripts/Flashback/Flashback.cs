using System;
using System.Collections.Generic;
using UnityEngine;
using Vesper.Audio;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Glitch;
using Vesper.Level;
using Vesper.UI;
using Vesper.Visuals;
using Random = UnityEngine.Random;

namespace Vesper.Flashbacks
{
    public class Flashback : MonoBehaviour
    {
        private const string Id = "flashback_metro";
        private const float ScriptLength = 50f;

        [Header("Станция")]
        [SerializeField] private LevelLayout layout;
        [Tooltip("Рамка станции: начало платформы на оси пути, ось Z — по ходу")]
        [SerializeField] private Transform frame;
        [Tooltip("Где лежит тело третьего, м от начала станции")]
        [SerializeField] private float middle = 50f;
        [SerializeField] private float platformTop = 0.9f;
        [SerializeField] private float platformEdge = 1.45f;
        [SerializeField] private float floorTop = -0.3f;
        [Tooltip("Станция, глобальная дистанция, м")]
        [SerializeField] private Vector2 station = new Vector2(0f, 100f);
        [Tooltip("Тело третьего, глобальная дистанция, м")]
        [SerializeField] private float bodyDistance = 50f;

        [Header("Вход: торможение у платформы")]
        [Tooltip("Зона запуска: ± м от тела третьего")]
        [SerializeField, Min(5f)] private float triggerHalfLength = 35f;
        [Tooltip("Скорость, с которой дрезина въехала в зону, м/с")]
        [SerializeField, Min(0.1f)] private float approachSpeed = 1.2f;
        [Tooltip("Ниже этой скорости — остановка, м/с")]
        [SerializeField, Min(0.01f)] private float stopSpeed = 0.35f;
        [SerializeField, Min(0f)] private float stopHold = 0.4f;

        [Header("Длительность")]
        [SerializeField, Range(40f, 60f)] private float duration = 50f;

        [Header("Постановка")]
        [SerializeField] private GameObject stage;
        [SerializeField] private Light[] lights = Array.Empty<Light>();
        [SerializeField] private FlashbackFigure comrade;
        [SerializeField] private FlashbackFigure third;
        [SerializeField] private AudioSource heroBreath;
        [Tooltip("Что из «настоящей» станции спрятать на время флешбэка")]
        [SerializeField] private string[] hideDuring = { "Station_Fight", "DeadMutant_0" };

        [Header("Мутанты")]
        [SerializeField, Range(2, 6)] private int maxMutants = 6;
        [Tooltip("Сила мутантов-нападающих: множитель здоровья, урона и скорости")]
        [SerializeField, Range(0.1f, 1f)] private float strength = 0.45f;
        [Tooltip("Волны нападающих из туннелей, с сценария (из 50)")]
        [SerializeField] private float[] waves = { 5f, 12f, 19f, 26f, 33f, 40f };
        [SerializeField, Min(1)] private int waveSize = 2;
        [Tooltip("Рывок капсулы на ударе, градусы")]
        [SerializeField, Min(0f)] private float joltDegrees = 2.4f;

        private static bool played;
        private bool stationRepeated;
        private bool stationApproached;
        private bool recognitionShown;

        private readonly List<Mutant> attackers = new List<Mutant>();
        private float[] lightBase = Array.Empty<float>();
        private ITrackProgress progress;
        private ITrackSpeedLimit limiter;
        private DraisineDismount dismount;
        private PlayerHealth health;
        private Mutant hunterThird;
        private Mutant hunterComrade;
        private float lastDistance = float.NaN;
        private bool armed;
        private float stopped;
        private float elapsed;
        private float scale = 1f;
        private int voiceBeat;
        private float nextMemoryVoice;
        private static readonly (float time, string clip, string text)[] MemoryThoughts =
        {
            (2f, "vesper_thought_memory_start", "\u0412\u043e\u0442 \u044d\u0442\u0430 \u0441\u0442\u0430\u043d\u0446\u0438\u044f. \u041c\u044b \u0433\u043d\u0430\u043b\u0438 \u0434\u0440\u0435\u0437\u0438\u043d\u0443 \u043a \u043b\u0435\u0441\u0443, \u043f\u043e\u043a\u0430 \u043d\u0430 \u043f\u043b\u0430\u0442\u0444\u043e\u0440\u043c\u0435 \u0435\u0449\u0451 \u0433\u043e\u0440\u0435\u043b\u0430 \u043e\u0434\u043d\u0430 \u043b\u0430\u043c\u043f\u0430. \u0422\u0440\u0435\u0442\u0438\u0439 \u0431\u0435\u0436\u0430\u043b \u0432\u043f\u0435\u0440\u0435\u0434\u0438 \u0438 \u043a\u0440\u0438\u0447\u0430\u043b, \u0447\u0442\u043e\u0431\u044b \u043c\u044b \u043d\u0435 \u0436\u0434\u0430\u043b\u0438. \u042f \u0438 \u0441\u0435\u0439\u0447\u0430\u0441 \u0441\u043b\u044b\u0448\u0443, \u043a\u0430\u043a \u0435\u0433\u043e \u0431\u043e\u0442\u0438\u043d\u043a\u0438 \u0441\u0442\u0443\u0447\u0430\u0442 \u043f\u043e \u043f\u043b\u0438\u0442\u043a\u0435. \u0414\u0430\u0436\u0435 \u0437\u043d\u0430\u044e, \u0433\u0434\u0435 \u043e\u043d \u0441\u0435\u0439\u0447\u0430\u0441 \u0441\u043f\u043e\u0442\u043a\u043d\u0451\u0442\u0441\u044f."),
            (15f, "vesper_thought_memory_third", "\u0415\u0433\u043e \u0441\u0445\u0432\u0430\u0442\u0438\u043b\u0438 \u0443 \u0441\u0430\u043c\u043e\u0433\u043e \u043a\u0440\u0430\u044f. \u041c\u044b \u043e\u0431\u0430 \u0440\u0432\u0430\u043d\u0443\u043b\u0438 \u043d\u0430\u0437\u0430\u0434. \u0422\u043e\u0432\u0430\u0440\u0438\u0449 \u0443\u0441\u043f\u0435\u043b \u0432\u0446\u0435\u043f\u0438\u0442\u044c\u0441\u044f \u0435\u043c\u0443 \u0432 \u0440\u0443\u043a\u0430\u0432, \u0438 \u0442\u043e\u0433\u0434\u0430 \u0435\u0433\u043e \u0443\u043a\u0443\u0441\u0438\u043b\u0438 \u0432 \u043f\u0440\u0435\u0434\u043f\u043b\u0435\u0447\u044c\u0435. \u041c\u044b \u0437\u0432\u0430\u043b\u0438 \u0442\u0440\u0435\u0442\u044c\u0435\u0433\u043e \u0438\u0437 \u0442\u0435\u043c\u043d\u043e\u0442\u044b \u0435\u0449\u0451 \u043d\u0435\u0441\u043a\u043e\u043b\u044c\u043a\u043e \u043c\u0438\u043d\u0443\u0442. \u0421\u043d\u0430\u0447\u0430\u043b\u0430 \u043e\u043d \u043e\u0442\u0432\u0435\u0447\u0430\u043b. \u041f\u043e\u0442\u043e\u043c \u043a\u0442\u043e-\u0442\u043e \u043f\u043e\u0432\u0442\u043e\u0440\u0438\u043b \u0435\u0433\u043e \u043f\u043e\u0441\u043b\u0435\u0434\u043d\u0435\u0435 \u0441\u043b\u043e\u0432\u043e. \u0423\u0436\u0435 \u0438\u0437 \u0442\u0443\u043d\u043d\u0435\u043b\u044f."),
            (31f, "vesper_thought_memory_guard", "\u042f \u0443\u0437\u043d\u0430\u043b \u0442\u0443 \u043a\u0443\u0440\u0442\u043a\u0443. \u042d\u0442\u043e \u0431\u044b\u043b \u0434\u0435\u0436\u0443\u0440\u043d\u044b\u0439, \u043a\u043e\u0442\u043e\u0440\u044b\u0439 \u0432\u0441\u0442\u0440\u0435\u0447\u0430\u043b \u043d\u0430\u0441 \u0443 \u0432\u043e\u0440\u043e\u0442. \u041f\u043e\u0441\u043b\u0435 \u0443\u043a\u0443\u0441\u0430 \u043e\u043d \u0441\u0430\u043c \u0437\u0430\u043f\u0435\u0440\u0441\u044f \u0432 \u0431\u0443\u0434\u043a\u0435 \u0438 \u0434\u0432\u043e\u0435 \u0441\u0443\u0442\u043e\u043a \u0433\u043e\u0432\u043e\u0440\u0438\u043b \u0441 \u043d\u0430\u043c\u0438 \u0447\u0435\u0440\u0435\u0437 \u0434\u0432\u0435\u0440\u044c. \u041f\u043e\u0442\u043e\u043c \u043f\u0435\u0440\u0435\u0441\u0442\u0430\u043b \u043e\u0442\u0432\u0435\u0447\u0430\u0442\u044c. \u0410 \u043d\u0430 \u043f\u043b\u0430\u0442\u0444\u043e\u0440\u043c\u0435 \u044f \u0443\u0432\u0438\u0434\u0435\u043b \u043d\u0430 \u043d\u0451\u043c \u0442\u0443 \u0436\u0435 \u043a\u0443\u0440\u0442\u043a\u0443 \u0438 \u043d\u0430 \u0441\u0435\u043a\u0443\u043d\u0434\u0443 \u0440\u0435\u0448\u0438\u043b, \u0447\u0442\u043e \u043e\u043d \u043f\u0440\u0438\u0448\u0451\u043b \u0437\u0430 \u043d\u0430\u043c\u0438."),
            (42f, "vesper_thought_memory_end", "\u041e\u043d \u0441\u043f\u0440\u044f\u0442\u0430\u043b \u0440\u0443\u043a\u0443 \u043f\u043e\u0434 \u043a\u0443\u0440\u0442\u043a\u0443 \u0438 \u0441\u043a\u0430\u0437\u0430\u043b, \u0447\u0442\u043e \u0432\u0441\u0451 \u0432 \u043f\u043e\u0440\u044f\u0434\u043a\u0435. \u041f\u043e\u043f\u0440\u043e\u0441\u0438\u043b \u0442\u043e\u043b\u044c\u043a\u043e \u0437\u0430\u0432\u0435\u0441\u0442\u0438 \u0434\u0440\u0435\u0437\u0438\u043d\u0443. \u042f \u043f\u0440\u043e\u0442\u044f\u043d\u0443\u043b \u0435\u043c\u0443 \u043a\u043b\u044e\u0447, \u0430 \u043e\u043d \u043f\u043e\u0434\u0441\u0442\u0430\u0432\u0438\u043b \u0434\u0440\u0443\u0433\u0443\u044e \u043b\u0430\u0434\u043e\u043d\u044c. \u0412\u043e\u0442 \u0442\u043e\u0433\u0434\u0430 \u044f \u043f\u043e\u043d\u044f\u043b, \u0447\u0442\u043e \u043f\u0430\u043b\u044c\u0446\u044b \u0443 \u043d\u0435\u0433\u043e \u0443\u0436\u0435 \u043d\u0435 \u0441\u043b\u0443\u0448\u0430\u044e\u0442\u0441\u044f. \u0412\u0441\u0451 \u0440\u0430\u0432\u043d\u043e \u0441\u043f\u0440\u043e\u0441\u0438\u043b, \u0441\u043c\u043e\u0436\u0435\u0442 \u043b\u0438 \u043e\u043d \u0434\u0435\u0440\u0436\u0430\u0442\u044c \u0444\u043e\u043d\u0430\u0440\u044c."),
        };
        private int wave;
        private int thirdStep;
        private int comradeStep;
        private float nextThirdCry;
        private float nextPull;
        private float nextComradeCry;
        private bool closing;
        private Vector3 hallThird;
        private Vector3 hallComrade;

        public static Flashback Instance { get; private set; }
        public static int RunCount { get; private set; }
        public static bool AutoTrigger { get; set; } = true;
        public static bool Played => played;

        public static event Action Started;
        public static event Action<bool> Ended;

        public bool Running { get; private set; }
        public float Elapsed => elapsed;
        public int Jolts { get; private set; }
        public int PeakMutants { get; private set; }
        public int Spawned { get; private set; }
        public float ZoneFrom => Mathf.Max(station.x + 2f, bodyDistance - triggerHalfLength);
        public float ZoneTo => Mathf.Min(station.y - 2f, bodyDistance + triggerHalfLength);
        public GameObject Stage => stage;
        public bool LightsOn => Array.Exists(lights, l => l != null && l.isActiveAndEnabled && l.intensity > 0f);
        public int LiveMutants => CountLive();

        public float Duration
        {
            get => duration;
            set => duration = Mathf.Max(3f, value);
        }

        public static void Rearm() => played = false;

        public void Setup(LevelLayout trackLayout, Transform stationFrame, float bodyZ, float top, float edge, float floor, Vector2 stationRange, float body,
            GameObject stageRoot, Light[] stageLights, FlashbackFigure comradeFigure, FlashbackFigure thirdFigure, AudioSource breathSource)
        {
            layout = trackLayout;
            frame = stationFrame;
            middle = bodyZ;
            platformTop = top;
            platformEdge = edge;
            floorTop = floor;
            station = stationRange;
            bodyDistance = body;
            stage = stageRoot;
            lights = stageLights;
            comrade = comradeFigure;
            third = thirdFigure;
            heroBreath = breathSource;
        }

        private void Awake()
        {
            Instance = this;
            lightBase = new float[lights.Length];
            for (var i = 0; i < lights.Length; i++)
                lightBase[i] = lights[i] != null ? lights[i].intensity : 0f;
            if (stage != null)
                stage.SetActive(false);
        }

        private void Start()
        {
            FlashbackVoice.Prepare();
            Bind();
        }

        private void OnEnable()
        {
            GameFlow.Restarting -= OnRestarting;
            GameFlow.Restarting += OnRestarting;
        }

        private void OnDisable()
        {
            GameFlow.Restarting -= OnRestarting;
            if (Running)
                Finish(true);
            var director = EventDirector.Instance;
            if (director != null)
                director.Jumped -= OnJumped;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnRestarting()
        {
            played = false;
            stationRepeated = false;
            stationApproached = false;
            recognitionShown = false;
        }

        private void Bind()
        {
            if (progress != null)
                return;
            var director = EventDirector.Instance;
            if (director == null || director.Progress == null)
                return;
            progress = director.Progress;
            limiter = progress as ITrackSpeedLimit;
            dismount = (progress as Component)?.GetComponent<DraisineDismount>();
            director.Jumped -= OnJumped;
            director.Jumped += OnJumped;
        }

        private void OnJumped(TrackEvent e)
        {
            armed = false;
            stopped = 0f;
            if (Running)
                Skip();
        }

        private void Update()
        {
            Bind();
            if (progress == null)
                return;
            var dt = Time.deltaTime;
            var d = progress.GlobalDistance;
            var jumped = !float.IsNaN(lastDistance) && Mathf.Abs(d - lastDistance) > 4f + Mathf.Abs(progress.Speed) * dt * 3f;
            lastDistance = d;
            if (Running)
            {
                if (jumped)
                    Skip();
                else
                    Tick(dt);
                return;
            }

            if (!stationRepeated && AutoTrigger && !played && dt > 0f)
            {
                if (!jumped && d >= station.x && d < station.y - 8f)
                    stationApproached = true;
                if (stationApproached && !jumped && d >= station.y - 8f && d < station.y && progress is ITrackTeleport teleport && (dismount == null || !dismount.OnFoot))
                {
                    stationRepeated = true;
                    MutantSpawner.Instance?.DespawnAll();
                    GlitchLook.Tear(1f, 2.4f);
                    teleport.Teleport(station.x - 2f);
                    lastDistance = progress.GlobalDistance;
                    Debug.Log("[Flashback] Station pass 2");
                }
                return;
            }
            Watch(d, jumped, dt);
        }

        private void Watch(float d, bool jumped, float dt)
        {
            if (played || !AutoTrigger || dt <= 0f || jumped || d < ZoneFrom || d > ZoneTo)
            {
                armed = false;
                stopped = 0f;
                return;
            }

            var cutscenes = CutscenePlayer.Instance;
            var flow = GameFlow.Instance;
            if ((cutscenes != null && cutscenes.Playing) || (flow != null && flow.Current != GameFlow.State.Playing))
                return;
            var speed = Mathf.Abs(progress.Speed);
            if (speed >= approachSpeed)
            {
                armed = true;
                stopped = 0f;
                if (d >= bodyDistance) Begin();
                return;
            }

            if (!armed || speed > stopSpeed)
            {
                stopped = 0f;
                return;
            }

            stopped += dt;
            if (stopped >= stopHold)
                Begin();
        }

        public bool Begin()
        {
            if (Running || !isActiveAndEnabled || frame == null || stage == null)
                return false;
            Bind();
            played = true;
            RunCount++;
            Running = true;
            elapsed = 0f;
            var playback = stationRepeated ? Mathf.Max(76f, duration + 6f) : Mathf.Max(70f, duration);
            voiceBeat = 0;
            nextMemoryVoice = 0f;
            EventDirector.Instance?.StopNarration();
            scale = playback / ScriptLength;
            if (stationRepeated && progress != null)
            {
                var room = Mathf.Max(1f, station.y - 7f - progress.GlobalDistance - 2f);
                limiter?.SetSpeedLimit(this, Mathf.Min(1.35f, room / playback));
            }
            armed = false;
            stopped = 0f;
            wave = 0;
            thirdStep = 0;
            comradeStep = 0;
            nextThirdCry = 0f;
            nextPull = 0f;
            nextComradeCry = 0f;
            closing = false;
            Jolts = 0;
            PeakMutants = 0;
            Spawned = 0;
            attackers.Clear();
            hunterThird = null;
            hunterComrade = null;

            RealityBreaks.Suppressed = true;
            MemoryLook.FadeTo(.68f, 2.2f);
            CutsceneEvents.RaiseMemoryStarted("Flashback_Metro");
            health = PlayerHealth.Instance;
            if (health != null)
                health.FlashbackShield = true;
            FlashbackVoice.Prepare();
            foreach (var name in hideDuring)
                GlitchKit.SetVisible(this, FindInScene(name), false);

            stage.SetActive(true);
            SetLights(0f);
            hallThird = L(24f, platformTop, 10f);
            hallComrade = L(26f, platformTop, -13f);
            third.Place(ThirdStart, Toward);
            third.Stand();
            comrade.Place(L(5.4f, platformTop, -3.6f), Toward);
            comrade.Stand();
            comrade.Breathe(FlashbackVoice.Breath, 0.5f, 1.05f);
            third.Breathe(FlashbackVoice.Breath, 0.35f, 0.92f);
            if (heroBreath != null)
            {
                heroBreath.clip = FlashbackVoice.Breath;
                heroBreath.loop = true;
                heroBreath.pitch = 0.88f;
                heroBreath.volume = 0.3f * AudioManager.EffectsMaster;
                heroBreath.Play();
            }

            GlitchLook.Tear(1f, 2.4f);
            AudioManager.Play(AudioManager.Glitch, 1f, 0.8f);
            Shake(1f, 1.2f);
            Jolt(1f);
            Debug.Log($"[Flashback] Метро: ночь побега, {duration:0} с (запуск №{RunCount}, дрезина на {progress?.GlobalDistance ?? 0f:0} м)", this);
            Started?.Invoke();
            return true;
        }

        public void Skip()
        {
            if (!Running)
                return;
            Debug.Log($"[Flashback] Пропущен на {elapsed:0.0} с", this);
            Finish(true);
        }

        private void Finish(bool skipped)
        {
            Running = false;
            EventDirector.Instance?.StopNarration();
            GlitchLook.Tear(1f, 1.6f);
            AudioManager.Play(AudioManager.Glitch, 0.9f, 0.7f);
            if (isActiveAndEnabled)
                Jolt(0.8f);
            foreach (var m in attackers)
                Remove(m);
            attackers.Clear();
            Remove(hunterThird);
            ClearGuardMark();
            Remove(hunterComrade);
            hunterThird = null;
            hunterComrade = null;
            comrade?.Silence();
            third?.Silence();
            if (heroBreath != null)
                heroBreath.Stop();
            SetLights(0f);
            if (stage != null)
                stage.SetActive(false);
            GlitchKit.RestoreAll(this);
            limiter?.ClearSpeedLimit(this);
            RealityBreaks.Suppressed = false;
            MemoryLook.FadeTo(0f, 2f);
            CutsceneEvents.RaiseMemoryEnded("Flashback_Metro");
            if (health != null)
                health.FlashbackShield = false;
            Debug.Log($"[Flashback] Конец{(skipped ? " (пропуск)" : "")}: мутантов было до {PeakMutants}, рывков {Jolts}", this);
            Ended?.Invoke(skipped);
        }

        private GameObject guardMark;
        private Material guardMaterial;

        private void MarkGuard(Mutant mutant)
        {
            var modelSpine = mutant.GuardMarkAnchor;
            var spine = modelSpine != null ? modelSpine : mutant.transform.Find("Visual/HipsBone/SpineBone");
            if (spine == null)
                return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                return;
            guardMaterial = new Material(shader);
            guardMaterial.SetColor("_BaseColor", new Color(0.75f, 0.78f, 0.72f));
            guardMaterial.EnableKeyword("_EMISSION");
            guardMaterial.SetColor("_EmissionColor", new Color(0.25f, 0.28f, 0.24f));
            guardMark = new GameObject("GuardStripe");
            guardMark.transform.SetParent(spine, false);
            foreach (var side in new[] { -1f, 1f })
            {
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.transform.SetParent(guardMark.transform, false);
                if (modelSpine != null)
                {
                    stripe.transform.SetParent(null, true);
                    stripe.transform.SetPositionAndRotation(mutant.transform.TransformPoint(new Vector3(side * .18f, 1.28f, .20f)), mutant.transform.rotation);
                    stripe.transform.localScale = new Vector3(.105f, .044f, .032f);
                    stripe.transform.SetParent(guardMark.transform, true);
                }
                else
                {
                    stripe.transform.localPosition = new Vector3(side * 0.23f, 0.28f, 0.66f);
                    stripe.transform.localScale = new Vector3(0.12f, 0.065f, 0.035f);
                }
                stripe.GetComponent<Collider>().enabled = false;
                stripe.GetComponent<Renderer>().sharedMaterial = guardMaterial;
            }
        }

        private void ClearGuardMark()
        {
            if (guardMark != null)
            {
                guardMark.SetActive(false);
                Destroy(guardMark);
            }
            if (guardMaterial != null)
                Destroy(guardMaterial);
            guardMark = null;
            guardMaterial = null;
        }

        private static void Remove(Mutant m)
        {
            if (m == null || m.Current == Mutant.State.Inactive)
                return;
            if (m.Scripted)
                m.Script(false);
            m.Despawn();
        }

        private void Tick(float dt)
        {
            elapsed += dt;
            var t = elapsed / Mathf.Max(0.01f, scale);
            Lights(t);
            if (voiceBeat < MemoryThoughts.Length && t >= MemoryThoughts[voiceBeat].time && elapsed >= nextMemoryVoice)
            {
                var thought = MemoryThoughts[voiceBeat++];
                nextMemoryVoice = elapsed + (EventDirector.Instance?.PlayNarration(thought.clip, thought.text) ?? 0f);
            }

            ThirdBeat(t);
            ComradeBeat(t);
            if (!closing && t >= ScriptLength - 2.5f)
            {
                closing = true;
                GlitchLook.Pulse(0.7f, 1.5f * scale);
                Shake(0.5f, 2f * scale);
            }

            if (heroBreath != null && heroBreath.isPlaying)
                heroBreath.volume = Mathf.Lerp(0.3f, 0.6f, Mathf.Clamp01(t / 30f)) * AudioManager.EffectsMaster;
            PeakMutants = Mathf.Max(PeakMutants, CountLive());
            if (elapsed >= scale * ScriptLength && (voiceBeat >= MemoryThoughts.Length && elapsed >= nextMemoryVoice))
                Finish(false);
        }

        private void Lights(float t)
        {
            if (t < 1.4f)
                SetLights(Random.value < 0.35f + 0.5f * t / 1.4f ? Random.Range(0.4f, 1f) : 0f);
            else if (closing)
                SetLights(Random.value < 0.5f ? Random.Range(0.2f, 1f) : 0f);
            else
                SetLights(1f);
        }

        private void SetLights(float factor)
        {
            for (var i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null)
                    continue;
                lights[i].intensity = lightBase[i] * factor;
                lights[i].enabled = factor > 0f;
            }
        }

        private void Waves(float t)
        {
            while (wave < waves.Length && t >= waves[wave])
            {
                wave++;
                SpawnWave();
            }
        }

        private void SpawnWave()
        {
            var spawner = MutantSpawner.Instance;
            if (spawner == null || layout == null || progress == null || PeacefulMode.Enabled)
                return;
            attackers.RemoveAll(m => m == null || m.Current == Mutant.State.Inactive || m.Scripted);
            var room = maxMutants - 2 - CountAttackers();
            var d = progress.GlobalDistance;
            for (var i = 0; i < Mathf.Min(waveSize, room); i++)
            {
                var ahead = (wave + i) % 2 == 0;
                var at = ahead ? Mathf.Min(d + Random.Range(22f, 28f), station.y + 6f) : Mathf.Max(d - Random.Range(22f, 28f), station.x - 6f);
                if (Mathf.Abs(at - d) < 10f)
                    at = d + (ahead ? 10f : -10f);
                var pose = layout.EvaluateGlobal(at);
                var position = pose.position + pose.Right * Random.Range(-1.2f, 0.6f);
                var forward = ahead ? -pose.FlatForward : pose.FlatForward;
                var m = spawner.Spawn(position, Quaternion.LookRotation(forward, Vector3.up), strength, ahead ? Mutant.Behaviour.Ambush : Mutant.Behaviour.Chaser);
                if (m == null)
                    continue;
                attackers.Add(m);
                Spawned++;
                AudioManager.PlayAt("distant_growl", position, 0.9f, Random.Range(0.9f, 1.1f));
            }
        }

        private int CountAttackers()
        {
            var count = 0;
            foreach (var m in attackers)
                if (m != null && m.Current != Mutant.State.Inactive && !m.Scripted)
                    count++;
            return count;
        }

        private int CountLive()
        {
            var count = CountAttackers();
            if (hunterThird != null && hunterThird.Scripted && hunterThird.Current != Mutant.State.Inactive)
                count++;
            if (hunterComrade != null && hunterComrade.Scripted && hunterComrade.Current != Mutant.State.Inactive)
                count++;
            return count;
        }

        private Mutant Hunter(ref Mutant hunter, Vector3 at)
        {
            if (hunter != null && hunter.Scripted && hunter.Current != Mutant.State.Inactive)
                return hunter;
            var spawner = MutantSpawner.Instance;
            hunter = spawner != null ? spawner.SpawnScripted(at, Quaternion.LookRotation(-Toward, Vector3.up)) : null;
            if (hunter != null)
                Spawned++;
            return hunter;
        }

        private Vector3 Toward => frame.TransformDirection(Vector3.left);

        private Vector3 L(float x, float y, float z) => frame.TransformPoint(new Vector3(x, y, middle + z));

        private Vector3 ThirdStart => L(8.9f, platformTop, 1.9f);

        private Vector3 ThirdEnd => L(3.75f, platformTop, 0f);

        private float GroundAt(Vector3 world)
        {
            var local = frame.InverseTransformPoint(world);
            return local.x < platformEdge + 0.05f ? frame.TransformPoint(new Vector3(0f, floorTop, 0f)).y : frame.TransformPoint(new Vector3(0f, platformTop, 0f)).y;
        }

        private Vector3 Grounded(Vector3 world)
        {
            world.y = GroundAt(world);
            return world;
        }

        private static Vector3 Along(Vector3[] path, float u)
        {
            var total = 0f;
            for (var i = 1; i < path.Length; i++)
                total += Vector3.Distance(path[i - 1], path[i]);
            var left = Mathf.Clamp01(u) * total;
            for (var i = 1; i < path.Length; i++)
            {
                var length = Vector3.Distance(path[i - 1], path[i]);
                if (left <= length || i == path.Length - 1)
                    return Vector3.Lerp(path[i - 1], path[i], length > 1e-4f ? Mathf.Clamp01(left / length) : 1f);
                left -= length;
            }

            return path[path.Length - 1];
        }

        private void ThirdBeat(float t)
        {
            const float spawn = 9f;
            const float grab = 12.5f;
            const float fallen = 13.1f;
            const float dragged = 23f;
            const float silent = 26.5f;
            var fwd = Toward;
            var start = ThirdStart;
            var end = ThirdEnd;
            var grabPoint = start + fwd * 2.4f;

            if (t < spawn)
            {
                third.Face(start + fwd, 90f);
                return;
            }

            var hunter = Hunter(ref hunterThird, hallThird);
            if (t < grab)
            {
                var u = (t - spawn) / (grab - spawn);
                var at = Along(new[] { hallThird, L(6.2f, platformTop, 4.3f), grabPoint }, u);
                var next = Along(new[] { hallThird, L(6.2f, platformTop, 4.3f), grabPoint }, u + 0.02f);
                hunter?.Drive(at, next - at, false);
                if (hunter != null && Vector3.Distance(hunter.transform.position, start) < 9f)
                    third.Face(hunter.transform.position, 220f);
                if (u > 0.55f)
                    third.Arms(new Vector3(-75f, 0f, -12f), new Vector3(-80f, 0f, 12f));
                if (thirdStep == 0 && u > 0.7f)
                {
                    thirdStep = 1;
                    third.Say(FlashbackVoice.Cry(), 1f, Random.Range(0.95f, 1.08f));
                }

                return;
            }

            if (thirdStep < 2)
            {
                thirdStep = 2;
                third.Place(start, fwd);
                third.Say(FlashbackVoice.Scream(), 1f, Random.Range(0.96f, 1.05f));
                third.Breathe(FlashbackVoice.Breath, 0f);
                Jolt(0.9f);
                nextThirdCry = grab + 2.2f;
            }

            if (t < fallen)
            {
                var f = Mathf.SmoothStep(0f, 1f, (t - grab) / (fallen - grab));
                third.Lean(90f * f);
                third.Arms(new Vector3(-80f - 90f * f, 0f, -10f), new Vector3(-80f - 90f * f, 0f, 10f));
                hunter?.Drive(Grounded(grabPoint), -fwd, true);
                return;
            }

            if (t < dragged)
            {
                var u = (t - fallen) / (dragged - fallen);
                var s = Mathf.SmoothStep(0f, 1f, u);
                var sway = Mathf.Sin(t * 5.3f) * 0.12f;
                var feet = Vector3.Lerp(start, end, s) + frame.TransformDirection(Vector3.forward) * sway * (1f - s);
                third.Place(feet, fwd);
                third.Lean(90f, Mathf.Sin(t * 7.1f) * 6f);
                third.Arms(new Vector3(-172f, 0f, -8f + sway * 30f), new Vector3(-168f, 0f, 8f - sway * 30f));
                var at = Grounded(feet + fwd * 2.65f);
                if (hunter != null && hunter.Drive(at, -fwd, Mathf.Repeat(t, 2.2f) < 0.9f))
                    Jolt(0.55f);
                if (t >= nextThirdCry)
                {
                    nextThirdCry = t + Random.Range(1.8f, 2.8f);
                    third.Say(Random.value < 0.6f ? FlashbackVoice.Scream() : FlashbackVoice.Cry(), 1f, Random.Range(0.92f, 1.08f));
                }

                return;
            }

            if (thirdStep < 3)
            {
                thirdStep = 3;
                third.Place(end, fwd);
                Jolt(0.7f);
            }

            var over = Grounded(end + fwd * 2.65f);
            if (t < silent)
            {
                if (hunter != null && hunter.Drive(over, -fwd, true))
                {
                    Jolt(0.6f);
                    third.Say(FlashbackVoice.Scream(), 0.9f, Random.Range(0.85f, 1f));
                }

                third.Lean(90f, Mathf.Sin(t * 11f) * 4f * (silent - t));
                return;
            }

            if (thirdStep < 4)
            {
                thirdStep = 4;
                third.Silence();
                third.Lean(90f);
                third.Arms(new Vector3(-165f, 0f, -20f), new Vector3(-150f, 0f, 25f));
            }

            hunter?.Drive(over, -fwd, false);
        }

        private void ComradeBeat(float t)
        {
            const float spawn = 14f;
            const float grab = 17.5f;
            const float free = 29f;
            const float gone = 32.5f;
            const float settled = 31f;
            var fwd = Toward;
            var stand = L(5.4f, platformTop, -3.6f);
            var grabPoint = L(6.55f, platformTop, -3.6f);
            var back = L(4.1f, platformTop, -4.3f);

            if (t < spawn)
            {
                if (t > 12.6f)
                    comrade.Face(third.transform.position, 160f);
                return;
            }

            if (t < free)
            {
                var hunter = Hunter(ref hunterComrade, hallComrade);
                if (stationRepeated && !recognitionShown && hunter != null)
                {
                    recognitionShown = true;
                    MarkGuard(hunter);
                }
                if (t < grab)
                {
                    var u = (t - spawn) / (grab - spawn);
                    var path = new[] { hallComrade, L(9.5f, platformTop, -6.2f), grabPoint };
                    var at = Along(path, u);
                    hunter?.Drive(at, Along(path, u + 0.02f) - at, false);
                    if (hunter != null && Vector3.Distance(hunter.transform.position, stand) < 11f)
                        comrade.Face(hunter.transform.position, 260f);
                    if (u > 0.6f)
                        comrade.Arms(new Vector3(-70f, 0f, -15f), new Vector3(-85f, 0f, 10f));
                    return;
                }

                var toMutant = grabPoint - stand;
                toMutant.y = 0f;
                toMutant.Normalize();
                if (comradeStep < 1)
                {
                    comradeStep = 1;
                    comrade.Say(FlashbackVoice.Cry(), 1f, 0.86f);
                    Jolt(0.8f);
                    nextPull = grab + 1.3f;
                    nextComradeCry = grab + 2.4f;
                }

                var phase = Mathf.Sin((t - grab) * Mathf.PI * 2f / 1.3f);
                comrade.Place(stand - toMutant * (0.12f + 0.16f * phase), toMutant);
                comrade.Lean(-12f - 8f * phase, Mathf.Sin(t * 3.7f) * 5f);
                comrade.Arms(new Vector3(-40f + 25f * phase, 0f, -10f), new Vector3(-88f, 0f, 4f));
                hunter?.Drive(grabPoint - toMutant * (0.1f + 0.2f * phase), -toMutant, true);
                if (t >= nextPull)
                {
                    nextPull = t + 1.3f;
                    Jolt(0.45f);
                }

                if (t >= nextComradeCry)
                {
                    nextComradeCry = t + Random.Range(2f, 3f);
                    comrade.Say(Random.value < 0.5f ? FlashbackVoice.Grunt : FlashbackVoice.Cry(), 0.9f, Random.Range(0.82f, 0.94f));
                }

                return;
            }

            if (comradeStep < 2)
            {
                comradeStep = 2;
                comrade.Say(FlashbackVoice.Scream(), 1f, 0.8f);
                comrade.Breathe(FlashbackVoice.Breath, 1f, 1.18f);
                Jolt(1f);
            }

            if (t < gone)
            {
                if (hunterComrade != null && hunterComrade.Scripted)
                {
                    var u = (t - free) / (gone - free);
                    var path = new[] { grabPoint, L(9f, platformTop, -7f), L(28f, platformTop, -16f) };
                    var at = Along(path, u * u);
                    hunterComrade.Drive(at, Along(path, u * u + 0.02f) - at, false);
                }
            }
            else if (comradeStep < 3)
            {
                comradeStep = 3;
                ClearGuardMark();
                Remove(hunterComrade);
                hunterComrade = null;
            }

            var s = Mathf.SmoothStep(0f, 1f, (t - free) / (settled - free));
            comrade.Move(Vector3.Lerp(stand, back, s));
            comrade.Face(third.transform.position, 120f);
            comrade.Lean(Mathf.Lerp(-12f, 14f, s) + Mathf.Sin(t * 4.2f) * 2.5f);
            comrade.Arms(new Vector3(-55f, 0f, 40f), new Vector3(-28f, 0f, 6f));
        }

        private void Jolt(float power)
        {
            if (dismount != null && dismount.OnFoot)
                return;
            var side = Random.value < 0.5f ? -1f : 1f;
            CutsceneEvents.RaiseMotion(Id, new CutsceneMotionMark
            {
                kind = CutsceneMotionKind.Jolt,
                pitch = -joltDegrees * power,
                roll = joltDegrees * 0.7f * power * side,
                duration = 0.35f,
                strength = 1f
            });
            Jolts++;
        }

        private void Shake(float power, float seconds)
        {
            if (dismount != null && dismount.OnFoot)
                return;
            CutsceneEvents.RaiseMotion(Id, new CutsceneMotionMark
            {
                kind = CutsceneMotionKind.Shake,
                pitch = joltDegrees * power,
                roll = joltDegrees * power,
                duration = Mathf.Max(0.2f, seconds),
                strength = 1f
            });
        }

        private GameObject FindInScene(string objectName)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name == objectName)
                    return root;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == objectName)
                        return t.gameObject;
                }
            }

            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            played = false;
            RunCount = 0;
            AutoTrigger = true;
            Started = null;
            Ended = null;
        }
    }
}

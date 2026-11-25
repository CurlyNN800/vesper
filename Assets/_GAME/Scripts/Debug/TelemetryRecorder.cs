using System;
using System.IO;
using UnityEngine;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.Notes;
using Vesper.Platform;
using Vesper.Turret;
using Vesper.UI;

namespace Vesper.Debugging
{
    [DefaultExecutionOrder(1000)]
    public class TelemetryRecorder : MonoBehaviour
    {
        private const float SampleSeconds = 1f / 30f;

        public const string Header =
            "time;real_time;target_pitch;target_roll;platform_target_pitch;platform_target_roll;sent_pitch;sent_roll;" +
            "slope_pitch;slope_roll;cutscene_pitch;cutscene_roll;tremor_pitch;tremor_roll;video_pitch;video_roll;" +
            "surge_pitch;curve_roll;track_pitch;track_roll;mutant_pitch;mutant_roll;turret_pitch;turret_roll;hit_pitch;hit_roll;" +
            "cueing_pitch;cueing_roll;manual_pitch;manual_roll;speed;distance;accel;lateral_accel;hold;soft_start;intensity;state;fps;frame_ms;event";

        private static readonly int Columns = Header.Split(';').Length - 1;

        private readonly float[] row = new float[Header.Split(';').Length - 1];
        private TelemetryWriter writer;
        private PlatformMotion motion;
        private FuturiftOutput futurift;
        private EventDirector director;
        private LevelStreamer streamer;
        private float nextSample;
        private float nextLookup;
        private float frames;
        private float window;
        private float fps;
        private bool failed;

        public static TelemetryRecorder Instance { get; private set; }

        public bool Recording => writer != null;

        public string FilePath { get; private set; }

        public int Rows => writer != null ? writer.Rows : 0;

        public int Dropped => writer != null ? writer.Dropped : 0;

        private void Awake() => Instance = this;

        private void OnEnable()
        {
            GameFlow.StateChanged += OnState;
            GameFlow.Restarting += OnRestarting;
            FuturiftOutput.HoldChanged += OnHold;
            DrivingEvents.LeverPushed += OnLever;
            DrivingEvents.BrakeChanged += OnBrake;
            Mutant.Spawned += OnSpawned;
            Mutant.HitDraisine += OnMutantHit;
            Mutant.Died += OnDied;
            PlayerHealth.PlayerHit += OnPlayerHit;
            PlayerHealth.Failed += OnFailed;
            PlayerHealth.Recovered += OnRecovered;
            DraisineTurret.TurretFired += OnTurret;
            WeaponSelector.ModeChanged += OnWeapon;
            DarkHourEvents.Started += OnDarkStarted;
            DarkHourEvents.Ended += OnDarkEnded;
            CutsceneEvents.Started += OnCutsceneStarted;
            CutsceneEvents.Ended += OnCutsceneEnded;
            CutsceneEvents.PlatformTilt += OnPlatformTilt;
            CutsceneEvents.Motion += OnMotion;
            FinaleEvents.ArrivedAtBuffer += OnArrived;
            FinaleEvents.FinaleStarted += OnFinaleStarted;
            FinaleEvents.Flooding += OnFlooding;
            FinaleEvents.FinaleEnded += OnFinaleEnded;
            NoteEvents.Read += OnNote;
            PlayerRecenter.Recentered += OnRecentered;
            TelemetrySettings.Changed += OnSetting;
        }

        private void OnDisable()
        {
            GameFlow.StateChanged -= OnState;
            GameFlow.Restarting -= OnRestarting;
            FuturiftOutput.HoldChanged -= OnHold;
            DrivingEvents.LeverPushed -= OnLever;
            DrivingEvents.BrakeChanged -= OnBrake;
            Mutant.Spawned -= OnSpawned;
            Mutant.HitDraisine -= OnMutantHit;
            Mutant.Died -= OnDied;
            PlayerHealth.PlayerHit -= OnPlayerHit;
            PlayerHealth.Failed -= OnFailed;
            PlayerHealth.Recovered -= OnRecovered;
            DraisineTurret.TurretFired -= OnTurret;
            WeaponSelector.ModeChanged -= OnWeapon;
            DarkHourEvents.Started -= OnDarkStarted;
            DarkHourEvents.Ended -= OnDarkEnded;
            CutsceneEvents.Started -= OnCutsceneStarted;
            CutsceneEvents.Ended -= OnCutsceneEnded;
            CutsceneEvents.PlatformTilt -= OnPlatformTilt;
            CutsceneEvents.Motion -= OnMotion;
            FinaleEvents.ArrivedAtBuffer -= OnArrived;
            FinaleEvents.FinaleStarted -= OnFinaleStarted;
            FinaleEvents.Flooding -= OnFlooding;
            FinaleEvents.FinaleEnded -= OnFinaleEnded;
            NoteEvents.Read -= OnNote;
            PlayerRecenter.Recentered -= OnRecentered;
            TelemetrySettings.Changed -= OnSetting;
            Hook(null, null);
            Close();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnSetting(bool value) => failed = false;

        private void Open()
        {
            try
            {
                var root = Directory.GetParent(Application.dataPath).FullName;
                var folder = Path.Combine(root, "Logs", "Telemetry");
                Directory.CreateDirectory(folder);
                var name = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                var path = Path.Combine(folder, name + ".csv");
                for (var i = 2; File.Exists(path); i++)
                    path = Path.Combine(folder, $"{name}_{i}.csv");
                writer = new TelemetryWriter(path, Header, Columns);
                FilePath = path;
                nextSample = 0f;
                Debug.Log($"[Telemetry] Запись: {path}");
                Event("start");
            }
            catch (Exception e)
            {
                failed = true;
                writer = null;
                Debug.LogWarning($"[Telemetry] Не удалось начать запись: {e.Message}");
            }
        }

        private void Close()
        {
            if (writer == null)
                return;
            Event("stop");
            writer.Dispose();
            Debug.Log($"[Telemetry] Запись закрыта: {FilePath}, строк {writer.Rows}, потеряно {writer.Dropped}");
            writer = null;
        }

        private void LateUpdate()
        {
            var active = TelemetrySettings.Active && !failed;
            if (active != Recording)
            {
                if (active)
                    Open();
                else
                    Close();
            }

            if (writer == null)
                return;
            if (writer.Error != null)
            {
                Debug.LogWarning($"[Telemetry] Запись остановлена: {writer.Error}");
                failed = true;
                Close();
                return;
            }

            CountFrame();
            if (Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 1f;
                Resolve();
            }

            if (Time.unscaledTime < nextSample)
                return;
            nextSample = Mathf.Max(nextSample + SampleSeconds, Time.unscaledTime);
            Write("");
        }

        private void CountFrame()
        {
            frames++;
            window += Time.unscaledDeltaTime;
            if (window < 0.5f)
                return;
            fps = frames / window;
            frames = 0f;
            window = 0f;
        }

        private void Resolve()
        {
            if (motion == null)
                motion = FindFirstObjectByType<PlatformMotion>();
            if (futurift == null)
                futurift = FindFirstObjectByType<FuturiftOutput>();
            if (director != EventDirector.Instance || streamer == null)
                Hook(EventDirector.Instance, streamer != null ? streamer : FindFirstObjectByType<LevelStreamer>());
        }

        private void Hook(EventDirector nextDirector, LevelStreamer nextStreamer)
        {
            if (!ReferenceEquals(director, null))
            {
                director.Entered -= OnEntered;
                director.Exited -= OnExited;
                director.Jumped -= OnJumped;
            }

            if (!ReferenceEquals(streamer, null))
                streamer.LocationLoaded -= OnLocation;
            director = nextDirector;
            streamer = nextStreamer;
            if (director != null)
            {
                director.Entered += OnEntered;
                director.Exited += OnExited;
                director.Jumped += OnJumped;
            }

            if (streamer != null)
                streamer.LocationLoaded += OnLocation;
        }

        private void Put(ref int at, Vector2 value)
        {
            row[at++] = value.x;
            row[at++] = value.y;
        }

        private void Write(string text)
        {
            var at = 0;
            row[at++] = Time.time;
            row[at++] = Time.realtimeSinceStartup;
            Put(ref at, futurift != null ? new Vector2(futurift.TargetPitch, futurift.TargetRoll) : motion != null ? motion.Output : Vector2.zero);
            Put(ref at, futurift != null ? futurift.PlatformTarget : Vector2.zero);
            Put(ref at, futurift != null ? new Vector2(futurift.SentPitch, futurift.SentRoll) : Vector2.zero);
            var has = motion != null;
            Put(ref at, has ? motion.SlopeTilt : Vector2.zero);
            Put(ref at, has ? motion.CueTilt : Vector2.zero);
            Put(ref at, has ? motion.TremorTilt : Vector2.zero);
            Put(ref at, has ? motion.VideoOffset : Vector2.zero);
            var cue = has ? motion.Cueing : null;
            row[at++] = has ? cue.ValueOf(MotionCueing.Term.Surge).x : 0f;
            row[at++] = has ? cue.ValueOf(MotionCueing.Term.Curve).y : 0f;
            Put(ref at, has ? cue.ValueOf(MotionCueing.Term.Track) : Vector2.zero);
            Put(ref at, has ? cue.ValueOf(MotionCueing.Term.MutantHit) : Vector2.zero);
            Put(ref at, has ? cue.ValueOf(MotionCueing.Term.Turret) : Vector2.zero);
            Put(ref at, has ? cue.ValueOf(MotionCueing.Term.PlayerHit) : Vector2.zero);
            Put(ref at, has ? cue.Sum : Vector2.zero);
            Put(ref at, has ? motion.ManualOffset : Vector2.zero);
            var progress = EventDirector.Instance != null ? EventDirector.Instance.Progress : null;
            row[at++] = progress != null ? progress.Speed : 0f;
            row[at++] = progress != null ? progress.GlobalDistance : 0f;
            row[at++] = has ? cue.Acceleration : 0f;
            row[at++] = has ? cue.LateralAcceleration : 0f;
            row[at++] = futurift != null ? (int)futurift.Holds : 0f;
            row[at++] = futurift != null ? futurift.SoftStart : 0f;
            row[at++] = PlatformSettings.Intensity;
            row[at++] = GameFlow.Instance != null ? (int)GameFlow.Instance.Current : -1f;
            row[at++] = fps;
            row[at] = Time.unscaledDeltaTime * 1000f;
            writer.Add(row, text);
        }

        private void Event(string text)
        {
            if (writer != null)
                Write(text.Replace(';', ',').Replace('\n', ' ').Replace('\r', ' '));
        }

        private void OnState(GameFlow.State state)
        {
            if (writer != null)
                Event("state:" + state);
        }

        private void OnHold(FuturiftOutput.Hold hold)
        {
            if (writer != null)
                Event("hold:" + hold.ToString().Replace(", ", "+"));
        }

        private void OnRestarting() => Event("restart");

        private void OnLever(float impulse) => Event("lever");

        private void OnBrake(float amount)
        {
            if (writer != null)
                Event(amount > 0f ? "brake:on" : "brake:off");
        }

        private void OnSpawned(Mutant mutant)
        {
            if (writer != null)
                Event("mutant_spawn:" + mutant.Kind);
        }

        private void OnMutantHit(DraisineHitInfo hit) => Event("mutant_hit");

        private void OnDied(Mutant mutant) => Event("mutant_death");

        private void OnPlayerHit(PlayerHitInfo hit) => Event("player_hit");

        private void OnFailed(float checkpoint) => Event("player_failed");

        private void OnRecovered(float checkpoint) => Event("player_recovered");

        private void OnTurret(TurretShot shot) => Event("turret_shot");

        private void OnWeapon(WeaponMode mode)
        {
            if (writer != null)
                Event("weapon:" + mode);
        }

        private void OnDarkStarted(float duration) => Event("dark_hour_start");

        private void OnDarkEnded() => Event("dark_hour_end");

        private void OnCutsceneStarted(string id)
        {
            if (writer != null)
                Event("cutscene_start:" + id);
        }

        private void OnCutsceneEnded(string id)
        {
            if (writer != null)
                Event("cutscene_end:" + id);
        }

        private void OnPlatformTilt(string id)
        {
            if (writer != null)
                Event("platform_tilt:" + id);
        }

        private void OnMotion(string id, CutsceneMotionMark mark)
        {
            if (writer != null)
                Event("motion_mark:" + mark.kind);
        }

        private void OnArrived() => Event("base_arrival");

        private void OnFinaleStarted() => Event("finale_start");

        private void OnFlooding() => Event("finale_flood");

        private void OnFinaleEnded() => Event("finale_end");

        private void OnNote(NoteData note) => Event("note_read");

        private void OnRecentered() => Event("recenter");

        private void OnEntered(TrackEvent e)
        {
            if (writer != null)
                Event("event_enter:" + e.id);
        }

        private void OnExited(TrackEvent e)
        {
            if (writer != null)
                Event("event_exit:" + e.id);
        }

        private void OnJumped(TrackEvent e)
        {
            if (writer != null)
                Event("jump:" + (e != null ? e.id : ""));
        }

        private void OnLocation(string scene)
        {
            if (writer != null)
                Event("location:" + scene);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
                return;
            var go = new GameObject("Telemetry");
            DontDestroyOnLoad(go);
            go.AddComponent<TelemetryRecorder>();
        }
    }
}

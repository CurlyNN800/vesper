using System.Collections.Generic;
using UnityEngine;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.Notes;
using Vesper.Turret;
using Vesper.UI;

namespace Vesper.Audio
{
    public class Soundscape : MonoBehaviour
    {
        private const float JointSpacing = 12.5f;
        private const float WheelBase = 1.6f;
        private const float StepLength = 0.72f;
        private const float FullRollSpeed = 8f;

        private static readonly string[] ForestDetails = { "tree_creak", "owl", "howl", "distant_growl" };
        private static readonly string[] MetroDetails = { "distant_metal", "distant_metal", "distant_growl" };
        private static readonly string[] BaseDetails = { "distant_metal", "distant_metal", "howl" };

        [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float rollVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float jointVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float stepVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float detailVolume = 0.35f;
        [SerializeField] private Vector2 detailInterval = new Vector2(18f, 45f);
        [SerializeField] private Vector2 growlInterval = new Vector2(3f, 7f);
        [SerializeField, Min(0.1f)] private float fadeSeconds = 2.5f;

        private readonly Dictionary<string, AudioSource> beds = new Dictionary<string, AudioSource>();
        private readonly Dictionary<Mutant, float> growlAt = new Dictionary<Mutant, float>();
        private readonly List<Mutant> gone = new List<Mutant>();
        private LevelStreamer streamer;
        private LevelLayout layout;
        private DraisineDismount dismount;
        private Component draisine;
        private DraisineTurret turret;
        private AudioSource roll;
        private bool silenced;
        private bool flooded;
        private bool wasOnFoot;
        private bool hasMountState;
        private bool hasHead;
        private Vector3 lastHead;
        private float walked;
        private float lastDistance = float.NaN;
        private float rearJointAt = -1f;
        private float nextDetail;
        private float nextLookup;

        public string CurrentBed { get; private set; }
        public int Steps { get; private set; }
        public int Joints { get; private set; }
        public bool Audible { get; private set; }
        public Component Draisine => draisine;
        public ITrackProgress Progress => draisine != null ? draisine as ITrackProgress : null;
        public LevelLayout Layout => layout;
        public bool OnFoot => dismount != null && dismount.OnFoot;

        private void Awake()
        {
            if (GetComponent<TunnelReverb>() == null)
                gameObject.AddComponent<TunnelReverb>();
            if (GetComponent<DraisineSounds>() == null)
                gameObject.AddComponent<DraisineSounds>();
        }

        private void OnEnable()
        {
            nextDetail = Time.time + detailInterval.x;
            DrivingEvents.LeverPushed += OnLever;
            HookTurret(DraisineTurret.Instance);
            Mutant.HitDraisine += OnMutantHitDraisine;
            Mutant.Spawned += OnMutantSpawned;
            Mutant.Died += OnMutantDied;
            NoteEvents.Closed += OnNoteClosed;
            WeaponSelector.ModeChanged += OnWeapon;
            PlayerHealth.Failed += OnFailed;
            DarkHourEvents.Started += OnDarkStarted;
            FinaleEvents.RadioDocked += OnRadioDocked;
            FinaleEvents.Flooding += OnFlooding;
            CutsceneEvents.Silence += OnSilence;
            CutsceneEvents.Ended += OnCutsceneEnded;
            GameFlow.Restarting += OnRestarting;
        }

        private void OnDisable()
        {
            DrivingEvents.LeverPushed -= OnLever;
            HookTurret(null);
            Mutant.HitDraisine -= OnMutantHitDraisine;
            Mutant.Spawned -= OnMutantSpawned;
            Mutant.Died -= OnMutantDied;
            NoteEvents.Closed -= OnNoteClosed;
            WeaponSelector.ModeChanged -= OnWeapon;
            PlayerHealth.Failed -= OnFailed;
            DarkHourEvents.Started -= OnDarkStarted;
            FinaleEvents.RadioDocked -= OnRadioDocked;
            FinaleEvents.Flooding -= OnFlooding;
            CutsceneEvents.Silence -= OnSilence;
            CutsceneEvents.Ended -= OnCutsceneEnded;
            GameFlow.Restarting -= OnRestarting;
            foreach (var m in growlAt.Keys)
            {
                if (m != null)
                    m.Damaged -= OnMutantDamaged;
            }

            growlAt.Clear();
        }

        private void HookTurret(DraisineTurret value)
        {
            if (turret != null)
            {
                turret.OverheatStarted -= OnOverheat;
                turret.OverheatEnded -= OnOverheatEnded;
            }

            turret = value;
            if (turret == null)
                return;
            turret.OverheatStarted += OnOverheat;
            turret.OverheatEnded += OnOverheatEnded;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 1f;
                Resolve();
            }

            var flow = GameFlow.Instance;
            var playing = flow == null || flow.Current == GameFlow.State.Playing;
            var cutscene = CutscenePlayer.Instance != null && CutscenePlayer.Instance.Playing;
            var mute = silenced || flooded || cutscene || (flow != null && flow.Current == GameFlow.State.End);
            UpdateBeds(mute ? 0f : playing ? 1f : 0.35f);
            var active = playing && !mute;
            Audible = active;
            UpdateDraisine(active);
            UpdateSteps(active);
            if (!active)
                return;
            UpdateGrowls();
            UpdateDetails();
        }

        private void Resolve()
        {
            if (streamer == null)
                streamer = FindFirstObjectByType<LevelStreamer>();
            if (layout == null)
            {
                var arrival = FindFirstObjectByType<BaseArrival>();
                layout = arrival != null ? arrival.Layout : null;
            }

            if (draisine == null)
            {
                draisine = EventDirector.Instance != null ? EventDirector.Instance.Progress as Component : null;
                dismount = null;
            }

            if (dismount == null && draisine != null)
                dismount = draisine.GetComponent<DraisineDismount>();
            if (turret != DraisineTurret.Instance)
                HookTurret(DraisineTurret.Instance);
        }

        private void UpdateBeds(float level)
        {
            var location = streamer != null ? streamer.CurrentLocation : null;
            string bed = null;
            if (DarkHourEvents.Active)
                bed = "amb_dark";
            else if (!string.IsNullOrEmpty(location))
                bed = "amb_" + location.ToLowerInvariant();
            CurrentBed = bed;
            if (bed != null && level > 0f && !beds.ContainsKey(bed))
            {
                var source = MakeLoop(bed, transform, 0f, 0f);
                if (source != null)
                    beds[bed] = source;
            }

            var full = ambientVolume * AudioManager.MasterVolume;
            var step = Time.unscaledDeltaTime / fadeSeconds * Mathf.Max(full, 0.1f);
            foreach (var pair in beds)
            {
                var target = pair.Key == bed ? full * level : 0f;
                Fade(pair.Value, target, step);
            }
        }

        private static void Fade(AudioSource s, float target, float step)
        {
            s.volume = Mathf.MoveTowards(s.volume, target, step);
            if (s.volume > 0.001f && !s.isPlaying)
                s.Play();
            else if (s.volume <= 0.001f && target <= 0f && s.isPlaying)
                s.Pause();
        }

        internal static AudioSource MakeLoop(string id, Transform parent, float spatial, float reverbMix)
        {
            if (!AudioManager.Has(id))
                return null;
            var go = new GameObject("Loop_" + id);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = AudioManager.ClipFor(id);
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f;
            s.maxDistance = 30f;
            s.dopplerLevel = 0f;
            s.reverbZoneMix = reverbMix;
            s.volume = 0f;
            return s;
        }

        private void UpdateDraisine(bool active)
        {
            if (!(draisine is ITrackProgress progress))
                return;
            var speed = Mathf.Abs(progress.Speed);
            if (roll == null)
                roll = MakeLoop("draisine_roll", draisine.transform, 0.5f, 0.5f);
            if (roll != null)
            {
                var k = Mathf.Clamp01(speed / FullRollSpeed);
                var target = active && speed > 0.05f ? Mathf.Lerp(0.15f, 1f, k) * rollVolume * AudioManager.MasterVolume : 0f;
                roll.pitch = Mathf.Lerp(0.75f, 1.15f, k);
                Fade(roll, target, Time.unscaledDeltaTime * 1.2f);
            }

            var distance = progress.GlobalDistance;
            var moved = float.IsNaN(lastDistance) ? 0f : Mathf.Abs(distance - lastDistance);
            if (active && moved > 0f && moved < 2f && Mathf.FloorToInt(distance / JointSpacing) != Mathf.FloorToInt(lastDistance / JointSpacing))
            {
                Joint(speed, 1f);
                rearJointAt = speed > 0.3f ? Time.time + WheelBase / speed : -1f;
            }

            if (rearJointAt > 0f && Time.time >= rearJointAt)
            {
                rearJointAt = -1f;
                if (active)
                    Joint(speed, 0.8f);
            }

            lastDistance = distance;

            if (dismount == null)
                return;
            if (hasMountState && dismount.OnFoot != wasOnFoot && active)
                AudioManager.PlayAt(dismount.OnFoot ? "dismount" : "mount", draisine.transform.position, 0.6f, Random.Range(0.92f, 1.08f));
            wasOnFoot = dismount.OnFoot;
            hasMountState = true;
        }

        private void Joint(float speed, float scale)
        {
            Joints++;
            AudioManager.PlayAt("rail_joint", draisine.transform.position, jointVolume * scale * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(speed / FullRollSpeed)), Random.Range(0.9f, 1.08f));
        }

        private void UpdateSteps(bool active)
        {
            var camera = Camera.main;
            if (!active || dismount == null || !dismount.OnFoot || camera == null)
            {
                hasHead = false;
                walked = 0f;
                return;
            }

            var head = camera.transform.position;
            if (hasHead)
            {
                var delta = head - lastHead;
                delta.y = 0f;
                if (delta.magnitude < 0.5f)
                    walked += delta.magnitude;
            }

            lastHead = head;
            hasHead = true;
            if (walked < StepLength)
                return;
            walked = 0f;
            Steps++;
            var metro = streamer != null && streamer.CurrentLocation == "Metro";
            AudioManager.PlayAt(metro ? "step_concrete" : "step_gravel", head + Vector3.down * 1.5f, stepVolume * Random.Range(0.8f, 1f), Random.Range(0.92f, 1.08f));
        }

        private void UpdateGrowls()
        {
            gone.Clear();
            foreach (var m in growlAt.Keys)
            {
                if (m == null || !m.IsAlive)
                    gone.Add(m);
            }

            foreach (var m in gone)
                Forget(m);

            Mutant ready = null;
            foreach (var pair in growlAt)
            {
                if (Time.time < pair.Value)
                    continue;
                ready = pair.Key;
                break;
            }

            if (ready == null)
                return;
            growlAt[ready] = Time.time + Random.Range(growlInterval.x, growlInterval.y);
            if (ready.Sounds != null)
                ready.Sounds.Growl();
            else
                AudioManager.PlayAt(AudioManager.Growl, ready.transform.position + Vector3.up, 0.55f, Random.Range(0.8f, 1.1f));
        }

        private void UpdateDetails()
        {
            if (Time.time < nextDetail)
                return;
            nextDetail = Time.time + Random.Range(detailInterval.x, detailInterval.y);
            var camera = Camera.main;
            var location = streamer != null ? streamer.CurrentLocation : null;
            var list = location == "Forest" ? ForestDetails : location == "Metro" ? MetroDetails : location == "Base" ? BaseDetails : null;
            if (camera == null || list == null || growlAt.Count > 0)
                return;
            var angle = Random.value * Mathf.PI * 2f;
            var at = camera.transform.position + new Vector3(Mathf.Cos(angle), 0.2f, Mathf.Sin(angle)) * Random.Range(12f, 22f);
            AudioManager.PlayAt(list[Random.Range(0, list.Length)], at, detailVolume, Random.Range(0.9f, 1.05f));
        }

        private void OnLever(float impulse)
        {
            if (draisine != null)
                AudioManager.PlayAt("lever", draisine.transform.position + Vector3.up, 0.5f, Random.Range(0.92f, 1.06f));
        }

        private void OnOverheat() => TurretSound("overheat", 0.7f);

        private void OnOverheatEnded() => TurretSound("turret_ready", 0.6f);

        private void TurretSound(string id, float volume)
        {
            if (turret != null)
                AudioManager.PlayAt(id, turret.Muzzle != null ? turret.Muzzle.position : turret.transform.position, volume, 1f);
        }

        private void OnMutantHitDraisine(DraisineHitInfo hit)
        {
            AudioManager.PlayAt("draisine_hit", hit.position, 0.9f, Random.Range(0.9f, 1.1f));
            AudioManager.PlayAt("mutant_attack", hit.position, 0.8f, Random.Range(0.9f, 1.1f));
        }

        private void OnMutantSpawned(Mutant mutant)
        {
            mutant.Damaged -= OnMutantDamaged;
            mutant.Damaged += OnMutantDamaged;
            growlAt[mutant] = Time.time + Random.Range(growlInterval.x, growlInterval.y);
        }

        private void OnMutantDamaged(Mutant mutant, float amount) => AudioManager.PlayAt("mutant_hit", mutant.transform.position + Vector3.up, 0.7f, Random.Range(0.9f, 1.1f));

        private void OnMutantDied(Mutant mutant) => Forget(mutant);

        private void Forget(Mutant mutant)
        {
            growlAt.Remove(mutant);
            if (mutant != null)
                mutant.Damaged -= OnMutantDamaged;
        }

        private void OnNoteClosed(NoteData note) => AudioManager.Play("paper_close", 0.5f);

        private void OnWeapon(WeaponMode mode) => AudioManager.Play("weapon_switch", 0.5f);

        private void OnFailed(float checkpoint) => AudioManager.Play("fail", 0.8f);

        private void OnDarkStarted(float duration) => AudioManager.Play("dark_start", 0.8f);

        private void OnRadioDocked(Transmitter transmitter) => AudioManager.PlayAt("radio_dock", transmitter.transform.position, 0.8f);

        private void OnFlooding() => flooded = true;

        private void OnSilence(string id) => silenced = true;

        private void OnCutsceneEnded(string id) => silenced = false;

        private void OnRestarting()
        {
            silenced = false;
            flooded = false;
            lastDistance = float.NaN;
        }
    }
}

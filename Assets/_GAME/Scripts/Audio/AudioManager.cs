using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Decay;
using Vesper.Enemies;
using Vesper.Finale;
using Vesper.Notes;
using Vesper.Turret;

namespace Vesper.Audio
{
    public class AudioManager : MonoBehaviour
    {
        public const string Heartbeat = "heartbeat";
        public const string Gunshot = "gunshot";
        public const string Beep = "beep";
        public const string Struggle = "struggle";
        public const string Growl = "growl";
        public const string Hit = "hit";
        public const string Turret = "turret";
        public const string Static = "static";
        public const string Paper = "paper";
        public const string Click = "click";
        public const string Voice = "voice";
        public const string Poison = "poison";
        public const string Glitch = "glitch";
        public const string Shovel = "shovel";
        public const string MutantDie = "mutant_die";

        private const int Rate = 44100;
        private const string ListenerKey = "Vesper.VolumeMaster";
        private const string EffectsKey = "Vesper.VolumeEffects";

        public const float VolumeStep = 0.1f;

        private static readonly Dictionary<string, float> Trims = new Dictionary<string, float>
        {
            { Glitch, 0.33f },
            { Static, 0.4f },
            { Poison, 0.3f },
            { Heartbeat, 0.8f },
            { Beep, 0.55f }
        };

        [SerializeField] private List<AudioClip> overrides = new List<AudioClip>();
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.8f;
        [SerializeField, Min(1)] private int voices = 12;

        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, List<AudioClip>> variants = new Dictionary<string, List<AudioClip>>();
        private readonly Dictionary<string, AudioClip> lastVariant = new Dictionary<string, AudioClip>();
        private readonly List<AudioSource> pool = new List<AudioSource>();
        private AudioSource source2D;
        private int next;
        private readonly List<AudioSource> dullScan = new List<AudioSource>();
        private readonly List<AudioDull> dulled = new List<AudioDull>();
        private float dullApplied;
        private float nextDullScan;

        private static float dullness;

        private static float? listenerVolume;
        private static float? effectsVolume;

        public static AudioManager Instance { get; private set; }

        public static event System.Action VolumeChanged;

        public static float ListenerVolume
        {
            get
            {
                listenerVolume ??= SnapVolume(PlayerPrefs.GetFloat(ListenerKey, 1f));
                return listenerVolume.Value;
            }
            set
            {
                var snapped = SnapVolume(value);
                if (Mathf.Approximately(ListenerVolume, snapped))
                    return;
                listenerVolume = snapped;
                PlayerPrefs.SetFloat(ListenerKey, snapped);
                PlayerPrefs.Save();
                ApplyListener();
                VolumeChanged?.Invoke();
            }
        }

        public static float EffectsVolume
        {
            get
            {
                effectsVolume ??= SnapVolume(PlayerPrefs.GetFloat(EffectsKey, 1f));
                return effectsVolume.Value;
            }
            set
            {
                var snapped = SnapVolume(value);
                if (Mathf.Approximately(EffectsVolume, snapped))
                    return;
                effectsVolume = snapped;
                PlayerPrefs.SetFloat(EffectsKey, snapped);
                PlayerPrefs.Save();
                VolumeChanged?.Invoke();
            }
        }

        public static string ListenerLabel => $"Громкость: {ListenerVolume * 100f:0}%";

        public static string EffectsLabel => $"Звуки эффектов: {EffectsVolume * 100f:0}%";

        private static float SnapVolume(float value) => Mathf.Clamp01(Mathf.Round(value / VolumeStep) * VolumeStep);

        public static bool Muted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ReadMute()
        {
            Muted = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mute") >= 0;
            if (Muted)
                AudioListener.volume = 0f;
        }

        private static void ApplyListener()
        {
            if (Application.isBatchMode)
                return;
            AudioListener.volume = Muted ? 0f : ListenerVolume;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void HookVolume()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyListener();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                ApplyListener();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetVolumeStatics()
        {
            listenerVolume = null;
            effectsVolume = null;
            VolumeChanged = null;
            dullness = 0f;
        }

        public static float Dullness
        {
            get => dullness;
            set => dullness = Mathf.Clamp01(value);
        }

        public static void Dull(AudioSource source)
        {
            if (Instance == null || source == null)
                return;
            var dull = AudioDull.Attach(source);
            if (Instance.dulled.Contains(dull))
                return;
            Instance.dulled.Add(dull);
            dull.Apply(dullness);
        }

        public static float MasterVolume
        {
            get => Instance != null ? Instance.masterVolume : 1f;
            set
            {
                if (Instance != null)
                    Instance.masterVolume = Mathf.Clamp01(value);
            }
        }

        public static float EffectsMaster => MasterVolume * EffectsVolume;

        public static float Trim(string id) => id != null && Trims.TryGetValue(id, out var trim) ? trim : 1f;

        public static void Play(string id, float volume = 1f, float pitch = 1f) => Ensure().Play2D(id, volume, pitch);

        public static void PlayAt(string id, Vector3 position, float volume = 1f, float pitch = 1f) => Ensure().Play3D(id, position, volume, pitch);

        public static AudioClip ClipFor(string id) => Ensure().Clip(id);

        public static bool Has(string id) => !string.IsNullOrEmpty(id) && (Ensure().clips.ContainsKey(id) || Ensure().variants.ContainsKey(id));

        private static AudioManager Ensure()
        {
            if (Instance != null)
                return Instance;
            var go = new GameObject("AudioManager");
            return go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            source2D = gameObject.AddComponent<AudioSource>();
            source2D.playOnAwake = false;
            source2D.spatialBlend = 0f;
            for (var i = 0; i < voices; i++)
            {
                var go = new GameObject($"Voice_{i}");
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 2f;
                s.maxDistance = 45f;
                pool.Add(s);
            }

            foreach (var clip in overrides)
            {
                if (clip != null)
                    clips[clip.name] = clip;
            }

            foreach (var clip in Resources.LoadAll<AudioClip>("Audio"))
            {
                if (!clips.ContainsKey(clip.name))
                    clips[clip.name] = clip;
            }

            foreach (var pair in clips)
            {
                var cut = pair.Key.LastIndexOf('_');
                if (cut <= 0 || !int.TryParse(pair.Key.Substring(cut + 1), out _))
                    continue;
                var id = pair.Key.Substring(0, cut);
                if (!variants.TryGetValue(id, out var list))
                    variants[id] = list = new List<AudioClip>();
                list.Add(pair.Value);
            }

            foreach (var pair in variants)
            {
                if (clips.TryGetValue(pair.Key, out var main))
                    pair.Value.Add(main);
            }

            if (GetComponent<Soundscape>() == null)
                gameObject.AddComponent<Soundscape>();
        }

        private void OnEnable()
        {
            PlayerHealth.PlayerHit += OnPlayerHit;
            DraisineTurret.TurretFired += OnTurretFired;
            Mutant.Spawned += OnMutantSpawned;
            Mutant.Died += OnMutantDied;
            NoteEvents.Read += OnNoteRead;
            FinaleEvents.TransmitterActivated += OnTransmitter;
            CutsceneEvents.Gunshot += OnGunshot;
            CutsceneEvents.Cue += OnCue;
            CutsceneEvents.Poison += OnPoison;
            CutsceneEvents.Silence += OnSilence;
        }

        private void OnDisable()
        {
            PlayerHealth.PlayerHit -= OnPlayerHit;
            DraisineTurret.TurretFired -= OnTurretFired;
            Mutant.Spawned -= OnMutantSpawned;
            Mutant.Died -= OnMutantDied;
            NoteEvents.Read -= OnNoteRead;
            FinaleEvents.TransmitterActivated -= OnTransmitter;
            CutsceneEvents.Gunshot -= OnGunshot;
            CutsceneEvents.Cue -= OnCue;
            CutsceneEvents.Poison -= OnPoison;
            CutsceneEvents.Silence -= OnSilence;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextDullScan)
            {
                nextDullScan = Time.unscaledTime + 2f;
                if (dullness > 0.001f)
                    ScanDull();
            }

            if (Mathf.Abs(dullness - dullApplied) < 0.004f)
                return;
            dullApplied = dullness;
            for (var i = dulled.Count - 1; i >= 0; i--)
            {
                if (dulled[i] == null)
                    dulled.RemoveAt(i);
                else
                    dulled[i].Apply(dullness);
            }
        }

        private void ScanDull()
        {
            GetComponentsInChildren(true, dullScan);
            foreach (var source in dullScan)
            {
                if (source.GetComponent<AudioDull>() == null)
                    Dull(source);
            }

            dullScan.Clear();
        }

        private void OnPlayerHit(PlayerHitInfo info) => Play2D(Hit, Mathf.Lerp(0.5f, 1f, info.strength), Random.Range(0.85f, 1.1f));

        private void OnTurretFired(TurretShot shot) => Play3D(Turret, shot.origin, 0.7f, Random.Range(0.92f, 1.08f));

        private void OnMutantSpawned(Mutant mutant) => Play3D(Growl, mutant.transform.position, 0.8f, Random.Range(0.8f, 1.15f));

        private void OnMutantDied(Mutant mutant) => Play3D(MutantDie, mutant.transform.position, 0.8f, Random.Range(0.9f, 1.05f));

        private void OnNoteRead(NoteData note) => Play2D(Paper, 0.6f, 1f);

        private void OnTransmitter(Transmitter transmitter)
        {
            Play3D(Click, transmitter.transform.position, 1f, 1f);
            Play3D(Static, transmitter.transform.position, 0.6f, 1f);
        }

        private void OnGunshot(string id) => Play2D(Gunshot, 1f, 1f);

        private void OnCue(string cue) => Play2D(cue, 1f, 1f);

        private void OnPoison(string id, float level) => Play2D(Poison, Mathf.Lerp(0.2f, 1f, level), Mathf.Lerp(1f, 1.18f, level));

        private void OnSilence(string id)
        {
            source2D.Stop();
            foreach (var s in pool)
                s.Stop();
        }

        public void Play2D(string id, float volume, float pitch)
        {
            var clip = Clip(id);
            if (clip == null)
                return;
            source2D.pitch = pitch;
            source2D.PlayOneShot(clip, volume * Trim(id) * masterVolume * EffectsVolume);
        }

        public void Play3D(string id, Vector3 position, float volume, float pitch)
        {
            var clip = Clip(id);
            if (clip == null || pool.Count == 0)
                return;
            var s = NextVoice();
            s.transform.position = position;
            s.pitch = pitch;
            s.clip = clip;
            s.volume = volume * Trim(id) * masterVolume * EffectsVolume;
            s.Play();
        }

        private AudioSource NextVoice()
        {
            for (var i = 0; i < pool.Count; i++)
            {
                var s = pool[(next + i) % pool.Count];
                if (s.isPlaying)
                    continue;
                next = (next + i + 1) % pool.Count;
                return s;
            }

            var oldest = pool[next];
            next = (next + 1) % pool.Count;
            return oldest;
        }

        private AudioClip Pick(string id, List<AudioClip> list)
        {
            var index = Random.Range(0, list.Count);
            if (list.Count > 1 && lastVariant.TryGetValue(id, out var last) && list[index] == last)
                index = (index + 1) % list.Count;
            lastVariant[id] = list[index];
            return list[index];
        }

        private AudioClip Clip(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (variants.TryGetValue(id, out var list))
                return Pick(id, list);
            if (clips.TryGetValue(id, out var clip))
                return clip;
            clip = Synthesize(id);
            if (clip != null)
                clips[id] = clip;
            else
                Debug.LogWarning($"[Audio] Нет звука «{id}»", this);
            return clip;
        }

        private static AudioClip Synthesize(string id)
        {
            var random = new System.Random(id.GetHashCode());
            float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);
            switch (id)
            {
                case Heartbeat:
                    return Make(id, 0.7f, t => Thump(t, 0f, 55f) + 0.7f * Thump(t, 0.22f, 48f));
                case Gunshot:
                    return Make(id, 1.4f, t => (Noise() * Mathf.Exp(-t * 9f) + Mathf.Sin(t * 2f * Mathf.PI * 70f) * Mathf.Exp(-t * 5f)) * 0.95f);
                case Beep:
                    return Make(id, 0.35f, t => Mathf.Sin(t * 2f * Mathf.PI * 1200f) * (t < 0.3f ? 0.5f : 0f));
                case Struggle:
                    return Make(id, 2.5f, t => Noise() * 0.4f * Mathf.Abs(Mathf.Sin(t * 9f + Mathf.Sin(t * 3f))) * Mathf.Exp(-t * 0.4f));
                case Growl:
                    return Make(id, 1.2f, t => (Mathf.Sin(t * 2f * Mathf.PI * (70f + 25f * Mathf.Sin(t * 30f))) * 0.6f + Noise() * 0.25f) * Envelope(t, 0.05f, 1.2f));
                case Hit:
                    return Make(id, 0.4f, t => (Noise() * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 90f)) * Mathf.Exp(-t * 14f));
                case Turret:
                    return Make(id, 0.18f, t => Noise() * Mathf.Exp(-t * 30f) + Mathf.Sin(t * 2f * Mathf.PI * 120f) * Mathf.Exp(-t * 25f) * 0.5f);
                case Static:
                    return Make(id, 2.2f, t => Noise() * 0.3f * Envelope(t, 0.1f, 2.2f) * (0.6f + 0.4f * Mathf.Sin(t * 40f)));
                case Paper:
                    return Make(id, 0.35f, t => Noise() * 0.35f * Mathf.Exp(-t * 10f) * (1f + Mathf.Sin(t * 180f)));
                case Click:
                    return Make(id, 0.12f, t => Noise() * Mathf.Exp(-t * 60f));
                case Poison:
                    return Make(id, 0.2f, t => Mathf.Sin(t * 2f * Mathf.PI * 2900f) * 0.45f * (t < 0.06f || (t > 0.1f && t < 0.16f) ? 1f : 0f));
                case Glitch:
                    return Make(id, 0.5f, t => Noise() * 0.5f * (Mathf.Sin(t * 90f) > 0f ? 1f : 0f) * Envelope(t, 0.01f, 0.5f));
                case Shovel:
                    return Make(id, 0.9f, t => Noise() * 0.3f * Mathf.Exp(-t * 5f) * (1f + Mathf.Sin(t * 60f)) + Mathf.Sin(t * 2f * Mathf.PI * 90f) * Mathf.Exp(-t * 14f) * 0.4f);
                case Voice:
                    return Make(id, 1.6f, t => Mathf.Sin(t * 2f * Mathf.PI * (140f + 30f * Mathf.Sin(t * 5f))) * 0.3f * Mathf.Abs(Mathf.Sin(t * 7f)) * Envelope(t, 0.1f, 1.6f));
                default:
                    return null;
            }
        }

        private static float Thump(float t, float start, float frequency)
        {
            var x = t - start;
            if (x < 0f)
                return 0f;
            return Mathf.Sin(x * 2f * Mathf.PI * frequency) * Mathf.Exp(-x * 18f);
        }

        private static float Envelope(float t, float attack, float length) => Mathf.Clamp01(t / attack) * Mathf.Clamp01((length - t) / (length * 0.4f));

        private static AudioClip Make(string id, float seconds, System.Func<float, float> wave)
        {
            var count = Mathf.CeilToInt(seconds * Rate);
            var data = new float[count];
            for (var i = 0; i < count; i++)
                data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(id, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

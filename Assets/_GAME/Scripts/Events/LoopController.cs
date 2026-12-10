using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Vesper.Debugging;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
using Vesper.Audio;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Glitch;
using Vesper.Level;
using Vesper.Visuals;

namespace Vesper.Events
{
    [DefaultExecutionOrder(-30)]
    public class LoopController : MonoBehaviour
    {
        public const string SignFaceName = "Face";
        public const int SignRows = 4;

        private const string Bench = "Glitch_Bench";
        private const string Crate = "Glitch_Crate";
        private const string Barrel = "Glitch_Barrel";
        private const string Sign = "Glitch_Sign";
        private const string Figure = "Glitch_Figure";

        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private const float FigureFar = 18f;

        [SerializeField] private LevelLayout layout;
        [Tooltip("Сколько раз игрок проезжает участок петли: 3 — проезд и два незаметных возврата в начало. 1 — без повторов")]
        [FormerlySerializedAs("repeats")]
        [SerializeField, Min(1)] private int laps = 2;
        [Tooltip("За сколько метров до конца петли переносить дрезину назад")]
        [SerializeField, Min(0.1f)] private float wrapMargin = 0.6f;

        [Header("Сила глюков по кругам")]
        [Tooltip("Сила глюков на каждом круге, 0–1: [0] — первый круг (почти незаметные), [1] — второй (заметные), [2] — третий (сильные). " +
                 "Если кругов больше — берётся последнее значение")]
        [SerializeField] private float[] lapStrength = { 0.3f, 0.65f, 1f };
        [Tooltip("Общий множитель силы глюков: картинка и громкость")]
        [SerializeField, Range(0f, 2f)] private float glitchScale = 1f;
        [Tooltip("Покачивать капсулу на заметных глюках. Идёт через PlatformTilt: амплитуда — из PlatformMotion, пределы — из FuturiftOutput")]
        [SerializeField] private bool capsuleShake = true;
        [Tooltip("С какой силы глюка круга капсула начинает покачиваться")]
        [SerializeField, Range(0f, 1f)] private float shakeFrom = 0.5f;
        [Tooltip("Звук, который плывёт на сильном круге")]
        [SerializeField] private string driftSound = AudioManager.Static;

        [Header("Глюки")]
        [Tooltip("Туман на каждом проходе: [0] — первый проезд, [1] — после первого переноса и т.д. Уже на первом проезде чуть гуще: " +
                 "дальний конец тоннеля (ворота) не должен просматриваться ни до, ни после переноса.")]
        [SerializeField] private float[] fogPerPass = { 1.2f, 1.3f, 1.45f, 1.6f };
        [Tooltip("Скорость, с которой туман догоняет нужную густоту, множитель в секунду")]
        [SerializeField, Min(0.01f)] private float fogResponse = 0.35f;
        [Tooltip("Цвет ламп на втором проходе — больной, зеленоватый")]
        [SerializeField] private Color sickLight = new Color(0.55f, 1f, 0.62f);
        [Tooltip("Цвет ламп на последнем проходе")]
        [SerializeField] private Color dreadLight = new Color(1f, 0.32f, 0.26f);
        [Tooltip("На сколько метров впереди едет двойник дрезины на последнем проходе")]
        [SerializeField, Min(4f)] private float ghostDistance = 15f;
        [SerializeField] private bool showHint = true;

        private sealed class Prop
        {
            public readonly Dictionary<int, Transform> layers = new Dictionary<int, Transform>();

            public Transform Main => layers.TryGetValue(0, out var t) ? t : null;
        }

        private sealed class Lamp
        {
            public Light light;
            public Renderer glow;
            public Color color;
            public float intensity;
            public Color emission;
        }

        private sealed class LampGroup
        {
            public float phase;
            public readonly List<Lamp> lamps = new List<Lamp>();
        }

        private readonly struct PassCue
        {
            public readonly int tier;
            public readonly float at;
            public readonly Action<float> action;

            public PassCue(int tier, float at, Action<float> action)
            {
                this.tier = tier;
                this.at = at;
                this.action = action;
            }
        }

        private readonly List<LampGroup> lampGroups = new List<LampGroup>();
        private readonly Dictionary<string, Prop> props = new Dictionary<string, Prop>();
        private readonly List<PassCue> cues = new List<PassCue>();
        private MaterialPropertyBlock lampBlock;
        private bool[] fired = Array.Empty<bool>();
        private TrackEvent loop;
        private ITrackProgress progress;
        private int iteration;
        private bool released;
        private bool collected;
        private float fog = 1f;
        private Color tint = Color.white;
        private Color tintTarget = Color.white;
        private float tintSpeed = 0.2f;
        private float wave;
        private float waveTarget;
        private float waveSpeed = 1f;
        private bool lampsDirty;
        private GameObject ghost;
        private GUIStyle hintStyle;
        private AudioSource drift;
        private float driftTime;
        private float driftLevel;

        public static LoopController Instance { get; private set; }

        public static event Action<string, Vector3> SoundCue;
        public event Action<int> LoopIteration;
        public event Action LoopEntered;
        public event Action LoopReleased;

        public int Iteration => iteration;
        public int Repeats => Mathf.Max(0, laps - 1);
        public int Laps => laps;
        public int Lap => iteration + 1;
        public int Tier => TierOf(iteration);
        public float Strength => StrengthOf(iteration);
        public bool InLoop => loop != null;
        public bool Released => released;

        public void Setup(LevelLayout trackLayout) => layout = trackLayout;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            var director = EventDirector.Instance;
            if (director == null || !director.isActiveAndEnabled || layout == null)
            {
                Debug.LogError("[Loop] Нет активного EventDirector или LevelLayout — петля метро не будет работать.", this);
                enabled = false;
                return;
            }

            laps = 1;
            progress = director.Progress;
            director.Subscribe(TrackEventKind.Loop, Enter, Exit);
            director.Jumped += _ => Abort("прыжок по событиям");
            BuildCues();
        }

        private void OnDisable()
        {
            AtmosphereApplier.SetFogMultiplier(this, 1f);
            StopDrift();
        }

        private float Period => loop != null ? Mathf.Max(1f, loop.End - loop.distance) : layout.metroLoopLength;

        private float ZoneStart => loop.distance - (layout.metroLoopStart - layout.MetroLoopZoneStart);

        private float ZoneEnd => loop.End + (layout.MetroLoopZoneEnd - layout.MetroLoopEnd);

        private void Enter(TrackEvent e)
        {
            if (loop != null)
                return;
            loop = e;
            iteration = 0;
            released = laps <= 1;
            collected = false;
            fired = new bool[cues.Count];
            TryCollect();
            Debug.Log($"[Loop] Вход в петлю: групп ламп {lampGroups.Count}, предметов {props.Count}, кругов {laps}", this);
            LoopEntered?.Invoke();
        }

        private void Exit(TrackEvent e)
        {
            if (loop == null || !released || progress.GlobalDistance < loop.End)
                return;
            Release();
        }

        private void Update()
        {
            if (loop == null)
            {
                BlendFog(1f);
                return;
            }

            if (!collected)
                TryCollect();
            UpdateLamps();
            UpdateDrift();

            var d = progress.GlobalDistance;
            if (d < ZoneStart - 30f || d > ZoneEnd + 30f)
            {
                Abort("дрезина ушла из петли");
                return;
            }

            BlendFog(fogPerPass.Length > 0 ? fogPerPass[Mathf.Clamp(iteration, 0, fogPerPass.Length - 1)] : 1f);
            if (released)
            {
                if (d >= loop.End)
                {
                    Release();
                    return;
                }
            }
            else if (d >= loop.End - wrapMargin)
            {
                BeginWrap();
                return;
            }

            RunCues(d - loop.distance);
        }

        private void BlendFog(float target)
        {
            if (Mathf.Approximately(fog, target) && (target > 1f || fog <= 1f))
                return;
            fog = Mathf.MoveTowards(fog, target, fogResponse * Time.deltaTime);
            AtmosphereApplier.SetFogMultiplier(this, fog);
        }

        private void LateUpdate()
        {
            if (ghost == null || loop == null)
                return;
            var pose = layout.EvaluateGlobal(progress.GlobalDistance + ghostDistance);
            ghost.transform.SetPositionAndRotation(pose.position, pose.Rotation);
        }

        private void BeginWrap()
        {
            iteration++;
            if (iteration >= laps - 1)
                released = true;
            fired = new bool[cues.Count];
            Wrap();
        }

        private void Wrap()
        {
            MoveBack(Period);
            Debug.Log($"[Loop] Круг {iteration + 1}/{laps} (глюки {Tier}, сила {Strength:0.00}): назад на {Period:0} м", this);
            LoopIteration?.Invoke(iteration);
        }

        private void MoveBack(float meters)
        {
            var d = progress.GlobalDistance;
            var from = layout.EvaluateGlobal(d).position;
            var target = d - meters;
            if (progress is ITrackTeleport teleport)
                teleport.Teleport(target);
            else
                progress.PlaceAt(target);

            var shift = layout.EvaluateGlobal(target).position - from;
            var spawner = MutantSpawner.Instance;
            if (spawner == null)
                return;
            foreach (var mutant in spawner.Active)
                mutant.transform.position += shift;
        }

        private void Release()
        {
            Debug.Log($"[Loop] Петля отпустила после {iteration + 1} кругов", this);
            Cue("loop_release", null);
            Clear();
            LoopReleased?.Invoke();
        }

        private void Abort(string reason)
        {
            if (loop == null)
                return;
            Debug.Log($"[Loop] Петля сброшена: {reason}", this);
            Clear();
        }

        private void Clear()
        {
            StopAllCoroutines();
            GlitchKit.RestoreAll(this);
            RestoreLamps();
            DropGhost();
            StopDrift();
            loop = null;
            iteration = 0;
            released = false;
            collected = false;
        }

        private void TryCollect()
        {
            RestoreLamps();
            lampGroups.Clear();
            props.Clear();
            var scene = SceneManager.GetSceneByName(loop.scene);
            if (!scene.isLoaded)
                return;

            collected = true;
            var index = layout.IndexOfScene(loop.scene);
            var zoneStart = ZoneStart;
            var zoneEnd = ZoneEnd;
            var hint = (zoneStart + zoneEnd) * 0.5f;
            var window = (zoneEnd - zoneStart) * 0.5f + 20f;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light.type != LightType.Point)
                        continue;
                    var s = layout.ProjectGlobal(index, light.transform.position, out var lateral, hint, window);
                    if (s < zoneStart - 0.5f || s > zoneEnd + 0.5f || Mathf.Abs(lateral) > 4f)
                        continue;
                    var phase = Mathf.Round(Mathf.Repeat(s - loop.distance, Period) * 2f) * 0.5f;
                    var group = lampGroups.Find(g => Mathf.Abs(Mathf.DeltaAngle(g.phase / Period * 360f, phase / Period * 360f)) < 1f);
                    if (group == null)
                    {
                        group = new LampGroup { phase = phase };
                        lampGroups.Add(group);
                    }

                    var glow = light.GetComponentInParent<Renderer>();
                    var emission = glow != null && glow.sharedMaterial != null && glow.sharedMaterial.HasProperty(EmissionColor)
                        ? glow.sharedMaterial.GetColor(EmissionColor)
                        : Color.black;
                    group.lamps.Add(new Lamp { light = light, glow = glow, color = light.color, intensity = light.intensity, emission = emission });
                }

                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Glitch_"))
                        continue;
                    var at = t.name.IndexOf('@');
                    var key = at < 0 ? t.name : t.name.Substring(0, at);
                    var layer = at < 0 ? 0 : int.Parse(t.name.Substring(at + 1));
                    if (!props.TryGetValue(key, out var prop))
                    {
                        prop = new Prop();
                        props[key] = prop;
                    }

                    prop.layers[layer] = t;
                }
            }

            lampGroups.Sort((a, b) => a.phase.CompareTo(b.phase));
        }

        private void BuildCues()
        {
            cues.Clear();

            cues.Add(new PassCue(1, 9f, s => FlickerAhead(12f, 0.25f + 0.2f * s)));
            cues.Add(new PassCue(1, 21f, s => Misplaced("loop_1_knock", AudioManager.Click, 7f, -1.8f, 0.55f, s)));
            cues.Add(new PassCue(1, 33f, s => FlickerAhead(9f, 0.15f + 0.15f * s)));
            cues.Add(new PassCue(1, 44f, s => Misplaced("loop_1_hum", AudioManager.Static, 9f, 2.2f, 0.3f, s)));

            cues.Add(new PassCue(2, 4f, s =>
            {
                Swap(Bench, Crate);
                Rotate(Sign, Quaternion.Euler(0f, 0f, 9f));
                Pulse(0.6f, 1f, s);
                Shake(s);
                Cue("loop_2_swap", Main(Bench), AudioManager.Glitch, 0.5f * s);
            }));
            cues.Add(new PassCue(2, 10f, s => TintLamps(Color.Lerp(Color.white, sickLight, Mathf.Clamp01(s * 1.3f)), 6f)));
            cues.Add(new PassCue(2, 14f, s =>
            {
                Shift(Figure, Forward * FigureFar, 0f);
                Shadow(Figure);
                Visible(Figure, true);
                Cue("loop_2_shadow", Main(Figure), AudioManager.Static, 0.35f * s, 0.8f);
            }));
            cues.Add(new PassCue(2, 20f, s =>
            {
                SignRow(1);
                Mirror(Sign);
                Echo(20f, 37f);
                Pulse(0.55f, 0.9f, s);
            }));
            cues.Add(new PassCue(2, 28f, s =>
            {
                Swap(Barrel, Crate);
                Cue("loop_2_swap2", Main(Barrel), AudioManager.Glitch, 0.4f * s, 0.9f);
            }));
            cues.Add(new PassCue(2, 42f, s =>
            {
                Visible(Figure, false);
                Pulse(0.8f, 1.2f, s);
                Shake(s);
                Cue("loop_2_vanish", Main(Figure), AudioManager.Glitch, 0.7f * s, 0.85f);
            }));

            cues.Add(new PassCue(3, 2f, s =>
            {
                Visible(Figure, true);
                Shift(Figure, -Forward * 36f, 4.5f);
                TintLamps(dreadLight, 6f);
                Tear(1.2f, s);
                Shake(s);
                StartDrift(s);
                Cue("loop_3_rush", Main(Figure), AudioManager.Growl, 0.7f * s, 0.7f);
            }));
            cues.Add(new PassCue(3, 8f, s =>
            {
                SpawnGhost();
                Pulse(0.8f, 1.5f, s);
                Cue("loop_3_double", ghost != null ? ghost.transform : null, AudioManager.Static, 0.5f * s, 0.6f);
            }));
            cues.Add(new PassCue(3, 14f, s =>
            {
                Ceiling(Bench);
                Float(Crate, 1.4f, 7f);
                Tear(0.9f, s);
                Cue("loop_3_float", Main(Crate), AudioManager.Glitch, 0.6f * s, 0.75f);
            }));
            cues.Add(new PassCue(3, 20f, s => WaveLamps(0.7f * Mathf.Clamp01(s), 2.6f)));
            cues.Add(new PassCue(3, 28f, s =>
            {
                Tear(1.6f, s);
                Shake(s);
            }));
            cues.Add(new PassCue(3, 40f, s =>
            {
                SignRow(2);
                DropGhost();
                Tear(2.2f, s);
                Shake(s);
                Cue("loop_3_scream", null, AudioManager.Growl, 0.9f * s, 0.55f);
            }));
        }

        private void RunCues(float phase)
        {
            var tier = Tier;
            var strength = Strength;
            for (var i = 0; i < cues.Count && i < fired.Length; i++)
            {
                if (fired[i] || cues[i].tier != tier || phase < cues[i].at)
                    continue;
                fired[i] = true;
                try
                {
                    cues[i].action(strength);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                }
            }
        }

        private int TierOf(int lap)
        {
            if (laps <= 1)
                return 3;
            return Mathf.Clamp(1 + Mathf.RoundToInt(lap * 2f / (laps - 1)), 1, 3);
        }

        private float StrengthOf(int lap)
        {
            var value = lapStrength != null && lapStrength.Length > 0 ? lapStrength[Mathf.Clamp(lap, 0, lapStrength.Length - 1)] : 1f;
            return Mathf.Clamp01(value) * glitchScale;
        }

        private float Phase => progress.GlobalDistance - loop.distance;

        private Vector3 Eye
        {
            get
            {
                var camera = Camera.main;
                return camera != null ? camera.transform.position : layout.EvaluateGlobal(progress.GlobalDistance).position + Vector3.up * 1.6f;
            }
        }

        private static void Pulse(float amount, float seconds, float strength) => GlitchLook.Pulse(amount * strength, seconds);

        private void Tear(float seconds, float strength)
        {
            GlitchLook.Tear(strength, seconds);
            Play(AudioManager.Glitch, Eye, 0.8f * strength, UnityEngine.Random.Range(0.7f, 1.3f));
        }

        private void Shake(float strength)
        {
            if (capsuleShake && strength >= shakeFrom)
                CutsceneEvents.RaisePlatformTilt("loop");
        }

        private void FlickerAhead(float meters, float seconds)
        {
            if (lampGroups.Count == 0)
                return;
            var want = Mathf.Repeat(Phase + meters, Period);
            LampGroup best = null;
            var bestGap = float.MaxValue;
            foreach (var group in lampGroups)
            {
                var gap = Mathf.Abs(Mathf.DeltaAngle(group.phase / Period * 360f, want / Period * 360f));
                if (gap >= bestGap)
                    continue;
                bestGap = gap;
                best = group;
            }

            foreach (var lamp in best.lamps)
                GlitchKit.Flicker(this, lamp.light, lamp.glow, seconds, 18f, 0.6f);
            SoundCue?.Invoke("loop_1_flicker", Eye);
        }

        private void Misplaced(string id, string sound, float behind, float side, float volume, float strength)
        {
            var forward = layout.EvaluateGlobal(progress.GlobalDistance).FlatForward;
            var right = Vector3.Cross(Vector3.up, forward);
            var position = Eye - forward * behind + right * side;
            Play(sound, position, volume * Mathf.Lerp(0.5f, 1f, strength), 1f);
            SoundCue?.Invoke(id, position);
        }

        private static void Play(string id, Vector3 position, float volume, float pitch)
        {
            if (volume > 0.01f)
                AudioManager.PlayAt(id, position, Mathf.Clamp01(volume), pitch);
        }

        private void Shadow(string name)
        {
            foreach (var t in Copies(name))
            {
                foreach (var renderer in t.GetComponentsInChildren<Renderer>(true))
                    GlitchKit.PropertyBlock(this, renderer, b => b.SetColor(BaseColor, new Color(0.015f, 0.015f, 0.02f)));
            }
        }

        private void StartDrift(float strength)
        {
            var clip = AudioManager.ClipFor(driftSound);
            if (clip == null)
                return;
            if (drift == null)
            {
                var go = new GameObject("Loop_DriftSound");
                go.transform.SetParent(transform, false);
                drift = go.AddComponent<AudioSource>();
                drift.playOnAwake = false;
                drift.loop = true;
                drift.spatialBlend = 1f;
                drift.rolloffMode = AudioRolloffMode.Linear;
                drift.minDistance = 2f;
                drift.maxDistance = 30f;
            }

            drift.clip = clip;
            driftLevel = Mathf.Clamp01(strength);
            driftTime = 0f;
            drift.volume = 0f;
            drift.Play();
            SoundCue?.Invoke("loop_3_drift", Eye);
        }

        private void UpdateDrift()
        {
            if (drift == null || !drift.isPlaying)
                return;
            driftTime += Time.deltaTime;
            var forward = layout.EvaluateGlobal(progress.GlobalDistance).FlatForward;
            var right = Vector3.Cross(Vector3.up, forward);
            var angle = driftTime * 0.9f;
            drift.transform.position = Eye + (forward * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * 4f;
            drift.pitch = 1f + driftLevel * (0.35f * (Mathf.PerlinNoise(driftTime * 0.45f, 3.1f) * 2f - 1f) + 0.12f * Mathf.Sin(driftTime * 1.7f));
            drift.volume = Mathf.Clamp01(driftTime / 3f) * 0.55f * driftLevel * AudioManager.Trim(driftSound) * AudioManager.EffectsMaster;
        }

        private void StopDrift()
        {
            if (drift != null)
                drift.Stop();
        }

        private Vector3 Forward => layout.EvaluateGlobal(loop.distance).FlatForward;

        private Vector3 Right => Vector3.Cross(Vector3.up, Forward);

        private Transform Main(string name) => props.TryGetValue(name, out var p) ? p.Main : null;

        private IEnumerable<Transform> Copies(string name)
        {
            if (!props.TryGetValue(name, out var p))
                yield break;
            foreach (var t in p.layers.Values)
                yield return t;
        }

        private void Swap(string a, string b)
        {
            if (!props.TryGetValue(a, out var pa) || !props.TryGetValue(b, out var pb))
                return;
            foreach (var pair in pa.layers)
            {
                if (pb.layers.TryGetValue(pair.Key, out var other))
                    GlitchKit.Swap(this, pair.Value, other);
            }
        }

        private void Shift(string name, Vector3 offset, float duration)
        {
            foreach (var t in Copies(name))
                GlitchKit.Shift(this, t, offset, duration);
        }

        private void Rotate(string name, Quaternion delta)
        {
            foreach (var t in Copies(name))
                GlitchKit.Rotate(this, t, delta);
        }

        private void Visible(string name, bool visible)
        {
            foreach (var t in Copies(name))
                GlitchKit.SetVisible(this, t.gameObject, visible);
        }

        private void SignRow(int row)
        {
            var st = new Vector4(1f, 1f / SignRows, 0f, (SignRows - 1 - row) / (float)SignRows);
            foreach (var t in Copies(Sign))
            {
                foreach (var renderer in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.name == SignFaceName)
                        GlitchKit.PropertyBlock(this, renderer, b => b.SetVector(BaseMapSt, st));
                }
            }
        }

        private void Echo(float playerPhase, float atPhase)
        {
            if (loop == null)
                return;
            var origin = layout.EvaluateGlobal(loop.distance).position;
            Transform best = null;
            var bestPhase = float.NegativeInfinity;
            foreach (var name in new[] { Bench, Crate, Barrel })
            {
                var t = Main(name);
                if (t == null)
                    continue;
                var phase = Vector3.Dot(t.position - origin, Forward);
                if (phase < playerPhase - 1.5f && phase > bestPhase)
                {
                    best = t;
                    bestPhase = phase;
                }
            }

            if (best == null)
                return;
            GlitchKit.Spawn(this, best.gameObject, best.position + Forward * (atPhase - bestPhase), best.rotation);
            Cue("loop_2_echo", best);
        }

        private void Mirror(string name)
        {
            foreach (var t in Copies(name))
                GlitchKit.Scale(this, t, new Vector3(-1f, 1f, 1f));
        }

        private void Float(string name, float height, float seconds)
        {
            var axis = (Vector3.up + Right * 0.35f).normalized;
            foreach (var t in Copies(name))
            {
                GlitchKit.Shift(this, t, Vector3.up * height, seconds);
                GlitchKit.Spin(this, t, axis, 14f);
            }
        }

        private void Ceiling(string name)
        {
            var main = Main(name);
            if (main == null)
                return;
            var rise = Physics.Raycast(main.position + Vector3.up * 1.2f, Vector3.up, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y - main.position.y
                : 4.6f;
            foreach (var t in Copies(name))
            {
                GlitchKit.Rotate(this, t, Quaternion.Euler(0f, 0f, 180f));
                GlitchKit.Shift(this, t, Vector3.up * rise);
            }
        }

        private void TintLamps(Color color, float seconds)
        {
            tintTarget = color;
            tintSpeed = 1f / Mathf.Max(0.05f, seconds);
            lampsDirty = true;
        }

        private void WaveLamps(float amount, float speed)
        {
            waveTarget = Mathf.Clamp(amount, 0f, 0.8f);
            waveSpeed = speed;
            lampsDirty = true;
        }

        private void UpdateLamps()
        {
            if (!lampsDirty)
                return;
            tint = MoveTowards(tint, tintTarget, tintSpeed * Time.deltaTime);
            wave = Mathf.MoveTowards(wave, waveTarget, 0.3f * Time.deltaTime);
            lampBlock ??= new MaterialPropertyBlock();
            foreach (var group in lampGroups)
            {
                var pulse = 1f - wave * 0.5f * (1f + Mathf.Sin((group.phase / Period * 2f - Time.time * waveSpeed * 0.5f) * Mathf.PI * 2f));
                foreach (var lamp in group.lamps)
                {
                    if (lamp.light != null)
                    {
                        lamp.light.color = lamp.color * tint;
                        lamp.light.intensity = lamp.intensity * pulse;
                    }

                    if (lamp.glow == null)
                        continue;
                    lampBlock.Clear();
                    lampBlock.SetColor(EmissionColor, lamp.emission * tint * pulse);
                    lamp.glow.SetPropertyBlock(lampBlock);
                }
            }
        }

        private void RestoreLamps()
        {
            foreach (var group in lampGroups)
            {
                foreach (var lamp in group.lamps)
                {
                    if (lamp.light != null)
                    {
                        lamp.light.color = lamp.color;
                        lamp.light.intensity = lamp.intensity;
                    }

                    if (lamp.glow != null)
                        lamp.glow.SetPropertyBlock(null);
                }
            }

            tint = tintTarget = Color.white;
            wave = waveTarget = 0f;
            lampsDirty = false;
        }

        private static Color MoveTowards(Color from, Color to, float step) => new Color(
            Mathf.MoveTowards(from.r, to.r, step),
            Mathf.MoveTowards(from.g, to.g, step),
            Mathf.MoveTowards(from.b, to.b, step),
            1f);

        private void SpawnGhost()
        {
            if (ghost != null || !(progress is Component vehicle))
                return;
            var source = vehicle.transform;
            ghost = new GameObject("Glitch_GhostDraisine");
            SceneManager.MoveGameObjectToScene(ghost, gameObject.scene);
            var inverse = Quaternion.Inverse(source.rotation);
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null)
                    continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;
                var part = new GameObject(renderer.name);
                part.transform.SetParent(ghost.transform, false);
                part.transform.localPosition = inverse * (renderer.transform.position - source.position);
                part.transform.localRotation = inverse * renderer.transform.rotation;
                part.transform.localScale = renderer.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = part.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = renderer.shadowCastingMode;
            }

            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(ghost.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 1.4f, -0.6f);
            lamp.type = LightType.Point;
            lamp.range = 6f;
            lamp.intensity = 2.5f;
            lamp.color = dreadLight;
            lamp.shadows = LightShadows.None;
            LateUpdate();
        }

        private void DropGhost()
        {
            if (ghost != null)
                Destroy(ghost);
            ghost = null;
        }

        private void Cue(string id, Transform at, string sound = null, float volume = 0.6f, float pitch = 1f)
        {
            var position = at != null ? at.position : Eye;
            if (!string.IsNullOrEmpty(sound))
                Play(sound, position, volume, pitch * (Tier >= 3 ? UnityEngine.Random.Range(0.85f, 1.15f) : 1f));
            SoundCue?.Invoke(id, position);
        }

        private void OnGUI()
        {
            if (!showHint || !OperatorOverlay.Visible || loop == null || progress == null)
                return;
            hintStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 5, 5) };
            var phase = progress.GlobalDistance - loop.distance;
            var text = $"Петля метро: круг {iteration + 1} из {laps}, глюки {Tier} ({Strength:0.00}) · {Mathf.Clamp(phase, 0f, Period):0} / {Period:0} м\n" +
                       (released ? "Последний круг — в конце отпустит" : "В конце участка вернёт в начало");
            GUI.Box(new Rect(Screen.width - 330f, 254f, 320f, 42f), text, hintStyle);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SoundCue = null;
    }
}

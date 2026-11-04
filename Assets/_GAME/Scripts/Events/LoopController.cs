using System;
using System.Collections.Generic;
using UnityEngine;
using Vesper.Debugging;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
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

        [SerializeField] private LevelLayout layout;
        [Tooltip("Сколько раз модуль повторяется, прежде чем отпустить")]
        [SerializeField, Min(0)] private int repeats = 3;
        [Tooltip("За сколько метров до конца петли переносить дрезину назад")]
        [SerializeField, Min(0.1f)] private float wrapMargin = 0.6f;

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
            public readonly int pass;
            public readonly float at;
            public readonly Action action;

            public PassCue(int pass, float at, Action action)
            {
                this.pass = pass;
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

        public static LoopController Instance { get; private set; }

        public static event Action<string, Vector3> SoundCue;
        public event Action<int> LoopIteration;
        public event Action LoopEntered;
        public event Action LoopReleased;

        public int Iteration => iteration;
        public int Repeats => repeats;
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

            progress = director.Progress;
            director.Subscribe(TrackEventKind.Loop, Enter, Exit);
            director.Jumped += _ => Abort("прыжок по событиям");
            BuildCues();
        }

        private void OnDisable() => AtmosphereApplier.SetFogMultiplier(this, 1f);

        private float Period => loop != null ? Mathf.Max(1f, loop.End - loop.distance) : layout.metroLoopLength;

        private float ZoneStart => loop.distance - (layout.metroLoopStart - layout.MetroLoopZoneStart);

        private float ZoneEnd => loop.End + (layout.MetroLoopZoneEnd - layout.MetroLoopEnd);

        private void Enter(TrackEvent e)
        {
            if (loop != null)
                return;
            loop = e;
            iteration = 0;
            released = repeats == 0;
            collected = false;
            fired = new bool[cues.Count];
            TryCollect();
            Debug.Log($"[Loop] Вход в петлю: групп ламп {lampGroups.Count}, предметов {props.Count}, повторов {repeats}", this);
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
            if (iteration >= repeats)
                released = true;
            Wrap();
        }

        private void Wrap()
        {
            MoveBack(Period);
            Debug.Log($"[Loop] Повтор {iteration}/{repeats}: назад на {Period:0} м", this);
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
            Debug.Log($"[Loop] Петля отпустила после {iteration} повторов", this);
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

            cues.Add(new PassCue(1, 6f, () =>
            {
                Swap(Bench, Crate);
                Rotate(Sign, Quaternion.Euler(0f, 0f, 9f));
                GlitchLook.Pulse(0.35f, 0.8f);
                Cue("loop_1_hum", Main(Bench));
            }));
            cues.Add(new PassCue(1, 18f, () => TintLamps(Color.Lerp(Color.white, sickLight, 0.55f), 6f)));
            cues.Add(new PassCue(1, 30f, () =>
            {
                Mirror(Sign);
                Cue("loop_1_mirror", Main(Sign));
            }));

            cues.Add(new PassCue(2, 4f, () =>
            {
                SignRow(1);
                Visible(Figure, true);
                Shift(Barrel, -Right * 0.7f, 1.5f);
                GlitchLook.Pulse(0.45f, 1f);
                Cue("loop_2_whisper", Main(Figure));
            }));
            cues.Add(new PassCue(2, 10f, () =>
            {
                TintLamps(sickLight, 5f);
                Float(Crate, 1.4f, 7f);
                Cue("loop_2_float", Main(Crate));
            }));
            cues.Add(new PassCue(2, 16f, () => Echo(16f, 37f)));
            cues.Add(new PassCue(2, 22f, () => WaveLamps(0.45f, 1.6f)));
            cues.Add(new PassCue(2, 34f, () =>
            {
                Ceiling(Bench);
                GlitchLook.Pulse(0.5f, 1.2f);
                Cue("loop_2_ceiling", Main(Bench));
            }));

            cues.Add(new PassCue(3, 2f, () =>
            {
                Shift(Figure, -Forward * 36f, 4.5f);
                TintLamps(dreadLight, 8f);
                Cue("loop_3_rush", Main(Figure));
            }));
            cues.Add(new PassCue(3, 8f, () =>
            {
                SpawnGhost();
                GlitchLook.Pulse(0.6f, 1.5f);
                Cue("loop_3_double", ghost != null ? ghost.transform : null);
            }));
            cues.Add(new PassCue(3, 20f, () => WaveLamps(0.7f, 2.6f)));
            cues.Add(new PassCue(3, 40f, () =>
            {
                SignRow(2);
                DropGhost();
                GlitchLook.Pulse(0.8f, 1.6f);
                Cue("loop_3_scream", null);
            }));
        }

        private void RunCues(float phase)
        {
            for (var i = 0; i < cues.Count && i < fired.Length; i++)
            {
                if (fired[i] || cues[i].pass != iteration || phase < cues[i].at)
                    continue;
                fired[i] = true;
                try
                {
                    cues[i].action();
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                }
            }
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

        private void Cue(string id, Transform at)
        {
            var position = at != null ? at.position : layout.EvaluateGlobal(progress.GlobalDistance).position;
            SoundCue?.Invoke(id, position);
        }

        private void OnGUI()
        {
            if (!showHint || !OperatorOverlay.Visible || loop == null || progress == null)
                return;
            hintStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 5, 5) };
            var phase = progress.GlobalDistance - loop.distance;
            var text = $"Петля метро: проход {iteration} из {repeats} · {Mathf.Clamp(phase, 0f, Period):0} / {Period:0} м\n" +
                       (released ? "Последний проход — в конце отпустит" : "В конце модуля перенесёт назад");
            GUI.Box(new Rect(Screen.width - 330f, 254f, 320f, 42f), text, hintStyle);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SoundCue = null;
    }
}

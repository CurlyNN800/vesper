using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
using Vesper.Enemies;
using Vesper.Glitch;
using Vesper.Level;

namespace Vesper.Events
{
    // Петля метро. Модуль (metroLoopStart … +metroLoopLength) и полосы по краям (guard) собраны так, что всё в них
    // повторяется с периодом длины модуля. У конца модуля дрезину переносят ровно на длину модуля назад —
    // вокруг игрока в этот момент та же картинка, шва не видно. После repeats переносов петля отпускает.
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

        [SerializeField] private LevelLayout layout;
        [Tooltip("Сколько раз модуль повторяется, прежде чем отпустить")]
        [SerializeField, Min(0)] private int repeats = 3;
        [Tooltip("За сколько метров до конца петли переносить дрезину назад")]
        [SerializeField, Min(0.1f)] private float wrapMargin = 0.6f;
        [SerializeField] private bool blinkOnLastWrap = true;

        [Header("Глюки")]
        [Tooltip("Туман на каждом проходе: [0] — первый проезд, [1] — после первого переноса и т.д. Уже на первом проезде чуть гуще: " +
                 "дальний конец тоннеля (ворота) не должен просматриваться ни до, ни после переноса.")]
        [SerializeField] private float[] fogPerPass = { 1.25f, 1.4f, 1.7f, 2.1f };
        [Tooltip("Скорость, с которой туман догоняет нужную густоту, множитель в секунду")]
        [SerializeField, Min(0.01f)] private float fogResponse = 0.35f;
        [Tooltip("На сколько метров «отматывает» дрезину рывок мира")]
        [SerializeField, Min(0f)] private float stutterRewind = 1.2f;
        [SerializeField] private bool showHint = true;

        private sealed class Prop
        {
            public readonly Dictionary<int, Transform> layers = new Dictionary<int, Transform>();

            public Transform Main => layers.TryGetValue(0, out var t) ? t : null;
        }

        private sealed class LampGroup
        {
            public float phase;
            public readonly List<(Light light, Renderer glow)> lamps = new List<(Light, Renderer)>();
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
        private readonly List<GlitchHandle> flickers = new List<GlitchHandle>();
        private readonly List<PassCue> cues = new List<PassCue>();
        private bool[] fired = Array.Empty<bool>();
        private TrackEvent loop;
        private ITrackProgress progress;
        private int iteration;
        private bool released;
        private bool wrapping;
        private bool collected;
        private float fog = 1f;
        private GlitchHandle echo;
        private GUIStyle hintStyle;

        public static event Action<string, Vector3> SoundCue;
        public event Action<int> LoopIteration;
        public event Action LoopEntered;
        public event Action LoopReleased;

        public int Iteration => iteration;
        public int Repeats => repeats;
        public bool InLoop => loop != null;
        public bool Released => released;

        public void Setup(LevelLayout trackLayout) => layout = trackLayout;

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
            wrapping = false;
            collected = false;
            fired = new bool[cues.Count];
            TryCollect();
            Debug.Log($"[Loop] Вход в петлю: групп ламп {lampGroups.Count}, предметов {props.Count}, повторов {repeats}", this);
            LoopEntered?.Invoke();
        }

        // Выход по EventDirector бывает и при переносе назад (дистанция < начала) — его игнорируем.
        private void Exit(TrackEvent e)
        {
            if (loop == null || wrapping || !released || progress.GlobalDistance < loop.End)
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

            var d = progress.GlobalDistance;
            if (d < ZoneStart - 30f || d > ZoneEnd + 30f)
            {
                Abort("дрезина ушла из петли");
                return;
            }

            BlendFog(fogPerPass.Length > 0 ? fogPerPass[Mathf.Clamp(iteration, 0, fogPerPass.Length - 1)] : 1f);
            if (wrapping)
                return;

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
                // Сценарий нового прохода начнётся со следующего кадра, уже от новой дистанции.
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

        private void BeginWrap()
        {
            iteration++;
            if (iteration >= repeats)
                released = true;

            var controller = TimeOfDayController.Instance;
            if (blinkOnLastWrap && released && controller != null)
            {
                wrapping = true;
                controller.Blink(() =>
                {
                    if (loop == null)
                        return;
                    Wrap();
                    OnLastPassDark();
                    wrapping = false;
                }, 0.12f, 0.15f, 0.5f);
                return;
            }

            Wrap();
            if (released)
                OnLastPassDark();
        }

        private void Wrap()
        {
            MoveBack(Period);
            Debug.Log($"[Loop] Повтор {iteration}/{repeats}: назад на {Period:0} м", this);
            LoopIteration?.Invoke(iteration);
        }

        // Перенос дрезины назад по пути; мутанты рядом переносятся вместе с ней.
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
            flickers.Clear();
            echo = null;
            loop = null;
            iteration = 0;
            released = false;
            wrapping = false;
            collected = false;
        }

        private void TryCollect()
        {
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

                    group.lamps.Add((light, light.GetComponentInParent<Renderer>()));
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

        // Сценарий проходов: (проход, метров от начала модуля, действие). Проход 1 — после первого переноса.
        private void BuildCues()
        {
            cues.Clear();

            cues.Add(new PassCue(1, 5f, () => StartCoroutine(Stutter(1, 0.14f, 0f, () =>
            {
                Swap(Bench, Crate);
                Rotate(Sign, Quaternion.Euler(0f, 0f, 9f));
                Cue("loop_1_hum", Main(Bench));
            }))));
            cues.Add(new PassCue(1, 24f, () => StartCoroutine(Die(lampGroups.Count - 1, 1.6f))));

            cues.Add(new PassCue(2, 4f, () => StartCoroutine(Stutter(1, 0.18f, 0f, () =>
            {
                SignRow(1);
                Visible(Figure, true);
                Shift(Barrel, -Right * 0.7f, 1.5f);
                Cue("loop_2_whisper", Main(Figure));
            }))));
            cues.Add(new PassCue(2, 16f, () => Echo(16f, 37f)));
            cues.Add(new PassCue(2, 20f, () => FlickerGroup(0, 3f, 0.85f)));
            cues.Add(new PassCue(2, 31f, () => StartCoroutine(Stutter(1, 0.1f, stutterRewind, null))));
            cues.Add(new PassCue(2, 44f, () => StartCoroutine(Die(lampGroups.Count - 2, 1.4f))));

            cues.Add(new PassCue(3, 2f, () =>
            {
                Shift(Figure, -Forward * 36f, 4.5f);
                Cue("loop_3_rush", Main(Figure));
            }));
            cues.Add(new PassCue(3, 22f, () => StartCoroutine(Stutter(2, 0.12f, stutterRewind * 0.8f, null))));
            cues.Add(new PassCue(3, 40f, () => Cue("loop_3_scream", null)));
        }

        // Последний проход начинается в темноте моргания: почти весь свет гаснет, табличка меняется.
        private void OnLastPassDark()
        {
            echo?.Restore();
            echo = null;
            foreach (var handle in flickers)
                handle.Restore();
            flickers.Clear();

            for (var i = 1; i < lampGroups.Count; i++)
                GroupOff(i);
            FlickerGroup(0, 7f, 0.4f);
            SignRow(2);
            Cue("loop_3_dark", null);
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

        // Табличка — атлас из SignRows строк, строка 0 сверху.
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

        // «То же самое впереди»: копия последнего проеханного предмета появляется в тёмном месте дальше по ходу.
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
            echo = GlitchKit.Spawn(this, best.gameObject, best.position + Forward * (atPhase - bestPhase), best.rotation);
            Cue("loop_2_echo", best);
        }

        private IEnumerator Die(int group, float flickerSeconds)
        {
            if (group < 0 || group >= lampGroups.Count)
                yield break;
            var dying = new List<GlitchHandle>();
            foreach (var (light, glow) in lampGroups[group].lamps)
                dying.Add(GlitchKit.Flicker(this, light, glow, flickerSeconds + 1f, 9f, 0.5f));
            Cue("loop_lamp_dies", lampGroups[group].lamps.Count > 0 ? lampGroups[group].lamps[0].light.transform : null);
            yield return new WaitForSeconds(flickerSeconds);
            // Сначала остановить мигание — иначе оно, закончившись, снова включит лампу.
            foreach (var handle in dying)
                handle.Restore();
            GroupOff(group);
        }

        private void GroupOff(int group)
        {
            if (group < 0 || group >= lampGroups.Count)
                return;
            foreach (var (light, glow) in lampGroups[group].lamps)
                GlitchKit.LightOff(this, light, glow);
        }

        private void FlickerGroup(int group, float rate, float onChance)
        {
            if (group < 0 || group >= lampGroups.Count)
                return;
            foreach (var (light, glow) in lampGroups[group].lamps)
                flickers.Add(GlitchKit.Flicker(this, light, glow, 0f, rate, onChance));
        }

        // Рывок мира: весь свет петли гаснет на мгновение, в темноте что-то меняется, дрезину чуть отматывает назад.
        private IEnumerator Stutter(int count, float dark, float rewind, Action whileDark)
        {
            for (var i = 0; i < count && loop != null; i++)
            {
                var states = new List<(Light light, Renderer glow, bool lightOn, bool glowOn)>();
                foreach (var group in lampGroups)
                {
                    foreach (var (light, glow) in group.lamps)
                    {
                        states.Add((light, glow, light != null && light.enabled, glow != null && glow.enabled));
                        if (light != null)
                            light.enabled = false;
                        if (glow != null)
                            glow.enabled = false;
                    }
                }

                if (i == 0)
                    whileDark?.Invoke();
                if (rewind > 0f && !wrapping)
                    MoveBack(rewind);
                Cue("loop_stutter", null);
                yield return new WaitForSeconds(dark);

                foreach (var (light, glow, lightOn, glowOn) in states)
                {
                    if (light != null)
                        light.enabled = lightOn;
                    if (glow != null)
                        glow.enabled = glowOn;
                }

                if (i + 1 < count)
                    yield return new WaitForSeconds(0.22f);
            }
        }

        private void Cue(string id, Transform at)
        {
            var position = at != null ? at.position : layout.EvaluateGlobal(progress.GlobalDistance).position;
            SoundCue?.Invoke(id, position);
        }

        private void OnGUI()
        {
            if (!showHint || loop == null || progress == null)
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

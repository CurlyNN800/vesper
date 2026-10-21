using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
using Vesper.Enemies;
using Vesper.Glitch;
using Vesper.Level;

namespace Vesper.Events
{
    [DefaultExecutionOrder(-30)]
    public class LoopController : MonoBehaviour
    {
        [SerializeField] private LevelLayout layout;
        [Tooltip("Сколько раз модуль повторяется, прежде чем отпустить")]
        [SerializeField, Min(0)] private int repeats = 3;
        [Tooltip("За сколько метров до конца петли переносить дрезину назад")]
        [SerializeField, Min(0.1f)] private float wrapMargin = 0.6f;
        [SerializeField] private bool blinkOnLastWrap = true;

        private readonly List<(Light light, Renderer glow)> lamps = new List<(Light, Renderer)>();
        private readonly Dictionary<string, Transform> props = new Dictionary<string, Transform>();
        private TrackEvent loop;
        private ITrackProgress progress;
        private int iteration;
        private bool released;
        private bool wrapping;

        public static event Action<string, Vector3> SoundCue;
        public event Action<int> LoopIteration;
        public event Action LoopEntered;
        public event Action LoopReleased;

        public int Iteration => iteration;
        public bool InLoop => loop != null;

        public void Setup(LevelLayout trackLayout) => layout = trackLayout;

        private void Start()
        {
            var director = EventDirector.Instance;
            if (director == null)
            {
                enabled = false;
                return;
            }

            progress = director.Progress;
            director.Subscribe(TrackEventKind.Loop, Enter, Exit);
            director.Jumped += _ => Reset();
        }

        private void Enter(TrackEvent e)
        {
            if (loop != null)
                return;
            loop = e;
            iteration = 0;
            released = repeats == 0;
            Collect(e);
            Debug.Log($"[Loop] Вход в петлю: ламп {lamps.Count}, предметов {props.Count}, повторов {repeats}", this);
            LoopEntered?.Invoke();
        }

        private void Exit(TrackEvent e)
        {
            if (loop == null || wrapping || !released)
                return;
            Debug.Log($"[Loop] Петля отпустила после {iteration} повторов", this);
            Reset();
            LoopReleased?.Invoke();
        }

        private void Reset()
        {
            GlitchKit.RestoreAll(this);
            loop = null;
            iteration = 0;
            released = false;
        }

        private void Update()
        {
            if (loop == null || released || progress == null || wrapping)
                return;
            var d = progress.GlobalDistance;
            if (d < loop.End - wrapMargin)
                return;

            iteration++;
            if (iteration >= repeats)
                released = true;
            var controller = TimeOfDayController.Instance;
            if (blinkOnLastWrap && released && controller != null)
            {
                wrapping = true;
                controller.Blink(() =>
                {
                    Wrap();
                    wrapping = false;
                }, 0.12f, 0.15f, 0.5f);
            }
            else
            {
                Wrap();
            }
        }

        private void Wrap()
        {
            var length = loop.End - loop.distance;
            var d = progress.GlobalDistance;
            var from = layout.EvaluateGlobal(d).position;
            var target = d - length;
            if (progress is ITrackTeleport teleport)
                teleport.Teleport(target);
            else
                progress.PlaceAt(target);

            var shift = layout.EvaluateGlobal(target).position - from;
            var spawner = MutantSpawner.Instance;
            if (spawner != null)
            {
                foreach (var mutant in spawner.Active)
                    mutant.transform.position += shift;
            }

            ApplyGlitches(iteration);
            Debug.Log($"[Loop] Повтор {iteration}/{repeats}: назад на {length:0} м", this);
            LoopIteration?.Invoke(iteration);
        }

        private void Collect(TrackEvent e)
        {
            lamps.Clear();
            props.Clear();
            var scene = SceneManager.GetSceneByName(e.scene);
            if (!scene.isLoaded)
                return;
            var index = layout.IndexOfScene(e.scene);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light.type != LightType.Point)
                        continue;
                    var s = layout.ProjectGlobal(index, light.transform.position, out var lateral, e.distance, e.End - e.distance + 20f);
                    if (s < e.distance - 1f || s > e.End + 1f || Mathf.Abs(lateral) > 4f)
                        continue;
                    var glow = light.GetComponentInParent<Renderer>();
                    lamps.Add((light, glow));
                }

                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Glitch_"))
                        props[t.name] = t;
                }
            }

            lamps.Sort((a, b) => (b.light.transform.position - layout.EvaluateGlobal(e.distance).position).sqrMagnitude
                .CompareTo((a.light.transform.position - layout.EvaluateGlobal(e.distance).position).sqrMagnitude));
        }

        private Transform Prop(string name) => props.TryGetValue(name, out var t) ? t : null;

        private void Cue(string id, Transform at)
        {
            var position = at != null ? at.position : layout.EvaluateGlobal(progress.GlobalDistance).position;
            SoundCue?.Invoke(id, position);
        }

        private void ApplyGlitches(int step)
        {
            var forward = layout.EvaluateGlobal(loop.distance).FlatForward;
            switch (step)
            {
                case 1:
                    if (lamps.Count > 0)
                        GlitchKit.LightOff(this, lamps[0].light, lamps[0].glow);
                    for (var i = 1; i < lamps.Count; i++)
                        GlitchKit.Flicker(this, lamps[i].light, lamps[i].glow, 2.5f);
                    GlitchKit.Swap(this, Prop("Glitch_Bench"), Prop("Glitch_Crate"));
                    Cue("loop_1_hum", Prop("Glitch_Bench"));
                    break;
                case 2:
                    for (var i = 1; i < lamps.Count; i += 2)
                        GlitchKit.LightOff(this, lamps[i].light, lamps[i].glow);
                    for (var i = 2; i < lamps.Count; i += 2)
                        GlitchKit.Flicker(this, lamps[i].light, lamps[i].glow, 0f, 6f, 0.6f);
                    GlitchKit.SetVisible(this, Prop("Glitch_Figure")?.gameObject, true);
                    GlitchKit.Shift(this, Prop("Glitch_Barrel"), Vector3.Cross(Vector3.up, forward) * -1.1f, 1.5f);
                    GlitchKit.Shift(this, Prop("Glitch_Sign"), Vector3.Cross(Vector3.up, forward) * -4.9f);
                    Cue("loop_2_whisper", Prop("Glitch_Figure"));
                    break;
                default:
                    for (var i = 0; i < lamps.Count - 1; i++)
                        GlitchKit.LightOff(this, lamps[i].light, lamps[i].glow);
                    GlitchKit.Shift(this, Prop("Glitch_Figure"), -forward * 30f, 6f);
                    GlitchKit.Swap(this, Prop("Glitch_Barrel"), Prop("Glitch_Bench"));
                    Cue("loop_3_scream", Prop("Glitch_Figure"));
                    break;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SoundCue = null;
    }
}


using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Vesper.Enemies
{
    internal sealed class MutantAppearance : MonoBehaviour
    {
        private const string Worker = "Infected/InfectedWorker";
        private const string Guard = "Infected/InfectedGuard";
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static int nextVariant;

        private enum Pose { Idle, Walk, Run, Attack, Jump, Death }

        private readonly AnimationClip[] clips = new AnimationClip[6];
        private Animation legacy;
        private AnimationMixerPlayable mixer;
        private PlayableGraph graph;
        private readonly AnimationClipPlayable[] tracks = new AnimationClipPlayable[6];
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private Color shade;
        private float transition;
        private Pose current = (Pose)(-1);

        internal Transform GuardMarkAnchor { get; private set; }

        internal bool Install(Transform oldVisual)
        {
            bool worker = nextVariant++ % 2 == 0;
            const string mutant7 = "MonsterMutant7/";
            var resource = mutant7 + "Model";
            var prefab = Resources.Load<GameObject>(resource);
            var custom = prefab != null;
            if (custom)
            {
                foreach (Pose pose in Enum.GetValues(typeof(Pose)))
                    clips[(int)pose] = Resources.Load<AnimationClip>(mutant7 + pose);
            }
            else
            {
                resource = worker ? Worker : Guard;
                prefab = Resources.Load<GameObject>(resource);
                if (prefab == null)
                {
                    Debug.LogWarning("[Mutant] Модель не импортирована: " + resource, this);
                    return false;
                }

                BindClips(Resources.LoadAll<AnimationClip>(resource));
            }
            if (clips[(int)Pose.Idle] == null || clips[(int)Pose.Run] == null)
            {
                Debug.LogWarning("[Mutant] Не найдены клипы Idle и Run: " + resource, this);
                return false;
            }

            var model = Instantiate(prefab, transform, false);
            model.name = custom ? "Monster Mutant 7" : "Человекоподобный мутант";
            renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length == 0)
            {
                Destroy(model);
                return false;
            }

            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            var height = bounds.size.y;
            if (height < .01f)
            {
                Destroy(model);
                return false;
            }

            var center = transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            var scale = custom ? 1f : (worker ? 1.72f : 1.67f) / height;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = custom ? Vector3.zero : -center * scale;
            foreach (var renderer in oldVisual.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;

            foreach (var joint in model.GetComponentsInChildren<Transform>(true))
            {
                if (joint.name == "Torso" || joint.name == "Spine" || joint.name.EndsWith("_Spine2", StringComparison.OrdinalIgnoreCase) || joint.name == "Body")
                {
                    GuardMarkAnchor = joint;
                    if (joint.name != "Body")
                        break;
                }
            }

            shade = custom ? new Color(.86f, .85f, .81f) : worker ? new Color(.70f, .73f, .68f) : new Color(.68f, .70f, .69f);
            block = new MaterialPropertyBlock();
            SetHit(0f);
            if (clips[(int)Pose.Idle].legacy)
            {
                legacy = model.GetComponentInChildren<Animation>(true) ?? model.AddComponent<Animation>();
                legacy.playAutomatically = false;
                legacy.Stop();
                for (var i = 0; i < clips.Length; i++)
                {
                    if (clips[i] == null)
                        continue;
                    var name = ((Pose)i).ToString();
                    legacy.AddClip(clips[i], name);
                    legacy[name].wrapMode = i == (int)Pose.Death || i == (int)Pose.Jump ? WrapMode.ClampForever : WrapMode.Loop;
                }
            }
            else
            {
                var animator = model.GetComponentInChildren<Animator>(true) ?? model.AddComponent<Animator>();
                animator.applyRootMotion = false;
                graph = PlayableGraph.Create("VESPER Infected");
                mixer = AnimationMixerPlayable.Create(graph, clips.Length);
                var output = AnimationPlayableOutput.Create(graph, "Presentation", animator);
                output.SetSourcePlayable(mixer);
                for (var i = 0; i < clips.Length; i++)
                {
                    if (clips[i] == null)
                        continue;
                    tracks[i] = AnimationClipPlayable.Create(graph, clips[i]);
                    tracks[i].SetApplyFootIK(false);
                    graph.Connect(tracks[i], 0, mixer, i);
                    tracks[i].Pause();
                }
                graph.Play();
            }

            return true;
        }

        internal void ResetPose()
        {
            current = (Pose)(-1);
            SetHit(0f);
            UpdatePose(Mutant.State.Idle, 0f);
        }

        internal void UpdatePose(Mutant.State state, float speed)
        {
            var pose = state switch
            {
                Mutant.State.Dead => Pose.Death,
                Mutant.State.Leap => Pose.Jump,
                Mutant.State.Attack or Mutant.State.Cling => Pose.Attack,
                Mutant.State.Chase when speed > (current == Pose.Run ? 2.45f : 2.85f) => Pose.Run,
                Mutant.State.Chase when speed > .22f => Pose.Walk,
                _ => Pose.Idle
            };
            if (clips[(int)pose] == null)
                pose = Pose.Idle;
            var rate = pose == Pose.Run ? Mathf.Clamp(speed / 4.25f, .76f, 1.42f)
                : pose == Pose.Walk ? Mathf.Clamp(speed / 1.12f, .48f, 1.65f) : 1f;

            if (legacy != null)
            {
                var name = pose.ToString();
                if (pose != current)
                    legacy.CrossFade(name, .14f);
                legacy[name].speed = rate;
            }
            else if (graph.IsValid())
            {
                var track = tracks[(int)pose];
                if (pose != current)
                {
                    var stride = pose is Pose.Walk or Pose.Run;
                    var match = stride && current is Pose.Walk or Pose.Run;
                    var phase = match ? tracks[(int)current].GetTime() / clips[(int)current].length % 1d : 0d;
                    track.SetTime(phase * clips[(int)pose].length);
                    track.Play();
                    transition = (int)current < 0 ? 0f : stride ? .19f : .10f;
                }
                var blend = transition <= 0f ? 1f : Mathf.Clamp01(Time.deltaTime / transition);
                transition = Mathf.Max(0f, transition - Time.deltaTime);
                for (var i = 0; i < tracks.Length; i++)
                {
                    if (!tracks[i].IsValid())
                        continue;
                    var weight = Mathf.Lerp(mixer.GetInputWeight(i), i == (int)pose ? 1f : 0f, blend);
                    mixer.SetInputWeight(i, weight);
                    if (weight == 0f && i != (int)pose)
                        tracks[i].Pause();
                }
                var elapsed = track.GetTime();
                var duration = clips[(int)pose].length;
                if (elapsed >= duration && duration > .01f)
                {
                    if (pose == Pose.Death || pose == Pose.Jump)
                    {
                        track.SetTime(Math.Max(0, duration - .015f));
                        track.Pause();
                    }
                    else
                    {
                        track.SetTime(elapsed % duration);
                    }
                }
                track.SetSpeed(rate);
            }
            current = pose;
        }

        internal void SetHit(float flash)
        {
            if (block == null)
                return;
            var color = Color.Lerp(shade, new Color(.95f, .47f, .43f), Mathf.Clamp01(flash) * .68f);
            block.SetColor(ColorId, color);
            block.SetColor(LegacyColorId, color);
            foreach (var renderer in renderers)
                renderer.SetPropertyBlock(block);
        }

        private void BindClips(AnimationClip[] available)
        {
            clips[(int)Pose.Idle] = Choose(available, "Idle");
            clips[(int)Pose.Walk] = Choose(available, "Walk", "Run");
            clips[(int)Pose.Run] = Choose(available, "Run", "Run_Arms", "Walk");
            clips[(int)Pose.Attack] = Choose(available, "Attack", "Idle_Attack", "Punch");
            clips[(int)Pose.Jump] = Choose(available, "Jump", "Attack");
            clips[(int)Pose.Death] = Choose(available, "Death");
        }

        private static AnimationClip Choose(AnimationClip[] available, params string[] labels)
        {
            foreach (var label in labels)
            foreach (var clip in available)
            {
                var name = clip.name;
                var separator = name.LastIndexOf('|');
                if (string.Equals(name.Substring(separator + 1), label, StringComparison.OrdinalIgnoreCase))
                    return clip;
            }
            return null;
        }

        private void OnDestroy()
        {
            if (graph.IsValid())
                graph.Destroy();
        }
    }
}


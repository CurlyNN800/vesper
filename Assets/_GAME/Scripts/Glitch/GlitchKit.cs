using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Glitch
{
    public sealed class GlitchHandle
    {
        private Action restore;
        private Coroutine routine;

        internal GlitchHandle(Action restoreAction) => restore = restoreAction;

        internal void Attach(Coroutine coroutine) => routine = coroutine;

        public bool Active => restore != null;

        public void Restore()
        {
            if (routine != null && GlitchKit.Runner != null)
                GlitchKit.Runner.StopCoroutine(routine);
            routine = null;
            var action = restore;
            restore = null;
            action?.Invoke();
        }
    }

    public static class GlitchKit
    {
        private static readonly Dictionary<object, List<GlitchHandle>> Owned = new Dictionary<object, List<GlitchHandle>>();
        private static GlitchRunner runner;

        internal static GlitchRunner Runner => runner;

        private static GlitchRunner EnsureRunner()
        {
            if (runner != null)
                return runner;
            var go = new GameObject("GlitchKit") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<GlitchRunner>();
            return runner;
        }

        private static GlitchHandle Track(object owner, GlitchHandle handle)
        {
            if (owner == null)
                return handle;
            if (!Owned.TryGetValue(owner, out var list))
            {
                list = new List<GlitchHandle>();
                Owned[owner] = list;
            }

            list.Add(handle);
            return handle;
        }

        public static void RestoreAll(object owner)
        {
            if (owner == null || !Owned.TryGetValue(owner, out var list))
                return;
            for (var i = list.Count - 1; i >= 0; i--)
                list[i].Restore();
            Owned.Remove(owner);
        }

        public static GlitchHandle LightOff(object owner, Light light, Renderer glow = null)
        {
            var lightWas = light != null && light.enabled;
            var glowWas = glow != null && glow.enabled;
            var flicker = Flickers(light, glow);
            foreach (var f in flicker)
                f.enabled = false;
            if (light != null)
                light.enabled = false;
            if (glow != null)
                glow.enabled = false;
            return Track(owner, new GlitchHandle(() =>
            {
                if (light != null)
                    light.enabled = lightWas;
                if (glow != null)
                    glow.enabled = glowWas;
                foreach (var f in flicker)
                    if (f != null)
                        f.enabled = true;
            }));
        }

        public static GlitchHandle Flicker(object owner, Light light, Renderer glow, float duration, float rate = 12f, float onChance = 0.45f)
        {
            var intensity = light != null ? light.intensity : 0f;
            var lightWas = light != null && light.enabled;
            var glowWas = glow != null && glow.enabled;
            var flicker = Flickers(light, glow);
            foreach (var f in flicker)
                f.enabled = false;

            void Restore()
            {
                if (light != null)
                {
                    light.intensity = intensity;
                    light.enabled = lightWas;
                }

                if (glow != null)
                    glow.enabled = glowWas;
                foreach (var f in flicker)
                    if (f != null)
                        f.enabled = true;
            }

            var handle = Track(owner, new GlitchHandle(Restore));
            handle.Attach(EnsureRunner().StartCoroutine(FlickerRoutine(handle, light, glow, intensity, duration, rate, onChance)));
            return handle;
        }

        private static IEnumerator FlickerRoutine(GlitchHandle handle, Light light, Renderer glow, float intensity, float duration, float rate, float onChance)
        {
            var end = duration > 0f ? Time.time + duration : float.PositiveInfinity;
            while (Time.time < end)
            {
                var on = UnityEngine.Random.value < onChance;
                if (light != null)
                {
                    light.enabled = on;
                    light.intensity = intensity * UnityEngine.Random.Range(0.3f, 1.1f);
                }

                if (glow != null)
                    glow.enabled = on;
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.4f, 1.6f) / rate);
            }

            handle.Restore();
        }

        public static GlitchHandle Swap(object owner, Transform a, Transform b)
        {
            if (a == null || b == null)
                return Track(owner, new GlitchHandle(null));
            var pa = a.position;
            var ra = a.rotation;
            var pb = b.position;
            var rb = b.rotation;
            a.SetPositionAndRotation(pb, rb);
            b.SetPositionAndRotation(pa, ra);
            return Track(owner, new GlitchHandle(() =>
            {
                if (a != null)
                    a.SetPositionAndRotation(pa, ra);
                if (b != null)
                    b.SetPositionAndRotation(pb, rb);
            }));
        }

        public static GlitchHandle Shift(object owner, Transform target, Vector3 worldOffset, float duration = 0f)
        {
            if (target == null)
                return Track(owner, new GlitchHandle(null));
            var start = target.position;
            var handle = Track(owner, new GlitchHandle(() =>
            {
                if (target != null)
                    target.position = start;
            }));
            if (duration <= 0f)
                target.position = start + worldOffset;
            else
                handle.Attach(EnsureRunner().StartCoroutine(ShiftRoutine(target, start, worldOffset, duration)));
            return handle;
        }

        private static IEnumerator ShiftRoutine(Transform target, Vector3 start, Vector3 offset, float duration)
        {
            for (var t = 0f; t < duration && target != null; t += Time.deltaTime)
            {
                target.position = start + offset * Mathf.SmoothStep(0f, 1f, t / duration);
                yield return null;
            }

            if (target != null)
                target.position = start + offset;
        }

        public static GlitchHandle Rotate(object owner, Transform target, Quaternion localDelta)
        {
            if (target == null)
                return Track(owner, new GlitchHandle(null));
            var start = target.localRotation;
            target.localRotation = start * localDelta;
            return Track(owner, new GlitchHandle(() =>
            {
                if (target != null)
                    target.localRotation = start;
            }));
        }

        public static GlitchHandle Scale(object owner, Transform target, Vector3 multiplier)
        {
            if (target == null)
                return Track(owner, new GlitchHandle(null));
            var start = target.localScale;
            target.localScale = Vector3.Scale(start, multiplier);
            return Track(owner, new GlitchHandle(() =>
            {
                if (target != null)
                    target.localScale = start;
            }));
        }

        public static GlitchHandle Spin(object owner, Transform target, Vector3 worldAxis, float degreesPerSecond)
        {
            if (target == null)
                return Track(owner, new GlitchHandle(null));
            var start = target.rotation;
            var handle = Track(owner, new GlitchHandle(() =>
            {
                if (target != null)
                    target.rotation = start;
            }));
            handle.Attach(EnsureRunner().StartCoroutine(SpinRoutine(target, worldAxis, degreesPerSecond)));
            return handle;
        }

        private static IEnumerator SpinRoutine(Transform target, Vector3 axis, float speed)
        {
            while (target != null)
            {
                target.rotation = Quaternion.AngleAxis(speed * Time.deltaTime, axis) * target.rotation;
                yield return null;
            }
        }

        public static GlitchHandle Spawn(object owner, GameObject template, Vector3 position, Quaternion rotation)
        {
            if (template == null)
                return Track(owner, new GlitchHandle(null));
            var copy = UnityEngine.Object.Instantiate(template, position, rotation, template.transform.parent);
            copy.name = template.name + "_Echo";
            return Track(owner, new GlitchHandle(() =>
            {
                if (copy != null)
                    UnityEngine.Object.Destroy(copy);
            }));
        }

        public static GlitchHandle PropertyBlock(object owner, Renderer renderer, Action<MaterialPropertyBlock> fill)
        {
            if (renderer == null || fill == null)
                return Track(owner, new GlitchHandle(null));
            MaterialPropertyBlock previous = null;
            if (renderer.HasPropertyBlock())
            {
                previous = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(previous);
            }

            var block = new MaterialPropertyBlock();
            if (previous != null)
                renderer.GetPropertyBlock(block);
            fill(block);
            renderer.SetPropertyBlock(block);
            return Track(owner, new GlitchHandle(() =>
            {
                if (renderer != null)
                    renderer.SetPropertyBlock(previous);
            }));
        }

        public static GlitchHandle SetVisible(object owner, GameObject target, bool visible)
        {
            if (target == null)
                return Track(owner, new GlitchHandle(null));
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            var states = new bool[renderers.Length];
            for (var i = 0; i < renderers.Length; i++)
            {
                states[i] = renderers[i].enabled;
                renderers[i].enabled = visible;
            }

            return Track(owner, new GlitchHandle(() =>
            {
                for (var i = 0; i < renderers.Length; i++)
                    if (renderers[i] != null)
                        renderers[i].enabled = states[i];
            }));
        }

        private static List<Behaviour> Flickers(Light light, Renderer glow)
        {
            var result = new List<Behaviour>();
            foreach (var c in new Component[] { light, glow })
            {
                if (c == null)
                    continue;
                foreach (var b in c.GetComponents<Behaviour>())
                {
                    if (b is Atmosphere.LampFlicker && b.enabled)
                        result.Add(b);
                }
            }

            return result;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Owned.Clear();
            runner = null;
        }
    }
}

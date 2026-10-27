using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vesper.Events;

namespace Vesper.Visuals
{
    public class GlitchLook : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float chromatic = 0.9f;
        [SerializeField, Range(-1f, 1f)] private float distortion = -0.35f;

        private static GlitchLook instance;

        private Volume volume;
        private float strength;
        private float decay = 1f;
        private LoopController loop;

        public static float Weight => instance != null && instance.volume != null ? instance.volume.weight : 0f;

        public static void Pulse(float amount, float seconds)
        {
            if (instance == null || !GraphicsQuality.Effects)
                return;
            instance.strength = Mathf.Max(instance.strength, Mathf.Clamp01(amount));
            instance.decay = Mathf.Max(0.05f, seconds);
        }

        private void Awake()
        {
            instance = this;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<ChromaticAberration>(true).intensity.Override(chromatic);
            var lens = profile.Add<LensDistortion>(true);
            lens.intensity.Override(distortion);
            lens.scale.Override(1.05f);
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.hueShift.Override(-12f);
            adjust.saturation.Override(-25f);
            var go = new GameObject("GlitchLook_Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 850f;
            volume.sharedProfile = profile;
            volume.weight = 0f;
        }

        private void Start()
        {
            loop = FindFirstObjectByType<LoopController>();
            if (loop == null)
                return;
            loop.LoopEntered += OnEntered;
            loop.LoopIteration += OnIteration;
            loop.LoopReleased += OnReleased;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
            if (loop == null)
                return;
            loop.LoopEntered -= OnEntered;
            loop.LoopIteration -= OnIteration;
            loop.LoopReleased -= OnReleased;
        }

        private void OnEntered() => Pulse(0.5f, 1.5f);

        private void OnIteration(int iteration) => Pulse(0.7f + 0.1f * iteration, 1.1f);

        private void OnReleased() => Pulse(0.4f, 2f);

        private void Update()
        {
            var flicker = strength > 0.01f ? 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 18f, 0.3f) : 0f;
            volume.weight = strength * flicker;
            strength = Mathf.MoveTowards(strength, 0f, Time.deltaTime / decay);
        }
    }
}

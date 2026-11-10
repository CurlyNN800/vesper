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
        private LensDistortion lens;
        private ChromaticAberration aberration;
        private float strength;
        private float decay = 1f;
        private float tear;
        private float tearDecay = 1f;
        private float tearNext;
        private float tearFlicker = 1f;
        private LoopController loop;

        public static float Weight => instance != null && instance.volume != null ? instance.volume.weight : 0f;

        public static float Tearing => instance != null ? instance.tear : 0f;

        public static void Tear(float amount, float seconds)
        {
            if (instance == null || !GraphicsQuality.Effects)
                return;
            Pulse(amount, seconds);
            instance.tear = Mathf.Max(instance.tear, Mathf.Clamp01(amount));
            instance.tearDecay = Mathf.Max(0.05f, seconds);
        }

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
            aberration = profile.Add<ChromaticAberration>(true);
            aberration.intensity.Override(chromatic);
            lens = profile.Add<LensDistortion>(true);
            lens.intensity.Override(distortion);
            lens.scale.Override(1.05f);
            lens.center.Override(new Vector2(0.5f, 0.5f));
            lens.xMultiplier.Override(1f);
            lens.yMultiplier.Override(1f);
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
            loop.LoopReleased += OnReleased;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
            if (loop == null)
                return;
            loop.LoopReleased -= OnReleased;
        }

        private void OnReleased() => Pulse(0.4f, 2f);

        private void Update()
        {
            var flicker = strength > 0.01f ? 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 18f, 0.3f) : 0f;
            UpdateTear();
            volume.weight = strength * flicker * tearFlicker;
            strength = Mathf.MoveTowards(strength, 0f, Time.deltaTime / decay);
        }

        private void UpdateTear()
        {
            if (tear <= 0.01f)
            {
                if (tearFlicker < 1f)
                {
                    tearFlicker = 1f;
                    tear = 0f;
                    lens.center.Override(new Vector2(0.5f, 0.5f));
                    lens.intensity.Override(distortion);
                    lens.xMultiplier.Override(1f);
                    lens.yMultiplier.Override(1f);
                    aberration.intensity.Override(chromatic);
                }

                return;
            }

            if (Time.time >= tearNext)
            {
                tearNext = Time.time + Random.Range(0.03f, 0.09f);
                tearFlicker = Random.Range(0.45f, 1f);
                lens.center.Override(new Vector2(0.5f + Random.Range(-0.2f, 0.2f) * tear, Random.Range(0.15f, 0.85f)));
                lens.intensity.Override(Mathf.Clamp(distortion + Random.Range(-0.6f, 0.6f) * tear, -1f, 1f));
                lens.xMultiplier.Override(Random.Range(0.2f, 1f));
                lens.yMultiplier.Override(Random.Range(0f, 0.25f));
                aberration.intensity.Override(1f);
            }

            strength = Mathf.Max(strength, tear * 0.9f);
            tear = Mathf.MoveTowards(tear, 0f, Time.deltaTime / tearDecay);
        }
    }
}

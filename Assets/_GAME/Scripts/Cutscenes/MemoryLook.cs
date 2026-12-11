using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vesper.Cutscenes
{
    public class MemoryLook : MonoBehaviour
    {
        private static MemoryLook instance;

        private Volume volume;
        private Coroutine routine;

        public static float Weight => instance != null ? instance.volume.weight : 0f;

        public static void FadeTo(float weight, float seconds)
        {
            if (instance == null)
            {
                if (weight <= 0f)
                    return;
                instance = new GameObject("MemoryLook").AddComponent<MemoryLook>();
            }

            if (instance.routine != null)
                instance.StopCoroutine(instance.routine);
            instance.routine = instance.StartCoroutine(instance.Fade(weight, seconds));
        }

        private void Awake()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.saturation.Override(19f);
            adjust.colorFilter.Override(new Color(0.91f, 0.79f, 1f));
            adjust.contrast.Override(17f);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(0.28f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.color.Override(Color.black);
            var lens = profile.Add<LensDistortion>(true);
            lens.intensity.Override(-0.2f);
            var chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.6f);
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 800f;
            volume.sharedProfile = profile;
            volume.weight = 0f;
        }

        private IEnumerator Fade(float target, float seconds)
        {
            var start = volume.weight;
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                volume.weight = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }

            volume.weight = target;
            routine = null;
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}

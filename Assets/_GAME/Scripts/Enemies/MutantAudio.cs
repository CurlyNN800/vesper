using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Audio;

namespace Vesper.Enemies
{
    public class MutantAudio : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float stepVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float voiceVolume = 0.8f;
        [SerializeField, Min(1f)] private float stepRange = 22f;
        [SerializeField, Min(1f)] private float voiceRange = 40f;
        [SerializeField, Min(0.02f)] private float minStepGap = 0.09f;

        private AudioSource feet;
        private AudioSource voice;
        private MutantRig rig;
        private float lastStep;

        public int StepSounds { get; private set; }
        public int Growls { get; private set; }
        public bool Spatial => feet != null && voice != null && feet.spatialBlend >= 1f && voice.spatialBlend >= 1f;

        private void Awake()
        {
            rig = GetComponent<MutantRig>();
            feet = Source("Feet", Vector3.up * 0.1f, 1.5f, stepRange);
            voice = Source("Voice", Vector3.up * 1.4f, 2f, voiceRange);
            if (rig != null && rig.Head != null)
                voice.transform.SetParent(rig.Head, false);
        }

        private void OnEnable()
        {
            if (rig != null)
                rig.Stepped += OnStep;
        }

        private void OnDisable()
        {
            if (rig != null)
                rig.Stepped -= OnStep;
        }

        private AudioSource Source(string childName, Vector3 position, float min, float max)
        {
            var go = new GameObject("Audio_" + childName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = min;
            s.maxDistance = max;
            s.dopplerLevel = 0f;
            s.spread = 20f;
            return s;
        }

        public void ResetCounters()
        {
            StepSounds = 0;
            Growls = 0;
        }

        private void OnStep(float strength)
        {
            if (Time.time - lastStep < minStepGap || !Near(stepRange))
                return;
            lastStep = Time.time;
            var metro = SceneManager.GetActiveScene().name == "Metro";
            var clip = AudioManager.ClipFor(metro ? "step_concrete" : "step_gravel");
            if (clip == null)
                return;
            StepSounds++;
            feet.pitch = Random.Range(0.72f, 0.88f);
            feet.PlayOneShot(clip, stepVolume * Mathf.Lerp(0.4f, 1f, strength) * AudioManager.EffectsMaster);
        }

        public void Growl(string id = null, float pitch = 1f)
        {
            var clip = AudioManager.ClipFor(string.IsNullOrEmpty(id) ? AudioManager.Growl : id);
            if (clip == null || !Near(voiceRange))
                return;
            Growls++;
            voice.pitch = pitch * Random.Range(0.85f, 1.08f);
            voice.PlayOneShot(clip, voiceVolume * AudioManager.EffectsMaster);
            if (rig != null)
                rig.OpenJaw(1f);
        }

        private bool Near(float range)
        {
            var camera = Camera.main;
            return camera != null && (camera.transform.position - transform.position).sqrMagnitude < range * range;
        }
    }
}

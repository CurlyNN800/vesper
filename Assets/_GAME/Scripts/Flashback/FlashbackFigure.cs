using UnityEngine;
using Vesper.Audio;

namespace Vesper.Flashbacks
{
    public class FlashbackFigure : MonoBehaviour
    {
        [SerializeField] private Transform pose;
        [SerializeField] private Transform armLeft;
        [SerializeField] private Transform armRight;
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioSource breath;

        private float breathVolume;

        public AudioSource Voice => voice;
        public bool Breathing => breath != null && breath.isPlaying;

        public void Setup(Transform poseRoot, Transform left, Transform right, AudioSource voiceSource, AudioSource breathSource)
        {
            pose = poseRoot;
            armLeft = left;
            armRight = right;
            voice = voiceSource;
            breath = breathSource;
        }

        public void Place(Vector3 position, Vector3 forward)
        {
            forward.y = 0f;
            transform.SetPositionAndRotation(position, forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward.normalized, Vector3.up) : transform.rotation);
        }

        public void Move(Vector3 position) => transform.position = position;

        public void Face(Vector3 point, float degreesPerSecond)
        {
            var look = point - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude < 1e-4f)
                return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), degreesPerSecond * Time.deltaTime);
        }

        public void Lean(float pitch, float roll = 0f)
        {
            if (pose != null)
                pose.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }

        public void Arms(Vector3 left, Vector3 right)
        {
            if (armLeft != null)
                armLeft.localRotation = Quaternion.Euler(left);
            if (armRight != null)
                armRight.localRotation = Quaternion.Euler(right);
        }

        public void Stand()
        {
            Lean(0f);
            Arms(new Vector3(0f, 0f, -6f), new Vector3(0f, 0f, 6f));
        }

        public void Say(AudioClip clip, float volume, float pitch = 1f)
        {
            if (voice == null || clip == null)
                return;
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = Mathf.Clamp01(volume * AudioManager.EffectsMaster);
            voice.Play();
        }

        public void Breathe(AudioClip clip, float volume, float pitch = 1f)
        {
            if (breath == null || clip == null)
                return;
            breathVolume = volume;
            breath.pitch = pitch;
            breath.volume = Mathf.Clamp01(volume * AudioManager.EffectsMaster);
            if (breath.clip == clip && breath.isPlaying)
                return;
            breath.clip = clip;
            breath.loop = true;
            breath.time = Random.Range(0f, clip.length * 0.9f);
            breath.Play();
        }

        public void Silence()
        {
            if (voice != null)
                voice.Stop();
            if (breath != null)
                breath.Stop();
            breathVolume = 0f;
        }

        private void Update()
        {
            if (breath != null && breath.isPlaying)
                breath.volume = Mathf.Clamp01(breathVolume * AudioManager.EffectsMaster * (voice != null && voice.isPlaying ? 0.3f : 1f));
        }
    }
}

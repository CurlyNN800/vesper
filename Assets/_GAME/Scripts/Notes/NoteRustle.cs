using UnityEngine;
using Vesper.Audio;

namespace Vesper.Notes
{
    [RequireComponent(typeof(Note))]
    public class NoteRustle : MonoBehaviour
    {
        [Tooltip("Ближе этого к записке — изредка слышен шелест, м")]
        [SerializeField, Min(0.5f)] private float radius = 3.5f;
        [SerializeField, Range(0f, 1f)] private float volume = 0.1f;
        [SerializeField] private Vector2 interval = new Vector2(5f, 11f);

        private Note note;
        private AudioSource source;
        private float next;

        private void Awake()
        {
            note = GetComponent<Note>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.4f;
            source.maxDistance = radius;
            source.dopplerLevel = 0f;
            next = Time.time + Random.Range(1f, interval.y);
        }

        private void Update()
        {
            if (Time.time < next)
                return;
            next = Time.time + Random.Range(interval.x, interval.y);
            var camera = Camera.main;
            if (camera == null || note.Held || note.Showing)
                return;
            if ((camera.transform.position - transform.position).sqrMagnitude > radius * radius)
                return;
            var clip = AudioManager.ClipFor(AudioManager.Paper);
            if (clip == null)
                return;
            source.pitch = Random.Range(0.85f, 1.1f);
            source.PlayOneShot(clip, volume * AudioManager.EffectsMaster * AudioManager.Trim(AudioManager.Paper));
        }
    }
}

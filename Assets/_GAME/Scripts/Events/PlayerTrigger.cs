using UnityEngine;

namespace Vesper.Events
{
    public class PlayerTrigger : MonoBehaviour
    {
        [SerializeField] private TrackEventKind kind = TrackEventKind.BaseArrival;
        [SerializeField] private Vector3 size = new Vector3(4f, 3f, 4f);
        [SerializeField] private bool once = true;

        private bool fired;

        public TrackEventKind Kind => kind;
        public bool Fired => fired;

        public void Setup(TrackEventKind eventKind, Vector3 zoneSize)
        {
            kind = eventKind;
            size = zoneSize;
        }

        public bool Contains(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.y) <= size.y * 0.5f && Mathf.Abs(local.z) <= size.z * 0.5f;
        }

        private void Update()
        {
            if (fired && once)
                return;
            var camera = Camera.main;
            if (camera == null || !Contains(camera.transform.position))
                return;
            var director = EventDirector.Instance;
            if (director == null)
                return;
            fired = director.Trigger(kind);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}

using UnityEngine;
using Vesper.Events;
using Vesper.Level;

namespace Vesper.Finale
{
    public class BaseArrival : MonoBehaviour
    {
        [SerializeField] private LevelLayout layout;

        [Header("Подход к буферу")]
        [Tooltip("За сколько метров до конца пути дрезина начинает тормозить, м")]
        [SerializeField, Min(2f)] private float brakeZone = 30f;
        [SerializeField, Min(0.1f)] private float deceleration = 2.2f;
        [SerializeField, Min(0f)] private float stopGap = 0.4f;
        [SerializeField, Min(0.1f)] private float crawlSpeed = 0.6f;
        [Tooltip("Ближе этого к концу и стоим — прибыли, м")]
        [SerializeField, Min(0.2f)] private float arriveDistance = 1.5f;

        private ITrackProgress progress;
        private ITrackSpeedLimit limiter;
        private DraisineDismount dismount;
        private bool limited;
        private bool arrived;

        public bool Arrived => arrived;
        public LevelLayout Layout => layout;

        public void Setup(LevelLayout trackLayout) => layout = trackLayout;

        private void Start()
        {
            var director = EventDirector.Instance;
            progress = director != null ? director.Progress : null;
            if (progress == null || layout == null)
            {
                Debug.LogError("[BaseArrival] Нужны EventDirector с ITrackProgress и LevelLayout.", this);
                enabled = false;
                return;
            }

            limiter = progress as ITrackSpeedLimit;
            dismount = (progress as Component)?.GetComponent<DraisineDismount>();
        }

        private void OnDestroy()
        {
            if (limited)
                limiter?.ClearSpeedLimit(this);
        }

        private void Update()
        {
            var remaining = layout.TotalLength - progress.GlobalDistance;
            if (remaining < brakeZone)
            {
                var room = remaining - stopGap;
                var limit = room <= 0f ? 0f : Mathf.Max(crawlSpeed, Mathf.Sqrt(2f * deceleration * room));
                limiter?.SetSpeedLimit(this, limit);
                limited = true;
            }
            else if (limited)
            {
                limiter?.ClearSpeedLimit(this);
                limited = false;
            }

            if (!arrived && remaining <= arriveDistance && Mathf.Abs(progress.Speed) < 0.05f)
            {
                arrived = true;
                if (dismount != null)
                    dismount.LeashEnabled = false;
                FinaleEvents.RaiseArrived();
            }
            else if (arrived && remaining > brakeZone)
            {
                arrived = false;
                if (dismount != null)
                    dismount.LeashEnabled = true;
                if (!FinaleEvents.Started)
                    FinaleEvents.ResetState();
            }
        }
    }
}

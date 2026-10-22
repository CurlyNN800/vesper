using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Events
{
    [CreateAssetMenu(fileName = "TrackEvents", menuName = "Vesper/Track Events")]
    public class TrackEventList : ScriptableObject
    {
        public List<TrackEvent> events = new List<TrackEvent>();

        public void Sort() => events.Sort((a, b) => a.distance.CompareTo(b.distance));

        public TrackEvent Find(TrackEventKind kind)
        {
            foreach (var e in events)
            {
                if (e.kind == kind)
                    return e;
            }

            return null;
        }
    }
}

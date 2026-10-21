using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Events
{
    public enum TrackEventKind
    {
        Prologue,
        HutStop,
        SwampAmbush,
        Ambush,
        Bridge,
        MastView,
        TunnelEntry,
        Station,
        TurretPickup,
        MetroAmbush,
        DarkHour,
        Loop,
        DepotGates,
        TunnelExit,
        BaseView,
        BaseArrival,
        Finale,
        DeadEnd
    }

    [Serializable]
    public struct SpawnPoint
    {
        public Vector3 position;
        public Quaternion rotation;
        public float distance;
        public float lateral;
    }

    [Serializable]
    public class TrackEvent
    {
        public string id;
        public TrackEventKind kind;
        public string scene;
        [Tooltip("Глобальная дистанция начала, м")]
        public float distance;
        [Tooltip("Длина зоны, м (минимум 1)")]
        [Min(1f)] public float length = 1f;
        public Vector3 anchorPosition;
        public Quaternion anchorRotation = Quaternion.identity;
        public List<SpawnPoint> spawns = new List<SpawnPoint>();
        [Tooltip("Не по дистанции дрезины: запускается PlayerTrigger или EventDirector.Trigger")]
        public bool manual;

        public float End => distance + Mathf.Max(1f, length);
        public bool Contains(float d) => d >= distance && d < End;

        public override string ToString() => $"{id} ({kind}) {distance:0}–{End:0} м";
    }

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

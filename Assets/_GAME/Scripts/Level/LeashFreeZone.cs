using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Level
{
    public class LeashFreeZone : MonoBehaviour
    {
        [SerializeField] private Vector3 size = new Vector3(30f, 12f, 50f);

        private static readonly List<LeashFreeZone> Zones = new List<LeashFreeZone>();

        public Vector3 Size => size;

        public void Setup(Vector3 zoneSize) => size = zoneSize;

        public static bool Contains(Vector3 world)
        {
            foreach (var zone in Zones)
            {
                if (zone == null)
                    continue;
                var local = zone.transform.InverseTransformPoint(world);
                if (Mathf.Abs(local.x) <= zone.size.x * 0.5f && Mathf.Abs(local.y) <= zone.size.y * 0.5f && Mathf.Abs(local.z) <= zone.size.z * 0.5f)
                    return true;
            }

            return false;
        }

        private void OnEnable() => Zones.Add(this);

        private void OnDisable() => Zones.Remove(this);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}

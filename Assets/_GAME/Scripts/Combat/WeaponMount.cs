using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using Vesper.Enemies;

namespace Vesper.Combat
{
    public struct WeaponHitInfo
    {
        public IDamageable target;
        public Collider collider;
        public Vector3 point;
        public Vector3 direction;
        public float damage;
    }

    public class WeaponMount : MonoBehaviour
    {
        public const string MountName = "WeaponMount_Right";

        [SerializeField] private string controllerName = "Right Controller";
        [SerializeField] private Vector3 localPosition = Vector3.zero;
        [SerializeField] private Vector3 localEuler = Vector3.zero;
        [SerializeField] private LayerMask hitMask = ~0;

        private XROrigin origin;

        public static WeaponMount Instance { get; private set; }
        public static event Action<WeaponHitInfo> Damaged;

        public Transform Point { get; private set; }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void LateUpdate()
        {
            if (Point != null)
                return;
            origin ??= FindFirstObjectByType<XROrigin>();
            if (origin == null || Time.frameCount % 30 != 0)
                return;
            foreach (var t in origin.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != controllerName)
                    continue;
                var existing = t.Find(MountName);
                Point = existing != null ? existing : new GameObject(MountName).transform;
                Point.SetParent(t, false);
                Point.localPosition = localPosition;
                Point.localRotation = Quaternion.Euler(localEuler);
                return;
            }
        }

        public bool Damage(Ray ray, float damage, float range, out WeaponHitInfo info)
        {
            info = default;
            if (!Physics.Raycast(ray, out var hit, range, hitMask, QueryTriggerInteraction.Ignore))
                return false;
            var target = hit.collider.GetComponentInParent<IDamageable>();
            info = new WeaponHitInfo { target = target, collider = hit.collider, point = hit.point, direction = ray.direction, damage = damage };
            if (target == null || !target.IsAlive)
                return false;
            target.TakeDamage(damage, hit.point, ray.direction);
            Damaged?.Invoke(info);
            return true;
        }

        public bool Damage(float damage, float range)
        {
            var from = Point != null ? Point : transform;
            return Damage(new Ray(from.position, from.forward), damage, range, out _);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Damaged = null;
    }
}

using System.Collections.Generic;
using Unity.Mathematics;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;
using Vesper.Atmosphere;
using Vesper.Desktop;

namespace Vesper.Level
{
    [DefaultExecutionOrder(200)]
    public class DraisineDismount : MonoBehaviour
    {
        public enum State
        {
            NoRider,
            Riding,
            ReadyToDismount,
            OnFoot,
            CanMount
        }

        [Header("Сход")]
        [Tooltip("Скорость, ниже которой можно сойти, м/с")]
        [SerializeField, Min(0f)] private float stopSpeed = 0.05f;
        [SerializeField] private float[] exitLaterals = { 1.7f, 2.1f, 2.6f, 3.2f };
        [SerializeField] private float[] exitAlong = { 0f, -0.6f, 0.6f, -1.3f, 1.3f };
        [SerializeField, Min(0.1f)] private float playerRadius = 0.3f;
        [SerializeField, Min(0.5f)] private float playerHeight = 1.75f;
        [Tooltip("Насколько земля может быть ниже/выше рельсов, м")]
        [SerializeField, Min(0f)] private float maxDrop = 1.2f;
        [SerializeField, Min(0f)] private float maxRise = 1f;
        [SerializeField] private LayerMask environmentMask = ~0;

        [Header("Посадка")]
        [SerializeField, Min(0.1f)] private float mountDistance = 1.5f;
        [Tooltip("Габарит дрезины в плане (X — ширина, Y — длина), м")]
        [SerializeField] private Vector2 footprint = new Vector2(1.9f, 2.4f);

        [Header("Поводок")]
        [SerializeField, Min(1f)] private float leashRadius = 15f;
        [Tooltip("Последние метры до границы, где шаг постепенно замедляется")]
        [SerializeField, Min(0.1f)] private float leashSoftZone = 2.5f;
        [Tooltip("За сколько метров до границы начинает густеть туман")]
        [SerializeField, Min(0.1f)] private float fogLead = 5f;
        [SerializeField, Min(1f)] private float maxFogMultiplier = 4.5f;
        [SerializeField, Min(0.1f)] private float fogResponse = 2f;

        [Header("Ввод")]
        [SerializeField] private InputAction stickClick = new InputAction("RightStickClick", InputActionType.Button,
            "<XRController>{RightHand}/{Primary2DAxisClick}");

        private readonly Collider[] overlapBuffer = new Collider[16];
        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
        private ITrackProgress progress;
        private DraisineSeat seat;
        private XROrigin rider;
        private Transform exitPoint;
        private bool onFoot;
        private bool hasLast;
        private Vector3 lastOffset;
        private float leashDistance;
        private bool inFreeZone;
        private float fog = 1f;
        private string lastMessage;
        private float messageUntil;

        public bool LeashEnabled { get; set; } = true;
        public bool OnFoot => onFoot;
        public Transform WalkingRig => onFoot && rider != null ? rider.transform : null;
        public float LeashRadius => leashRadius;
        public float LeashDistance => leashDistance;
        public bool InFreeZone => inFreeZone;
        public float MountDistance => mountDistance;
        public string Message => Time.time < messageUntil ? lastMessage : null;

        public State Current
        {
            get
            {
                Resolve();
                if (onFoot)
                    return DistanceToDraisine(HeadPosition()) <= mountDistance ? State.CanMount : State.OnFoot;
                if (seat == null || !seat.IsMounted)
                    return State.NoRider;
                return CanDismount ? State.ReadyToDismount : State.Riding;
            }
        }

        public bool CanDismount
        {
            get
            {
                Resolve();
                return seat != null && seat.IsMounted && progress != null && Mathf.Abs(progress.Speed) <= stopSpeed;
            }
        }

        private void Awake() => Resolve();

        private void OnEnable()
        {
            stickClick.Enable();
            DesktopInput.RightStickClicked += OnDesktopClick;
        }

        private void OnDesktopClick() => Toggle();

        private void OnDestroy()
        {
            if (exitPoint != null)
                Destroy(exitPoint.gameObject);
        }

        private void OnDisable()
        {
            stickClick.Disable();
            DesktopInput.RightStickClicked -= OnDesktopClick;
            fog = 1f;
            AtmosphereApplier.SetFogMultiplier(1f);
        }

        private void Resolve()
        {
            progress ??= GetComponent<ITrackProgress>();
            if (seat == null)
                seat = GetComponentInChildren<DraisineSeat>(true);
        }

        private void Update()
        {
            if (stickClick.WasPressedThisFrame())
                Toggle();
        }

        public bool Toggle()
        {
            Resolve();
            if (onFoot)
                return TryMount();
            return TryDismount();
        }

        public bool TryDismount()
        {
            Resolve();
            if (seat == null || !seat.IsMounted)
                return false;
            if (!CanDismount)
            {
                Say("Сначала остановитесь");
                return false;
            }

            if (!FindExit(out var point, out var facing))
            {
                Say("Некуда сойти: рядом препятствия");
                return false;
            }

            if (exitPoint == null)
                exitPoint = new GameObject("DismountExit") { hideFlags = HideFlags.HideAndDontSave }.transform;

            exitPoint.SetPositionAndRotation(point, Quaternion.LookRotation(facing, Vector3.up));
            rider = seat.Rider;
            seat.Dismount(exitPoint);
            onFoot = true;
            hasLast = false;
            return true;
        }

        public bool PlaceOnFoot(Vector3 point, Vector3 facing)
        {
            Resolve();
            if (seat == null || !seat.IsMounted)
                return false;
            facing = Flat(facing);
            if (facing.sqrMagnitude < 1e-6f)
                facing = Flat(transform.forward);
            if (exitPoint == null)
                exitPoint = new GameObject("DismountExit") { hideFlags = HideFlags.HideAndDontSave }.transform;
            exitPoint.SetPositionAndRotation(point, Quaternion.LookRotation(facing.normalized, Vector3.up));
            rider = seat.Rider;
            seat.Dismount(exitPoint);
            onFoot = true;
            hasLast = false;
            return true;
        }

        public bool TryMount()
        {
            Resolve();
            if (!onFoot || seat == null)
                return false;
            if (DistanceToDraisine(HeadPosition()) > mountDistance)
            {
                Say("Подойдите к дрезине ближе");
                return false;
            }

            if (!seat.Mount(rider))
                return false;
            onFoot = false;
            hasLast = false;
            leashDistance = 0f;
            return true;
        }

        public bool ForceMount()
        {
            Resolve();
            if (!onFoot || seat == null || !seat.Mount(rider))
                return false;
            onFoot = false;
            hasLast = false;
            leashDistance = 0f;
            return true;
        }

        private void Say(string message)
        {
            lastMessage = message;
            messageUntil = Time.time + 2.5f;
        }

        private void LateUpdate()
        {
            if (onFoot && seat != null && seat.IsMounted)
                onFoot = false;

            if (!onFoot || rider == null)
            {
                inFreeZone = false;
                BlendFog(1f);
                return;
            }

            var head = HeadPosition();
            var offset = Flat(head - transform.position);
            var distance = offset.magnitude;
            inFreeZone = !LeashEnabled || Vesper.Events.EventDirector.Instance?.IsInside(Vesper.Events.TrackEventKind.Station) == true ||
                         LeashFreeZone.Contains(head) || LeashFreeZone.Contains(rider.transform.position);

            if (!inFreeZone && hasLast && distance > 1e-4f)
            {
                var lastDistance = lastOffset.magnitude;
                var step = distance - lastDistance;
                if (step > 0f && distance > leashRadius - leashSoftZone)
                {
                    var room = Mathf.Max(0f, leashRadius - lastDistance);
                    var ease = Mathf.Clamp01(room / leashSoftZone);
                    var allowed = Mathf.Min(step * ease, room);
                    var excess = step - allowed;
                    if (excess > 1e-5f)
                    {
                        rider.transform.position -= offset / distance * excess;
                        Physics.SyncTransforms();
                        offset = Flat(HeadPosition() - transform.position);
                        distance = offset.magnitude;
                    }
                }
            }

            lastOffset = offset;
            hasLast = true;
            leashDistance = distance;

            var t = inFreeZone ? 0f : Mathf.Clamp01((distance - (leashRadius - fogLead)) / fogLead);
            BlendFog(Mathf.Lerp(1f, maxFogMultiplier, t * t * (3f - 2f * t)));
        }

        private void BlendFog(float target)
        {
            fog = Mathf.MoveTowards(fog, target, fogResponse * maxFogMultiplier * Time.deltaTime);
            AtmosphereApplier.SetFogMultiplier(fog);
        }

        private Vector3 HeadPosition()
        {
            if (rider == null)
                return transform.position;
            return rider.Camera != null ? rider.Camera.transform.position : rider.transform.position;
        }

        public float DistanceToDraisine(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            var dx = Mathf.Max(0f, Mathf.Abs(local.x) - footprint.x * 0.5f);
            var dz = Mathf.Max(0f, Mathf.Abs(local.z) - footprint.y * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public bool FindExit(out Vector3 point, out Vector3 facing)
        {
            var forward = Flat(transform.forward);
            if (forward.sqrMagnitude < 1e-6f)
                forward = Vector3.forward;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            var origin = transform.position;
            var foreign = ForeignTracks(origin);

            point = default;
            facing = right;
            var bestScore = float.NegativeInfinity;
            var found = false;
            foreach (var side in new[] { 1f, -1f })
            {
                if (!FirstFreeSpot(origin, forward, right * side, out var candidate))
                    continue;

                var railClearance = RailClearance(candidate, foreign);
                var room = Room(candidate);
                var score = Mathf.Min(railClearance, 6f) * 10f + room + (side > 0f ? 0.01f : 0f);
                if (score <= bestScore)
                    continue;
                bestScore = score;
                point = candidate;
                facing = right * side;
                found = true;
            }

            return found;
        }

        private bool FirstFreeSpot(Vector3 origin, Vector3 forward, Vector3 outward, out Vector3 spot)
        {
            foreach (var lateral in exitLaterals)
            {
                foreach (var along in exitAlong)
                {
                    var probe = origin + outward * lateral + forward * along;
                    if (!Ground(probe, origin.y, out var ground))
                        continue;
                    if (Blocked(ground, playerRadius))
                        continue;
                    spot = ground;
                    return true;
                }
            }

            spot = default;
            return false;
        }

        private bool Ground(Vector3 probe, float railY, out Vector3 ground)
        {
            ground = default;
            var top = new Vector3(probe.x, railY + 1.8f, probe.z);
            var count = Physics.RaycastNonAlloc(top, Vector3.down, hitBuffer, 1.8f + maxDrop + 0.5f, environmentMask, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            var hit = false;
            for (var i = 0; i < count; i++)
            {
                var h = hitBuffer[i];
                if (IsOwn(h.collider) || h.distance >= best)
                    continue;
                best = h.distance;
                hit = true;
                ground = h.point;
                if (h.normal.y < 0.7f)
                    hit = false;
            }

            if (!hit)
                return false;
            return ground.y >= railY - maxDrop && ground.y <= railY + maxRise;
        }

        private bool Blocked(Vector3 ground, float radius)
        {
            var bottom = ground + Vector3.up * (radius + 0.15f);
            var top = ground + Vector3.up * Mathf.Max(radius + 0.2f, playerHeight - radius);
            var count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlapBuffer, environmentMask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!IsOwn(overlapBuffer[i]))
                    return true;
            }

            return false;
        }

        private float Room(Vector3 ground)
        {
            var room = playerRadius;
            for (var r = playerRadius + 0.2f; r <= 1.2f; r += 0.2f)
            {
                if (Blocked(ground, r))
                    break;
                room = r;
            }

            return room;
        }

        private bool IsOwn(Collider collider)
        {
            if (collider == null)
                return true;
            var t = collider.transform;
            if (t.IsChildOf(transform))
                return true;
            var origin = seat != null ? seat.Rider : rider;
            return origin != null && t.IsChildOf(origin.transform);
        }

        private List<SplineContainer> ForeignTracks(Vector3 origin)
        {
            var result = new List<SplineContainer>();
            SplineContainer current = null;
            var best = float.MaxValue;
            foreach (var container in FindObjectsByType<SplineContainer>(FindObjectsSortMode.None))
            {
                if (container.Spline == null || container.Spline.Count < 2)
                    continue;
                result.Add(container);
                var distance = NearestDistance(container, origin);
                if (distance < best)
                {
                    best = distance;
                    current = container;
                }
            }

            result.Remove(current);
            return result;
        }

        private static float RailClearance(Vector3 point, List<SplineContainer> tracks)
        {
            var best = float.MaxValue;
            foreach (var track in tracks)
                best = Mathf.Min(best, NearestDistance(track, point));
            return best;
        }

        private static float NearestDistance(SplineContainer container, Vector3 world)
        {
            var local = container.transform.InverseTransformPoint(world);
            SplineUtility.GetNearestPoint(container.Spline, (float3)local, out var nearest, out _, 4, 2);
            var delta = container.transform.TransformPoint(nearest) - world;
            delta.y *= 0.25f;
            return delta.magnitude;
        }
    }
}

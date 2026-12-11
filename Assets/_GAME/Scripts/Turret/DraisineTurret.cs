using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Vesper.Desktop;
using Vesper.Enemies;

namespace Vesper.Turret
{
    public struct TurretShot
    {
        public Vector3 origin;
        public Vector3 direction;
        public Vector3 end;
        public Collider hit;
        public bool damaged;
        public int hands;
        public float heat;
    }

    public class DraisineTurret : MonoBehaviour
    {
        [Header("Узлы")]
        [SerializeField] private Transform yawPivot;
        [SerializeField] private Transform pitchPivot;
        [SerializeField] private Transform muzzle;
        [SerializeField] private Transform handleLeft;
        [SerializeField] private Transform handleRight;
        [SerializeField] private Renderer barrel;
        [SerializeField] private Light flashLight;
        [SerializeField] private LineRenderer tracer;
        [Tooltip("Корень дрезины: его коллайдеры не мешают выстрелу")]
        [SerializeField] private Transform owner;
        [Tooltip("Основная турель: Instance до первого использования")]
        [SerializeField] private bool primary;

        [Header("Наведение")]
        [SerializeField] private Vector2 yawLimits = new Vector2(-60f, 75f);
        [SerializeField] private Vector2 pitchLimits = new Vector2(-20f, 35f);
        [SerializeField, Min(1f)] private float turnSpeed = 240f;

        [Header("Стрельба")]
        [SerializeField, Min(0.5f)] private float fireRate = 9f;
        [SerializeField, Min(0f)] private float damage = 14f;
        [SerializeField, Min(1f)] private float range = 120f;
        [SerializeField, Min(0f)] private float spread = 0.6f;

        [Header("Перегрев")]
        [SerializeField, Min(0.001f)] private float heatPerShot = 0.045f;
        [SerializeField, Min(0.01f)] private float coolRate = 0.3f;
        [SerializeField, Min(0f)] private float coolDelay = 0.25f;
        [Tooltip("После перегрева стрелять можно, когда нагрев упадёт ниже этого")]
        [SerializeField, Range(0f, 1f)] private float recoverLevel = 0.3f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly List<DraisineTurret> all = new List<DraisineTurret>();

        private readonly List<Transform> hands = new List<Transform>();
        private readonly HashSet<Transform> triggers = new HashSet<Transform>();
        private readonly RaycastHit[] hitBuffer = new RaycastHit[64];
        private MaterialPropertyBlock block;
        private float yaw;
        private float pitch;
        private float heat;
        private float nextShot;
        private float lastShot;
        private float flashUntil;
        private bool overheated;
        private bool desktopManned;
        private bool stationMounted;

        [Header("Отладка: клавиатура")]
        [SerializeField] private bool keyboardDebug = true;
        [SerializeField, Min(1f)] private float keyboardTurnSpeed = 70f;

        private bool keyboardFire;

        public static DraisineTurret Instance { get; private set; }
        public static IReadOnlyList<DraisineTurret> All => all;

        public static event Action<TurretShot> TurretFired;

        public event Action<TurretShot> Fired;
        public event Action OverheatStarted;
        public event Action OverheatEnded;
        public event Action<float> HeatChanged;
        public event Action<int> HandsChanged;

        public float Heat => heat;
        public bool Overheated => overheated;
        public int HandCount => hands.Count;
        public bool DesktopManned => desktopManned;
        public Transform Muzzle => muzzle;
        public bool Firing => !overheated && (triggers.Count > 0 || keyboardFire || (desktopManned && DesktopInput.TriggerHeld));
        public int ShotCount { get; private set; }

        public void Setup(Transform draisine, Transform yawNode, Transform pitchNode, Transform muzzleNode, Transform left, Transform right, Renderer barrelRenderer, Light flash, LineRenderer line)
            => Setup(draisine, yawNode, pitchNode, muzzleNode, left, right, barrelRenderer, flash, line, yawLimits, true);

        public void Setup(Transform draisine, Transform yawNode, Transform pitchNode, Transform muzzleNode, Transform left, Transform right, Renderer barrelRenderer, Light flash, LineRenderer line, Vector2 yawRange, bool isPrimary)
        {
            yawLimits = yawRange;
            primary = isPrimary;
            owner = draisine;
            yawPivot = yawNode;
            pitchPivot = pitchNode;
            muzzle = muzzleNode;
            handleLeft = left;
            handleRight = right;
            barrel = barrelRenderer;
            flashLight = flash;
            tracer = line;
        }

        public Transform HandleLeft => handleLeft;
        public Transform HandleRight => handleRight;
        public Vector2 YawLimits => yawLimits;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Transform Mount => yawPivot != null && yawPivot.parent != null ? yawPivot.parent : transform;

        private void Awake()
        {
            if (!all.Contains(this))
                all.Add(this);
            if (Instance == null || primary)
                Instance = this;
            block = new MaterialPropertyBlock();
            if (owner == null)
                owner = transform.parent != null ? transform.parent : transform;
            if (flashLight != null)
                flashLight.enabled = false;
            if (tracer != null)
                tracer.enabled = false;
        }

        private void OnEnable() => DesktopInput.TurretToggleRequested += OnDesktopToggle;

        private void OnDisable()
        {
            DesktopInput.TurretToggleRequested -= OnDesktopToggle;
            SetDesktopManned(false);
        }

        private void OnDestroy()
        {
            all.Remove(this);
            if (Instance == this)
                Instance = all.Count > 0 ? all[0] : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            TurretFired = null;
            all.Clear();
            Instance = null;
        }

        private void MarkUsed() => Instance = this;

        private void OnDesktopToggle()
        {
            foreach (var t in all)
            {
                if (t == null || !t.isActiveAndEnabled)
                    continue;
                if (t == this)
                    ToggleDesktopAny();
                return;
            }
        }

        public static void ToggleDesktopAny()
        {
            foreach (var t in all)
            {
                if (t == null || !t.desktopManned)
                    continue;
                foreach (var other in all)
                {
                    if (other != null)
                        other.SetDesktopManned(false);
                }

                return;
            }

            var best = BestForAim(DesktopInput.AimRay.direction);
            if (best != null)
                best.SetDesktopManned(true);
        }

        public static DraisineTurret BestForAim(Vector3 direction)
        {
            DraisineTurret best = null;
            var bestScore = float.MinValue;
            foreach (var t in all)
            {
                if (t == null || !t.isActiveAndEnabled)
                    continue;
                if (t.stationMounted && (Camera.main == null || Vector3.Distance(Camera.main.transform.position, t.transform.position) > 4f))
                    continue;
                var score = t.AimScore(direction) + (t.stationMounted ? 1.5f : 0f);
                if (score <= bestScore)
                    continue;
                bestScore = score;
                best = t;
            }

            return best;
        }

        public float AimScore(Vector3 direction)
        {
            var local = Mount.InverseTransformDirection(direction);
            var angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            var center = (yawLimits.x + yawLimits.y) * 0.5f;
            var half = Mathf.Max(1f, (yawLimits.y - yawLimits.x) * 0.5f);
            return 1f - Mathf.Abs(Mathf.DeltaAngle(center, angle)) / half;
        }

        public void ToggleDesktop() => SetDesktopManned(!desktopManned);

        public void SetDesktopManned(bool value)
        {
            if (desktopManned == value)
                return;
            if (value)
            {
                foreach (var other in all)
                {
                    if (other != null && other != this)
                        other.SetDesktopManned(false);
                }

                MarkUsed();
            }

            desktopManned = value;
            Debug.Log($"[Turret] Пулемёт {name} {(value ? "взят (мышь — наведение, ЛКМ — огонь)" : "отпущен")}", this);
            HandsChanged?.Invoke(HandCount + (value ? 1 : 0));
        }

        public void ConfigureStationMount(Transform stand)
        {
            owner = stand;
            stationMounted = true;
            primary = false;
            enabled = true;
            yawLimits = new Vector2(-105f, 105f);
            pitchLimits = new Vector2(-35f, 45f);
            damage = 26f;
            fireRate = 10f;
            heatPerShot = 0.029f;
            ResetAim();
            foreach (var grip in GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>(true))
                grip.enabled = true;
        }

        public void ResetAim()
        {
            yaw = 0f;
            pitch = 0f;
            if (yawPivot != null && pitchPivot != null)
                ApplyAngles();
        }

        public void AddHand(Transform hand)
        {
            if (hand == null || hands.Contains(hand))
                return;
            MarkUsed();
            hands.Add(hand);
            HandsChanged?.Invoke(hands.Count);
        }

        public void RemoveHand(Transform hand)
        {
            triggers.Remove(hand);
            if (hands.Remove(hand))
                HandsChanged?.Invoke(hands.Count);
        }

        public void SetTrigger(Transform hand, bool pulled)
        {
            if (pulled && hands.Contains(hand))
                triggers.Add(hand);
            else
                triggers.Remove(hand);
        }

        public void AimAt(Vector3 world) => Aim((world - yawPivot.position).normalized, Time.deltaTime);

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f || yawPivot == null || pitchPivot == null)
                return;

            var keyboardAim = ReadKeyboard(dt);
            if (desktopManned && hands.Count == 0)
                HandOverDesktop();
            if (hands.Count > 0)
                Aim(HandAim(), dt);
            else if (keyboardAim)
                ApplyAngles();
            else if (desktopManned)
                Aim(DesktopAim(), dt);

            if (Firing && Time.time >= nextShot)
                Shoot();

            if (Time.time - lastShot > coolDelay && heat > 0f)
                SetHeat(heat - coolRate * dt);
            if (overheated && heat <= recoverLevel)
            {
                overheated = false;
                OverheatEnded?.Invoke();
            }

            if (flashLight != null)
                flashLight.enabled = Time.time < flashUntil;
            if (tracer != null && Time.time >= flashUntil)
                tracer.enabled = false;
            UpdateBarrel();
        }

        private void HandOverDesktop()
        {
            var direction = DesktopInput.AimRay.direction;
            if (direction.sqrMagnitude < 1e-6f)
                return;
            var best = BestForAim(direction);
            if (best == null || best == this || best.AimScore(direction) < AimScore(direction) + 0.25f)
                return;
            best.SetDesktopManned(true);
        }

        private bool ReadKeyboard(float dt)
        {
            keyboardFire = false;
            var keyboard = Keyboard.current;
            if (!keyboardDebug || keyboard == null || Instance != this)
                return false;
            var h = (keyboard.numpad6Key.isPressed ? 1f : 0f) - (keyboard.numpad4Key.isPressed ? 1f : 0f);
            var v = (keyboard.numpad8Key.isPressed ? 1f : 0f) - (keyboard.numpad2Key.isPressed ? 1f : 0f);
            keyboardFire = keyboard.numpad0Key.isPressed;
            if (keyboard.numpad5Key.wasPressedThisFrame)
            {
                yaw = 0f;
                pitch = 0f;
                return true;
            }

            if (h == 0f && v == 0f)
                return false;
            yaw = Mathf.Clamp(yaw + h * keyboardTurnSpeed * dt, yawLimits.x, yawLimits.y);
            pitch = Mathf.Clamp(pitch + v * keyboardTurnSpeed * dt, pitchLimits.x, pitchLimits.y);
            return true;
        }

        private void ApplyAngles()
        {
            yawPivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            pitchPivot.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
        }

        private Vector3 HandAim()
        {
            var mid = Vector3.zero;
            foreach (var hand in hands)
                mid += hand.position;
            mid /= hands.Count;
            var grip = (handleLeft.position + handleRight.position) * 0.5f;
            if (hands.Count == 1)
                grip = Vector3.Distance(mid, handleLeft.position) < Vector3.Distance(mid, handleRight.position) ? handleLeft.position : handleRight.position;
            var gripLocal = pitchPivot.InverseTransformPoint(grip);
            var away = yawPivot.position - mid;
            var lift = Mathf.Atan2(-gripLocal.y, -gripLocal.z) * Mathf.Rad2Deg;
            return Quaternion.AngleAxis(lift, Vector3.Cross(Vector3.up, away).normalized) * away.normalized;
        }

        private Vector3 DesktopAim()
        {
            var ray = DesktopInput.AimRay;
            var point = ray.origin + ray.direction * 60f;
            var count = Physics.RaycastNonAlloc(ray, hitBuffer, 120f, ~0, QueryTriggerInteraction.Collide);
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                if (IgnoreShotCollider(hitBuffer[i].collider) || hitBuffer[i].distance < 1.5f || hitBuffer[i].distance >= best)
                    continue;
                best = hitBuffer[i].distance;
                point = hitBuffer[i].point;
            }

            return (point - muzzle.position).normalized;
        }

        private void Aim(Vector3 worldDirection, float dt)
        {
            if (worldDirection.sqrMagnitude < 1e-6f)
                return;
            var mount = yawPivot.parent != null ? yawPivot.parent : transform;
            var local = mount.InverseTransformDirection(worldDirection);
            var wantYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, yawLimits.x, yawLimits.y);
            var flat = new Vector2(local.x, local.z).magnitude;
            var wantPitch = Mathf.Clamp(Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg, pitchLimits.x, pitchLimits.y);
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, turnSpeed * dt);
            pitch = Mathf.MoveTowardsAngle(pitch, wantPitch, turnSpeed * dt);
            yawPivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            pitchPivot.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
        }

        private void Shoot()
        {
            nextShot = Time.time + 1f / fireRate;
            lastShot = Time.time;
            ShotCount++;
            MarkUsed();

            var origin = muzzle.position;
            var direction = muzzle.rotation * Quaternion.Euler(UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-spread, spread), 0f) * Vector3.forward;
            var end = origin + direction * range;
            Collider hit = null;
            var damaged = false;
            var count = Physics.RaycastNonAlloc(origin, direction, hitBuffer, range, ~0, QueryTriggerInteraction.Collide);
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                if (IgnoreShotCollider(hitBuffer[i].collider) || hitBuffer[i].distance >= best)
                    continue;
                best = hitBuffer[i].distance;
                hit = hitBuffer[i].collider;
                end = hitBuffer[i].point;
            }

            var target = hit != null ? hit.GetComponentInParent<IDamageable>() : null;
            if (target == null)
            {
                var blockedAt = best;
                count = Physics.SphereCastNonAlloc(origin, 0.13f, direction, hitBuffer, Mathf.Min(range, blockedAt), ~0, QueryTriggerInteraction.Collide);
                for (var i = 0; i < count; i++)
                {
                    var candidate = hitBuffer[i];
                    if (candidate.distance <= 0f || candidate.distance >= best || IsOwn(candidate.collider))
                        continue;
                    var damageable = candidate.collider.GetComponentInParent<IDamageable>();
                    if (damageable?.IsAlive != true)
                        continue;
                    if (Physics.Linecast(origin, candidate.point, out var obstruction, ~0, QueryTriggerInteraction.Ignore) &&
                        !IsOwn(obstruction.collider) && obstruction.collider.GetComponentInParent<IDamageable>() != damageable)
                        continue;
                    target = damageable;
                    best = candidate.distance;
                    hit = candidate.collider;
                    end = candidate.point;
                }
            }

            if (hit != null)
            {
                if (target != null && target.IsAlive)
                {
                    target.TakeDamage(damage, end, direction);
                    damaged = true;
                }
            }

            flashUntil = Time.time + 0.045f;
            if (tracer != null)
            {
                tracer.enabled = true;
                tracer.SetPosition(0, origin);
                tracer.SetPosition(1, end);
            }

            SetHeat(heat + heatPerShot);
            var shot = new TurretShot
            {
                origin = origin,
                direction = direction,
                end = end,
                hit = hit,
                damaged = damaged,
                hands = hands.Count + (desktopManned ? 1 : 0),
                heat = heat
            };
            Fired?.Invoke(shot);
            TurretFired?.Invoke(shot);

            if (heat >= 1f && !overheated)
            {
                overheated = true;
                triggers.Clear();
                OverheatStarted?.Invoke();
                Debug.Log("[Turret] Перегрев!", this);
            }
        }

        private void SetHeat(float value)
        {
            var clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(clamped, heat))
                return;
            heat = clamped;
            HeatChanged?.Invoke(heat);
        }

        private void UpdateBarrel()
        {
            if (barrel == null)
                return;
            barrel.GetPropertyBlock(block);
            var glow = heat * heat;
            block.SetColor(EmissionId, new Color(2.5f, 0.45f, 0.1f) * glow * (overheated ? 1.6f : 1f));
            barrel.SetPropertyBlock(block);
        }

        private bool IgnoreShotCollider(Collider c) => IsOwn(c) || (c.isTrigger && c.GetComponentInParent<IDamageable>()?.IsAlive != true);

        private bool IsOwn(Collider c)
        {
            if (c == null)
                return true;
            if (owner != null && c.transform.IsChildOf(owner))
                return true;
            return c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null;
        }
    }
}

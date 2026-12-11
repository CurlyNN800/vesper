using System;
using UnityEngine;
using Vesper.Level;

namespace Vesper.Enemies
{
    public class Mutant : MonoBehaviour, IDamageable
    {
        public enum State
        {
            Inactive,
            Idle,
            Chase,
            Attack,
            Dead,
            Leap,
            Cling
        }

        public enum Behaviour
        {
            Ambush,
            Chaser,
            Leaper
        }

        [Header("Здоровье")]
        [SerializeField, Min(1f)] private float maxHealth = 60f;

        [Header("Движение")]
        [SerializeField, Min(0.1f)] private float runSpeed = 8f;
        [SerializeField, Min(0.1f)] private float sprintSpeed = 12f;
        [Tooltip("Дальше этого позади дрезины — бег на максимум")]
        [SerializeField, Min(1f)] private float sprintDistance = 25f;
        [SerializeField, Min(0.1f)] private float acceleration = 18f;
        [SerializeField, Min(0.1f)] private float turnSpeed = 540f;
        [SerializeField, Min(0.5f)] private float sideOffset = 1.55f;
        [SerializeField, Min(0.1f)] private float radius = 0.35f;
        [Tooltip("Сколько стоять на месте спавна перед рывком, с")]
        [SerializeField] private Vector2 idleTime = new Vector2(0.4f, 1.4f);
        [Tooltip("Если дрезина ближе — бросается сразу")]
        [SerializeField, Min(0f)] private float aggroDistance = 30f;
        [Tooltip("Отстал сильнее — исчезает")]
        [SerializeField, Min(10f)] private float giveUpDistance = 90f;
        [Tooltip("Спавн впереди дрезины: ждать в засаде, пока она не подъедет ближе aggroDistance")]
        [SerializeField] private bool waitAhead = true;
        [SerializeField, Min(1f)] private float maxWait = 60f;

        [Header("Атака")]
        [SerializeField, Min(0.1f)] private float attackRange = 1.3f;
        [SerializeField, Min(0.1f)] private float attackInterval = 1.1f;
        [SerializeField, Min(0f)] private float attackDamage = 10f;

        [Header("Погоня")]
        [Tooltip("Множитель скорости преследователя")]
        [SerializeField, Range(1f, 1.6f)] private float chaserSpeed = 1.15f;

        [Header("Прыжок на дрезину")]
        [SerializeField] private Vector2 leapRange = new Vector2(1f, 5f);
        [SerializeField, Min(0.1f)] private float leapSeconds = 0.55f;
        [SerializeField, Min(0f)] private float leapHeight = 0.9f;
        [SerializeField, Min(0.5f)] private float leapCooldown = 6f;
        [Tooltip("Сколько ударов, вися на борту, прежде чем спрыгнуть")]
        [SerializeField, Min(1)] private int clingHits = 2;

        [Header("Реакция на попадание")]
        [SerializeField, Min(0f)] private float staggerSeconds = 0.3f;
        [SerializeField, Range(0.1f, 1f)] private float staggerSpeed = 0.45f;

        [Header("Вид")]
        [SerializeField] private Renderer body;
        [SerializeField] private Transform visual;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly Vector3[] ClingAnchors =
        {
            new Vector3(-1.25f, 0.1f, 0.35f), new Vector3(1.25f, 0.1f, 0.35f), new Vector3(-1.25f, 0.1f, -0.7f), new Vector3(1.25f, 0.1f, -0.7f)
        };

        private static readonly Mutant[] ClingOwners = new Mutant[4];

        private const float Pace = 0.72f;
        private const float CollisionSkin = 0.055f;
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private MaterialPropertyBlock block;
        private Collider[] colliders;
        private LevelLayout layout;
        private ITrackProgress target;
        private Transform targetTransform;
        private State state = State.Inactive;
        private float health;
        private float speed;
        private float stateTime;
        private float idleFor;
        private float nextAttack;
        private float trackS = float.NaN;
        private float side = 1f;
        private float flash;
        private Vector3 velocity;
        private Vector3 targetVelocity;
        private Action<Mutant> release;
        private DraisineDismount dismount;
        private float strength = 1f;
        private float damageScale = 1f;
        private MutantRig rig;
        private MutantAppearance appearance;
        private float displayedFlash;
        private MutantAudio sounds;
        private Renderer[] skins = Array.Empty<Renderer>();
        private Color skinColor;
        private Behaviour behaviour;
        private int clingSlot = -1;
        private Vector3 leapFrom;
        private float nextLeap;
        private int clingCount;
        private float stagger;
        private float fallSpeed;

        public static event Action<DraisineHitInfo> HitDraisine;
        public static event Action<Mutant> Died;
        public static event Action<Mutant> Spawned;
        public event Action<Mutant, float> Damaged;

        public State Current => state;
        public bool IsAlive => state != State.Dead && state != State.Inactive;
        public float Health => health;
        public float MaxHealth => maxHealth;
        public int Hits { get; private set; }
        public float Strength => strength;
        public Behaviour Kind => behaviour;
        public int Leaps { get; private set; }
        public float Stagger => stagger;
        public MutantRig Rig => rig;
        internal Transform GuardMarkAnchor => appearance?.GuardMarkAnchor;
        public MutantAudio Sounds => sounds;
        public bool HuntingOnFoot => FootTarget() != null;
        public bool Scripted { get; private set; }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            colliders = GetComponentsInChildren<Collider>(true);
            if (visual == null)
                visual = transform;
            rig = GetComponent<MutantRig>();
            sounds = GetComponent<MutantAudio>();
            if (visual != transform)
            {
                var replacement = gameObject.AddComponent<MutantAppearance>();
                if (replacement.Install(visual))
                    appearance = replacement;
                else
                    Destroy(replacement);
            }
            if (body != null)
                skins = Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.sharedMaterial == body.sharedMaterial);
        }

        public void Spawn(Vector3 position, Quaternion rotation, LevelLayout trackLayout, ITrackProgress draisine, Action<Mutant> onRelease) =>
            Spawn(position, rotation, trackLayout, draisine, onRelease, 1f, Behaviour.Ambush);

        public void Spawn(Vector3 position, Quaternion rotation, LevelLayout trackLayout, ITrackProgress draisine, Action<Mutant> onRelease, float power, Behaviour kind)
        {
            behaviour = kind;
            Scripted = false;
            layout = trackLayout;
            target = draisine;
            targetTransform = (draisine as Component)?.transform;
            dismount = targetTransform != null ? targetTransform.GetComponent<DraisineDismount>() : null;
            strength = Mathf.Clamp(power, 0.05f, 1f);
            damageScale = strength < 1f ? Mathf.Clamp01(strength + 0.1f) : 1f;
            release = onRelease;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            visual.localRotation = Quaternion.identity;
            visual.localPosition = Vector3.zero;
            health = maxHealth * strength;
            speed = 0f;
            velocity = Vector3.zero;
            trackS = float.NaN;
            Hits = 0;
            flash = 0f;
            skinColor = Color.clear;
            stagger = 0f;
            fallSpeed = 0f;
            clingCount = 0;
            Leaps = 0;
            nextLeap = Time.time + 0.5f;
            idleFor = UnityEngine.Random.Range(idleTime.x, Mathf.Max(idleTime.x, idleTime.y));
            foreach (var c in colliders)
                c.enabled = true;
            gameObject.SetActive(true);
            rig?.ResetPose();
            displayedFlash = 0f;
            appearance?.ResetPose();
            sounds?.ResetCounters();
            SetState(State.Idle);
            Snap();
            Spawned?.Invoke(this);
        }

        public void AdvanceFromEntrance()
        {
            if (state == State.Idle)
                SetState(State.Chase);
        }

        public void Despawn()
        {
            if (state == State.Inactive)
                return;
            ReleaseSlot();
            state = State.Inactive;
            gameObject.SetActive(false);
            release?.Invoke(this);
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (!IsAlive || amount <= 0f)
                return;
            health -= amount;
            if (Scripted)
                health = Mathf.Max(1f, health);
            flash = 1f;
            stagger = staggerSeconds;
            var force = Mathf.Clamp01(amount / maxHealth);
            rig?.Hit(direction, force);
            MutantFx.Hit(point, -direction, force);
            if (health > 0f)
                sounds?.Growl("growl", 1.2f);
            Damaged?.Invoke(this, amount);
            if (state == State.Idle)
                SetState(State.Chase);
            if (health > 0f)
                return;

            health = 0f;
            SetState(State.Dead);
            foreach (var c in colliders)
                c.enabled = false;
            var away = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (away.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(-away.normalized, Vector3.up);
            MutantFx.Death(transform.position + Vector3.up, direction);
            Died?.Invoke(this);
        }

        private void SetState(State next)
        {
            if (next != State.Leap && next != State.Cling)
                ReleaseSlot();
            if (next == State.Chase && state == State.Idle)
                sounds?.Growl("growl", 0.95f);
            state = next;
            stateTime = 0f;
        }

        private bool TakeSlot()
        {
            var local = targetTransform.InverseTransformPoint(transform.position);
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < ClingAnchors.Length; i++)
            {
                if (ClingOwners[i] != null || ClingAnchors[i].x * local.x < 0f)
                    continue;
                var d = (ClingAnchors[i] - local).sqrMagnitude;
                if (d >= bestDistance)
                    continue;
                bestDistance = d;
                best = i;
            }

            if (best < 0)
                return false;
            clingSlot = best;
            ClingOwners[best] = this;
            return true;
        }

        private void ReleaseSlot()
        {
            if (clingSlot < 0)
                return;
            if (ClingOwners[clingSlot] == this)
                ClingOwners[clingSlot] = null;
            clingSlot = -1;
        }

        private bool TryLeap(float distance, float behind)
        {
            if (behaviour != Behaviour.Leaper || Time.time < nextLeap || stagger > 0f || Mathf.Abs(behind) > 4.5f)
                return false;
            if (distance < leapRange.x || distance > leapRange.y || !TakeSlot())
                return false;
            leapFrom = transform.position;
            Leaps++;
            SetState(State.Leap);
            sounds?.Growl("mutant_attack", 1f);
            return true;
        }

        private void UpdateLeap(float dt)
        {
            if (targetTransform == null || clingSlot < 0 || FootTarget() != null)
            {
                Drop();
                return;
            }

            var anchor = targetTransform.TransformPoint(ClingAnchors[clingSlot]);
            var look = Vector3.ProjectOnPlane(targetTransform.position - transform.position, Vector3.up);
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), turnSpeed * dt);
            visual.localRotation = Quaternion.identity;
            velocity = targetVelocity;

            if (state == State.Leap)
            {
                var t = Mathf.Clamp01(stateTime / leapSeconds);
                var next = Vector3.Lerp(leapFrom, anchor, t) + Vector3.up * (leapHeight * 4f * t * (1f - t));
                var delta = next - transform.position;
                if (delta.sqrMagnitude > 0.0001f && MoveSwept(delta.normalized, delta.magnitude).magnitude + CollisionSkin < delta.magnitude)
                {
                    Drop();
                    return;
                }
                if (t < 1f)
                    return;
                SetState(State.Cling);
                clingCount = 0;
                nextAttack = Time.time;
            }

            transform.position = anchor;
            if (Time.time < nextAttack)
                return;
            if (clingCount >= clingHits)
            {
                Drop();
                return;
            }

            clingCount++;
            side = Mathf.Sign(ClingAnchors[clingSlot].x);
            Strike((targetTransform.position - transform.position).normalized, side);
        }

        private void Drop()
        {
            nextLeap = Time.time + leapCooldown;
            speed = targetVelocity.magnitude;
            SetState(State.Chase);
        }

        private void Strike(Vector3 direction, float hitSide)
        {
            nextAttack = Time.time + attackInterval;
            Hits++;
            HitDraisine?.Invoke(new DraisineHitInfo
            {
                mutant = this,
                position = transform.position,
                direction = direction,
                damage = attackDamage * damageScale * .75f,
                side = hitSide
            });
        }

        private float AttackPhase => Mathf.Clamp01(1f - (nextAttack - Time.time) / attackInterval);

        private bool Hiding => state == State.Idle && FootTarget() == null && IsAhead();

        private void LateUpdate()
        {
            if (rig != null)
                rig.Animate(state, state == State.Dead || state == State.Idle ? 0f : velocity.magnitude, AttackPhase, Hiding, Time.deltaTime);
            appearance?.UpdatePose(state, velocity.magnitude);
        }

        private void Fall(float dt)
        {
            var before = transform.position.y;
            Snap();
            var ground = transform.position.y;
            if (before - ground < 0.05f)
                return;
            fallSpeed += 9.81f * dt;
            var p = transform.position;
            p.y = Mathf.Max(ground, before - fallSpeed * dt);
            transform.position = p;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            if (PeacefulMode.Enabled && !Scripted)
            {
                Despawn();
                return;
            }

            stateTime += dt;
            stagger = Mathf.Max(0f, stagger - dt);
            if (Scripted && state != State.Dead)
            {
                UpdateFlash(dt);
                return;
            }

            TrackTarget(dt);
            UpdateFlash(dt);

            if (MonsterGrace.Active && (state == State.Idle || state == State.Chase || state == State.Attack || state == State.Leap || state == State.Cling))
            {
                HoldOff(dt);
                return;
            }

            switch (state)
            {
                case State.Idle:
                    if (FootTarget() != null)
                    {
                        if (stateTime >= idleFor || FootDistance() < aggroDistance * 0.5f)
                            SetState(State.Chase);
                        break;
                    }

                    var gap = DistanceToTarget();
                    var waiting = waitAhead && IsAhead() && (behaviour == Behaviour.Chaser || gap > aggroDistance);
                    if (waiting && stateTime > maxWait)
                        Despawn();
                    else if ((!waiting && stateTime >= idleFor) || (gap < aggroDistance * 0.5f && behaviour != Behaviour.Chaser))
                        SetState(State.Chase);
                    else if (waiting)
                        FaceTarget(dt);
                    break;
                case State.Chase:
                case State.Attack:
                    if (FootTarget() != null)
                        MoveOnFoot(dt);
                    else
                        Move(dt);
                    break;
                case State.Leap:
                case State.Cling:
                    UpdateLeap(dt);
                    break;
                case State.Dead:
                    Fall(dt);
                    var fall = Mathf.Clamp01(stateTime / 0.45f);
                    visual.localRotation = Quaternion.Euler(-90f * fall * fall, 0f, 0f);
                    visual.localPosition = Vector3.down * Mathf.Clamp01((stateTime - 1.5f) / 1.5f) * 1.2f;
                    if (stateTime > 3f)
                        Despawn();
                    break;
            }
        }

        public void Script(bool on)
        {
            if (!IsAlive)
                return;
            Scripted = on;
            ReleaseSlot();
            if (on)
                SetState(State.Chase);
        }

        public bool Drive(Vector3 position, Vector3 look, bool attacking)
        {
            if (!Scripted || !IsAlive)
                return false;
            var dt = Time.deltaTime;
            var next = attacking ? State.Attack : State.Chase;
            if (state != next)
            {
                state = next;
                stateTime = 0f;
                if (attacking)
                    nextAttack = Time.time + attackInterval * 0.5f;
            }

            velocity = dt > 0f ? (position - transform.position) / dt : Vector3.zero;
            velocity.y = 0f;
            transform.position = position;
            look.y = 0f;
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), turnSpeed * Mathf.Max(dt, 0.02f));
            if (!attacking)
            {
                visual.localRotation = Quaternion.Euler(12f * Mathf.Clamp01(velocity.magnitude / runSpeed), 0f, 0f);
                return false;
            }

            var lunge = Mathf.Clamp01(1f - (nextAttack - Time.time) / attackInterval);
            visual.localRotation = Quaternion.Euler(Mathf.Sin(lunge * Mathf.PI) * 25f, 0f, 0f);
            if (Time.time < nextAttack)
                return false;
            nextAttack = Time.time + attackInterval;
            Hits++;
            sounds?.Growl("mutant_attack", UnityEngine.Random.Range(0.9f, 1.1f));
            return true;
        }

        private void HoldOff(float dt)
        {
            if (state != State.Idle && state != State.Chase)
                SetState(State.Chase);
            var foot = FootTarget();
            var anchor = foot != null ? foot : targetTransform;
            if (anchor == null)
                return;
            var away = transform.position - anchor.position;
            away.y = 0f;
            var distance = away.magnitude;
            var dir = distance > 1e-3f ? away / distance : -transform.forward;
            var gap = MonsterGrace.Radius + 0.5f - distance;
            speed = Mathf.MoveTowards(speed, gap > 0f ? sprintSpeed * Pace : 0f, acceleration * 2f * dt);
            if (gap > 0f)
            {
                var move = Avoid(dir);
                var step = Mathf.Min(speed * dt, gap);
                velocity = MoveSwept(move, step) / dt;
            }
            else
            {
                velocity = Vector3.zero;
            }

            if (dir.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-dir, Vector3.up), turnSpeed * dt);
            visual.localRotation = Quaternion.identity;
            Snap();
        }

        private void TrackTarget(float dt)
        {
            if (targetTransform == null || target == null)
                return;
            var forward = Vector3.ProjectOnPlane(targetTransform.forward, Vector3.up);
            var wanted = forward.sqrMagnitude > 1e-6f ? forward.normalized * target.Speed : Vector3.zero;
            targetVelocity = Vector3.Lerp(targetVelocity, wanted, Mathf.Clamp01(dt * 10f));
        }

        private bool IsAhead()
        {
            if (targetTransform == null)
                return false;
            return Vector3.Dot(targetTransform.forward, transform.position - targetTransform.position) > 2f;
        }

        private void FaceTarget(float dt)
        {
            var look = Vector3.ProjectOnPlane(targetTransform.position - transform.position, Vector3.up);
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), turnSpeed * 0.3f * dt);
        }

        private float DistanceToTarget()
        {
            if (targetTransform == null)
                return float.MaxValue;
            var local = targetTransform.InverseTransformPoint(transform.position);
            var dx = Mathf.Max(0f, Mathf.Abs(local.x) - 0.95f);
            var dz = Mathf.Max(0f, Mathf.Abs(local.z) - 1.2f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void Move(float dt)
        {
            if (targetTransform == null || layout == null || target == null)
                return;

            var draisineS = target.GlobalDistance;
            var index = layout.Locate(draisineS, out _);
            trackS = layout.ProjectGlobal(index, transform.position, out var lateral, float.IsNaN(trackS) ? draisineS : trackS, float.IsNaN(trackS) ? 120f : 25f);
            if (Mathf.Abs(lateral) > 0.3f)
                side = Mathf.Sign(lateral);

            var behind = draisineS - trackS;
            if (Mathf.Abs(behind) > giveUpDistance)
            {
                Despawn();
                return;
            }

            var distance = DistanceToTarget();
            if (state == State.Chase && TryLeap(distance, behind))
                return;
            if (state == State.Chase && distance <= attackRange)
                SetState(State.Attack);
            else if (state == State.Attack && distance > attackRange * 2.5f)
                SetState(State.Chase);

            Vector3 goal;
            if (state == State.Attack || Mathf.Abs(behind) < 4f)
            {
                goal = targetTransform.position + targetTransform.right * (side * sideOffset) + targetVelocity * 0.25f;
            }
            else if (Mathf.Abs(lateral) > sideOffset + 1f)
            {
                var reach = Mathf.Abs(lateral) > 4f ? 1.5f : 5f;
                var ahead = layout.EvaluateGlobal(trackS + Mathf.Clamp(behind, -reach, reach));
                goal = ahead.position + ahead.Right * (side * sideOffset);
            }
            else
            {
                var ahead = layout.EvaluateGlobal(trackS + Mathf.Clamp(behind, -8f, 8f));
                goal = ahead.position + ahead.Right * (side * sideOffset);
            }

            var chasing = behaviour == Behaviour.Chaser;
            var wanted = (behind > (chasing ? 4f : sprintDistance) ? sprintSpeed : runSpeed) * Pace;
            if (chasing)
                wanted *= Mathf.Lerp(1f, chaserSpeed, .6f);
            if (state == State.Attack)
                wanted = Mathf.Min(sprintSpeed * Pace, targetVelocity.magnitude + 1.2f);
            if (stagger > 0f && state == State.Chase)
                wanted *= staggerSpeed;
            speed = Mathf.MoveTowards(speed, wanted, acceleration * dt);

            var to = goal - transform.position;
            to.y = 0f;
            var dir = to.sqrMagnitude > 1e-4f ? to.normalized : transform.forward;
            dir = Avoid(dir);
            var step = Mathf.Min(speed * dt, to.magnitude + (state == State.Attack ? targetVelocity.magnitude * dt : 0f));
            if (state == State.Attack && to.magnitude < 0.3f)
                step = targetVelocity.magnitude * dt;
            velocity = MoveSwept(dir, step) / dt;

            var look = state == State.Attack ? Vector3.ProjectOnPlane(targetTransform.position - transform.position, Vector3.up) : dir;
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), turnSpeed * dt);
            Snap();

            if (state == State.Attack)
            {
                var lunge = Mathf.Clamp01(1f - (nextAttack - Time.time) / attackInterval);
                visual.localRotation = Quaternion.Euler(Mathf.Sin(lunge * Mathf.PI) * 25f, 0f, 0f);
                if (Time.time >= nextAttack && distance <= attackRange && AttackPathClear(targetTransform.position + Vector3.up * .9f))
                {
                    Strike((targetTransform.position - transform.position).normalized, side);
                }
            }
            else
            {
                visual.localRotation = Quaternion.Euler(12f * Mathf.Clamp01(speed / runSpeed), 0f, 0f);
            }
        }

        private Transform FootTarget()
        {
            if (dismount == null || !dismount.OnFoot)
                return null;
            var camera = Camera.main;
            return camera != null ? camera.transform : null;
        }

        private float FootDistance()
        {
            var foot = FootTarget();
            if (foot == null)
                return float.MaxValue;
            var delta = foot.position - transform.position;
            delta.y = 0f;
            return Mathf.Max(0f, delta.magnitude - 0.3f);
        }

        private void MoveOnFoot(float dt)
        {
            var foot = FootTarget();
            var to = foot.position - transform.position;
            to.y = 0f;
            var distance = Mathf.Max(0f, to.magnitude - 0.3f);
            if (distance > giveUpDistance)
            {
                Despawn();
                return;
            }

            if (state == State.Chase && distance <= attackRange)
                SetState(State.Attack);
            else if (state == State.Attack && distance > attackRange * 2.5f)
                SetState(State.Chase);

            var wanted = state == State.Attack ? 0f : runSpeed * Pace * Mathf.Lerp(0.55f, .9f, strength);
            if (stagger > 0f)
                wanted *= staggerSpeed;
            speed = Mathf.MoveTowards(speed, wanted, acceleration * dt);
            var dir = to.sqrMagnitude > 1e-4f ? to.normalized : transform.forward;
            if (state != State.Attack && distance > 2.5f)
                dir = Avoid(dir);
            var step = Mathf.Min(speed * dt, Mathf.Max(0f, distance - attackRange * 0.6f));
            velocity = MoveSwept(dir, step) / dt;
            if (to.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized, Vector3.up), turnSpeed * dt);
            Snap();

            if (state == State.Attack)
            {
                var lunge = Mathf.Clamp01(1f - (nextAttack - Time.time) / attackInterval);
                visual.localRotation = Quaternion.Euler(Mathf.Sin(lunge * Mathf.PI) * 25f, 0f, 0f);
                if (Time.time >= nextAttack && distance <= attackRange && AttackPathClear(foot.position - Vector3.up * .45f))
                {
                    Strike(to.normalized, Mathf.Sign(Vector3.Dot(foot.right, transform.position - foot.position)));
                }
            }
            else
            {
                visual.localRotation = Quaternion.Euler(12f * Mathf.Clamp01(speed / runSpeed), 0f, 0f);
            }
        }

        private bool EnvironmentCollider(Collider c) => c != null &&
            c.GetComponentInParent<Mutant>() == null &&
            c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() == null &&
            (targetTransform == null || !c.transform.IsChildOf(targetTransform));

        private float ClearDistance(Vector3 direction, float distance, out Vector3 wallNormal)
        {
            wallNormal = Vector3.zero;
            if (distance <= .001f)
                return 0f;
            var origin = transform.position;
            var count = Physics.CapsuleCastNonAlloc(origin + Vector3.up * .48f, origin + Vector3.up * 1.16f,
                radius, direction, hits, distance + CollisionSkin, ~0, QueryTriggerInteraction.Ignore);
            var clear = distance;
            for (var i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!EnvironmentCollider(hit.collider) || hit.normal.y > .64f || Vector3.Dot(direction, hit.normal) >= -.02f)
                    continue;
                var allowed = Mathf.Max(0f, hit.distance - CollisionSkin);
                if (allowed >= clear)
                    continue;
                clear = allowed;
                wallNormal = hit.normal;
            }
            return clear;
        }

        private Vector3 Avoid(Vector3 direction)
        {
            if (ClearDistance(direction, 1.45f, out var normal) >= 1.45f)
                return direction;
            var tangent = Vector3.ProjectOnPlane(direction, normal);
            tangent.y = 0f;
            if (tangent.sqrMagnitude < .04f)
                tangent = Vector3.Cross(Vector3.up, normal) * side;
            tangent.Normalize();
            var first = ClearDistance(tangent, .9f, out _);
            var second = ClearDistance(-tangent, .9f, out _);
            return second > first + .2f ? -tangent : tangent;
        }

        private Vector3 MoveSwept(Vector3 direction, float distance)
        {
            var step = direction * ClearDistance(direction, distance, out _);
            transform.position += step;
            return step;
        }

        private bool AttackPathClear(Vector3 point)
        {
            var origin = transform.position + Vector3.up * .9f;
            var delta = point - origin;
            var count = Physics.RaycastNonAlloc(origin, delta.normalized, hits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (EnvironmentCollider(hits[i].collider))
                    return false;
            }
            return true;
        }

        private void Snap()
        {
            var origin = transform.position + Vector3.up * 1.6f;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 5f, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            var y = float.NaN;
            for (var i = 0; i < count; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform) || c.GetComponentInParent<Mutant>() != null)
                    continue;
                if (targetTransform != null && c.transform.IsChildOf(targetTransform))
                    continue;
                if (hits[i].normal.y > .5f && hits[i].point.y <= transform.position.y + 1.02f && hits[i].distance < best)
                {
                    best = hits[i].distance;
                    y = hits[i].point.y;
                }
            }

            if (float.IsNaN(y))
                return;
            var p = transform.position;
            p.y = Mathf.Abs(y - p.y) < 0.6f ? Mathf.MoveTowards(p.y, y, 6f * Time.deltaTime + 0.02f) : y;
            transform.position = p;
        }

        private void UpdateFlash(float dt)
        {
            if (body == null)
                return;
            flash = Mathf.MoveTowards(flash, 0f, dt * 4f);
            if (appearance != null)
            {
                if (!Mathf.Approximately(displayedFlash, flash))
                {
                    displayedFlash = flash;
                    appearance.SetHit(flash);
                }
                return;
            }
            var color = state == State.Dead
                ? Color.Lerp(new Color(0.32f, 0.16f, 0.13f), new Color(0.05f, 0.04f, 0.04f), Mathf.Clamp01(stateTime * 0.8f))
                : new Color(0.32f, 0.16f, 0.13f);
            if (flash <= 0f && color == skinColor)
                return;
            skinColor = flash > 0f ? Color.clear : color;
            foreach (var skin in skins)
            {
                skin.GetPropertyBlock(block);
                block.SetColor(EmissionId, new Color(3f, 0.2f, 0.1f) * flash);
                block.SetColor(BaseColorId, color);
                skin.SetPropertyBlock(block);
            }
        }

        public void Setup(Renderer bodyRenderer, Transform visualRoot)
        {
            body = bodyRenderer;
            visual = visualRoot;
        }
    }
}

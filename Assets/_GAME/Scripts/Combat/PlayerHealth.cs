using System;
using System.Collections;
using UnityEngine;
using Vesper.Atmosphere;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Level;

namespace Vesper.Combat
{
    public struct PlayerHitInfo
    {
        public float strength;
        public float damage;
        public Vector3 point;
        public Vector3 direction;
        public Vector3 localDirection;
        public float side;
    }

    public class PlayerHealth : MonoBehaviour
    {
        [Header("Здоровье")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Tooltip("Урон, который считается ударом силы 1")]
        [SerializeField, Min(0.1f)] private float fullStrengthDamage = 20f;
        [SerializeField, Min(0f)] private float regenDelay = 4f;
        [SerializeField, Min(0f)] private float regenRate = 12f;

        [Header("Провал")]
        [SerializeField, Min(0f)] private float fadeOut = 0.8f;
        [SerializeField, Min(0f)] private float hold = 1.2f;
        [SerializeField, Min(0f)] private float fadeIn = 1.4f;
        [Tooltip("Насколько раньше события ставить чекпоинт, м")]
        [SerializeField, Min(0f)] private float checkpointLead = 12f;

        private static readonly TrackEventKind[] Ambushes = { TrackEventKind.SwampAmbush, TrackEventKind.Ambush, TrackEventKind.MetroAmbush };
        private static readonly TrackEventKind[] NoCheckpoint = { TrackEventKind.Loop, TrackEventKind.DeadEnd, TrackEventKind.Finale, TrackEventKind.BaseArrival };

        private EventDirector director;
        private ITrackProgress progress;
        private float health;
        private float lastHit = float.NegativeInfinity;
        private float checkpoint;
        private bool failing;

        public static PlayerHealth Instance { get; private set; }

        public static event Action<PlayerHitInfo> PlayerHit;
        public static event Action<float> Failed;
        public static event Action<float> Recovered;

        public float Health => health;
        public float MaxHealth => maxHealth;
        public float Checkpoint => checkpoint;
        public bool Failing => failing;
        public int FailCount { get; private set; }
        public bool Invulnerable { get; set; }
        public bool FlashbackShield { get; set; }

        public void SetCheckpoint(float distance) => checkpoint = Mathf.Max(0f, distance);

        private void Awake()
        {
            Instance = this;
            health = maxHealth;
        }

        private void OnEnable() => Mutant.HitDraisine += OnMutantHit;

        private void OnDisable() => Mutant.HitDraisine -= OnMutantHit;

        private void Start()
        {
            director = EventDirector.Instance;
            if (director == null)
                return;
            progress = director.Progress;
            director.Entered += OnEventEntered;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (director != null)
                director.Entered -= OnEventEntered;
        }

        private void OnEventEntered(TrackEvent e)
        {
            if (e.manual || Array.IndexOf(NoCheckpoint, e.kind) >= 0)
                return;
            var point = SafePoint(Mathf.Max(0f, e.distance - checkpointLead));
            if (point <= checkpoint)
                return;
            checkpoint = point;
            Debug.Log($"[PlayerHealth] Чекпоинт {checkpoint:0} м ({e.id})", this);
        }

        private float SafePoint(float point)
        {
            var moved = true;
            for (var guard = 0; moved && guard < 8; guard++)
            {
                moved = false;
                foreach (var e in director.List.events)
                {
                    if (e.manual || Array.IndexOf(Ambushes, e.kind) < 0 || !e.Contains(point))
                        continue;
                    point = Mathf.Max(0f, e.distance - checkpointLead);
                    moved = true;
                }
            }

            return point;
        }

        private void OnMutantHit(DraisineHitInfo hit)
        {
            var draisine = (progress as Component)?.transform;
            var local = draisine != null ? draisine.InverseTransformDirection(hit.direction) : hit.direction;
            Hit(new PlayerHitInfo
            {
                damage = hit.damage,
                strength = Mathf.Clamp01(hit.damage / fullStrengthDamage),
                point = hit.position,
                direction = hit.direction,
                localDirection = local,
                side = hit.side
            });
        }

        public void Hit(PlayerHitInfo info)
        {
            if (failing)
                return;
            lastHit = Time.time;
            if (!Invulnerable && !FlashbackShield)
                health = Mathf.Max(0f, health - info.damage);
            PlayerHit?.Invoke(info);
            if (health <= 0f)
                StartCoroutine(Fail());
        }

        public void DebugHit(float damage)
        {
            var camera = Camera.main;
            var forward = camera != null ? camera.transform.forward : Vector3.forward;
            var right = camera != null ? camera.transform.right : Vector3.right;
            var side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            var direction = (-right * side + forward * 0.2f).normalized;
            var draisine = (progress as Component)?.transform;
            Hit(new PlayerHitInfo
            {
                damage = damage,
                strength = Mathf.Clamp01(damage / fullStrengthDamage),
                point = (camera != null ? camera.transform.position : Vector3.zero) - direction,
                direction = direction,
                localDirection = draisine != null ? draisine.InverseTransformDirection(direction) : direction,
                side = side
            });
        }

        private void Update()
        {
            if (failing || health >= maxHealth || Time.time - lastHit < regenDelay)
                return;
            health = Mathf.Min(maxHealth, health + regenRate * Time.deltaTime);
        }

        private IEnumerator Fail()
        {
            failing = true;
            FailCount++;
            Debug.Log($"[PlayerHealth] Провал: откат на {checkpoint:0} м", this);
            Failed?.Invoke(checkpoint);
            var fade = TimeOfDayController.Instance;
            fade?.FadeTo(1f, fadeOut);
            yield return new WaitForSeconds(fadeOut + 0.05f);

            MutantSpawner.Instance?.DespawnAll();
            var dismount = (progress as Component)?.GetComponent<DraisineDismount>();
            if (dismount != null && dismount.OnFoot)
                dismount.ForceMount();
            progress?.PlaceAt(checkpoint);
            health = maxHealth;
            yield return new WaitForSeconds(hold);

            fade?.FadeTo(0f, fadeIn);
            failing = false;
            MonsterGrace.Arm();
            Recovered?.Invoke(checkpoint);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PlayerHit = null;
            Failed = null;
            Recovered = null;
        }
    }
}

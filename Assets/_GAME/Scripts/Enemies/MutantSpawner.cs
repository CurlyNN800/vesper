using System.Collections.Generic;
using UnityEngine;
using Vesper.Events;
using Vesper.Level;

namespace Vesper.Enemies
{
    public class MutantSpawner : MonoBehaviour
    {
        [SerializeField] private Mutant prefab;
        [SerializeField] private LevelLayout layout;
        [Tooltip("Компонент, реализующий ITrackProgress (дрезина)")]
        [SerializeField] private MonoBehaviour progressSource;
        [SerializeField, Min(1)] private int poolSize = 16;
        [Tooltip("Больше этого одновременно живых мутантов не будет")]
        [SerializeField, Min(1)] private int maxActive = 10;
        [Tooltip("Какие события сами спавнят мутантов на своих точках")]
        [SerializeField] private TrackEventKind[] spawnOn = { TrackEventKind.SwampAmbush, TrackEventKind.Ambush };
        [SerializeField] private bool despawnOnJump = true;
        [Tooltip("Лёгкие монстры: события, где мутанты слабее")]
        [SerializeField] private TrackEventKind[] lightOn = { TrackEventKind.SwampAmbush, TrackEventKind.Ambush };
        [Tooltip("Сила лёгкого мутанта: множитель здоровья, урона и скорости")]
        [SerializeField, Range(0.1f, 1f)] private float lightStrength = 0.45f;

        private readonly Stack<Mutant> free = new Stack<Mutant>();
        private readonly List<Mutant> active = new List<Mutant>();
        private ITrackProgress progress;
        private EventDirector director;

        public static MutantSpawner Instance { get; private set; }

        public int ActiveCount => active.Count;
        public int MaxActive => maxActive;
        public IReadOnlyList<Mutant> Active => active;
        public ITrackProgress Progress => progress;

        public void Setup(Mutant mutantPrefab, LevelLayout trackLayout, MonoBehaviour source)
        {
            prefab = mutantPrefab;
            layout = trackLayout;
            progressSource = source;
        }

        private void Awake()
        {
            Instance = this;
            progress = progressSource as ITrackProgress ?? progressSource?.GetComponent<ITrackProgress>();
            if (prefab == null || layout == null || progress == null)
            {
                Debug.LogError("[MutantSpawner] Нужны префаб мутанта, LevelLayout и ITrackProgress.", this);
                enabled = false;
                return;
            }

            for (var i = 0; i < poolSize; i++)
                free.Push(Create(i));
        }

        private Mutant Create(int index)
        {
            var mutant = Instantiate(prefab, transform);
            mutant.name = $"Mutant_{index:00}";
            mutant.gameObject.SetActive(false);
            return mutant;
        }

        private void Start()
        {
            director = EventDirector.Instance;
            if (director == null)
                return;
            foreach (var kind in spawnOn)
                director.Subscribe(kind, OnAmbush);
            director.Jumped += OnJumped;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (director == null)
                return;
            foreach (var kind in spawnOn)
                director.Unsubscribe(kind, OnAmbush);
            director.Jumped -= OnJumped;
        }

        private void OnAmbush(TrackEvent e)
        {
            var spawned = 0;
            var strength = System.Array.IndexOf(lightOn, e.kind) >= 0 ? lightStrength : 1f;
            foreach (var point in e.spawns)
            {
                if (Spawn(point.position, point.rotation, strength, Mix(spawned)) != null)
                    spawned++;
            }

            Debug.Log($"[MutantSpawner] {e.id}: заспавнено {spawned} из {e.spawns.Count}, живых {active.Count}/{maxActive}", this);
        }

        private void OnJumped(TrackEvent e)
        {
            if (despawnOnJump)
                DespawnAll();
        }

        public Mutant Spawn(Vector3 position, Quaternion rotation) => Spawn(position, rotation, 1f);

        public static Mutant.Behaviour Mix(int index) => (Mutant.Behaviour)(index % 3);

        public Mutant Spawn(Vector3 position, Quaternion rotation, float strength) => Spawn(position, rotation, strength, Mutant.Behaviour.Ambush);

        public Mutant Spawn(Vector3 position, Quaternion rotation, float strength, Mutant.Behaviour behaviour)
        {
            if (PeacefulMode.Enabled || active.Count >= maxActive || progress == null || progress.GlobalDistance < 30f || Vesper.Combat.WeaponSelector.Instance == null || !Vesper.Combat.WeaponSelector.Instance.PistolAcquired)
                return null;
            var mutant = free.Count > 0 ? free.Pop() : null;
            if (mutant == null)
            {
                if (active.Count + free.Count >= poolSize * 2)
                    return null;
                mutant = Create(active.Count + free.Count);
            }

            active.Add(mutant);
            mutant.Spawn(position, rotation, layout, progress, Release, strength, behaviour);
            return mutant;
        }

        public Mutant SpawnScripted(Vector3 position, Quaternion rotation)
        {
            var mutant = free.Count > 0 ? free.Pop() : null;
            if (mutant == null)
            {
                if (active.Count + free.Count >= poolSize * 2)
                    return null;
                mutant = Create(active.Count + free.Count);
            }

            active.Add(mutant);
            mutant.Spawn(position, rotation, layout, progress, Release, 1f, Mutant.Behaviour.Ambush);
            mutant.Script(true);
            return mutant;
        }

        public void DespawnAll()
        {
            for (var i = active.Count - 1; i >= 0; i--)
                active[i].Despawn();
        }

        private void Release(Mutant mutant)
        {
            if (active.Remove(mutant))
                free.Push(mutant);
        }
    }
}

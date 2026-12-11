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
        private bool hutScarePlayed;
        private bool baseExteriorPlayed;
        private bool baseInteriorPlayed;
        private DraisineDismount dismount;
        private readonly HashSet<Mutant> stationEnemies = new HashSet<Mutant>();
        private enum StationPhase { None, OnFoot, Remounted, TurretWave }
        private StationPhase stationPhase;
        private bool stationComplete;
        private bool stationReturnPrompt;
        private float stationWaveTime;
        private float roarStartedAt;
        private int stationWave;
        private float tunnelEntrance;
        private float stationTurretDistance;
        private GameObject stationStand;
        private GameObject stationPortal;
        private AudioSource stationRoar;
        private static readonly int[] StationWaveSizes = { 1, 2, 2, 2 };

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
            Vesper.Combat.PlayerHealth.Failed += OnPlayerFailed;
        }


        private void Update()
        {
            if (director == null || Vesper.UI.GameFlow.Instance?.Current != Vesper.UI.GameFlow.State.Playing ||
                Vesper.Cutscenes.VideoCutscene.Active != null)
                return;

            UpdateStation();
            UpdateBaseEnemies();
            if (progress.Speed > 0.4f)
                return;

            if (!hutScarePlayed && director.IsInside(TrackEventKind.HutStop))
                hutScarePlayed = SpawnAtStop(-1f);

        }


        private void UpdateStation()
        {
            if (Vesper.Combat.PlayerHealth.Instance?.Failing == true)
                return;

            if (dismount == null)
                dismount = (progress as Component)?.GetComponent<DraisineDismount>();
            if (dismount == null)
                return;

            if (!director.IsInside(TrackEventKind.Station))
            {
                if (stationPhase != StationPhase.None)
                    FinishStation();
                else
                    ClearStationProps();
                return;
            }

            if (stationComplete || Vesper.Flashbacks.Flashback.Instance?.Running == true || PeacefulMode.Enabled)
            {
                if (stationPhase != StationPhase.None)
                    FinishStation();
                return;
            }

            if (stationStand == null && stationPortal == null)
                SetupStationDefense();
            stationEnemies.RemoveWhere(mutant => !mutant.IsAlive);
            switch (stationPhase)
            {
                case StationPhase.None:
                    if (!dismount.OnFoot || Mathf.Abs(progress.GlobalDistance - stationTurretDistance) > 22f ||
                        Vesper.Combat.WeaponSelector.Instance?.PistolAcquired != true)
                        return;
                    (progress as ITrackSpeedLimit)?.SetSpeedLimit(stationEnemies, 0f);
                    stationPhase = StationPhase.OnFoot;
                    SpawnStation(tunnelEntrance - progress.GlobalDistance + 3f, -.85f, .55f);
                    SpawnStation(tunnelEntrance - progress.GlobalDistance + 7f, .85f, .6f);
                    Vesper.Cutscenes.SubtitleCard.Show("На платформе мутанты. Держите пистолет наготове.", 4f);
                    break;
                case StationPhase.OnFoot:
                    if (stationEnemies.Count > 0 || !dismount.OnFoot && dismount.Current == DraisineDismount.State.NoRider)
                        return;
                    if (dismount.OnFoot)
                    {
                        if (!stationReturnPrompt)
                        {
                            stationReturnPrompt = true;
                            Vesper.Cutscenes.SubtitleCard.Show("Платформа чиста. Осмотрите станцию и вернитесь к дрезине.", 5f);
                        }
                        return;
                    }
                    stationPhase = StationPhase.Remounted;
                    stationWave = 0;
                    roarStartedAt = Time.time;
                    stationWaveTime = roarStartedAt + 12f;
                    if (stationRoar != null)
                        stationRoar.Play();
                    Vesper.Audio.AudioManager.PlayAt("station_relay", stationPortal != null ? stationPortal.transform.position : transform.position, .8f, .8f);
                    Vesper.Cutscenes.SubtitleCard.Show("Рёв из туннеля. Сойдите с дрезины и займите турель рядом с платформой.", 8f);
                    break;
                case StationPhase.Remounted:
                    if (stationRoar != null)
                        stationRoar.volume = Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(roarStartedAt, stationWaveTime, Time.time)) * Vesper.Audio.AudioManager.EffectsMaster;
                    if (Time.time < stationWaveTime)
                        return;
                    stationRoar?.Stop();
                    stationPhase = StationPhase.TurretWave;
                    goto case StationPhase.TurretWave;
                case StationPhase.TurretWave:
                    if (stationWave < StationWaveSizes.Length)
                    {
                        if (Time.time >= stationWaveTime && CanSpawnWave(StationWaveSizes[stationWave]))
                        {
                            SpawnStationWave(StationWaveSizes[stationWave++]);
                            stationWaveTime = Time.time + 5.2f;
                        }
                        return;
                    }
                    if (stationEnemies.Count == 0)
                    {
                        FinishStation();
                        Vesper.Cutscenes.SubtitleCard.Show("Путь свободен. Можно разгонять дрезину.", 4f);
                    }
                    break;
            }
        }

        private void SetupStationDefense()
        {
            var station = director.List.Find(TrackEventKind.Station);
            if (station == null)
                return;
            stationTurretDistance = station.distance + station.length * .5f;
            var pose = layout.EvaluateGlobal(stationTurretDistance);
            var gunPosition = pose.Offset(2.45f, .9f);

            var turrets = Vesper.Combat.WeaponSelector.Instance?.Turrets;
            var template = turrets != null && turrets.Count > 0 ? turrets[0] : null;
            if (template != null)
            {
                stationStand = new GameObject("Турель станции");
                stationStand.transform.SetPositionAndRotation(gunPosition, pose.FlatRotation);
                AddStationBlock(stationStand.transform, "Опора", new Vector3(0f, .32f, 0f), new Vector3(.82f, .64f, .82f));
                var turret = Instantiate(template, stationStand.transform);
                turret.name = "Станковая турель";
                turret.transform.localPosition = Vector3.up * .19f;
                turret.transform.localRotation = Quaternion.identity;
                turret.transform.localScale = Vector3.one * 1.23f;
                turret.ConfigureStationMount(stationStand.transform);
            }

            tunnelEntrance = station.End - 7f;
            var entrance = layout.EvaluateGlobal(tunnelEntrance);
            stationPortal = new GameObject("Выход мутантов из туннеля");
            stationPortal.transform.SetPositionAndRotation(entrance.position, entrance.FlatRotation);
            AddStationBlock(stationPortal.transform, "Левая стойка", new Vector3(-2.2f, 1.2f, 0f), new Vector3(.42f, 2.4f, .55f));
            AddStationBlock(stationPortal.transform, "Правая стойка", new Vector3(2.2f, 1.2f, 0f), new Vector3(.42f, 2.4f, .55f));
            AddStationBlock(stationPortal.transform, "Перекрытие", new Vector3(0f, 2.65f, 0f), new Vector3(4.8f, .5f, .55f));
            var marker = Vesper.Finale.OutpostDressing.Box(stationPortal.transform, "Туннельный сигнал",
                new Vector3(-2.01f, 1.76f, -.32f), new Vector3(.16f, .23f, .1f), Vesper.Finale.OutpostDressing.Amber);
            marker.GetComponent<Collider>().enabled = false;
            var signal = marker.AddComponent<Light>();
            signal.color = new Color(1f, .33f, .12f);
            signal.range = 3.8f;
            signal.intensity = 1.9f;
            stationRoar = stationPortal.AddComponent<AudioSource>();
            stationRoar.playOnAwake = false;
            stationRoar.loop = true;
            stationRoar.spatialBlend = .85f;
            stationRoar.minDistance = 9f;
            stationRoar.maxDistance = 55f;
            stationRoar.pitch = .76f;
            stationRoar.clip = Vesper.Audio.AudioManager.ClipFor("distant_growl");
        }

        private static void AddStationBlock(Transform parent, string label, Vector3 position, Vector3 scale) =>
            Vesper.Finale.OutpostDressing.Box(parent, label, position, scale, Vesper.Finale.OutpostDressing.Metal);

        private bool CanSpawnWave(int count) => active.Count + count <= maxActive;

        private void SpawnStationWave(int count)
        {
            for (var i = 0; i < count; i++)
                SpawnStation(tunnelEntrance - progress.GlobalDistance + 4f + i * 2.5f, count == 1 ? 0f : i == 0 ? -1.15f : 1.15f, .76f);
        }

        private void UpdateBaseEnemies()
        {
            if (dismount?.OnFoot != true || !Vesper.Finale.FinaleEvents.Arrived || Vesper.Finale.FinaleEvents.Started || Camera.main == null)
                return;
            if (!baseExteriorPlayed)
                baseExteriorPlayed = SpawnAtStop(-1f);
            if (baseInteriorPlayed)
                return;

            var transmitter = Vesper.Finale.Transmitter.Current;
            if (transmitter == null || Vector3.Distance(Camera.main.transform.position, transmitter.transform.position) > 12f)
                return;
            var point = transmitter.transform.position + transmitter.transform.right * 2.3f;
            baseInteriorPlayed = Spawn(point, transmitter.transform.rotation, .65f, Mutant.Behaviour.Ambush) != null;
        }

        private void SpawnStation(float ahead, float lateral, float strength)
        {
            var pose = layout.EvaluateGlobal(progress.GlobalDistance + ahead);
            var position = pose.position + pose.Right * lateral;
            var mutant = Spawn(position, Quaternion.LookRotation(-pose.FlatForward), strength, Mutant.Behaviour.Leaper);
            if (mutant == null)
                return;
            mutant.AdvanceFromEntrance();
            stationEnemies.Add(mutant);
        }

        private void FinishStation()
        {
            (progress as ITrackSpeedLimit)?.ClearSpeedLimit(stationEnemies);
            stationPhase = StationPhase.None;
            stationEnemies.Clear();
            stationComplete = true;
            ClearStationProps();
        }

        private void ClearStationProps()
        {
            if (stationStand != null)
                Destroy(stationStand);
            if (stationPortal != null)
                Destroy(stationPortal);
            stationStand = null;
            stationPortal = null;
            stationRoar = null;
        }

        private bool SpawnAtStop(float side)
        {
            var pose = layout.EvaluateGlobal(progress.GlobalDistance + 3f);
            var position = pose.position + pose.Right * (side * 4f);
            return Spawn(position, Quaternion.LookRotation(-pose.Right * side), 0.4f, Mutant.Behaviour.Leaper) != null;
        }

        private void OnDestroy()
        {
            FinishStation();
            if (Instance == this)
                Instance = null;
            if (director == null)
                return;
            foreach (var kind in spawnOn)
                director.Unsubscribe(kind, OnAmbush);
            director.Jumped -= OnJumped;
            Vesper.Combat.PlayerHealth.Failed -= OnPlayerFailed;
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

        private void OnPlayerFailed(float checkpoint)
        {
            if (stationPhase != StationPhase.None)
                ResetStation();
        }

        private void ResetStation()
        {
            FinishStation();
            stationComplete = false;
            stationReturnPrompt = false;
        }

        private void OnJumped(TrackEvent e)
        {
            ResetStation();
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
            stationEnemies.Remove(mutant);
            if (active.Remove(mutant))
                free.Push(mutant);
        }
    }
}

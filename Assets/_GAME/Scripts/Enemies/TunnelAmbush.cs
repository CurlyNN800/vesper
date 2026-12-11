using System;
using System.Collections.Generic;
using UnityEngine;
using Vesper.Events;
using Vesper.Level;

namespace Vesper.Enemies
{
    public class TunnelAmbush : MonoBehaviour
    {
        [SerializeField] private MutantSpawner spawner;
        [SerializeField] private LevelLayout layout;
        [SerializeField] private TrackEventKind kind = TrackEventKind.MetroAmbush;

        [Header("Дрезина")]
        [Tooltip("Ограничение скорости дрезины во время засады, м/с")]
        [SerializeField, Min(0f)] private float speedLimit = 4f;

        [Header("Волны")]
        [SerializeField, Min(0.1f)] private float firstWaveDelay = 1f;
        [SerializeField, Min(0.5f)] private float waveInterval = 9f;
        [SerializeField, Min(1)] private int firstWaveSize = 1;
        [SerializeField, Min(1)] private int maxWaveSize = 2;
        [Tooltip("Боковые проходы впереди: от и до, м от дрезины")]
        [SerializeField] private Vector2 aheadRange = new Vector2(6f, 45f);
        [Tooltip("Сзади по тоннелю, м от дрезины")]
        [SerializeField] private Vector2 behindRange = new Vector2(14f, 24f);
        [Tooltip("Сила мутантов туннеля: множитель здоровья, урона и скорости (1 — полная)")]
        [SerializeField, Range(0.1f, 1f)] private float strength = 0.45f;

        private TrackEvent current;
        private ITrackSpeedLimit limiter;
        private float nextWave;
        private int wave;

        public event Action<TrackEvent> AmbushStarted;
        public event Action<TrackEvent> AmbushEnded;
        public event Action<int, int> WaveSpawned;

        public bool Active => current != null;
        public int Wave => wave;
        public float Strength => strength;

        public void Setup(MutantSpawner mutants, LevelLayout trackLayout)
        {
            spawner = mutants;
            layout = trackLayout;
        }

        private void Start()
        {
            var director = EventDirector.Instance;
            if (director == null || spawner == null)
            {
                enabled = false;
                return;
            }

            director.Subscribe(kind, Begin, End);
            director.Jumped += _ => End(current);
        }

        private void Begin(TrackEvent e)
        {
            current = e;
            wave = 0;
            nextWave = Time.time + firstWaveDelay;
            limiter = spawner.Progress as ITrackSpeedLimit;
            limiter?.SetSpeedLimit(this, speedLimit);
            Debug.Log($"[TunnelAmbush] Засада {e.id}: скорость ≤ {speedLimit} м/с{(limiter == null ? " (дрезина не поддерживает ITrackSpeedLimit)" : "")}", this);
            AmbushStarted?.Invoke(e);
        }

        private void End(TrackEvent e)
        {
            if (current == null)
                return;
            limiter?.ClearSpeedLimit(this);
            Debug.Log($"[TunnelAmbush] Засада {current.id} закончилась после {wave} волн", this);
            AmbushEnded?.Invoke(current);
            current = null;
        }

        private void OnDestroy() => limiter?.ClearSpeedLimit(this);

        private void Update()
        {
            if (current == null || Time.time < nextWave)
                return;
            nextWave = Time.time + waveInterval;
            SpawnWave();
        }

        private void SpawnWave()
        {
            var d = spawner.Progress.GlobalDistance;
            var size = Mathf.Min(maxWaveSize, firstWaveSize + wave);
            var candidates = new List<SpawnPoint>();
            foreach (var point in current.spawns)
            {
                var delta = point.distance - d;
                var ahead = delta >= aheadRange.x && delta <= aheadRange.y;
                var behind = -delta >= behindRange.x && -delta <= behindRange.y;
                if (point.distance >= 0f && (layout == null || point.distance <= layout.TotalLength) &&
                    Mathf.Abs(point.lateral) > 3f && (ahead || behind))
                    candidates.Add(point);
            }

            var spawned = 0;
            for (var i = 0; i < Mathf.Min(size, candidates.Count); i++)
            {
                var point = candidates[(i + wave) % candidates.Count];
                var mutant = spawner.Spawn(point.position, point.rotation, strength, Mutant.Behaviour.Ambush);
                if (mutant == null)
                    continue;
                mutant.AdvanceFromEntrance();
                spawned++;
            }

            wave++;
            Debug.Log($"[TunnelAmbush] Волна {wave}: {spawned} мутантов (из размеченных проходов {candidates.Count} точек), живых {spawner.ActiveCount}", this);
            WaveSpawned?.Invoke(wave, spawned);
        }
    }
}

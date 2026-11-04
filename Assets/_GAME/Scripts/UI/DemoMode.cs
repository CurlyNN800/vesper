using System;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;

namespace Vesper.UI
{
    public class DemoMode : MonoBehaviour
    {
        public enum Chapter
        {
            Forest,
            Metro,
            Base,
            Finale
        }

        [Header("Старт главы")]
        [Tooltip("За сколько метров до входа в тоннель стартует глава «Метро»")]
        [SerializeField, Min(0f)] private float metroLead = 8f;
        [Tooltip("За сколько метров до выхода из тоннеля стартует глава «База»")]
        [SerializeField, Min(0f)] private float baseLead = 6f;
        [Tooltip("Сколько ждать загрузку локации, с")]
        [SerializeField, Min(1f)] private float loadTimeout = 30f;
        [SerializeField, Min(0f)] private float fadeOut = 0.3f;
        [SerializeField, Min(0f)] private float fadeIn = 1f;

        [Header("Короткий маршрут")]
        [Tooltip("Скорость на перегонах без событий, м/с")]
        [SerializeField, Min(1f)] private float fastSpeed = 8f;
        [Tooltip("За сколько метров до события возвращать обычную скорость")]
        [SerializeField, Min(0f)] private float eventLead = 8f;

        private EventDirector director;
        private ITrackProgress progress;
        private ITrackCruise cruise;
        private ITrackSpeedLimit limiter;
        private LevelLayout layout;

        public static DemoMode Instance { get; private set; }

        public static event Action<Chapter> ChapterReady;

        public bool Busy { get; private set; }
        public bool Active { get; private set; }
        public bool ShortRoute { get; private set; }
        public float FastSpeed => fastSpeed;

        private void Awake() => Instance = this;

        private void Start()
        {
            director = EventDirector.Instance;
            progress = director != null ? director.Progress : null;
            cruise = progress as ITrackCruise;
            limiter = progress as ITrackSpeedLimit;
            var arrival = FindFirstObjectByType<BaseArrival>();
            layout = arrival != null ? arrival.Layout : null;
            PlayerHealth.Recovered += OnRecovered;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            PlayerHealth.Recovered -= OnRecovered;
            limiter?.ClearSpeedLimit(this);
        }

        private void OnRecovered(float checkpoint)
        {
            if (Active)
                cruise?.SetTargetSpeed(cruise.CruiseSpeed);
        }

        public float StartPoint(Chapter chapter)
        {
            var list = director != null ? director.List : null;
            if (list == null || layout == null)
                return 0f;
            switch (chapter)
            {
                case Chapter.Metro:
                    return Mathf.Max(0f, list.Find(TrackEventKind.TunnelEntry).distance - metroLead);
                case Chapter.Base:
                    return Mathf.Max(0f, list.Find(TrackEventKind.TunnelExit).distance - baseLead);
                case Chapter.Finale:
                    return layout.TotalLength - 0.6f;
                default:
                    return 0f;
            }
        }

        public void StartChapter(Chapter chapter)
        {
            if (Busy || GameFlow.Instance == null || progress == null)
                return;
            Debug.Log($"[Demo] Глава {chapter}", this);
            Active = true;
            StartCoroutine(Begin(chapter));
        }

        public void StartShortRoute()
        {
            if (Busy || GameFlow.Instance == null || cruise == null)
                return;
            Debug.Log($"[Demo] Короткий маршрут: {fastSpeed:0.#} м/с на перегонах", this);
            Active = true;
            ShortRoute = true;
            GameFlow.Instance.StartGame();
            ChapterReady?.Invoke(Chapter.Forest);
        }

        private IEnumerator Begin(Chapter chapter)
        {
            if (chapter == Chapter.Forest)
            {
                GameFlow.Instance.StartGame();
                ChapterReady?.Invoke(chapter);
                yield break;
            }

            Busy = true;
            var time = TimeOfDayController.Instance;
            time?.FadeTo(1f, fadeOut);
            yield return Realtime(fadeOut + 0.05f);

            var point = StartPoint(chapter);
            MarkPassed(point);
            progress.PlaceAt(point);
            PlayerHealth.Instance?.SetCheckpoint(point);

            var sceneName = layout.GetSceneName(layout.Locate(point, out _));
            var end = Time.realtimeSinceStartup + loadTimeout;
            while (Time.realtimeSinceStartup < end && !Ready(sceneName))
                yield return null;
            if (!Ready(sceneName))
                Debug.LogError($"[Demo] Локация {sceneName} не загрузилась за {loadTimeout:0} с.", this);

            yield return null;
            var location = LocationAtmosphere.ForScene(SceneManager.GetSceneByName(sceneName));
            if (time != null && location != null && location.DefaultPreset != null)
                time.SetImmediate(location.DefaultPreset);

            GameFlow.Instance.StartGame();
            if (chapter == Chapter.Finale)
                yield return ToTransmitter();
            else
            {
                cruise?.SetTargetSpeed(cruise.CruiseSpeed);
                PlayerRecenter.Instance?.Recenter();
            }

            time?.FadeTo(0f, fadeIn);
            Busy = false;
            ChapterReady?.Invoke(chapter);
        }

        private static bool Ready(string sceneName)
        {
            var scene = SceneManager.GetSceneByName(sceneName);
            return scene.isLoaded && SceneManager.GetActiveScene() == scene;
        }

        private void MarkPassed(float point)
        {
            var cutscenes = CutscenePlayer.Instance;
            foreach (var e in director.List.events)
            {
                if (e.manual || e.End > point)
                    continue;
                cutscenes?.MarkPlayed(cutscenes.IdFor(e.kind));
                if (e.kind == TrackEventKind.DarkHour)
                    DarkHourDirector.Instance?.MarkPlayed();
            }

            cutscenes?.StopCurrent();
        }

        private IEnumerator ToTransmitter()
        {
            var end = Time.realtimeSinceStartup + loadTimeout;
            while (Time.realtimeSinceStartup < end && (!FinaleEvents.Arrived || Transmitter.Current == null))
                yield return null;

            var dismount = (progress as Component)?.GetComponent<DraisineDismount>();
            var transmitter = Transmitter.Current;
            if (dismount == null || transmitter == null || !dismount.TryDismount())
            {
                Debug.LogError("[Demo] Не удалось поставить игрока у передатчика: он остаётся на дрезине.", this);
                PlayerRecenter.Instance?.Recenter();
                yield break;
            }

            yield return null;
            PlaceAtTransmitter(transmitter);
        }

        private static void PlaceAtTransmitter(Transmitter transmitter)
        {
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin == null || origin.Camera == null)
                return;
            var spot = transmitter.transform.position + transmitter.transform.forward;
            var ground = spot.y - 1.1f;
            if (Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                ground = hit.point.y;

            var eye = origin.Camera.transform;
            var position = origin.transform.position;
            origin.transform.position = new Vector3(position.x + spot.x - eye.position.x, ground, position.z + spot.z - eye.position.z);
            var from = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
            var to = Vector3.ProjectOnPlane(transmitter.Lever.position - eye.position, Vector3.up);
            if (from.sqrMagnitude > 1e-4f && to.sqrMagnitude > 1e-4f)
                origin.transform.RotateAround(eye.position, Vector3.up, Vector3.SignedAngle(from, to, Vector3.up));
            Physics.SyncTransforms();
        }

        private static IEnumerator Realtime(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
                yield return null;
        }

        private bool Calm(float distance)
        {
            foreach (var e in director.List.events)
            {
                if (!e.manual && distance >= e.distance - eventLead && distance < e.End + 2f)
                    return false;
            }

            return true;
        }

        private void Update()
        {
            if (!ShortRoute || cruise == null || GameFlow.Instance == null || GameFlow.Instance.Current != GameFlow.State.Playing)
                return;
            cruise.SetTargetSpeed(fastSpeed);
            if (limiter == null)
                return;
            if (Calm(progress.GlobalDistance))
                limiter.ClearSpeedLimit(this);
            else
                limiter.SetSpeedLimit(this, cruise.CruiseSpeed);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ChapterReady = null;
    }
}

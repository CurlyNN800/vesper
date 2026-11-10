using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
using Vesper.Events;
using Vesper.UI;

namespace Vesper.Level
{
    public class StartOnFoot : MonoBehaviour
    {
        public const string MarkerName = "Marker_PlayerStart";

        [Tooltip("Начинать пешком, только если дрезина стоит у начала пути ближе этого, м")]
        [SerializeField, Min(0f)] private float maxStartDistance = 5f;
        [Tooltip("Сколько ждать загрузки леса и recenter, с")]
        [SerializeField, Min(0f)] private float sceneWait = 20f;
        [SerializeField, Min(0f)] private float fadeIn = 1.2f;

        public static bool Skip { get; set; }
        public static StartOnFoot Instance { get; private set; }

        private ITrackProgress progress;
        private DraisineDismount dismount;
        private bool begun;
        private bool watching;

        public bool Placed { get; private set; }
        public bool Boarded { get; private set; }
        public Vector3 StartPoint { get; private set; }

        private void Awake() => Instance = this;

        private void OnEnable() => GameFlow.StateChanged += OnStateChanged;

        private void OnDisable() => GameFlow.StateChanged -= OnStateChanged;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            progress = EventDirector.Instance != null ? EventDirector.Instance.Progress : null;
            dismount = (progress as Component)?.GetComponent<DraisineDismount>();
            if (GameFlow.Instance == null || GameFlow.Instance.Current == GameFlow.State.Playing)
                Begin();
        }

        private void OnStateChanged(GameFlow.State state)
        {
            if (state == GameFlow.State.Playing)
                Begin();
        }

        private void Begin()
        {
            if (begun || !isActiveAndEnabled)
                return;
            begun = true;
            StartCoroutine(Routine());
        }

        private bool Wanted() =>
            !Skip && progress != null && dismount != null && (DemoMode.Instance == null || !DemoMode.Instance.ShortRoute) && progress.GlobalDistance <= maxStartDistance;

        private IEnumerator Routine()
        {
            yield return null;
            if (!Wanted())
                yield break;

            var seat = dismount.GetComponentInChildren<DraisineSeat>(true);
            var end = Time.realtimeSinceStartup + sceneWait;
            Transform marker = null;
            var nextSearch = 0f;
            while (Time.realtimeSinceStartup < end)
            {
                if (marker == null && Time.realtimeSinceStartup >= nextSearch)
                {
                    marker = FindMarker();
                    nextSearch = Time.realtimeSinceStartup + 0.5f;
                }
                var recentered = PlayerRecenter.Instance == null || PlayerRecenter.Instance.AutoDone || Time.realtimeSinceStartup > end - sceneWait + 6f;
                if (marker != null && seat != null && seat.IsMounted && recentered)
                    break;
                yield return null;
            }

            if (!Wanted() || marker == null || seat == null || !seat.IsMounted)
            {
                if (Wanted())
                    Debug.LogWarning($"[StartOnFoot] Нет {MarkerName} или игрока на дрезине — старт на дрезине.", this);
                yield break;
            }

            var fade = TimeOfDayController.Instance;
            fade?.FadeTo(1f, 0f);
            StartPoint = marker.position;
            Placed = dismount.PlaceOnFoot(marker.position, marker.forward);
            Vesper.Enemies.MonsterGrace.Arm();
            Debug.Log(Placed ? $"[StartOnFoot] Старт пешком в {marker.position}, до дрезины {Vector3.Distance(marker.position, dismount.transform.position):0} м" : "[StartOnFoot] Не удалось сойти с дрезины.", this);
            yield return null;
            fade?.FadeTo(0f, fadeIn);
            watching = Placed;
        }

        private void Update()
        {
            if (!watching || dismount == null)
                return;
            if (!dismount.OnFoot)
            {
                watching = false;
                Boarded = true;
                Debug.Log("[StartOnFoot] Герой сел на дрезину", this);
                return;
            }

            if (progress.GlobalDistance > maxStartDistance)
            {
                watching = false;
                dismount.ForceMount();
                Debug.Log("[StartOnFoot] Дрезину переставили — игрок посажен на неё", this);
            }
        }

        private static Transform FindMarker()
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded)
                    continue;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == MarkerName)
                        return t;
                }
            }

            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Skip = false;
    }
}

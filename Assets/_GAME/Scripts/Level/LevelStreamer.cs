using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Vesper.Level
{
    public class LevelStreamer : MonoBehaviour
    {
        private enum State
        {
            Unloaded,
            Loading,
            Loaded,
            Unloading
        }

        [SerializeField] private LevelLayout layout;
        [SerializeField] private MonoBehaviour progressSource;

        [Header("Старт")]
        [SerializeField, Min(0f)] private float startGlobalDistance;

        public event Action<string> LocationLoaded;
        public event Action<string> LocationUnloaded;

        private readonly Dictionary<string, State> states = new Dictionary<string, State>();
        private readonly Dictionary<string, List<Action>> pendingCallbacks = new Dictionary<string, List<Action>>();
        private readonly HashSet<string> pinned = new HashSet<string>();
        private readonly HashSet<string> desired = new HashSet<string>();
        private readonly List<string> known = new List<string>();
        private ITrackProgress progress;
        private int currentIndex = -1;
        private bool started;

        public string CurrentLocation => currentIndex >= 0 ? layout.GetSceneName(currentIndex) : null;

        public bool IsLoaded(string sceneName) => states.TryGetValue(sceneName, out var state) && state == State.Loaded;

        public void LoadLocation(string sceneName, Action onLoaded = null)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[LevelStreamer] Сцена «{sceneName}» не найдена в Build Settings.", this);
                return;
            }

            pinned.Add(sceneName);
            if (onLoaded != null)
            {
                if (IsLoaded(sceneName))
                    onLoaded();
                else
                    Callbacks(sceneName).Add(onLoaded);
            }

            Log($"Запрошена загрузка {sceneName} (вручную)");
        }

        public void UnloadLocation(string sceneName)
        {
            if (pinned.Remove(sceneName))
                Log($"Снято закрепление {sceneName}");
        }

        private void OnValidate()
        {
            if (progressSource == null || progressSource is ITrackProgress)
                return;

            progressSource = progressSource.GetComponent<ITrackProgress>() as MonoBehaviour;
            if (progressSource == null)
                Debug.LogWarning("[LevelStreamer] На объекте нет компонента, реализующего ITrackProgress.", this);
        }

        private void Awake()
        {
            progress = progressSource as ITrackProgress;
            if (layout == null || progress == null)
            {
                Debug.LogError("[LevelStreamer] Укажите LevelLayout и Progress Source (ITrackProgress).", this);
                enabled = false;
                return;
            }

            layout.Recalculate();
            for (var i = 0; i < LevelLayout.LocationCount; i++)
            {
                var sceneName = layout.GetSceneName(i);
                var loaded = SceneManager.GetSceneByName(sceneName).isLoaded;
                states[sceneName] = loaded ? State.Loaded : State.Unloaded;
                if (loaded)
                    Log($"{sceneName} уже открыта");
            }
        }

        private void Start()
        {
            progress.PlaceAt(startGlobalDistance);
            var index = layout.Locate(startGlobalDistance, out var local);
            Log($"Старт: {layout.GetSceneName(index)}, {local:0} м (всего {startGlobalDistance:0} м)");
            started = true;
        }

        private void Update()
        {
            if (!started)
                return;

            var distance = progress.GlobalDistance;
            var index = layout.Locate(distance, out var local);
            var length = layout.GetSegment(index).length;

            desired.Clear();
            desired.Add(layout.GetSceneName(index));
            if (index + 1 < LevelLayout.LocationCount && local >= length - layout.streamPreloadDistance)
                desired.Add(layout.GetSceneName(index + 1));
            if (index > 0 && local < layout.streamUnloadDistance)
                desired.Add(layout.GetSceneName(index - 1));
            desired.UnionWith(pinned);

            foreach (var sceneName in desired)
            {
                if (StateOf(sceneName) == State.Unloaded)
                    BeginLoad(sceneName, distance);
            }

            known.Clear();
            known.AddRange(states.Keys);
            foreach (var sceneName in known)
            {
                if (!desired.Contains(sceneName) && StateOf(sceneName) == State.Loaded)
                    BeginUnload(sceneName, distance);
            }

            if (index != currentIndex)
            {
                if (currentIndex >= 0)
                    Log($"Переход: {layout.GetSceneName(currentIndex)} → {layout.GetSceneName(index)} ({distance:0} м)");
                currentIndex = index;
            }

            UpdateActiveScene();
        }

        private void UpdateActiveScene()
        {
            var scene = SceneManager.GetSceneByName(layout.GetSceneName(currentIndex));
            if (!scene.IsValid() || !scene.isLoaded || SceneManager.GetActiveScene() == scene)
                return;

            SceneManager.SetActiveScene(scene);
            Log($"Активная сцена: {scene.name}");
        }

        private void BeginLoad(string sceneName, float distance)
        {
            var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (operation == null)
            {
                Debug.LogError($"[LevelStreamer] Не удалось начать загрузку {sceneName}.", this);
                pinned.Remove(sceneName);
                return;
            }

            states[sceneName] = State.Loading;
            var startTime = Time.realtimeSinceStartup;
            Log($"Загрузка {sceneName}… (дрезина на {distance:0} м)");
            operation.completed += _ =>
            {
                states[sceneName] = State.Loaded;
                Log($"Загружена {sceneName} за {Time.realtimeSinceStartup - startTime:0.00} с");
                LocationLoaded?.Invoke(sceneName);
                if (pendingCallbacks.TryGetValue(sceneName, out var callbacks))
                {
                    pendingCallbacks.Remove(sceneName);
                    foreach (var callback in callbacks)
                        callback();
                }
            };
        }

        private void BeginUnload(string sceneName, float distance)
        {
            var scene = SceneManager.GetSceneByName(sceneName);
            if (SceneManager.GetActiveScene() == scene)
                SceneManager.SetActiveScene(gameObject.scene);

            var operation = SceneManager.UnloadSceneAsync(scene);
            if (operation == null)
            {
                states[sceneName] = State.Unloaded;
                return;
            }

            states[sceneName] = State.Unloading;
            Log($"Выгрузка {sceneName}… (дрезина на {distance:0} м)");
            operation.completed += _ =>
            {
                states[sceneName] = State.Unloaded;
                Log($"Выгружена {sceneName}");
                LocationUnloaded?.Invoke(sceneName);
            };
        }

        private State StateOf(string sceneName) => states.TryGetValue(sceneName, out var state) ? state : State.Unloaded;

        private List<Action> Callbacks(string sceneName)
        {
            if (!pendingCallbacks.TryGetValue(sceneName, out var list))
            {
                list = new List<Action>();
                pendingCallbacks[sceneName] = list;
            }

            return list;
        }

        private void Log(string message) => Debug.Log($"[LevelStreamer] {message}", this);
    }
}

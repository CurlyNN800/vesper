using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Vesper.Events;
using Vesper.Level;

namespace Vesper.Cutscenes
{
    public class CutscenePlayer : MonoBehaviour
    {
        [System.Serializable]
        public struct Binding
        {
            public TrackEventKind kind;
            public string id;
        }

        [SerializeField] private TrackEventKind[] plays = { TrackEventKind.Prologue, TrackEventKind.Finale };
        [Tooltip("Катсцены, которые запускаются не по своему имени: событие → Cutscene_<id>")]
        [SerializeField] private Binding[] bindings =
        {
            new Binding { kind = TrackEventKind.Station, id = "Flashback_Metro" },
            new Binding { kind = TrackEventKind.BaseView, id = "Flashback_Bunker" },
            new Binding { kind = TrackEventKind.MastView, id = "Flashback_Forest" }
        };
        [Tooltip("Катсцены, которые сейчас не запускаются по событиям пути (заменятся видео автора)")]
        [SerializeField] private string[] disabledIds = { "Prologue", "Flashback_Forest", "Flashback_Metro", "Flashback_Bunker", "Finale" };
        [Tooltip("Ставить постановку вокруг игрока, камеру не забирать")]
        [SerializeField] private bool stageAroundPlayer = true;
        [Tooltip("Сколько ждать загрузки сцены с катсценой, с")]
        [SerializeField, Min(0f)] private float sceneWait = 20f;
        [SerializeField] private bool holdDraisine = true;

        private readonly HashSet<string> played = new HashSet<string>();
        private EventDirector director;
        private ITrackSpeedLimit limiter;
        private PlayableDirector playing;
        private string playingId;
        private bool skipWaiting;

        public static CutscenePlayer Instance { get; private set; }

        public bool Playing => playing != null;
        public string PlayingId => playingId;
        public PlayableDirector Current => playing;

        public bool WasPlayed(string id) => played.Contains(id);

        public void MarkPlayed(string id)
        {
            played.Add(id);
            if (playing == null && playingId == id)
                skipWaiting = true;
        }

        private void Awake() => Instance = this;

        private void Start()
        {
            director = EventDirector.Instance;
            if (director == null)
            {
                enabled = false;
                return;
            }

            limiter = director.Progress as ITrackSpeedLimit;
            foreach (var kind in plays)
                director.Subscribe(kind, OnEvent);
            foreach (var b in bindings)
                director.Subscribe(b.kind, OnEvent);
            director.Jumped += OnJumped;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            limiter?.ClearSpeedLimit(this);
            if (director == null)
                return;
            director.Jumped -= OnJumped;
            foreach (var kind in plays)
                director.Unsubscribe(kind, OnEvent);
            foreach (var b in bindings)
                director.Unsubscribe(b.kind, OnEvent);
        }

        private void OnJumped(TrackEvent e)
        {
            StopCurrent();
            if (e != null)
                played.Remove(IdFor(e.kind));
        }

        public string IdFor(TrackEventKind kind)
        {
            foreach (var b in bindings)
            {
                if (b.kind == kind && !string.IsNullOrEmpty(b.id))
                    return b.id;
            }

            return kind.ToString();
        }

        public bool PlayById(string id)
        {
            if (playing != null)
                return false;
            StartCoroutine(PlayRoutine(id));
            return true;
        }

        public void StopCurrent()
        {
            if (playing == null || playingId == "Finale")
                return;
            playing.time = playing.duration;
            playing.Evaluate();
            playing.Stop();
        }

        private void Stage(PlayableDirector target)
        {
            var camera = Camera.main;
            if (!stageAroundPlayer || camera == null)
                return;
            var eye = camera.transform.position;
            var ground = eye - Vector3.up * 1.2f;
            if (Physics.Raycast(eye, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                ground = hit.point;
            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.forward;
            target.transform.SetPositionAndRotation(ground, Quaternion.LookRotation(forward.normalized, Vector3.up));
        }

        public void Hold(bool hold)
        {
            if (limiter == null)
                return;
            if (hold)
                limiter.SetSpeedLimit(this, 0f);
            else
                limiter.ClearSpeedLimit(this);
        }

        private void OnEvent(TrackEvent e)
        {
            var id = IdFor(e.kind);
            if (IsDisabled(id) || playing != null || played.Contains(id))
                return;
            StartCoroutine(PlayRoutine(id));
        }

        public bool IsDisabled(string id) => disabledIds != null && System.Array.IndexOf(disabledIds, id) >= 0;

        public static PlayableDirector Find(string id)
        {
            var name = "Cutscene_" + id;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded)
                    continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name != name)
                        continue;
                    var found = root.GetComponent<PlayableDirector>();
                    if (found != null)
                        return found;
                }
            }

            return null;
        }

        private IEnumerator PlayRoutine(string id)
        {
            playingId = id;
            if (holdDraisine)
                Hold(true);

            var waited = 0f;
            var target = Find(id);
            while (target == null && waited < sceneWait && !skipWaiting)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                target = Find(id);
            }

            if (skipWaiting)
            {
                skipWaiting = false;
                Hold(false);
                playingId = null;
                yield break;
            }

            if (target == null)
            {
                Debug.LogWarning($"[Cutscene] Не найден Cutscene_{id} в загруженных сценах — пропуск.", this);
                Hold(false);
                playingId = null;
                yield break;
            }

            playing = target;
            played.Add(id);
            Stage(target);
            target.time = 0;
            target.Play();
            Debug.Log($"[Cutscene] ▶ {id} ({target.duration:0.0} с)", this);
            CutsceneEvents.RaiseStarted(id);
            while (target != null && target.state == PlayState.Playing)
                yield return null;

            Hold(false);
            if (id.StartsWith("Flashback"))
                MemoryLook.FadeTo(0f, 0.5f);
            playing = null;
            playingId = null;
            Debug.Log($"[Cutscene] ■ {id}", this);
            CutsceneEvents.RaiseEnded(id);
        }
    }
}

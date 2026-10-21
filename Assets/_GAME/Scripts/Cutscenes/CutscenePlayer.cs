using System.Collections;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Vesper.Events;
using Vesper.Level;

namespace Vesper.Cutscenes
{
    public class CutscenePlayer : MonoBehaviour
    {
        [SerializeField] private TrackEventKind[] plays = { TrackEventKind.Prologue, TrackEventKind.Finale };
        [Tooltip("Сколько ждать загрузки сцены с катсценой, с")]
        [SerializeField, Min(0f)] private float sceneWait = 20f;
        [SerializeField] private bool holdDraisine = true;

        private EventDirector director;
        private ITrackSpeedLimit limiter;
        private PlayableDirector playing;
        private string playingId;

        public static CutscenePlayer Instance { get; private set; }

        public bool Playing => playing != null;
        public string PlayingId => playingId;
        public PlayableDirector Current => playing;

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
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            limiter?.ClearSpeedLimit(this);
            if (director == null)
                return;
            foreach (var kind in plays)
                director.Unsubscribe(kind, OnEvent);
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
            if (playing != null)
                return;
            StartCoroutine(PlayRoutine(e));
        }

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

        private IEnumerator PlayRoutine(TrackEvent e)
        {
            var id = e.kind.ToString();
            playingId = id;
            if (holdDraisine)
                Hold(true);

            var waited = 0f;
            var target = Find(id);
            while (target == null && waited < sceneWait)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                target = Find(id);
            }

            if (target == null)
            {
                Debug.LogWarning($"[Cutscene] Не найден Cutscene_{id} в загруженных сценах — пропуск.", this);
                Hold(false);
                playingId = null;
                yield break;
            }

            playing = target;
            target.Play();
            Debug.Log($"[Cutscene] ▶ {id} ({target.duration:0.0} с)", this);
            CutsceneEvents.RaiseStarted(id);
            while (target != null && target.state == PlayState.Playing)
                yield return null;

            Hold(false);
            playing = null;
            playingId = null;
            Debug.Log($"[Cutscene] ■ {id}", this);
            CutsceneEvents.RaiseEnded(id);
        }
    }
}

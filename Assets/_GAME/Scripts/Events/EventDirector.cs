using System;
using System.Collections.Generic;
using UnityEngine;
using Vesper.Debugging;
using UnityEngine.InputSystem;
using Vesper.Level;

namespace Vesper.Events
{
    [DefaultExecutionOrder(-20)]
    public class EventDirector : MonoBehaviour
    {
        private enum Phase
        {
            Pending,
            Inside,
            Done
        }

        [SerializeField] private TrackEventList eventList;
        [Tooltip("Компонент, реализующий ITrackProgress (дрезина)")]
        [SerializeField] private MonoBehaviour progressSource;

        [Header("Отладка")]
        [SerializeField] private Key nextKey = Key.RightBracket;
        [SerializeField] private Key previousKey = Key.LeftBracket;
        [Tooltip("За сколько метров до события ставить дрезину при прыжке")]
        [SerializeField, Min(0f)] private float jumpLead = 15f;
        [Tooltip("Скачок дистанции больше этого за кадр считается телепортом, события между — без срабатывания")]
        [SerializeField, Min(1f)] private float teleportThreshold = 25f;
        [SerializeField] private bool showHint = true;

        private readonly Dictionary<TrackEventKind, List<Action<TrackEvent>>> enterHandlers = new Dictionary<TrackEventKind, List<Action<TrackEvent>>>();
        private readonly Dictionary<TrackEventKind, List<Action<TrackEvent>>> exitHandlers = new Dictionary<TrackEventKind, List<Action<TrackEvent>>>();
        private Phase[] phases = Array.Empty<Phase>();
        private ITrackProgress progress;
        private float lastDistance;
        private bool started;
        private GUIStyle hintStyle;
        private readonly HashSet<TrackEventKind> locationTitles = new HashSet<TrackEventKind>();

        private void ShowLocationTitle(TrackEvent e)
        {
            string title;
            switch (e.kind)
            {
                case TrackEventKind.HutStop: title = "1. Путевой дом"; break;
                case TrackEventKind.Station: title = "2. Станция"; break;
                case TrackEventKind.BaseView: title = "3. VESPER"; break;
                default: return;
            }
            var flow = Vesper.UI.GameFlow.Instance;
            if (flow != null && flow.Current != Vesper.UI.GameFlow.State.Playing) return;
            if (Vesper.Cutscenes.SubtitleCard.Visible || Camera.main == null) return;
            if (locationTitles.Add(e.kind)) Vesper.Cutscenes.SubtitleCard.Show(title, 2.8f);
        }

        public static EventDirector Instance { get; private set; }

        public event Action<TrackEvent> Entered;
        public event Action<TrackEvent> Exited;
        public event Action<TrackEvent> Jumped;

        public TrackEventList List => eventList;
        public ITrackProgress Progress => progress;
        public float Distance => progress != null ? progress.GlobalDistance : 0f;

        public void Setup(TrackEventList list, MonoBehaviour source)
        {
            eventList = list;
            progressSource = source;
        }

        public void Subscribe(TrackEventKind kind, Action<TrackEvent> onEnter, Action<TrackEvent> onExit = null)
        {
            if (onEnter != null)
                Handlers(enterHandlers, kind).Add(onEnter);
            if (onExit != null)
                Handlers(exitHandlers, kind).Add(onExit);
        }

        public void Unsubscribe(TrackEventKind kind, Action<TrackEvent> onEnter, Action<TrackEvent> onExit = null)
        {
            if (onEnter != null && enterHandlers.TryGetValue(kind, out var a))
                a.Remove(onEnter);
            if (onExit != null && exitHandlers.TryGetValue(kind, out var b))
                b.Remove(onExit);
        }

        public bool IsInside(TrackEventKind kind)
        {
            if (eventList == null)
                return false;
            for (var i = 0; i < eventList.events.Count; i++)
            {
                if (eventList.events[i].kind == kind && phases[i] == Phase.Inside)
                    return true;
            }

            return false;
        }

        public bool Trigger(TrackEventKind kind)
        {
            if (eventList == null)
                return false;
            var any = false;
            for (var i = 0; i < eventList.events.Count; i++)
            {
                var e = eventList.events[i];
                if (e.kind != kind || !e.manual || phases[i] == Phase.Done)
                    continue;
                phases[i] = Phase.Done;
                Fire(e, true);
                any = true;
            }

            return any;
        }

        public TrackEvent Next(float distance)
        {
            if (eventList == null)
                return null;
            foreach (var e in eventList.events)
            {
                if (!e.manual && e.distance > distance + 0.01f)
                    return e;
            }

            return null;
        }

        public TrackEvent Previous(float distance)
        {
            if (eventList == null)
                return null;
            TrackEvent result = null;
            foreach (var e in eventList.events)
            {
                if (!e.manual && e.distance < distance - jumpLead - 1f)
                    result = e;
            }

            return result;
        }

        public void JumpTo(TrackEvent e)
        {
            if (e == null || progress == null)
                return;
            var current = progress.GlobalDistance;
            var target = e.distance - jumpLead;
            if (e.distance > current && target <= current + 0.5f)
                target = e.distance - 1f;
            progress.PlaceAt(Mathf.Max(0f, target));
            Debug.Log($"[EventDirector] Прыжок к {e}", this);
            Jumped?.Invoke(e);
        }

        public void JumpNext()
        {
            JumpTo(Next(Distance + 0.5f));
        }

        public void JumpPrevious() => JumpTo(Previous(Distance));

        private static List<Action<TrackEvent>> Handlers(Dictionary<TrackEventKind, List<Action<TrackEvent>>> map, TrackEventKind kind)
        {
            if (!map.TryGetValue(kind, out var list))
            {
                list = new List<Action<TrackEvent>>();
                map[kind] = list;
            }

            return list;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[EventDirector] Второй EventDirector отключён.", this);
                enabled = false;
                return;
            }

            Instance = this;
            progress = progressSource as ITrackProgress;
            if (progress == null && progressSource != null)
                progress = progressSource.GetComponent<ITrackProgress>();
            if (eventList == null || progress == null)
            {
                Debug.LogError("[EventDirector] Нужны TrackEventList и источник ITrackProgress.", this);
                enabled = false;
                return;
            }

            eventList.Sort();
            phases = new Phase[eventList.events.Count];
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            HandleKeys();

            var d = progress.GlobalDistance;
            var teleport = !started || Mathf.Abs(d - lastDistance) > teleportThreshold;
            started = true;
            for (var i = 0; i < eventList.events.Count; i++)
            {
                var e = eventList.events[i];
                if (e.manual)
                    continue;
                var phase = phases[i];
                if (d < e.distance)
                {
                    if (phase == Phase.Inside)
                        Fire(e, false);
                    phases[i] = Phase.Pending;
                }
                else if (d < e.End)
                {
                    if (phase == Phase.Inside)
                        continue;
                    if (phase == Phase.Done && !teleport)
                        continue;
                    phases[i] = Phase.Inside;
                    Fire(e, true);
                }
                else
                {
                    if (phase == Phase.Inside)
                        Fire(e, false);
                    else if (phase == Phase.Pending && !teleport)
                    {
                        Fire(e, true);
                        Fire(e, false);
                    }

                    phases[i] = Phase.Done;
                }
            }

            lastDistance = d;
        }

        private void Fire(TrackEvent e, bool enter)
        {
            Debug.Log($"[EventDirector] {(enter ? "→" : "←")} {e}", this);
            var map = enter ? enterHandlers : exitHandlers;
            try
            {
                (enter ? Entered : Exited)?.Invoke(e);
                if (map.TryGetValue(e.kind, out var list))
                {
                    foreach (var handler in list.ToArray())
                        handler(e);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (nextKey != Key.None && keyboard[nextKey].wasPressedThisFrame)
                JumpNext();
            if (previousKey != Key.None && keyboard[previousKey].wasPressedThisFrame)
                JumpPrevious();
        }

        private void OnGUI()
        {
            if (!showHint || !OperatorOverlay.Visible || eventList == null || progress == null)
                return;

            hintStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 5, 5) };
            var d = progress.GlobalDistance;
            var next = Next(d);
            var inside = new List<string>();
            for (var i = 0; i < eventList.events.Count; i++)
            {
                if (phases[i] == Phase.Inside)
                    inside.Add(eventList.events[i].id);
            }

            var text = next != null ? $"Следующее событие: {next.id} ({next.kind}) через {next.distance - d:0} м" : "Событий впереди нет";
            if (inside.Count > 0)
                text += $"\nСейчас: {string.Join(", ", inside)}";
            text += $"\n{previousKey} / {nextKey} — прыжок к предыдущему / следующему";
            GUI.Box(new Rect(Screen.width - 330f, 184f, 320f, 62f), text, hintStyle);
        }
    }
}

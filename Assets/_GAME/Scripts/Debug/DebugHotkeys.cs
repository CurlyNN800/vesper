using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Vesper.Combat;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Flashbacks;
using Vesper.Level;
using Vesper.Notes;

namespace Vesper.Debugging
{
    public class DebugHotkeys : MonoBehaviour
    {
        private struct Binding
        {
            public Key key;
            public string label;
            public Action action;
        }

        [SerializeField] private Key toggleHintKey = Key.F12;
        [SerializeField] private Key overlayKey = Key.Slash;
        [SerializeField] private Key peacefulKey = Key.Equals;
        [SerializeField] private Key flashbackKey = Key.NumpadMinus;
        [SerializeField] private bool showHint = true;
        [SerializeField, Min(0.5f)] private float noteSearchRadius = 3f;

        private static readonly List<Binding> Extra = new List<Binding>();
        private readonly List<Binding> bindings = new List<Binding>();
        private Note openNote;
        private GUIStyle hintStyle;
        private string lastMessage;
        private float messageUntil;

        public static DebugHotkeys Instance { get; private set; }

        public static void Register(Key key, string label, Action action)
        {
            Extra.RemoveAll(b => b.key == key);
            Extra.Add(new Binding { key = key, label = label, action = action });
        }

        public static void Unregister(Key key) => Extra.RemoveAll(b => b.key == key);

        public static void Say(string message)
        {
            if (Instance == null)
            {
                Debug.Log($"[Debug] {message}");
                return;
            }

            Instance.lastMessage = message;
            Instance.messageUntil = Time.unscaledTime + 3f;
            Debug.Log($"[Debug] {message}", Instance);
        }

        private void Awake()
        {
            Instance = this;
            bindings.Add(new Binding { key = overlayKey, label = "режим показа: скрыть/показать все подсказки", action = OperatorOverlay.Toggle });
            bindings.Add(new Binding { key = Key.F1, label = "прочитать ближайшую записку", action = ReadNearestNote });
            bindings.Add(new Binding { key = Key.F2, label = "включить передатчик «Веспер»", action = UseTransmitter });
            bindings.Add(new Binding { key = Key.F3, label = "убить ближайшего мутанта", action = KillNearestMutant });
            bindings.Add(new Binding { key = Key.F4, label = "удар по игроку (PlayerHit)", action = () => PlayerHealth.Instance?.DebugHit(25f) });
            bindings.Add(new Binding { key = Key.F8, label = "мутант впереди у путей", action = () => SpawnMutantAhead() });
            bindings.Add(new Binding { key = Key.F9, label = "бессмертие вкл/выкл", action = ToggleGodMode });
            bindings.Add(new Binding { key = peacefulKey, label = "мирный режим (без монстров) вкл/выкл", action = TogglePeaceful });
            bindings.Add(new Binding { key = Key.F11, label = "прыжок к глухому часу (DarkHour)", action = JumpToDarkHour });
            bindings.Add(new Binding { key = Key.Insert, label = "рычаг: толчок (ITrackDrive.Push)", action = PushLever });
            bindings.Add(new Binding { key = Key.Delete, label = "тормоз вкл/выкл (ITrackDrive.SetBrake)", action = ToggleBrake });
            bindings.Add(new Binding { key = flashbackKey, label = "пропустить флешбэк в метро", action = SkipFlashback });
            bindings.Add(new Binding { key = Key.NumpadPlus, label = "рация: в слот передатчика / вынуть", action = ToggleRadioDock });
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (toggleHintKey != Key.None && keyboard[toggleHintKey].wasPressedThisFrame)
                showHint = !showHint;
            Run(keyboard, bindings);
            Run(keyboard, Extra);
        }

        private static void Run(Keyboard keyboard, List<Binding> list)
        {
            for (var i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (b.key != Key.None && keyboard[b.key].wasPressedThisFrame)
                    b.action?.Invoke();
            }
        }

        public void ReadNearestNote()
        {
            if (openNote != null && openNote.Showing)
            {
                openNote.SetForced(false);
                openNote = null;
                return;
            }

            var camera = Camera.main;
            if (camera == null)
                return;
            var note = Note.FindNearest(camera.transform.position, noteSearchRadius);
            if (note == null)
            {
                Say($"Записок ближе {noteSearchRadius:0} м нет");
                return;
            }

            openNote = note;
            note.SetForced(true);
        }

        public void ToggleGodMode()
        {
            var health = PlayerHealth.Instance;
            if (health == null)
                return;
            health.Invulnerable = !health.Invulnerable;
            Say(health.Invulnerable ? "Бессмертие включено" : "Бессмертие выключено");
        }

        public void TogglePeaceful()
        {
            PeacefulMode.Toggle();
            Say(PeacefulMode.Label);
        }

        public void KillNearestMutant()
        {
            var spawner = MutantSpawner.Instance;
            var camera = Camera.main;
            if (spawner == null || camera == null)
                return;
            Mutant best = null;
            var bestDistance = float.MaxValue;
            foreach (var mutant in spawner.Active)
            {
                if (mutant == null || !mutant.IsAlive)
                    continue;
                var d = Vector3.Distance(mutant.transform.position, camera.transform.position);
                if (d >= bestDistance)
                    continue;
                bestDistance = d;
                best = mutant;
            }

            if (best == null)
            {
                Say("Живых мутантов нет");
                return;
            }

            IDamageable target = best;
            target.TakeDamage(10000f, best.transform.position + Vector3.up, (best.transform.position - camera.transform.position).normalized);
            Say($"Мутант убит ({bestDistance:0} м)");
        }

        public Mutant SpawnMutantAhead()
        {
            var spawner = MutantSpawner.Instance;
            var progress = spawner != null ? spawner.Progress : null;
            var draisine = (progress as Component)?.transform;
            if (draisine == null)
                return null;
            var side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            var position = draisine.position + draisine.forward * 35f + draisine.right * (side * 6f);
            var mutant = spawner.Spawn(position, Quaternion.LookRotation(-draisine.forward));
            Say(mutant != null ? "Мутант ждёт впереди" : "Лимит мутантов");
            return mutant;
        }

        public void UseTransmitter()
        {
            var transmitter = Transmitter.Current;
            if (transmitter == null)
            {
                Say("Передатчик не найден: база ещё не загружена");
                return;
            }

            if (!transmitter.Activate())
                Say(transmitter.Activated ? "Передатчик уже включён" : "Передатчику нужна рация в слоте");
        }

        public void ToggleRadioDock()
        {
            var transmitter = Transmitter.Current;
            if (transmitter == null)
            {
                Say("Передатчик не найден: база ещё не загружена");
                return;
            }

            transmitter.SetRadioDocked(!transmitter.RadioDocked);
            Say(transmitter.RadioDocked ? "Рация в слоте передатчика" : "Рация вынута из слота");
        }

        private static ITrackDrive Drive()
        {
            var drive = EventDirector.Instance != null ? EventDirector.Instance.Progress as ITrackDrive : null;
            if (drive == null)
                Say("Дрезина не реализует ITrackDrive");
            return drive;
        }

        public void SkipFlashback()
        {
            var flashback = Flashback.Instance;
            if (flashback == null || !flashback.Running)
            {
                Say("Флешбэк не идёт");
                return;
            }

            flashback.Skip();
            Say("Флешбэк пропущен");
        }

        public void PushLever() => Drive()?.Push(1f);

        public void ToggleBrake()
        {
            var drive = Drive();
            if (drive == null)
                return;
            drive.SetBrake(drive.BrakeAmount > 0f ? 0f : 1f);
            Say(drive.BrakeAmount > 0f ? "Тормоз зажат" : "Тормоз отпущен");
        }

        public void JumpToDarkHour()
        {
            var director = EventDirector.Instance;
            var target = director != null && director.List != null ? director.List.Find(TrackEventKind.DarkHour) : null;
            if (target == null)
            {
                Say("События DarkHour нет");
                return;
            }

            director.JumpTo(target);
            if (director.Progress is ITrackCruise cruise)
                cruise.SetTargetSpeed(cruise.CruiseSpeed);
        }

        private void OnGUI()
        {
            if (!showHint || !OperatorOverlay.Visible)
                return;
            hintStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 5, 5) };
            var text = $"Отладка ({toggleHintKey} — скрыть):";
            foreach (var b in bindings)
                text += $"\n{b.key} — {b.label}";
            foreach (var b in Extra)
                text += $"\n{b.key} — {b.label}";
            if (Time.unscaledTime < messageUntil && !string.IsNullOrEmpty(lastMessage))
                text += $"\n> {lastMessage}";
            var content = new GUIContent(text);
            var width = 300f;
            var height = hintStyle.CalcHeight(content, width);
            GUI.Box(new Rect(Screen.width - width - 10f, 256f, width, height), content, hintStyle);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Extra.Clear();
    }
}

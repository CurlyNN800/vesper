using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.Notes;
using Vesper.Platform;
using Vesper.UI;

namespace Vesper.Debugging
{
    public class Telemetry : MonoBehaviour
    {
        private const string PrefsKey = "Vesper.Telemetry";
        private const string Argument = "-telemetry";

        [SerializeField, Range(1f, 120f)] private float sampleRate = 20f;
        [SerializeField, Min(0.1f)] private float flushInterval = 1f;
        [SerializeField, Min(0.5f)] private float searchInterval = 1f;
        [SerializeField, Min(0f)] private float termsTimeout = 3f;

        private static bool? saved;
        private static bool? argument;
        private static Telemetry instance;

        private readonly StringBuilder buffer = new StringBuilder(4096);
        private readonly StringBuilder pending = new StringBuilder();
        private readonly List<KeyValuePair<string, Vector2>> terms = new List<KeyValuePair<string, Vector2>>();
        private readonly List<string> termNames = new List<string>();
        private readonly Dictionary<string, Vector2> termValues = new Dictionary<string, Vector2>();
        private readonly List<Action> unbind = new List<Action>();
        private StreamWriter writer;
        private string path;
        private bool header;
        private bool failed;
        private float started;
        private float nextSample;
        private float nextFlush;
        private float nextSearch;
        private float lastSample;
        private int frames;
        private PlatformMotion motion;
        private FuturiftOutput futurift;
        private Component draisine;
        private ITrackProgress progress;
        private ITrackDrive drive;
        private BrakeLever brakeLever;

        public static event Action<bool> Changed;

        public static bool Enabled
        {
            get
            {
                saved ??= PlayerPrefs.GetInt(PrefsKey, 0) == 1;
                return saved.Value;
            }
            set
            {
                if (Enabled == value)
                    return;
                saved = value;
                PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        public static bool FromCommandLine
        {
            get
            {
                argument ??= Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Argument, StringComparison.OrdinalIgnoreCase));
                return argument.Value;
            }
        }

        public static bool Active => FromCommandLine || (Enabled && !Application.isBatchMode);

        public static bool Recording => instance != null && instance.writer != null;

        public static string FilePath => instance != null ? instance.path : null;

        public static string Label => FromCommandLine ? "Телеметрия: вкл (ключ)" : $"Телеметрия: {(Enabled ? "вкл" : "выкл")}";

        public static void Toggle() => Enabled = !Enabled;

        public static string Folder => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "Telemetry");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;
            var go = new GameObject("Telemetry");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Telemetry>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            saved = null;
            argument = null;
            instance = null;
            Changed = null;
        }

        private void OnEnable()
        {
            Bind<string>(h => CutsceneEvents.Started += h, h => CutsceneEvents.Started -= h, id => Mark("cutscene_start", id));
            Bind<string>(h => CutsceneEvents.Ended += h, h => CutsceneEvents.Ended -= h, id => Mark("cutscene_end", id));
            Bind<string>(h => CutsceneEvents.PlatformTilt += h, h => CutsceneEvents.PlatformTilt -= h, id => Mark("cutscene_tilt", id));
            Bind<string>(h => CutsceneEvents.Heartbeat += h, h => CutsceneEvents.Heartbeat -= h, id => Mark("heartbeat", id));
            Bind<string>(h => CutsceneEvents.Gunshot += h, h => CutsceneEvents.Gunshot -= h, id => Mark("gunshot", id));
            Bind<string>(h => CutsceneEvents.TitleShown += h, h => CutsceneEvents.TitleShown -= h, id => Mark("title", id));
            Bind<string>(h => CutsceneEvents.FinaleShot += h, h => CutsceneEvents.FinaleShot -= h, id => Mark("finale_shot", id));
            Bind<string>(h => CutsceneEvents.Pulse += h, h => CutsceneEvents.Pulse -= h, id => Mark("pulse", id));
            Bind<string>(h => CutsceneEvents.RadioBeep += h, h => CutsceneEvents.RadioBeep -= h, id => Mark("radio_beep", id));
            Bind<string>(h => CutsceneEvents.Silence += h, h => CutsceneEvents.Silence -= h, id => Mark("silence", id));
            Bind<string>(h => CutsceneEvents.Struggle += h, h => CutsceneEvents.Struggle -= h, id => Mark("struggle", id));
            Bind<string>(h => CutsceneEvents.MemoryStarted += h, h => CutsceneEvents.MemoryStarted -= h, id => Mark("memory_start", id));
            Bind<string>(h => CutsceneEvents.MemoryEnded += h, h => CutsceneEvents.MemoryEnded -= h, id => Mark("memory_end", id));
            Bind<string>(h => CutsceneEvents.Cue += h, h => CutsceneEvents.Cue -= h, id => Mark("cue", id));
            Bind<string, float>(h => CutsceneEvents.Poison += h, h => CutsceneEvents.Poison -= h, (id, level) => Mark("poison", $"{id} {Number(level)}"));
            Bind<string, CutsceneMotionMark>(h => CutsceneEvents.Motion += h, h => CutsceneEvents.Motion -= h, (id, mark) => Mark("cutscene_motion", id));
            Bind<float>(h => DrivingEvents.LeverPushed += h, h => DrivingEvents.LeverPushed -= h, impulse => Mark("lever", Number(impulse)));
            Bind<PlayerHitInfo>(h => PlayerHealth.PlayerHit += h, h => PlayerHealth.PlayerHit -= h, hit => Mark("player_hit", Number(hit.damage)));
            Bind<float>(h => PlayerHealth.Failed += h, h => PlayerHealth.Failed -= h, value => Mark("player_failed", Number(value)));
            Bind<float>(h => PlayerHealth.Recovered += h, h => PlayerHealth.Recovered -= h, value => Mark("player_recovered", Number(value)));
            Bind<Mutant>(h => Mutant.Spawned += h, h => Mutant.Spawned -= h, mutant => Mark("mutant_spawn", null));
            Bind<Mutant>(h => Mutant.Died += h, h => Mutant.Died -= h, mutant => Mark("mutant_died", null));
            Bind<DraisineHitInfo>(h => Mutant.HitDraisine += h, h => Mutant.HitDraisine -= h, hit => Mark("draisine_hit", Number(hit.damage)));
            Bind<WeaponMode>(h => WeaponSelector.ModeChanged += h, h => WeaponSelector.ModeChanged -= h, mode => Mark("weapon", mode.ToString()));
            Bind<NoteData>(h => NoteEvents.Read += h, h => NoteEvents.Read -= h, note => Mark("note", note != null ? note.name : null));
            Bind<float>(h => DarkHourEvents.Started += h, h => DarkHourEvents.Started -= h, duration => Mark("dark_hour_start", Number(duration)));
            Bind(h => DarkHourEvents.Ended += h, h => DarkHourEvents.Ended -= h, () => Mark("dark_hour_end", null));
            Bind<string, Vector3>(h => LoopController.SoundCue += h, h => LoopController.SoundCue -= h, (id, position) => Mark("loop_cue", id));
            Bind(h => FinaleEvents.ArrivedAtBuffer += h, h => FinaleEvents.ArrivedAtBuffer -= h, () => Mark("finale_buffer", null));
            Bind<Transmitter>(h => FinaleEvents.TransmitterActivated += h, h => FinaleEvents.TransmitterActivated -= h, t => Mark("transmitter", null));
            Bind<Transmitter>(h => FinaleEvents.RadioDocked += h, h => FinaleEvents.RadioDocked -= h, t => Mark("radio_docked", null));
            Bind<Transmitter>(h => FinaleEvents.RadioUndocked += h, h => FinaleEvents.RadioUndocked -= h, t => Mark("radio_undocked", null));
            Bind(h => FinaleEvents.FinaleStarted += h, h => FinaleEvents.FinaleStarted -= h, () => Mark("finale_start", null));
            Bind(h => FinaleEvents.Flooding += h, h => FinaleEvents.Flooding -= h, () => Mark("finale_flood", null));
            Bind(h => FinaleEvents.FinaleEnded += h, h => FinaleEvents.FinaleEnded -= h, () => Mark("finale_end", null));
            Bind<GameFlow.State>(h => GameFlow.StateChanged += h, h => GameFlow.StateChanged -= h, s => Mark("state", s.ToString()));
            Bind(h => GameFlow.Restarting += h, h => GameFlow.Restarting -= h, () => Mark("restart", null));
            Bind<DemoMode.Chapter>(h => DemoMode.ChapterReady += h, h => DemoMode.ChapterReady -= h, chapter => Mark("chapter", chapter.ToString()));
            Bind(h => PlayerRecenter.Recentered += h, h => PlayerRecenter.Recentered -= h, () => Mark("recenter", null));
            Bind<float>(h => PlatformSettings.IntensityChanged += h, h => PlatformSettings.IntensityChanged -= h, value => Mark("intensity", Number(value)));
            Bind(h => PlatformSettings.InvertChanged += h, h => PlatformSettings.InvertChanged -= h, () => Mark("invert", $"{(PlatformSettings.InvertPitch ? "pitch" : "")}{(PlatformSettings.InvertRoll ? "+roll" : "")}"));
            Application.quitting += Close;
        }

        private void OnDisable()
        {
            foreach (var action in unbind)
                action();
            unbind.Clear();
            Application.quitting -= Close;
            Close();
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private void Bind(Action<Action> add, Action<Action> remove, Action handler)
        {
            add(handler);
            unbind.Add(() => remove(handler));
        }

        private void Bind<T>(Action<Action<T>> add, Action<Action<T>> remove, Action<T> handler)
        {
            add(handler);
            unbind.Add(() => remove(handler));
        }

        private void Bind<T1, T2>(Action<Action<T1, T2>> add, Action<Action<T1, T2>> remove, Action<T1, T2> handler)
        {
            add(handler);
            unbind.Add(() => remove(handler));
        }

        private void Mark(string name, string detail)
        {
            if (writer == null)
                return;
            if (pending.Length > 0)
                pending.Append("; ");
            pending.Append(name);
            if (!string.IsNullOrEmpty(detail))
                pending.Append(':').Append(detail);
        }

        private void Update()
        {
            frames++;
        }

        private void LateUpdate()
        {
            var active = Active;
            if (!active)
                failed = false;
            if (active && writer == null && !failed)
                Open();
            else if (!active && writer != null)
                Close();
            if (writer == null)
                return;

            var now = Time.realtimeSinceStartup;
            if (now >= nextSearch)
            {
                nextSearch = now + searchInterval;
                Search();
            }

            if (now >= nextSample)
            {
                var interval = 1f / sampleRate;
                nextSample += interval;
                if (nextSample < now)
                    nextSample = now + interval;
                Sample(now);
            }

            if (now >= nextFlush)
            {
                nextFlush = now + flushInterval;
                Flush();
            }
        }

        private void Open()
        {
            try
            {
                var folder = Folder;
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".csv");
                writer = new StreamWriter(path, false, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Telemetry] Не удалось открыть файл телеметрии: {e.Message}");
                writer = null;
                path = null;
                failed = true;
                return;
            }

            header = false;
            termNames.Clear();
            buffer.Clear();
            pending.Clear();
            started = Time.realtimeSinceStartup;
            lastSample = started;
            nextSample = started;
            nextFlush = started + flushInterval;
            nextSearch = started;
            frames = 0;
            Debug.Log($"[Telemetry] Запись {sampleRate:0} Гц в {path}{(FromCommandLine ? " (ключ -telemetry)" : "")}");
        }

        private void Close()
        {
            if (writer == null)
                return;
            try
            {
                if (!header)
                    WriteHeader();
                writer.Write(buffer.ToString());
                writer.Flush();
                writer.Dispose();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Telemetry] Ошибка при закрытии файла: {e.Message}");
            }

            Debug.Log($"[Telemetry] Файл закрыт: {path}");
            writer = null;
            buffer.Clear();
            pending.Clear();
        }

        private void Flush()
        {
            if (writer == null || buffer.Length == 0)
                return;
            try
            {
                writer.Write(buffer.ToString());
                writer.Flush();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Telemetry] Ошибка записи: {e.Message}");
            }

            buffer.Clear();
        }

        private void Search()
        {
            if (motion == null)
                motion = FindFirstObjectByType<PlatformMotion>();
            if (futurift == null)
                futurift = FuturiftOutput.Instance != null ? FuturiftOutput.Instance : FindFirstObjectByType<FuturiftOutput>();
            if (draisine == null)
            {
                progress = null;
                drive = null;
                var source = EventDirector.Instance != null ? EventDirector.Instance.Progress : null;
                draisine = source as Component;
                if (draisine == null)
                    draisine = FindFirstObjectByType<DraisineDebugMover>();
                if (draisine != null)
                {
                    progress = draisine as ITrackProgress ?? draisine.GetComponent<ITrackProgress>();
                    drive = draisine as ITrackDrive ?? draisine.GetComponent<ITrackDrive>();
                }
            }

            if (brakeLever == null)
                brakeLever = FindFirstObjectByType<BrakeLever>();
        }

        private void Sample(float now)
        {
            if (!header)
            {
                if (motion == null && now - started < termsTimeout)
                    return;
                WriteHeader();
            }

            var dt = now - lastSample;
            var fps = dt > 0f ? frames / dt : 0f;
            frames = 0;
            lastSample = now;

            var b = buffer;
            Append(b, now - started);
            b.Append(',').Append(GameFlow.Instance != null ? GameFlow.Instance.Current.ToString() : "");
            var target = motion != null ? motion.Output : Vector2.zero;
            b.Append(',');
            Append(b, target.x);
            b.Append(',');
            Append(b, target.y);
            var sent = futurift != null ? futurift.LastSent : Vector2.zero;
            b.Append(',');
            Append(b, sent.x);
            b.Append(',');
            Append(b, sent.y);
            b.Append(',').Append(futurift != null && futurift.Leveling ? '1' : '0');

            termValues.Clear();
            if (motion != null && termNames.Count > 0)
            {
                terms.Clear();
                motion.GetTerms(terms);
                foreach (var term in terms)
                    termValues[Column(term.Key)] = term.Value;
            }

            foreach (var name in termNames)
            {
                if (termValues.TryGetValue(name, out var value))
                {
                    b.Append(',');
                    Append(b, value.x);
                    b.Append(',');
                    Append(b, value.y);
                }
                else
                    b.Append(",,");
            }

            if (progress != null && draisine != null)
            {
                var position = draisine.transform.position;
                b.Append(',');
                Append(b, progress.Speed);
                b.Append(',');
                Append(b, progress.GlobalDistance);
                b.Append(',');
                Append(b, position.x);
                b.Append(',');
                Append(b, position.y);
                b.Append(',');
                Append(b, position.z);
            }
            else
                b.Append(",,,,,");

            b.Append(',');
            Append(b, drive != null && draisine != null ? drive.BrakeAmount : DrivingEvents.Brake);
            b.Append(',');
            if (brakeLever != null)
                Append(b, brakeLever.Force);
            b.Append(',');
            Append(b, fps);
            b.Append(',');
            if (pending.Length > 0)
            {
                b.Append('"').Append(pending.ToString().Replace("\"", "\"\"")).Append('"');
                pending.Clear();
            }

            b.Append('\n');
        }

        private void WriteHeader()
        {
            header = true;
            termNames.Clear();
            if (motion != null)
            {
                terms.Clear();
                motion.GetTerms(terms);
                foreach (var term in terms)
                {
                    var name = Column(term.Key);
                    if (!termNames.Contains(name))
                        termNames.Add(name);
                }
            }

            var line = new StringBuilder("time,state,target_pitch,target_roll,sent_pitch,sent_roll,leveling");
            foreach (var name in termNames)
                line.Append(',').Append(name).Append("_pitch,").Append(name).Append("_roll");
            line.Append(",speed,distance,pos_x,pos_y,pos_z,brake,brake_lever,fps,events\n");
            buffer.Insert(0, line.ToString());
        }

        private static string Column(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "term";
            var b = new StringBuilder(name.Length);
            foreach (var c in name)
                b.Append(char.IsLetterOrDigit(c) || c == '_' ? char.ToLowerInvariant(c) : '_');
            return b.ToString();
        }

        private static void Append(StringBuilder b, float value) => b.Append(value.ToString("0.####", CultureInfo.InvariantCulture));

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}

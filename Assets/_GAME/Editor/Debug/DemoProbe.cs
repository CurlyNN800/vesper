using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Debugging;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Graybox;
using Vesper.Level;
using Vesper.UI;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class DemoProbe
    {
        private const string ActiveKey = "Vesper.DemoProbe.Active";
        private const string StartKey = "Vesper.DemoProbe.Start";
        private const string RouteKey = "Vesper.DemoProbe.Route";
        private const float TimeoutSeconds = 1200f;

        private static Runner runner;

        static DemoProbe()
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-route");
            var route = index >= 0 && index + 1 < args.Length ? args[index + 1] : "short";
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetString(StartKey, DateTime.UtcNow.Ticks.ToString());
            SessionState.SetString(RouteKey, route);
            EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
            EditorApplication.isPlaying = true;
        }

        private static void Watchdog()
        {
            if (!long.TryParse(SessionState.GetString(StartKey, ""), out var ticks))
                return;
            if ((DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalSeconds > TimeoutSeconds)
            {
                runner?.Report("ТАЙМАУТ");
                Finish(3);
            }
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode)
                return;
            runner = new Runner(SessionState.GetString(RouteKey, "short"));
            Application.logMessageReceived += runner.OnLog;
            EditorApplication.update += runner.Tick;
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(ActiveKey);
            SessionState.EraseString(StartKey);
            SessionState.EraseString(RouteKey);
            EditorApplication.Exit(code);
        }

        private sealed class Runner
        {
            private readonly StringBuilder log = new StringBuilder();
            private readonly List<string> errors = new List<string>();
            private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            private readonly List<string> cutscenes = new List<string>();
            private readonly string route;
            private int failures;
            private bool done;

            public Runner(string routeName)
            {
                route = routeName;
                stack.Push(Main());
            }

            public void OnLog(string message, string trace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    errors.Add($"{type}: {message}\n{trace}");
            }

            public void Tick()
            {
                if (done || !EditorApplication.isPlaying)
                    return;
                try
                {
                    while (stack.Count > 0)
                    {
                        var top = stack.Peek();
                        if (!top.MoveNext())
                        {
                            stack.Pop();
                            continue;
                        }

                        if (top.Current is IEnumerator nested)
                        {
                            stack.Push(nested);
                            continue;
                        }

                        return;
                    }

                    Report("готово");
                    Complete(failures == 0 && errors.Count == 0 ? 0 : 1);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Report("исключение в пробе");
                    Complete(4);
                }
            }

            private void Complete(int code)
            {
                done = true;
                EditorApplication.update -= Tick;
                Application.logMessageReceived -= OnLog;
                Finish(code);
            }

            public void Report(string status)
            {
                var text = new StringBuilder($"[DemoProbe] {route}: {status}\n");
                text.Append(log);
                text.Append($"Ошибок в логе: {errors.Count}\n");
                for (var i = 0; i < errors.Count && i < 25; i++)
                    text.Append("  ! ").Append(errors[i]).Append('\n');
                Debug.Log(text.ToString());
            }

            private void Check(bool ok, string what)
            {
                log.Append(ok ? "  ✓ " : "  ✗ ").Append(what).Append('\n');
                if (!ok)
                    failures++;
            }

            private static IEnumerator WaitFor(Func<bool> condition, float timeout)
            {
                var end = Time.realtimeSinceStartup + timeout;
                while (!condition() && Time.realtimeSinceStartup < end)
                    yield return null;
            }

            private IEnumerator Main()
            {
                DraisineDebugMover mover = null;
                yield return WaitFor(() =>
                {
                    mover = UnityEngine.Object.FindFirstObjectByType<DraisineDebugMover>();
                    return mover != null && EventDirector.Instance != null && GameFlow.Instance != null && DemoMode.Instance != null && Camera.main != null;
                }, 30f);

                var flow = GameFlow.Instance;
                var demo = DemoMode.Instance;
                Check(flow != null && demo != null, "GameFlow и DemoMode в Core");
                if (flow == null || demo == null)
                    yield break;
                Check(AudioListener.volume == 0f, $"Звук в batch выключен ({AudioListener.volume:0.00})");
                var director = EventDirector.Instance;
                var layout = GrayboxKit.LoadLayout();
                var dismount = mover.GetComponent<DraisineDismount>();
                var seat = mover.GetComponentInChildren<DraisineSeat>(true);
                var dark = DarkHourDirector.Instance;
                CutsceneEvents.Started += id => cutscenes.Add(id);
                var recentered = 0;
                PlayerRecenter.Recentered += () => recentered++;

                yield return null;
                StartOnFoot.Skip = true;
                flow.ConfirmSafety();
                flow.ShowChapters();
                Check(flow.Current == GameFlow.State.Chapters, "Меню: экран выбора главы открывается");
                flow.ShowMenu();
                Check(flow.Current == GameFlow.State.Menu, "Кнопка «Назад» возвращает меню");
                flow.ShowChapters();

                var started = Time.realtimeSinceStartup;
                var ready = false;
                DemoMode.ChapterReady += _ => ready = true;
                var chapter = DemoMode.Chapter.Forest;
                var isShort = route == "short";
                if (isShort)
                    demo.StartShortRoute();
                else
                {
                    chapter = (DemoMode.Chapter)Enum.Parse(typeof(DemoMode.Chapter), route, true);
                    demo.StartChapter(chapter);
                }

                yield return WaitFor(() => ready, 45f);
                Check(ready, $"Старт за {Time.realtimeSinceStartup - started:0.0} с");
                Check(flow.Current == GameFlow.State.Playing && Time.timeScale == 1f, "После старта игра идёт");
                var point = isShort ? 0f : demo.StartPoint(chapter);
                var health = PlayerHealth.Instance;
                health.Invulnerable = true;
                Check(Mathf.Abs(mover.GlobalDistance - point) < 3f, $"Дрезина в точке главы: {mover.GlobalDistance:0.0} м, ждали {point:0.0}");
                Check(Mathf.Approximately(health.Checkpoint, point), $"Чекпоинт в точке главы: {health.Checkpoint:0.0}");

                var player = CutscenePlayer.Instance;
                foreach (var e in director.List.events)
                {
                    if (e.manual || e.End > point || player.IdFor(e.kind) == e.kind.ToString() && e.kind != TrackEventKind.Prologue)
                        continue;
                    Check(player.WasPlayed(player.IdFor(e.kind)), $"Катсцена {player.IdFor(e.kind)} до главы отмечена просмотренной");
                }

                var pastDark = point >= director.List.Find(TrackEventKind.DarkHour).End;
                Check(dark.Played == pastDark, $"Глухой час отмечен {(pastDark ? "пройденным" : "непройденным")}");
                Check(Vesper.Turret.DraisineTurret.Instance != null, "Турель на дрезине");

                if (chapter == DemoMode.Chapter.Finale && !isShort)
                {
                    Check(dismount.OnFoot, "Финал: игрок сошёл с дрезины");
                    Check(FinaleEvents.Arrived, "Финал: прибытие к буферу засчитано");
                    yield return WaitFor(() => Transmitter.Current != null && Transmitter.Current.PlayerNear, 2f);
                    Check(Transmitter.Current != null && Transmitter.Current.PlayerNear, $"Финал: игрок у передатчика ({Vector3.Distance(Camera.main.transform.position, Transmitter.Current.Lever.position):0.0} м)");
                }
                else
                {
                    Check(seat != null && seat.IsMounted, "Игрок на дрезине");
                    if (!isShort)
                        Check(recentered > 0, $"Recenter при старте главы (×{recentered})");
                    yield return WaitFor(() => mover.Speed > 0.5f || (player.Playing), 8f);
                    Check(mover.Speed > 0.5f || player.Playing, $"Дрезина едет ({mover.Speed:0.0} м/с)");
                }

                var ride = Time.realtimeSinceStartup;
                var peak = 0f;
                var cutsceneTop = 0f;
                var last = -1f;
                var nextLog = Time.realtimeSinceStartup + 60f;
                var darkRuns = dark.RunCount;
                while (!FinaleEvents.Arrived && Time.realtimeSinceStartup - ride < 1000f)
                {
                    peak = Mathf.Max(peak, mover.Speed);
                    if (player.Playing)
                        cutsceneTop = Mathf.Max(cutsceneTop, mover.Speed);
                    if (Time.realtimeSinceStartup > nextLog)
                    {
                        nextLog += 60f;
                        Debug.Log($"[DemoProbe] {Time.realtimeSinceStartup - ride:0} с: {mover.GlobalDistance:0} м, {mover.Speed:0.0} м/с");
                        Check(mover.GlobalDistance != last || player.Playing || dark.Running || (LoopController.Instance != null && LoopController.Instance.InLoop), $"Движение за минуту: {mover.GlobalDistance:0} м");
                        last = mover.GlobalDistance;
                    }

                    yield return null;
                }

                var rideSeconds = Time.realtimeSinceStartup - ride;
                Check(FinaleEvents.Arrived, $"Дрезина у буфера за {rideSeconds:0} с ({rideSeconds / 60f:0.0} мин), пик {peak:0.0} м/с");
                if (isShort)
                    Check(peak >= demo.FastSpeed - 0.5f, $"Короткий маршрут разогнался до {peak:0.0} м/с");
                Check(cutsceneTop < 0.5f + mover.CruiseSpeed, $"В катсценах дрезина не разгоняется ({cutsceneTop:0.0} м/с)");
                if (!pastDark)
                    Check(dark.RunCount == darkRuns + 1 || dark.RunCount == 1, $"Глухой час сработал один раз ({dark.RunCount})");
                else
                    Check(dark.RunCount == 0, "Глухой час не сработал после своей точки");

                yield return WaitFor(() => !player.Playing, 30f);
                var transmitter = Transmitter.Current;
                Check(transmitter != null, "Передатчик загружен");
                if (transmitter == null)
                    yield break;

                if (!dismount.OnFoot)
                {
                    var walk = Vector3.Distance(mover.transform.position, transmitter.Lever.position);
                    log.Append($"  · от буфера до передатчика по прямой {walk:0} м\n");
                    Check(dismount.TryDismount(), "Сход у буфера");
                    yield return null;
                    var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                    origin.transform.position = transmitter.transform.position + transmitter.transform.forward - Vector3.up * 1.1f;
                    Physics.SyncTransforms();
                    yield return WaitFor(() => transmitter.PlayerNear, 5f);
                }

                var ended = false;
                FinaleEvents.FinaleEnded += () => ended = true;
                Check(transmitter.Activate(), "Передатчик включён");
                var sequence = FinaleSequence.Instance;
                yield return WaitFor(() => sequence != null && sequence.Running, 5f);
                Check(sequence != null && sequence.Running && !player.Playing, "Финал: передатчик проигрывает запись (FinaleSequence, катсцена Finale отключена)");
                var lights = BaseLights.Instance;
                var lit = lights != null ? lights.Lit : 0;
                var flood = 0f;
                yield return WaitFor(() =>
                {
                    flood = Mathf.Max(flood, sequence != null ? sequence.Flood : 0f);
                    return ended;
                }, 90f);
                Check(ended, "Финал закончился");
                Check(lights != null && lit > 0 && lights.Lit == 0, $"Огни базы погасли: {lit} → {(lights != null ? lights.Lit : -1)}");
                Check(flood > 0.99f, $"Свет залил всё белым ({flood:0.00})");
                if (sequence != null)
                    Check(sequence.Heartbeats > 0 && (!sequence.VideoIsStub || TitleCard.Text == FinaleSequence.VideoStubLine || Vesper.Cutscenes.VideoCutscene.For(Vesper.Cutscenes.VideoCutscene.FinaleId) != null),
                        $"Слот видео: {(sequence.VideoIsStub ? $"заглушка «{TitleCard.Text}»" : "клип")}, ударов пульса {sequence.Heartbeats}; запись: {(sequence.RecordIsStub ? "заглушка" : "клип")} {sequence.RecordSeconds:0.#} с");
                yield return WaitFor(() => flow.Current == GameFlow.State.End, 20f);
                Check(flow.Current == GameFlow.State.End, $"Экран «Конец» ({flow.Current})");
                var total = Time.realtimeSinceStartup - started;
                log.Append($"  · весь прогон {total:0} с ({total / 60f:0.0} мин), катсцены: {string.Join(", ", cutscenes)}\n");
                var repeats = new HashSet<string>();
                var once = true;
                foreach (var id in cutscenes)
                    once &= repeats.Add(id);
                Check(once, "Катсцены не повторялись");
            }
        }
    }
}

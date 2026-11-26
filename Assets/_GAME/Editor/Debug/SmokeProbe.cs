using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Debugging;
using Vesper.Events;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeProbe
    {
        private const string ActiveKey = "Vesper.SmokeProbe.Active";
        private const string StartKey = "Vesper.SmokeProbe.Start";
        private const float TimeoutSeconds = 1500f;

        private static readonly List<Func<SmokeContext, IEnumerator>> Extra = new List<Func<SmokeContext, IEnumerator>>();
        private static Runner runner;

        static SmokeProbe()
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        private static readonly List<Func<SmokeContext, IEnumerator>> BeforeFinale = new List<Func<SmokeContext, IEnumerator>>();

        public static void RegisterBeforeFinale(Func<SmokeContext, IEnumerator> step) => BeforeFinale.Add(step);

        public static void Register(Func<SmokeContext, IEnumerator> step) => Extra.Add(step);

        [MenuItem("Vesper/Debug/Smoke Probe (Play)", priority = 210)]
        private static void Menu()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetString(StartKey, DateTime.UtcNow.Ticks.ToString());
            EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
            EditorApplication.isPlaying = true;
        }

        public static void Batch() => Menu();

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
            runner = new Runner();
            Application.logMessageReceived += runner.OnLog;
            EditorApplication.update += runner.Tick;
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(ActiveKey);
            SessionState.EraseString(StartKey);
            if (Application.isBatchMode)
                EditorApplication.Exit(code);
            else
                EditorApplication.isPlaying = false;
        }

        internal sealed class SmokeContext
        {
            public readonly StringBuilder log = new StringBuilder();
            public LevelLayout layout;
            public DraisineDebugMover mover;
            public EventDirector director;
            public int failures;
            public int heartbeats;

            public void Check(bool ok, string what)
            {
                log.Append(ok ? "  ✓ " : "  ✗ ").Append(what).Append('\n');
                if (!ok)
                    failures++;
            }

            public IEnumerator Wait(float seconds)
            {
                var end = Time.realtimeSinceStartup + seconds;
                while (Time.realtimeSinceStartup < end)
                    yield return null;
            }

            public IEnumerator WaitFor(Func<bool> condition, float timeout)
            {
                var end = Time.realtimeSinceStartup + timeout;
                while (!condition() && Time.realtimeSinceStartup < end)
                    yield return null;
            }

            public IEnumerator Ride(float distance, float speed = 10f)
            {
                yield return WaitFor(() => Cutscenes.CutscenePlayer.Instance == null || !Cutscenes.CutscenePlayer.Instance.Playing, 30f);
                mover.PlaceAt(distance);
                yield return WaitFor(() => SceneLoaded(distance), 20f);
                mover.SetTargetSpeed(speed);
            }

            public bool SceneLoaded(float distance)
            {
                var index = layout.Locate(distance, out _);
                return SceneManager.GetSceneByName(layout.GetSceneName(index)).isLoaded;
            }

            public void Shot(string name, Vector3 position, Vector3 forward)
            {
                var folder = System.Environment.GetEnvironmentVariable("VESPER_SHOTS");
                if (string.IsNullOrEmpty(folder))
                    return;
                System.IO.Directory.CreateDirectory(folder);
                var go = new GameObject("ShotCamera");
                var camera = go.AddComponent<Camera>();
                var main = Camera.main;
                if (main != null)
                    camera.CopyFrom(main);
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
                var data = go.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() ?? go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                var rt = new RenderTexture(960, 540, 24);
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
                camera.targetTexture = null;
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(go);
            }

            public IEnumerator Stop()
            {
                mover.PlaceAt(mover.GlobalDistance);
                yield return Wait(0.3f);
            }
        }

        private sealed class Runner
        {
            private readonly SmokeContext context = new SmokeContext();
            private readonly List<string> errors = new List<string>();
            private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            private bool done;

            public Runner() => stack.Push(Main());

            public void OnLog(string message, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    errors.Add($"{type}: {message}\n{stack}");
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
                    Complete(context.failures == 0 && errors.Count == 0 ? 0 : 1);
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
                var text = new StringBuilder($"[SmokeProbe] {status}\n");
                text.Append(context.log);
                text.Append($"Ошибок в логе: {errors.Count}\n");
                for (var i = 0; i < errors.Count && i < 25; i++)
                    text.Append("  ! ").Append(errors[i]).Append('\n');
                Debug.Log(text.ToString());
            }

            private IEnumerator Main()
            {
                var c = context;
                var deadline = Time.realtimeSinceStartup + 30f;
                while ((c.mover == null || EventDirector.Instance == null || Camera.main == null) && Time.realtimeSinceStartup < deadline)
                {
                    c.mover = UnityEngine.Object.FindFirstObjectByType<DraisineDebugMover>();
                    yield return null;
                }

                c.Check(!Application.isBatchMode || AudioListener.volume == 0f, $"Звук в batch выключен (громкость {AudioListener.volume:0.00})");
                var flow = Vesper.UI.GameFlow.Instance;
                c.Check(flow != null && flow.Current == Vesper.UI.GameFlow.State.Safety && Time.timeScale == 0f, "Экран безопасности при старте, игра на паузе");
                if (flow != null)
                {
                    flow.ConfirmSafety();
                    c.Check(flow.Current == Vesper.UI.GameFlow.State.Menu, "Меню после безопасности");
                    flow.StartGame();
                    c.Check(flow.Current == Vesper.UI.GameFlow.State.Playing && Time.timeScale == 1f, "Начать: игра идёт");
                }

                c.director = EventDirector.Instance;
                c.Check(c.mover != null && c.director != null && c.director.isActiveAndEnabled, "Core: дрезина и EventDirector на месте");
                if (c.mover == null || c.director == null || !c.director.isActiveAndEnabled)
                    yield break;
                c.layout = GrayboxKit.LoadLayout();
                yield return c.WaitFor(() => c.SceneLoaded(0f), 20f);
                c.Check(c.SceneLoaded(0f), "Стартовая локация загружена");
                yield return StartAndPeaceful(c);

                var entered = new List<string>();
                void OnEnter(TrackEvent e) => entered.Add(e.id);
                c.director.Entered += OnEnter;
                var loop = UnityEngine.Object.FindFirstObjectByType<LoopController>();
                Cutscenes.CutsceneEvents.Heartbeat += _ => c.heartbeats++;
                var tunnel = UnityEngine.Object.FindFirstObjectByType<Vesper.Enemies.TunnelAmbush>();
                var tunnelCount = 0;
                var tunnelMax = 0f;
                void OnTunnelSpawn(Vesper.Enemies.Mutant spawned)
                {
                    if (tunnel == null || !tunnel.Active)
                        return;
                    tunnelCount++;
                    tunnelMax = Mathf.Max(tunnelMax, spawned.Strength);
                }

                Vesper.Enemies.Mutant.Spawned += OnTunnelSpawn;
                var god = Vesper.Combat.PlayerHealth.Instance;
                if (god != null)
                    god.Invulnerable = true;
                foreach (var e in c.director.List.events)
                {
                    if (e.manual || e.distance < 1f)
                        continue;
                    yield return c.Ride(Mathf.Max(0f, e.distance - 8f), 10f);
                    yield return c.WaitFor(() => entered.Contains(e.id), 6f);
                    c.Check(entered.Contains(e.id), $"Событие {e.id} сработало");
                    if (e.kind == TrackEventKind.DarkHour)
                        DarkHourDirector.Instance?.Abort();
                    if (e.kind == TrackEventKind.MetroAmbush)
                        yield return c.WaitFor(() => tunnelCount > 0, 8f);
                    if (e.kind == TrackEventKind.Loop && loop != null)
                    {
                        var glitch = 0f;
                        var loopEnd = Time.realtimeSinceStartup + 120f;
                        while (!loop.Released && Time.realtimeSinceStartup < loopEnd)
                        {
                            glitch = Mathf.Max(glitch, Vesper.Visuals.GlitchLook.Weight);
                            yield return null;
                        }

                        c.Check(glitch > 0.3f, $"Глитч-пост (хроматика/искажение) в петле: {glitch:0.00}");
                        yield return c.WaitFor(() => loop.Released, 120f);
                        c.Check(loop.Released, $"Петля отпустила после {loop.Iteration} повторов");
                        yield return c.Wait(1f);
                    }
                }

                c.director.Entered -= OnEnter;
                Vesper.Enemies.Mutant.Spawned -= OnTunnelSpawn;
                c.Check(tunnel != null && tunnel.Strength < 1f && tunnelCount > 0 && tunnelMax < 1f,
                    $"Монстры в туннеле лёгкие: волна из {tunnelCount}, сила {tunnelMax:0.00} (настройка {(tunnel != null ? tunnel.Strength : 0f):0.00})");
                c.mover.SetTargetSpeed(0f);
                if (god != null)
                    god.Invulnerable = false;

                yield return Dismount(c);
                yield return Operator(c);
                yield return Frames(c);
                yield return Notes(c);
                yield return Mutants(c);
                yield return DarkHour(c);
                yield return Flow(c);
                yield return SmokeWeaponVideo.Weapons(c);
                yield return SmokeWeaponVideo.Video(c);
                foreach (var step in BeforeFinale)
                    yield return step(c);
                yield return Finale(c);
                HapticsReport(c);

                foreach (var step in Extra)
                    yield return step(c);
            }

            private static IEnumerator Frames(SmokeContext c)
            {
                foreach (var scene in new[] { "Forest", "Metro", "Base" })
                {
                    var probe = 0f;
                    var target = scene == "Metro" ? c.director.List.Find(TrackEventKind.DarkHour) : c.director.List.events.Find(e => e.scene == scene && !e.manual);
                    if (target == null)
                        continue;
                    yield return c.Ride(target.distance + 2f, 6f);
                    yield return c.Wait(1.5f);
                    var root = SceneManager.GetSceneByName(scene).GetRootGameObjects();
                    var extra = System.Array.Exists(root, r => r.name == "Detail_Extra");
                    foreach (var low in new[] { false, true })
                    {
                        Vesper.Visuals.GraphicsQuality.Low = low;
                        yield return c.Wait(0.5f);
                        var frames = 0;
                        var start = Time.realtimeSinceStartup;
                        while (Time.realtimeSinceStartup - start < 2f)
                        {
                            frames++;
                            yield return null;
                        }

                        probe = (Time.realtimeSinceStartup - start) / frames * 1000f;
                        c.log.Append($"  · {scene} ({(low ? "низкое" : "высокое")}): {probe:0.0} мс/кадр, Detail_Extra {(extra ? "есть" : "нет")}\n");
                    }

                    Vesper.Visuals.GraphicsQuality.Low = false;
                    yield return c.Wait(0.3f);
                    var eye = Camera.main.transform;
                    c.Shot($"view_{scene}", eye.position, eye.forward);
                    c.Check(extra, $"{scene}: слой Detail_Extra загружен");
                }

                c.mover.SetTargetSpeed(0f);
            }

            private static IEnumerator Notes(SmokeContext c)
            {
                var hotkeys = UnityEngine.Object.FindFirstObjectByType<DebugHotkeys>();
                c.Check(hotkeys != null, "DebugHotkeys в Core");
                var hut = c.director.List.Find(TrackEventKind.HutStop);
                if (hut == null || hotkeys == null)
                    yield break;
                yield return c.Ride(hut.distance + 4f, 0f);
                yield return c.Wait(1f);
                var dismount = c.mover.GetComponent<DraisineDismount>();
                dismount.TryDismount();
                yield return c.Wait(0.5f);
                var note = Vesper.Notes.Note.FindNearest(Camera.main.transform.position, 50f);
                c.Check(note != null && note.Data != null, $"Записка у будки найдена ({(note != null ? Vector3.Distance(note.transform.position, Camera.main.transform.position) : -1f):0.0} м)");
                if (note == null)
                    yield break;
                var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                var back = origin != null ? origin.transform.position : Vector3.zero;
                if (origin != null)
                {
                    origin.transform.position = note.transform.position - origin.transform.forward * 1.2f;
                    Physics.SyncTransforms();
                }

                var before = Vesper.Notes.NoteEvents.ReadCount;
                hotkeys.ReadNearestNote();
                yield return c.Wait(0.5f);
                c.Check(note.Showing && Vesper.Notes.NoteEvents.ReadCount == before + 1, $"Записка «{note.Data.title}» открыта клавишей, событие прочитано");
                hotkeys.ReadNearestNote();
                yield return c.Wait(0.3f);
                c.Check(!note.Showing, "Записка закрыта повторным нажатием");
                if (origin != null)
                {
                    origin.transform.position = back;
                    Physics.SyncTransforms();
                    yield return null;
                }

                c.Check(dismount.TryMount(), "Посадка после чтения");
                yield return c.Wait(0.3f);
                c.Check(Vesper.Notes.Note.Active.Count > 0, $"Активных записок в загруженных сценах: {Vesper.Notes.Note.Active.Count}");
                yield return StationNote(c);
            }

            private static IEnumerator Mutants(SmokeContext c)
            {
                var spawner = Vesper.Enemies.MutantSpawner.Instance;
                var health = Vesper.Combat.PlayerHealth.Instance;
                var hotkeys = UnityEngine.Object.FindFirstObjectByType<DebugHotkeys>();
                c.Check(spawner != null && health != null, "MutantSpawner и PlayerHealth в Core");
                if (spawner == null || health == null)
                    yield break;
                var bridge = c.director.List.Find(TrackEventKind.Bridge);
                yield return c.Ride(bridge.distance - 60f, 0f);
                yield return c.Wait(1f);
                spawner.DespawnAll();
                var mutant = hotkeys.SpawnMutantAhead();
                c.Check(mutant != null, "Мутант заспавнен впереди");
                yield return c.Wait(0.3f);
                if (mutant != null)
                {
                    var mp = mutant.transform.position;
                    var view = mp + mutant.transform.forward * 3.2f + mutant.transform.right * 1.2f + Vector3.up * 1.6f;
                    c.Shot("mutant", view, mp + Vector3.up * 1f - view);
                }
                yield return c.Wait(2.5f);
                c.Check(mutant.Current == Vesper.Enemies.Mutant.State.Idle, $"Мутант ждёт в засаде ({mutant.Current})");
                var hits = 0;
                var vignette = 0f;
                void OnHit(Vesper.Combat.PlayerHitInfo info) => hits++;
                Vesper.Combat.PlayerHealth.PlayerHit += OnHit;
                c.mover.SetTargetSpeed(4f);
                var end = Time.realtimeSinceStartup + 25f;
                while (hits < 2 && Time.realtimeSinceStartup < end)
                {
                    vignette = Mathf.Max(vignette, UnityEngine.Object.FindFirstObjectByType<Vesper.Combat.HitVignette>().Weight);
                    yield return null;
                }

                c.Check(hits >= 2, $"Мутант догнал и ударил (PlayerHit ×{hits}), состояние {mutant.Current}");
                c.Check(vignette > 0.3f, $"Виньетка удара ({vignette:0.00})");
                hotkeys.KillNearestMutant();
                yield return c.Wait(0.2f);
                c.Check(!mutant.IsAlive, "F3 убил мутанта через IDamageable");
                Vesper.Combat.PlayerHealth.PlayerHit -= OnHit;

                var checkpoint = health.Checkpoint;
                var failed = false;
                Vesper.Combat.PlayerHealth.Failed += _ => failed = true;
                for (var i = 0; i < 10 && !failed; i++)
                    health.DebugHit(25f);
                yield return c.WaitFor(() => !health.Failing && failed, 10f);
                yield return c.Wait(0.3f);
                c.Check(failed && Mathf.Abs(c.mover.GlobalDistance - checkpoint) < 1f, $"Провал: откат на чекпоинт {checkpoint:0} м (дрезина {c.mover.GlobalDistance:0} м)");
                c.Check(health.Health >= health.MaxHealth - 0.1f, "Здоровье восстановлено");
                yield return c.WaitFor(() => Vesper.Atmosphere.TimeOfDayController.Instance == null || Vesper.Atmosphere.TimeOfDayController.Instance.FadeAmount < 0.01f, 5f);
            }

            private static IEnumerator DarkHour(SmokeContext c)
            {
                var dark = DarkHourDirector.Instance;
                var hotkeys = UnityEngine.Object.FindFirstObjectByType<DebugHotkeys>();
                var motion = UnityEngine.Object.FindFirstObjectByType<Vesper.Platform.PlatformMotion>();
                var health = Vesper.Combat.PlayerHealth.Instance;
                var haptics = Vesper.Combat.ControllerHaptics.Instance;
                var time = Vesper.Atmosphere.TimeOfDayController.Instance;
                c.Check(dark != null, "DarkHourDirector в Core");
                c.Check(dark != null && dark.Lantern != null, "Фонарь на дрезине создан");
                if (dark == null || hotkeys == null || motion == null || health == null || time == null)
                    yield break;

                var e = c.director.List.Find(TrackEventKind.DarkHour);
                yield return c.WaitFor(() => Cutscenes.CutscenePlayer.Instance == null || !Cutscenes.CutscenePlayer.Instance.Playing, 30f);
                health.Invulnerable = true;
                var runs = dark.RunCount;
                var rumble = haptics != null ? haptics.CountOf(Vesper.Combat.ControllerHaptics.Kind.DarkHour) : 0;
                var preset = time.Target;
                var ambient = RenderSettings.ambientSkyColor.grayscale;
                motion.ResetPeakTremor();
                hotkeys.JumpToDarkHour();
                c.Check(Mathf.Abs(c.mover.GlobalDistance - e.distance) < 20f, $"F11 прыгает к глухому часу ({c.mover.GlobalDistance:0} м)");
                yield return c.WaitFor(() => dark.Running, 25f);
                c.Check(dark.Running && dark.RunCount == runs + 1, "F11: дрезина сама доехала, событие запустилось");
                var started = Time.time;
                var glitch = 0f;
                var slowest = 0f;
                var darkAmbient = ambient;
                var unlit = 0;
                var lanternOff = false;
                while (dark.Running && Time.time - started < 25f)
                {
                    glitch = Mathf.Max(glitch, Vesper.Visuals.GlitchLook.Weight);
                    if (dark.Elapsed > 2f)
                        slowest = Mathf.Max(slowest, c.mover.Speed);
                    if (dark.Elapsed > 6f && dark.Elapsed < 12f)
                    {
                        darkAmbient = Mathf.Min(darkAmbient, RenderSettings.ambientSkyColor.grayscale);
                        unlit = Mathf.Max(unlit, dark.LampCount - dark.LitLamps);
                        lanternOff |= dark.Lantern != null && !dark.Lantern.enabled;
                    }

                    yield return null;
                }

                var length = Time.time - started;
                c.Check(length >= 15f && length <= 20.5f, $"Глухой час длится {length:0.0} с");
                c.Check(dark.LampCount > 0 && unlit == dark.LampCount, $"Лампы погасли: {unlit} из {dark.LampCount}");
                c.Check(lanternOff, "Фонарь дрезины погас");
                c.Check(darkAmbient < ambient, $"Атмосфера потемнела: {ambient:0.000} → {darkAmbient:0.000}");
                c.Check(glitch > 0.3f, $"Глитчи в событии: {glitch:0.00}");
                c.Check(dark.RoarCount >= 2 && dark.RoarCount <= 3, $"Рёв монстра ×{dark.RoarCount}");
                c.Check(slowest <= dark.SpeedLimit + 0.05f, $"Дрезина замедлена: не быстрее {slowest:0.00} м/с");
                c.Check(motion.PeakTremor > 0.2f && motion.PeakTremor <= 3.01f, $"Тряска капсулы: пик {motion.PeakTremor:0.00}°, предел 3°");
                c.Check(haptics == null || haptics.CountOf(Vesper.Combat.ControllerHaptics.Kind.DarkHour) > rumble, "Вибрация в глухой час");
                yield return c.Wait(1f);
                c.Check(!Vesper.Events.DarkHourEvents.Active, "DarkHourEvents.Ended пришло");
                c.Check(dark.LitLamps == dark.LampCount, $"Лампы вернулись: {dark.LitLamps} из {dark.LampCount}");
                c.Check(dark.Lantern != null && dark.Lantern.enabled, "Фонарь вернулся");
                c.Check(time.Target == preset, $"Атмосфера вернулась на {(time.Target != null ? time.Target.name : "—")}");
                c.Check(c.mover.SpeedLimit > dark.SpeedLimit, $"Ограничение скорости снято ({c.mover.SpeedLimit:0.#} м/с)");

                health.Invulnerable = false;
                var fails = health.FailCount;
                health.DebugHit(10000f);
                yield return c.WaitFor(() => health.FailCount > fails && !health.Failing, 12f);
                c.Check(health.FailCount > fails, "Провал после глухого часа");
                health.Invulnerable = true;
                runs = dark.RunCount;
                yield return c.Ride(e.distance - 6f, 6f);
                yield return c.Wait(4f);
                c.Check(dark.RunCount == runs && !dark.Running, "После смерти глухой час не повторяется");
                c.mover.SetTargetSpeed(0f);

                var intensity = Vesper.Platform.PlatformSettings.Intensity;
                Vesper.Platform.PlatformSettings.Intensity = 0f;
                Vesper.Visuals.GraphicsQuality.Low = true;
                motion.ResetPeakTremor();
                hotkeys.JumpToDarkHour();
                yield return c.WaitFor(() => dark.Running, 25f);
                glitch = 0f;
                var low = Time.time;
                while (Time.time - low < 6f)
                {
                    glitch = Mathf.Max(glitch, Vesper.Visuals.GlitchLook.Weight);
                    yield return null;
                }

                c.Check(dark.Running && glitch < 0.01f, $"Graphics Low: глитчей нет ({glitch:0.00}), событие идёт");
                c.Check(motion.PeakTremor < 0.001f, $"Интенсивность 0: тряски нет ({motion.PeakTremor:0.000}°)");
                c.Check(dark.LitLamps < dark.LampCount, "Graphics Low: свет всё равно гаснет");
                var aborted = dark.LampCount;
                dark.Abort();
                yield return c.Wait(0.3f);
                c.Check(!dark.Running && dark.LitLamps == aborted, $"Прерывание возвращает свет: {dark.LitLamps} из {aborted}");
                Vesper.Visuals.GraphicsQuality.Low = false;
                Vesper.Platform.PlatformSettings.Intensity = intensity;
                health.Invulnerable = false;
                c.mover.SetTargetSpeed(0f);
            }

            private static IEnumerator Flow(SmokeContext c)
            {
                var turret = Vesper.Turret.DraisineTurret.Instance;
                var fired = 0;
                void OnFired(Vesper.Turret.TurretShot shot) => fired++;
                Vesper.Turret.DraisineTurret.TurretFired += OnFired;
                if (turret != null)
                {
                    turret.SetDesktopManned(true);
                    UnityEngine.Object.FindFirstObjectByType<Vesper.Desktop.DesktopMode>()?.SetTrigger(true);
                    yield return c.Wait(0.6f);
                    UnityEngine.Object.FindFirstObjectByType<Vesper.Desktop.DesktopMode>()?.SetTrigger(false);
                    turret.SetDesktopManned(false);
                }

                Vesper.Turret.DraisineTurret.TurretFired -= OnFired;
                c.Check(fired > 0, $"Турель стреляет, TurretFired ×{fired}, нагрев {(turret != null ? turret.Heat : 0f):0.00}");
                c.Check(Vesper.Audio.AudioManager.Instance != null, "AudioManager в Core");
                foreach (var id in new[] { "gunshot", "turret", "growl", "glitch", "heartbeat", "poison", "static", "shovel", "beep", "click" })
                    c.Check(Resources.Load<AudioClip>("Audio/" + id) != null, $"Звук {id} загружается из Resources/Audio");

                var flow = Vesper.UI.GameFlow.Instance;
                if (flow == null)
                    yield break;
                flow.Pause();
                c.Check(flow.Current == Vesper.UI.GameFlow.State.Paused && Time.timeScale == 0f, "Пауза");
                flow.Resume();
                c.Check(Time.timeScale == 1f, "Продолжить");
                var before = Vesper.Platform.PlatformSettings.Intensity;
                Vesper.Platform.PlatformSettings.Intensity = 0.5f;
                c.Check(Mathf.Approximately(Vesper.Platform.PlatformSettings.Intensity, 0.5f), "Множитель интенсивности платформы");
                Vesper.Platform.PlatformSettings.Intensity = before;

                var flashback = c.director.List.Find(TrackEventKind.Station);
                var seen = "";
                void OnStart(string id) => seen += id + " ";
                Cutscenes.CutsceneEvents.Started += OnStart;
                if (flashback != null)
                {
                    yield return c.Ride(flashback.distance - 6f, 6f);
                    yield return c.Wait(5f);
                }

                var cutscenes = Cutscenes.CutscenePlayer.Instance;
                c.Check(cutscenes != null && !seen.Contains("Flashback_Metro") && !cutscenes.Playing, $"Флешбэк в метро отключён (запущено: {(seen.Trim().Length > 0 ? seen.Trim() : "ничего")})");
                c.Check(cutscenes != null && cutscenes.IsDisabled("Prologue") && cutscenes.IsDisabled("Flashback_Forest") && cutscenes.IsDisabled("Flashback_Bunker") && cutscenes.IsDisabled("Finale"),
                    "Пролог, флешбэки и финальная катсцена не запускаются по событиям");
                c.Check(Cutscenes.CutscenePlayer.Find("Flashback_Metro") != null, "Катсцены на месте (не удалены)");
                c.mover.SetTargetSpeed(0f);
                Cutscenes.CutsceneEvents.Started -= OnStart;
            }

            private static float ClosestMutant(Vector3 point)
            {
                var spawner = Vesper.Enemies.MutantSpawner.Instance;
                var best = float.MaxValue;
                if (spawner == null)
                    return best;
                foreach (var m in spawner.Active)
                {
                    if (m == null || !m.IsAlive || !m.gameObject.activeInHierarchy)
                        continue;
                    var d = m.transform.position - point;
                    d.y = 0f;
                    best = Mathf.Min(best, d.magnitude);
                }

                return best;
            }

            private static IEnumerator Grace(SmokeContext c, Vector3 eye)
            {
                var spawner = Vesper.Enemies.MutantSpawner.Instance;
                c.Check(Vesper.Enemies.MonsterGrace.Active, $"После старта монстры не атакуют ещё {Vesper.Enemies.MonsterGrace.Remaining:0.0} с");
                if (spawner == null)
                    yield break;
                var hits = 0;
                void OnHit(Vesper.Enemies.DraisineHitInfo h) => hits++;
                Vesper.Enemies.Mutant.HitDraisine += OnHit;
                var flat = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
                if (flat.sqrMagnitude < 0.5f)
                    flat = Vector3.forward;
                var near = spawner.Spawn(eye + flat * 4f, Quaternion.LookRotation(-flat));
                yield return c.WaitFor(() => Vesper.Enemies.MonsterGrace.Remaining < 5f, 6f);
                var closest = float.MaxValue;
                var until = Time.realtimeSinceStartup + 8f;
                while (Vesper.Enemies.MonsterGrace.Remaining > 0.3f && Time.realtimeSinceStartup < until)
                {
                    closest = Mathf.Min(closest, ClosestMutant(Camera.main.transform.position));
                    yield return null;
                }

                c.Check(near != null && closest >= 9.5f && hits == 0, $"8 с после старта: ближайший монстр {closest:0.0} м (подставной появился в 4 м), ударов {hits}");
                float Gap() => near != null && near.IsAlive ? Vector3.ProjectOnPlane(near.transform.position - Camera.main.transform.position, Vector3.up).magnitude : 0f;
                yield return c.WaitFor(() => !Vesper.Enemies.MonsterGrace.Active, 3f);
                var held = Gap();
                yield return c.Wait(2f);
                var after = Gap();
                c.Check(!Vesper.Enemies.MonsterGrace.Active && near != null && after < held - 1f, $"После 8 с монстр снова идёт к игроку: {held:0.0} → {after:0.0} м");
                Vesper.Enemies.Mutant.HitDraisine -= OnHit;
                spawner.DespawnAll();
            }

            private static IEnumerator StationNote(SmokeContext c)
            {
                var station = c.director.List.Find(TrackEventKind.Station);
                if (station == null)
                {
                    c.Check(false, "Нет события Station для записки 5");
                    yield break;
                }

                yield return c.Ride(station.distance, 0f);
                yield return c.Wait(2f);
                var go = GameObject.Find("Note_Metro_Order");
                c.Check(go != null, "Записка 5 на станции");
                if (go == null)
                    yield break;
                var index = c.layout.IndexOfScene(go.scene.name);
                var s = c.layout.ProjectGlobal(index, go.transform.position, out var lateral, c.mover.GlobalDistance, 200f);
                yield return c.Ride(s, 0f);
                yield return c.Wait(1f);
                var eye = Camera.main.transform.position;
                var toNote = go.transform.position - eye;
                var facing = Vector3.Dot(go.transform.up, -toNote.normalized);
                c.Check(Mathf.Abs(lateral) < 1.7f && toNote.magnitude < 2.2f && facing > 0.4f,
                    $"Записка 5 у края платформы: {Mathf.Abs(lateral):0.00} м от оси пути, от глаз с дрезины {toNote.magnitude:0.00} м, высота над глазами {toNote.y:0.00} м, к пути {facing:0.00}");
                var nearest = Vesper.Notes.Note.FindNearest(eye, 3f);
                c.Check(nearest != null && nearest.gameObject == go, "С дрезины она ближайшая записка в 3 м (F1 читает её)");
                c.Check(GameObject.Find("Note_Metro_Order_Post") != null, "Под запиской столбик на краю платформы");
                c.Shot("station_note", eye, toNote.normalized);

                var third = GameObject.Find("Note_Metro_Third");
                Transform body = null;
                if (third != null)
                {
                    foreach (var root in third.scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "Marker_Body")
                            body = t;
                    }
                }

                c.Check(third != null && body != null && GameObject.Find("Station_Fight") != null, "Метро: труп третьего, следы боя и записка 6 в сцене");
                if (third != null && body != null)
                {
                    var bodyDistance = c.layout.ProjectGlobal(index, body.position, out var bodyLateral, c.mover.GlobalDistance, 200f);
                    var gap = Vector3.Distance(third.transform.position, body.position);
                    c.Check(Mathf.Abs(bodyLateral) < 3f && gap < 1.2f,
                        $"Труп третьего у путей: {bodyDistance:0} м пути, {Mathf.Abs(bodyLateral):0.00} м от оси, записка 6 в {gap:0.00} м от него");
                    var look = body.position + Vector3.up * 0.2f;
                    var shotEye = body.position + body.forward * 2.2f + body.right * 1.6f + Vector3.up * 1.4f;
                    c.Shot("station_body", shotEye, (look - shotEye).normalized);
                }
            }

            private static IEnumerator StartAndPeaceful(SmokeContext c)
            {
                var start = StartOnFoot.Instance;
                var dismount = c.mover.GetComponent<DraisineDismount>();
                c.Check(start != null, "StartOnFoot в Core");
                if (start != null && dismount != null)
                {
                    yield return c.WaitFor(() => start.Placed, 25f);
                    yield return c.Wait(0.5f);
                    var eye = Camera.main.transform.position;
                    var toDraisine = Vector3.Distance(eye, c.mover.transform.position);
                    c.Check(start.Placed && dismount.OnFoot, $"Старт пешком: игрок сошёл, до дрезины {toDraisine:0} м");
                    c.Check(toDraisine > 20f && toDraisine < 80f, $"Дрезина в нескольких десятках метров ({toDraisine:0} м)");
                    var below = c.mover.transform.position.y - start.StartPoint.y;
                    c.Check(below > 1f, $"Старт ниже путей (на {below:0.0} м)");
                    c.Check(LeashFreeZone.Contains(eye), "Старт внутри зоны без поводка");
                    c.Check(c.mover.GlobalDistance < 5f && c.mover.Speed < 0.5f, $"Дрезина ждёт на путях ({c.mover.GlobalDistance:0.0} м, {c.mover.Speed:0.0} м/с)");
                    c.Shot("start_on_foot", eye, (c.mover.transform.position - eye).normalized);
                    yield return Grace(c, eye);
                    var pit = GameObject.Find("PitGrave");
                    c.Check(pit != null && Vector3.Distance(pit.transform.position, start.StartPoint) < 12f, "Яма-могила у старта");
                    c.Check(GameObject.Find("Grave") == null, "Старой могилы с крестом нет");
                    dismount.ForceMount();
                    yield return c.Wait(0.5f);
                    c.Check(!dismount.OnFoot, "Посадка на дрезину после старта пешком");
                }

                var mount = Vesper.Combat.WeaponMount.Instance;
                yield return c.WaitFor(() => mount != null && mount.Point != null, 3f);
                c.Check(mount != null && mount.Point != null && mount.Point.parent != null && mount.Point.parent.name == "Right Controller", "Точка крепления оружия на правой руке");

                var spawner = Vesper.Enemies.MutantSpawner.Instance;
                var was = Vesper.Enemies.PeacefulMode.Enabled;
                if (spawner != null)
                {
                    var probe = spawner.Spawn(c.mover.transform.position + c.mover.transform.forward * 30f, Quaternion.identity);
                    Vesper.Enemies.PeacefulMode.Enabled = true;
                    yield return c.Wait(0.3f);
                    var alive = 0;
                    foreach (var m in spawner.Active)
                        if (m != null && m.IsAlive && m.gameObject.activeInHierarchy)
                            alive++;
                    var blocked = spawner.Spawn(c.mover.transform.position + c.mover.transform.forward * 30f, Quaternion.identity) == null;
                    c.Check(probe != null && alive == 0 && blocked, $"Мирный режим: живых {alive}, новый спавн {(blocked ? "запрещён" : "прошёл")}");
                    c.Check(PlayerPrefs.GetInt("Vesper.Peaceful", 0) == 1, "Мирный режим пишется в PlayerPrefs");
                    Vesper.Enemies.PeacefulMode.Enabled = false;
                    var back = spawner.Spawn(c.mover.transform.position + c.mover.transform.forward * 30f, Quaternion.identity);
                    c.Check(back != null, "Без мирного режима спавн снова работает");
                    spawner.DespawnAll();
                }

                Vesper.Enemies.PeacefulMode.Enabled = was;
            }

            private static IEnumerator Finale(SmokeContext c)
            {
                var view = c.director.List.Find(TrackEventKind.BaseView);
                var farLevel = 0f;
                var farDistance = 0f;
                if (view != null)
                {
                    yield return c.Ride(view.distance + 2f, 0f);
                    yield return c.WaitFor(() => Vesper.Finale.BaseLights.Instance != null, 20f);
                    yield return c.Wait(1f);
                    var far = Vesper.Finale.BaseLights.Instance;
                    c.Check(far != null && far.Total > 20 && far.HaloCount > 20,
                        far != null ? $"VESPER светится издалека: огней {far.Total}, из них тёплых гирлянд и фонарей {far.HaloCount}, разбитых ламп {far.BrokenCount}" : "В Base нет BaseLights");
                    if (far != null)
                    {
                        var farEye = Camera.main.transform.position;
                        farLevel = far.Level;
                        farDistance = Vector3.Distance(farEye, far.Center);
                        c.Shot("base_far", farEye, (far.Center + Vector3.up * 10f - farEye).normalized);
                    }
                }

                yield return c.Ride(c.layout.TotalLength - 40f, 9f);
                yield return c.WaitFor(() => Vesper.Finale.FinaleEvents.Arrived, 30f);
                c.Check(Vesper.Finale.FinaleEvents.Arrived, $"Дрезина остановилась у буфера ({c.layout.TotalLength - c.mover.GlobalDistance:0.00} м до конца)");
                var dismount = c.mover.GetComponent<DraisineDismount>();
                c.Check(dismount != null && !dismount.LeashEnabled, "Поводок снят");
                c.Check(Cutscenes.TitleCard.Visible == false, "Титр не показан до передатчика");
                c.Check(dismount != null && dismount.TryDismount(), "Сход у буфера");
                var close = Vesper.Finale.BaseLights.Instance;
                if (close != null)
                {
                    var closeEye = Camera.main.transform.position;
                    c.Check(close.Level > farLevel + 0.2f,
                        $"Чем ближе, тем ярче: за {farDistance:0} м яркость {farLevel:0.00}, за {Vector3.Distance(closeEye, close.Center):0} м — {close.Level:0.00}");
                    c.Shot("base_near", closeEye, (close.Center + Vector3.up * 6f - closeEye).normalized);
                }

                var walk = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                var w = GameObject.Find("Walkable");
                if (w != null)
                {
                    var t = w.transform;
                    c.Check(GameObject.Find("Bunker_Wreck") != null && GameObject.Find("Yard_Wreck") != null, "VESPER: разгром внутри и во дворе загружен (Story_Dressing)");
                    c.Shot("yard_wreck", t.TransformPoint(new Vector3(0f, Vesper.Graybox.BaseGraybox.FloorTop + 1.7f, -6.5f)), t.TransformDirection(new Vector3(0.45f, -0.2f, 1f)));
                    c.Shot("radio_room", t.TransformPoint(new Vector3(10.7f, Vesper.Graybox.BaseGraybox.InnerFloor + 1.6f, 23.5f)), t.TransformDirection(new Vector3(1f, -0.35f, 0.15f)));
                    c.Shot("barracks", t.TransformPoint(new Vector3(8.1f, Vesper.Graybox.BaseGraybox.InnerFloor + 1.6f, 27f)), t.TransformDirection(new Vector3(-1f, -0.4f, 0.2f)));
                    c.Shot("bunker_corridor", t.TransformPoint(new Vector3(9.3f, Vesper.Graybox.BaseGraybox.InnerFloor + 1.6f, 21.2f)), t.TransformDirection(new Vector3(0f, -0.25f, 1f)));
                    c.Shot("bunker_infirmary", t.TransformPoint(new Vector3(9.3f, Vesper.Graybox.BaseGraybox.InnerFloor + 1.6f, 29.5f)), t.TransformDirection(new Vector3(1f, -0.3f, 0.3f)));
                }

                var transmitter = Vesper.Finale.Transmitter.Current;
                c.Check(transmitter != null && transmitter.RadioSlot != null, "Передатчик и место под рацию в сцене");
                if (transmitter == null)
                    yield break;
                var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                var near = false;
                Vesper.Finale.FinaleEvents.PlayerNearTransmitter += _ => near = true;
                var started = false;
                Vesper.Finale.FinaleEvents.FinaleStarted += () => started = true;
                origin.transform.position = transmitter.transform.position + transmitter.transform.forward * 1f - Vector3.up * 1.1f;
                Physics.SyncTransforms();
                yield return c.Wait(1f);
                c.Check(near, $"Событие «игрок у передатчика» ({Vector3.Distance(Camera.main.transform.position, transmitter.Lever.position):0.0} м)");
                UnityEngine.Object.FindFirstObjectByType<DebugHotkeys>().UseTransmitter();
                yield return c.Wait(1f);
                c.Check(started && transmitter.Activated, "Развязка началась");
                c.Check(Cutscenes.CutscenePlayer.Instance == null || !Cutscenes.CutscenePlayer.Instance.Playing, "Катсцена Finale не запускается (финал ведёт FinaleSequence)");
                var sequence = Vesper.Finale.FinaleSequence.Instance;
                c.Check(sequence != null && sequence.Running && sequence.Current == Vesper.Finale.FinaleSequence.Stage.Record,
                    $"Финал: передатчик проигрывает запись ({(sequence != null ? sequence.Current.ToString() : "нет FinaleSequence")})");
                if (sequence == null)
                    yield break;
                var motion = UnityEngine.Object.FindFirstObjectByType<Vesper.Platform.PlatformMotion>();
                c.Check(motion == null || motion.Idle, "Пешком у передатчика: наклон пути убран");
                c.Check(c.heartbeats == 0, $"Пульс до финала не звучал (событий пульса {c.heartbeats})");
                var ended = false;
                Vesper.Finale.FinaleEvents.FinaleEnded += () => ended = true;
                var flooding = false;
                Vesper.Finale.FinaleEvents.Flooding += () => flooding = true;
                yield return c.WaitFor(() => sequence.RecordSeconds > 0f, 4f);
                yield return c.Wait(0.3f);
                if (sequence.RecordIsStub)
                    c.Check(Cutscenes.SubtitleCard.Current == Vesper.Finale.FinaleSequence.RecordStubLine,
                        $"Запись ночи разгрома — заглушка: шум рации {sequence.RecordSeconds:0.#} с, субтитр «{Cutscenes.SubtitleCard.Current}»");
                else
                    c.log.Append($"  · Запись ночи разгрома: клип {sequence.RecordSeconds:0.#} с\n");

                var lights = Vesper.Finale.BaseLights.Instance;
                var total = lights != null ? lights.Lit : 0;
                yield return c.WaitFor(() => sequence.Current == Vesper.Finale.FinaleSequence.Stage.LightsOut, 120f);
                c.Check(lights != null && total > 0, $"Перед угасанием огней базы горит {total}");
                var dialGroup = GameObject.Find($"{Vesper.Detail.BaseDetail.RootName}/{Vesper.Finale.BaseLights.GlowGroup}");
                var dials = dialGroup != null ? dialGroup.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                var dialsLit = 0;
                foreach (var dial in dials)
                    if (dial.enabled)
                        dialsLit++;
                c.Check(dials.Length > 0 && dialsLit == dials.Length, $"Шкалы и приборы бункера светятся до угасания: {dialsLit} из {dials.Length}");
                var stageStart = Time.time;
                var steps = 0;
                var lastLit = total;
                var stageEnd = Time.realtimeSinceStartup + 30f;
                while (sequence.Current == Vesper.Finale.FinaleSequence.Stage.LightsOut && Time.realtimeSinceStartup < stageEnd)
                {
                    if (lights != null && lights.Lit != lastLit)
                    {
                        steps++;
                        lastLit = lights.Lit;
                    }

                    yield return null;
                }

                var outSeconds = Time.time - stageStart;
                c.Check(lights != null && lights.Lit == 0 && steps >= total / 2 && outSeconds >= 8f && outSeconds <= 12.5f,
                    $"Огни базы гаснут по одному: {total} → {(lights != null ? lights.Lit : -1)} за {outSeconds:0.0} с, шагов {steps}");
                dialsLit = 0;
                foreach (var dial in dials)
                    if (dial != null && dial.enabled)
                        dialsLit++;
                c.Check(dials.Length > 0 && dialsLit == 0, $"Шкалы и приборы погасли вместе с огнями: горит {dialsLit} из {dials.Length}");
                var solidGroup = GameObject.Find("Story_Dressing/Colliders");
                var solidCount = solidGroup != null ? solidGroup.GetComponentsInChildren<Collider>(true).Length : 0;
                c.Check(solidCount > 0, $"Коллайдеры тел и завалов на пути от буфера до передатчика: {solidCount}");

                stageStart = Time.time;
                var flood = 0f;
                stageEnd = Time.realtimeSinceStartup + 20f;
                while (sequence.Current == Vesper.Finale.FinaleSequence.Stage.Flood && Time.realtimeSinceStartup < stageEnd)
                {
                    flood = Mathf.Max(flood, sequence.Flood);
                    yield return null;
                }

                var floodSeconds = Time.time - stageStart;
                c.Check(flooding && flood > 0.99f && floodSeconds >= 3f && floodSeconds <= 4.3f, $"Свет залил всё белым ({flood:0.00}) за {floodSeconds:0.0} с");
                c.Check(motion == null || motion.Idle, "С белой вспышки капсула ведётся в 0 (наклон пути, покачивания и тряска сняты)");
                var futurift = UnityEngine.Object.FindFirstObjectByType<Vesper.Platform.FuturiftOutput>();
                c.log.Append(futurift != null && futurift.IsRunning
                    ? $"  · FuturiftOutput после вспышки: тангаж {futurift.SentPitch:0.00}°, крен {futurift.SentRoll:0.00}°\n"
                    : "  · FuturiftOutput в пробе не запущен, углы капсулы не измерены\n");

                yield return c.WaitFor(() => sequence.Current == Vesper.Finale.FinaleSequence.Stage.Video || ended, 5f);
                stageStart = Time.realtimeSinceStartup;
                yield return c.Wait(0.5f);
                var finaleVideo = Cutscenes.VideoCutscene.For(Cutscenes.VideoCutscene.FinaleId);
                if (finaleVideo != null)
                    c.Check(finaleVideo.Playing && GameObject.Find("VideoScreen_" + finaleVideo.Id) != null,
                        $"Видео финала на экране в VR: {finaleVideo.Source}{(finaleVideo.IsStub ? " (заглушка)" : "")}, {finaleVideo.Duration:0.0} с");
                else if (sequence.VideoIsStub)
                    c.Check(Cutscenes.TitleCard.Visible && Cutscenes.TitleCard.Text == Vesper.Finale.FinaleSequence.VideoStubLine,
                        $"Слот видео финала — заглушка: чёрный экран, надпись «{Cutscenes.TitleCard.Text}»");
                else
                    c.log.Append("  · Слот видео финала: назначен клип\n");
                yield return c.WaitFor(() => ended, 60f);
                c.Check(ended, $"Финал завершён, слот видео занял {Time.realtimeSinceStartup - stageStart:0.0} с");
                c.Check(sequence.Heartbeats > 0 && c.heartbeats == sequence.Heartbeats,
                    $"Пульс только в слоте видео: ударов {sequence.Heartbeats}, событий пульса за весь прогон {c.heartbeats}");
                var flow = Vesper.UI.GameFlow.Instance;
                if (flow == null)
                    yield break;
                yield return c.WaitFor(() => flow.Current == Vesper.UI.GameFlow.State.End, 15f);
                c.Check(flow.Current == Vesper.UI.GameFlow.State.End && Time.timeScale == 0f, $"Экран «Конец» с меню ({flow.Current})");
            }

            private static IEnumerator Operator(SmokeContext c)
            {
                var overlay = OperatorOverlay.Visible;
                OperatorOverlay.Toggle();
                c.Check(OperatorOverlay.Visible != overlay && PlayerPrefs.GetInt("Vesper.OperatorOverlay", -1) == (OperatorOverlay.Visible ? 1 : 0), "Режим показа переключается и пишется в PlayerPrefs");
                OperatorOverlay.Visible = overlay;

                var recenter = PlayerRecenter.Instance;
                var seat = c.mover.GetComponentInChildren<DraisineSeat>(true);
                var dismount = c.mover.GetComponent<DraisineDismount>();
                var desktop = UnityEngine.Object.FindFirstObjectByType<Vesper.Desktop.DesktopMode>();
                c.Check(recenter != null && recenter.AutoDone, "Автоматический recenter после старта выполнен");
                if (recenter == null || seat == null || dismount == null || desktop == null)
                    yield break;

                var eye = Camera.main.transform;
                var reattach = seat.ReattachCount;
                desktop.Look(70f, 10f);
                yield return c.Wait(0.2f);
                eye.localPosition += new Vector3(0.2f, 0.1f, -0.15f);
                recenter.Recenter();
                var head = seat.transform.InverseTransformPoint(eye.position);
                var look = Vector3.ProjectOnPlane(seat.transform.InverseTransformDirection(eye.forward), Vector3.up);
                c.Check(Vector3.Angle(look, Vector3.forward) < 1f, $"Recenter на дрезине: взгляд вперёд ({Vector3.Angle(look, Vector3.forward):0.00}°)");
                c.Check(new Vector2(head.x, head.z).magnitude < 0.01f && Mathf.Abs(head.y - seat.SeatEyeHeight) < 0.01f, $"Recenter на дрезине: голова на сиденье ({head.x:0.000}, {head.y:0.000}, {head.z:0.000})");
                yield return c.Wait(0.3f);
                c.Check(seat.ReattachCount == reattach, "Recenter не считается отцеплением от дрезины");
                desktop.Look(0f, 0f);
                yield return c.Wait(0.2f);
                recenter.Recenter();

                c.Check(dismount.TryDismount(), "Сход для recenter пешком");
                yield return c.Wait(0.5f);
                desktop.Look(50f, 0f);
                yield return c.Wait(0.2f);
                var before = eye.position;
                recenter.Recenter();
                var flat = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
                var ahead = Vector3.ProjectOnPlane(c.mover.transform.forward, Vector3.up);
                c.Check(Vector3.Angle(flat, ahead) < 1f && Vector3.Distance(before, eye.position) < 0.01f && dismount.OnFoot, $"Recenter пешком: взгляд по дрезине ({Vector3.Angle(flat, ahead):0.00}°), голова на месте");
                desktop.Look(0f, 0f);
                yield return c.Wait(0.2f);
                c.Check(dismount.TryMount(), "Посадка после recenter пешком");
                yield return c.Wait(0.3f);
                c.Check(Quaternion.Angle(seat.Rider.transform.localRotation, Quaternion.identity) < 1f, "После посадки калибровка сиденья не сбита");

                var haptics = Vesper.Combat.ControllerHaptics.Instance;
                var hotkeys = UnityEngine.Object.FindFirstObjectByType<DebugHotkeys>();
                c.Check(haptics != null, "ControllerHaptics в Core");
                if (haptics == null || hotkeys == null)
                    yield break;
                var strength = Vesper.Combat.HapticsSettings.Strength;
                Vesper.Combat.HapticsSettings.Strength = 1f;
                hotkeys.PushLever();
                var full = haptics.LastAmplitude;
                Vesper.Combat.HapticsSettings.Strength = 0.5f;
                hotkeys.PushLever();
                var half = haptics.LastAmplitude;
                Vesper.Combat.HapticsSettings.Strength = 0f;
                var count = haptics.CountOf(Vesper.Combat.ControllerHaptics.Kind.LeverPush);
                hotkeys.PushLever();
                c.Check(full > 0f && Mathf.Approximately(half, full * 0.5f) && haptics.CountOf(Vesper.Combat.ControllerHaptics.Kind.LeverPush) == count, $"Вибрация: 100% = {full:0.00}, 50% = {half:0.00}, 0% — без импульса");
                Vesper.Combat.HapticsSettings.Strength = strength;
                yield return c.Stop();
            }

            private static void HapticsReport(SmokeContext c)
            {
                var haptics = Vesper.Combat.ControllerHaptics.Instance;
                if (haptics == null)
                    return;
                var cutscenesOff = Cutscenes.CutscenePlayer.Instance != null && Cutscenes.CutscenePlayer.Instance.IsDisabled("Finale");
                foreach (Vesper.Combat.ControllerHaptics.Kind kind in Enum.GetValues(typeof(Vesper.Combat.ControllerHaptics.Kind)))
                {
                    if (kind == Vesper.Combat.ControllerHaptics.Kind.Heartbeat)
                    {
                        var sequence = Vesper.Finale.FinaleSequence.Instance;
                        c.Check(sequence != null && haptics.CountOf(kind) == sequence.Heartbeats,
                            $"Вибрация Heartbeat: импульсов {haptics.CountOf(kind)} — только удары пульса в слоте видео финала ({(sequence != null ? sequence.Heartbeats : 0)})");
                        continue;
                    }

                    if (cutscenesOff && kind == Vesper.Combat.ControllerHaptics.Kind.FinaleShot)
                    {
                        c.log.Append($"  · Вибрация {kind}: импульсов {haptics.CountOf(kind)} — идёт только из катсцен, они отключены\n");
                        continue;
                    }

                    if (kind == Vesper.Combat.ControllerHaptics.Kind.Brake)
                    {
                        c.log.Append($"  · Вибрация {kind}: импульсов {haptics.CountOf(kind)} — только когда рычаг тормоза держат рукой\n");
                        continue;
                    }

                    c.Check(haptics.CountOf(kind) > 0, $"Вибрация {kind}: импульсов {haptics.CountOf(kind)}");
                }
            }

            private static IEnumerator Dismount(SmokeContext c)
            {
                var hut = c.director.List.Find(TrackEventKind.HutStop);
                if (hut == null)
                    yield break;
                yield return c.Ride(hut.distance + 4f, 0f);
                yield return c.Wait(1.5f);
                var dismount = c.mover.GetComponent<DraisineDismount>();
                c.Check(dismount != null && dismount.TryDismount(), "Сход с дрезины на остановке у будки");
                yield return c.Wait(1f);
                c.Check(dismount != null && dismount.OnFoot, "Игрок пешком");
                c.Check(dismount != null && dismount.TryMount(), "Посадка обратно");
                yield return c.Wait(0.5f);
            }
        }
    }
}

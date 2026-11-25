using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vesper.Debugging;
using Vesper.Enemies;
using Vesper.Graybox;
using Vesper.Level;
using Vesper.Platform;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class MotionProbe
    {
        private const string ActiveKey = "Vesper.MotionProbe.Active";
        private const string StartKey = "Vesper.MotionProbe.Start";
        private const float TimeoutSeconds = 300f;
        private const float SampleSeconds = 0.1f;

        private static Runner runner;

        static MotionProbe()
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        [MenuItem("Vesper/Debug/Motion Probe (Play)", priority = 213)]
        private static void Menu() => Batch();

        public static void Batch()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetString(StartKey, DateTime.UtcNow.Ticks.ToString());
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
                Debug.LogError("[MotionProbe] ТАЙМАУТ");
                Finish(3);
            }
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode)
                return;
            runner = new Runner();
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

        private sealed class Runner
        {
            private readonly System.Collections.Generic.Stack<IEnumerator> stack = new System.Collections.Generic.Stack<IEnumerator>();
            private DraisineDebugMover mover;
            private PlatformMotion motion;
            private PlatformEmulator emulator;
            private FuturiftOutput futurift;

            public Runner() => stack.Push(Main());

            public void Tick()
            {
                if (!EditorApplication.isPlaying)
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

                    EditorApplication.update -= Tick;
                    Debug.Log("[MotionProbe] готово");
                    Finish(0);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogException(e);
                    Finish(2);
                }
            }

            private static IEnumerator Wait(float seconds)
            {
                var end = Time.realtimeSinceStartup + seconds;
                while (Time.realtimeSinceStartup < end)
                    yield return null;
            }

            private IEnumerator Main()
            {
                while ((mover = UnityEngine.Object.FindFirstObjectByType<DraisineDebugMover>()) == null || Vesper.UI.GameFlow.Instance == null || Camera.main == null)
                    yield return null;
                yield return Wait(2f);
                var peaceful = PeacefulMode.Enabled;
                var intensity = PlatformSettings.Intensity;
                PeacefulMode.Enabled = true;
                PlatformSettings.Intensity = 1f;
                Vesper.UI.GameFlow.Instance.ConfirmSafety();
                Vesper.UI.GameFlow.Instance.StartGame();
                motion = UnityEngine.Object.FindFirstObjectByType<PlatformMotion>();
                emulator = UnityEngine.Object.FindFirstObjectByType<PlatformEmulator>();
                futurift = UnityEngine.Object.FindFirstObjectByType<FuturiftOutput>();
                if (futurift != null)
                    futurift.SetUnfocused(false);
                yield return Wait(2f);

                var layout = GrayboxKit.LoadLayout();
                var turn = 60f;
                var best = 0f;
                for (var d = 60f; d < 780f; d += 5f)
                {
                    var k = Mathf.Abs(Mathf.DeltaAngle(layout.EvaluateGlobal(d).yaw, layout.EvaluateGlobal(d + 15f).yaw));
                    if (k <= best)
                        continue;
                    best = k;
                    turn = d;
                }

                yield return Section("razgon", 345f, 0f, 1f, 12f, false);
                yield return Section("tormozhenie", 300f, 11f, 9f, 0f, true);
                yield return Section("povorot", Mathf.Max(1f, turn - 40f), 9f, 0f, 9f, false, 9f + 60f / 9f);
                PeacefulMode.Enabled = peaceful;
                PlatformSettings.Intensity = intensity;
            }

            private IEnumerator Section(string name, float start, float warm, float lead, float target, bool brake, float length = 14f)
            {
                mover.SetBrake(0f);
                mover.PlaceAt(start);
                yield return Wait(2.5f);
                mover.SetTargetSpeed(warm);
                var log = new StringBuilder("t;distance;speed;accel;lateral;curvature;surge_pitch;curve_roll;track_pitch;track_roll;cue_pitch;cue_roll;track_tilt_pitch;track_tilt_roll;out_pitch;out_roll;emu_pitch;emu_roll;futurift_pitch;futurift_roll\n");
                if (warm > 0f && target <= 0f)
                    yield return Wait(lead);
                var began = Time.time;
                var next = 0f;
                var acted = false;
                while (Time.time - began < length)
                {
                    var t = Time.time - began;
                    if (!acted && t >= (brake ? 1f : lead))
                    {
                        acted = true;
                        mover.SetTargetSpeed(target);
                        mover.SetBrake(brake ? 0.6f : 0f);
                    }

                    if (t >= next)
                    {
                        next += SampleSeconds;
                        Row(log, t);
                    }

                    yield return null;
                }

                mover.SetBrake(0f);
                mover.SetTargetSpeed(0f);
                var folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "motion_cueing");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, name + ".csv"), log.ToString(), new UTF8Encoding(false));
                Debug.Log($"[MotionProbe] {name}: старт {start:0} м, строк {(int)(length / SampleSeconds)}");
            }

            private void Row(StringBuilder log, float t)
            {
                var cue = motion.Cueing;
                var surge = cue.ValueOf(MotionCueing.Term.Surge);
                var curve = cue.ValueOf(MotionCueing.Term.Curve);
                var track = cue.ValueOf(MotionCueing.Term.Track);
                var values = new[]
                {
                    t, mover.GlobalDistance, mover.Speed, cue.Acceleration, cue.LateralAcceleration, motion.Curvature,
                    surge.x, curve.y, track.x, track.y, cue.Sum.x, cue.Sum.y, motion.TrackTiltOutput.x, motion.TrackTiltOutput.y,
                    motion.Output.x, motion.Output.y,
                    emulator != null ? emulator.CurrentPitch : 0f, emulator != null ? emulator.CurrentRoll : 0f,
                    futurift != null ? futurift.SentPitch : 0f, futurift != null ? futurift.SentRoll : 0f
                };
                for (var i = 0; i < values.Length; i++)
                    log.Append(i > 0 ? ";" : "").Append(values[i].ToString("0.####", CultureInfo.InvariantCulture));
                log.Append('\n');
            }
        }
    }
}

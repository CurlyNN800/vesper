using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Debugging;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class FrameProbe
    {
        private const string ActiveKey = "Vesper.FrameProbe.Active";
        private const string StartKey = "Vesper.FrameProbe.Start";
        private const string LabelKey = "Vesper.FrameProbe.Label";
        private const float TimeoutSeconds = 1500f;
        private const int EyeWidth = 2064;
        private const int EyeHeight = 2208;
        private const float EyeSeparation = 0.064f;
        private const int WarmFrames = 4;
        private const int Frames = 10;
        private const float Budget72 = 1000f / 72f;
        private static readonly float[] Yaws = { 0f, -55f, 55f, 180f };
        private static readonly float[] Steps = { 45f, 45f, 35f };

        private static Runner runner;

        static FrameProbe()
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        [MenuItem("Vesper/Debug/Frame Probe", priority = 210)]
        private static void Menu() => Start("menu");

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-label");
            Start(index >= 0 && index + 1 < args.Length ? args[index + 1] : "run");
        }

        private static void Start(string label)
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetString(StartKey, DateTime.UtcNow.Ticks.ToString());
            SessionState.SetString(LabelKey, label);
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
                runner?.Flush("ТАЙМАУТ");
                Finish(3);
            }
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode)
                return;
            runner = new Runner(SessionState.GetString(LabelKey, "run"));
            Application.logMessageReceived += runner.OnLog;
            EditorApplication.update += runner.Tick;
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(ActiveKey);
            SessionState.EraseString(StartKey);
            SessionState.EraseString(LabelKey);
            if (Application.isBatchMode)
                EditorApplication.Exit(code);
            else
                EditorApplication.isPlaying = false;
        }

        private struct Point
        {
            public string location;
            public string where;
            public float median;
            public float worst;
            public int renderers;
            public float worstYaw;
        }

        private sealed class Runner
        {
            private readonly StringBuilder text = new StringBuilder();
            private readonly List<string> errors = new List<string>();
            private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            private readonly List<Point> points = new List<Point>();
            private readonly string label;
            private readonly string folder;
            private bool done;
            private bool? peaceful;
            private RenderTexture rt;
            private Texture2D pixel;

            public Runner(string label)
            {
                this.label = label;
                folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "auto", $"frame_{label}");
                Directory.CreateDirectory(folder);
                stack.Push(Main());
            }

            public void OnLog(string message, string trace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    errors.Add($"{type}: {message}");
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

                    Flush("готово");
                    Complete(errors.Count == 0 ? 0 : 1);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Flush("исключение в пробе");
                    Complete(4);
                }
            }

            private void Complete(int code)
            {
                done = true;
                EditorApplication.update -= Tick;
                Application.logMessageReceived -= OnLog;
                if (rt != null)
                    UnityEngine.Object.Destroy(rt);
                if (pixel != null)
                    UnityEngine.Object.Destroy(pixel);
                Finish(code);
            }

            public void Flush(string status)
            {
                if (peaceful.HasValue)
                {
                    Vesper.Enemies.PeacefulMode.Enabled = peaceful.Value;
                    peaceful = null;
                }

                var report = new StringBuilder($"# FrameProbe {label}: {status}\n\n");
                report.Append(text);
                if (points.Count > 0)
                {
                    report.Append("\n## Итог по локациям (два глаза подряд)\n\n| Локация | Точек | Медиана, мс | Худшая точка, мс | Мин. к/с | Точек хуже 72 к/с |\n|---|---|---|---|---|---|\n");
                    foreach (var group in points.GroupBy(p => p.location))
                    {
                        var list = group.ToList();
                        var medians = list.Select(p => p.median).OrderBy(v => v).ToList();
                        var worst = list.OrderByDescending(p => p.worst).First();
                        report.Append($"| {group.Key} | {list.Count} | {medians[medians.Count / 2]:0.00} | {worst.worst:0.00} ({worst.where}) | {1000f / worst.worst:0} | {list.Count(p => p.worst > Budget72)} |\n");
                    }

                    report.Append("\n## Все точки\n\n| Локация | Где | Медиана, мс | Худшее направление, мс | Поворот худшего | Рендереров в пирамиде |\n|---|---|---|---|---|---|\n");
                    foreach (var p in points)
                        report.Append($"| {p.location} | {p.where} | {p.median:0.00} | {p.worst:0.00} | {p.worstYaw:+0;-0;0}° | {p.renderers} |\n");
                }

                report.Append($"\nОшибок в логе: {errors.Count}\n");
                for (var i = 0; i < errors.Count && i < 15; i++)
                    report.Append("  ! ").Append(errors[i]).Append('\n');
                File.WriteAllText(Path.Combine(folder, "report.md"), report.ToString(), new UTF8Encoding(false));
                Debug.Log($"[FrameProbe] {label}: {status}\n{report}");
            }

            private static IEnumerator WaitFor(Func<bool> condition, float timeout)
            {
                var end = Time.realtimeSinceStartup + timeout;
                while (!condition() && Time.realtimeSinceStartup < end)
                    yield return null;
            }

            private static IEnumerator Wait(float seconds)
            {
                var end = Time.realtimeSinceStartup + seconds;
                while (Time.realtimeSinceStartup < end)
                    yield return null;
            }

            private IEnumerator Main()
            {
                DraisineDebugMover mover = null;
                yield return WaitFor(() =>
                {
                    mover = UnityEngine.Object.FindFirstObjectByType<DraisineDebugMover>();
                    return mover != null && EventDirector.Instance != null && Vesper.UI.GameFlow.Instance != null && Camera.main != null;
                }, 30f);
                if (mover == null)
                {
                    text.Append("Нет дрезины в Core.\n");
                    yield break;
                }

                yield return null;
                StartOnFoot.Skip = true;
                var flow = Vesper.UI.GameFlow.Instance;
                flow.ConfirmSafety();
                flow.StartGame();
                var health = Vesper.Combat.PlayerHealth.Instance;
                if (health != null)
                    health.Invulnerable = true;
                peaceful = Vesper.Enemies.PeacefulMode.Enabled;
                Vesper.Enemies.PeacefulMode.Enabled = true;

                rt = new RenderTexture(EyeWidth, EyeHeight, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);

                var layout = GrayboxKit.LoadLayout();
                text.Append($"- GPU: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}\n");
                text.Append($"- Кадр = два рендера глаза {EyeWidth}×{EyeHeight} подряд (MSAA 4x, пост-эффекты камеры), без single-pass instancing, поэтому оценка с запасом\n");
                text.Append($"- В каждой точке {Yaws.Length} направления взгляда, по {Frames} кадров; бюджет 72 к/с = {Budget72:0.00} мс\n\n");

                var segments = new[]
                {
                    (name: "Лес", scene: layout.forestScene, from: 0f, to: layout.forest.length),
                    (name: "Метро", scene: layout.metroScene, from: layout.forest.length, to: layout.forest.length + layout.metro.length),
                    (name: "База", scene: layout.baseScene, from: layout.forest.length + layout.metro.length, to: layout.TotalLength)
                };

                for (var k = 0; k < segments.Length; k++)
                {
                    var segment = segments[k];
                    for (var s = segment.from + 5f; s < segment.to - 2f; s += Steps[k])
                    {
                        mover.PlaceAt(s);
                        var sceneName = segment.scene;
                        yield return WaitFor(() => SceneManager.GetSceneByName(sceneName).isLoaded, 40f);
                        yield return Wait(0.6f);
                        Measure(segment.name, $"{s:0} м пути", Camera.main.transform.position, Camera.main.transform.rotation);
                        yield return null;
                    }
                }

                mover.PlaceAt(layout.TotalLength - 40f);
                mover.SetTargetSpeed(9f);
                yield return WaitFor(() => FinaleEvents.Arrived, 40f);
                yield return Wait(1f);
                var dismount = mover.GetComponent<DraisineDismount>();
                if (dismount != null)
                    dismount.TryDismount();
                yield return Wait(0.5f);
                if (BaseLights.Instance != null)
                {
                    BaseGraybox.Frame(layout, out _, out var frameRotation);
                    var yard = BaseGraybox.FramePoint(layout, new Vector3(0f, BaseGraybox.FloorTop + 1.65f, BaseGraybox.YardZ0(layout) + 5f));
                    var rig = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                    if (rig != null)
                    {
                        rig.transform.position += yard - Camera.main.transform.position;
                        Physics.SyncTransforms();
                    }

                    yield return Wait(1.5f);
                    Measure("База", "двор, пешком", yard, frameRotation);
                    BaseLights.Instance.Extinguish(0.1f);
                    yield return Wait(0.5f);
                }
            }

            private void Measure(string location, string where, Vector3 eye, Quaternion baseLook)
            {
                var camera = Camera.main;
                if (camera == null)
                    return;
                var flat = Quaternion.Euler(0f, baseLook.eulerAngles.y, 0f);
                var previous = camera.targetTexture;
                var aspect = camera.aspect;
                camera.targetTexture = rt;
                camera.aspect = (float)EyeWidth / EyeHeight;
                var watch = new System.Diagnostics.Stopwatch();
                var perYaw = new List<float>();
                var all = new List<float>();
                var visible = 0;
                foreach (var yaw in Yaws)
                {
                    var look = Quaternion.Euler(0f, yaw, 0f) * flat * Quaternion.Euler(6f, 0f, 0f);
                    var right = look * Vector3.right * (EyeSeparation * 0.5f);
                    var times = new List<float>();
                    for (var i = 0; i < WarmFrames + Frames; i++)
                    {
                        watch.Restart();
                        for (var e = -1; e <= 1; e += 2)
                        {
                            camera.transform.SetPositionAndRotation(eye + right * e, Quaternion.Euler(0f, (i % 5 - 2) * 0.4f, 0f) * look);
                            camera.Render();
                        }

                        RenderTexture.active = rt;
                        pixel.ReadPixels(new Rect(EyeWidth / 2, EyeHeight / 2, 1, 1), 0, 0);
                        RenderTexture.active = null;
                        watch.Stop();
                        if (i >= WarmFrames)
                            times.Add((float)watch.Elapsed.TotalMilliseconds);
                    }

                    times.Sort();
                    perYaw.Add(times[times.Count / 2]);
                    all.AddRange(times);
                    visible = Mathf.Max(visible, Visible(camera));
                }

                camera.targetTexture = previous;
                camera.aspect = aspect;
                camera.transform.SetPositionAndRotation(eye, baseLook);
                all.Sort();
                points.Add(new Point { location = location, where = where, median = all[all.Count / 2], worst = perYaw.Max(), worstYaw = Yaws[perYaw.IndexOf(perYaw.Max())], renderers = visible });
            }

            private static int Visible(Camera camera)
            {
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                var count = 0;
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.enabled && r.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(planes, r.bounds))
                        count++;
                }

                return count;
            }
        }
    }
}

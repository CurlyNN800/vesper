using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Vesper.Debugging;
using Vesper.Events;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class LoopProbe
    {
        private const string ActiveKey = "Vesper.LoopProbe.Active";
        private const string OutKey = "Vesper.LoopProbe.Out";
        private const string StartKey = "Vesper.LoopProbe.Start";
        private const float TimeoutSeconds = 300f;

        private static Runner runner;

        static LoopProbe()
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-probeOut");
            var output = index >= 0 && index + 1 < args.Length ? args[index + 1] : Path.GetFullPath("Temp/LoopProbe");
            Directory.CreateDirectory(output);
            SessionState.SetString(OutKey, output);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetString(StartKey, DateTime.UtcNow.Ticks.ToString());

            EditorSceneManager.OpenScene(GrayboxKit.ScenePath("Core"), OpenSceneMode.Single);
            var layout = GrayboxKit.LoadLayout();
            var streamer = UnityEngine.Object.FindFirstObjectByType<LevelStreamer>();
            if (streamer == null)
            {
                Debug.LogError("[LoopProbe] В Core нет LevelStreamer.");
                EditorApplication.Exit(2);
                return;
            }

            var serialized = new SerializedObject(streamer);
            serialized.FindProperty("startGlobalDistance").floatValue = layout.forest.length + layout.metroLoopStart - 14f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
            EditorApplication.isPlaying = true;
        }

        private static void Watchdog()
        {
            if (!long.TryParse(SessionState.GetString(StartKey, ""), out var ticks))
                return;
            if ((DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalSeconds > TimeoutSeconds)
                Finish(3, "таймаут");
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                runner = new Runner(SessionState.GetString(OutKey, Path.GetFullPath("Temp/LoopProbe")));
                EditorApplication.update += runner.Tick;
            }
        }

        private static void Finish(int code, string message)
        {
            Debug.Log($"[LoopProbe] Завершение ({code}): {message}");
            SessionState.EraseBool(ActiveKey);
            SessionState.EraseString(StartKey);
            EditorApplication.Exit(code);
        }

        private sealed class Runner
        {
            private static readonly float[] ShotPhases = { 3f, 8f, 14f, 20f, 30f, 45f, 55f };

            private readonly string output;
            private readonly StringBuilder report = new StringBuilder("[LoopProbe] Отчёт\n");
            private readonly HashSet<string> shots = new HashSet<string>();
            private readonly List<string> cues = new List<string>();
            private readonly HashSet<int> noteLaps = new HashSet<int>();
            private readonly List<string> noteTexts = new List<string>();
            private LevelLayout layout;
            private DraisineDebugMover mover;
            private LoopController loop;
            private TrackEvent loopEvent;
            private Camera probe;
            private RenderTexture target;
            private Texture2D readback;
            private Vector3 eyeOffset;
            private Vector2Int worstAt;
            private int stage;
            private float stageTime;
            private int lastIteration;
            private bool sawLoop;
            private bool failed;
            private float maxTilt;

            public Runner(string output) => this.output = output;

            public void Tick()
            {
                if (!EditorApplication.isPlaying)
                    return;
                try
                {
                    Step();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Done(4, "исключение");
                }
            }

            private void Step()
            {
                switch (stage)
                {
                    case 0:
                        mover = UnityEngine.Object.FindFirstObjectByType<DraisineDebugMover>();
                        loop = UnityEngine.Object.FindFirstObjectByType<LoopController>();
                        var director = EventDirector.Instance;
                        if (mover == null || loop == null || director == null || Camera.main == null)
                            return;
                        if (!director.isActiveAndEnabled)
                        {
                            Done(5, "EventDirector выключен (список событий не загрузился?)");
                            return;
                        }

                        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-plain") >= 0)
                            Plain();
                        layout = AssetDatabase.LoadAssetAtPath<LevelLayout>(GrayboxKit.LayoutPath);
                        loopEvent = director.List.Find(TrackEventKind.Loop);
                        if (loopEvent == null)
                        {
                            Done(6, "в TrackEvents нет события Loop");
                            return;
                        }

                        var flow = Vesper.UI.GameFlow.Instance;
                        if (flow != null)
                        {
                            Vesper.Level.StartOnFoot.Skip = true;
                            flow.ConfirmSafety();
                            flow.StartGame();
                        }

                        mover.SetSpeedLimit(this, 0f);
                        LoopController.SoundCue += (id, _) => cues.Add($"{id}@{mover.GlobalDistance - loopEvent.distance:0}");
                        loop.LoopIteration += OnIteration;
                        report.Append($"Событие Loop: {loopEvent.distance:0}–{loopEvent.End:0} м, EventDirector включён ✓\n");
                        Next();
                        break;

                    case 1:
                        if (!SceneManager.GetSceneByName(loopEvent.scene).isLoaded || Time.unscaledTime - stageTime < 3f)
                            return;
                        eyeOffset = mover.transform.InverseTransformPoint(Camera.main.transform.position);
                        CreateProbe();
                        HideEditorGizmos();
                        SeamTest();
                        mover.ClearSpeedLimit(this);
                        mover.SetTargetSpeed(8f);
                        Next();
                        break;

                    case 2:
                        Ride();
                        break;

                    case 3:
                        if (!SceneManager.GetSceneByName(layout.baseScene).isLoaded || Time.unscaledTime - stageTime < 4f)
                            return;
                        BaseShots();
                        Done(failed || lastIteration != loop.Repeats ? 1 : 0, "петля пройдена");
                        break;
                }
            }

            private void Next()
            {
                stage++;
                stageTime = Time.unscaledTime;
            }

            private void Ride()
            {
                var d = mover.GlobalDistance;
                var phase = d - loopEvent.distance;
                maxTilt = Mathf.Max(maxTilt, Mathf.Abs(mover.Tilt.bumpPitch), Mathf.Abs(mover.Tilt.roll));
                if (loop.InLoop)
                {
                    sawLoop = true;
                    if (noteLaps.Add(loop.Lap))
                    {
                        var loopNote = UnityEngine.Object.FindFirstObjectByType<Vesper.Notes.LoopNote>();
                        var data = loopNote != null ? loopNote.GetComponent<Vesper.Notes.Note>().Data : null;
                        noteTexts.Add(data != null ? data.body : "нет записки");
                    }

                    foreach (var at in ShotPhases)
                    {
                        var name = $"pass{loop.Iteration}_{at:00}";
                        if (phase >= at && phase < at + 3f && shots.Add(name))
                        {
                            Shot(Camera.main.transform.position, Camera.main.transform.rotation, name);
                            report.Append($"  {name}: ламп петли горит {LitLoopLamps()}, туман ×{Vesper.Atmosphere.AtmosphereApplier.FogMultiplier:0.00}\n");
                        }
                    }
                }

                if (Time.unscaledTime - stageTime > 200f)
                {
                    Done(7, $"дрезина не доехала до конца петли: {mover.GlobalDistance:0.0} м, скорость {mover.Speed:0.00}, предел {mover.SpeedLimit:0.0}, пешком {UnityEngine.Object.FindFirstObjectByType<DraisineDismount>()?.OnFoot}, петля {loop.InLoop}");
                    return;
                }

                if (sawLoop && !loop.InLoop && d > loopEvent.End + 6f)
                {
                    report.Append($"Петля отпустила: повторов {lastIteration} из {loop.Repeats}, дрезина на {d:0} м ✓\n");
                    report.Append($"Звуковые метки: {string.Join(", ", cues)}\n");
                    var tiers = Enumerable.Range(1, 3).Count(t => cues.Any(id => id.StartsWith($"loop_{t}_")));
                    var lapsOk = loop.Laps == 3 && lastIteration == 2 && tiers == 3;
                    failed |= !lapsOk;
                    report.Append($"Кругов {loop.Laps}, переносов {lastIteration}, уровней глюков {tiers} из 3 {(lapsOk ? "✓" : "✗")}\n");
                    var notesOk = noteTexts.Count == 3 && noteTexts.Distinct().Count() == 3 && !noteTexts.Contains("нет записки");
                    failed |= !notesOk;
                    report.Append($"Записка петли по кругам: {string.Join(" / ", noteTexts.Select((text, i) => $"{i + 1} — «{text}»"))} {(notesOk ? "✓" : "✗")}\n");
                    report.Append($"Макс. наклон дрезины в зоне петли: {maxTilt:0.000}°\n");
                    report.Append($"TrackSurface.Active: {(TrackSurface.Active != null ? TrackSurface.Active.Tilt.ToString() : "нет")}\n");
                    mover.PlaceAt(layout.TotalLength - 4f);
                    Next();
                }
            }

            private void BaseShots()
            {
                HideEditorGizmos();
                var hidden = HideDraisine();
                var portal = layout.EvaluateGlobal(layout.forest.length + layout.metro.length + layout.basePortalDistance + 30f);
                Shot(portal.position + Vector3.up * 1.7f, Quaternion.Euler(-8f, portal.yaw + 180f, 0f), "base_portal");

                var end = layout.EvaluateGlobal(layout.TotalLength - 3f);
                var path = BaseGraybox.PathPoints(layout);
                var eye = end.position + end.Right * 2.4f + Vector3.up * 1.6f;
                var look = path[Mathf.Min(14, path.Count - 1)] - eye;
                Shot(eye, Quaternion.LookRotation(look.normalized + Vector3.down * 0.35f), "base_path");

                BaseGraybox.Frame(layout, out var frame, out var rotation);
                var corridor = frame + rotation * new Vector3(BaseGraybox.DoorX, BaseGraybox.InnerFloor + 1.6f, BaseGraybox.BunkerZ0 + 1.2f);
                Shot(corridor, rotation * Quaternion.Euler(8f, 0f, 0f), "base_corridor");
                foreach (var renderer in hidden)
                    renderer.enabled = true;
                report.Append("Кадры базы: base_portal, base_path, base_corridor\n");
            }

            private void OnIteration(int iteration)
            {
                lastIteration = iteration;
                var d = mover.GlobalDistance;
                report.Append($"Перенос {iteration}: дистанция → {d:0.00} м, проход {iteration}\n");
                if (loop.Released && iteration == loop.Repeats)
                    return;

                var camera = Camera.main.transform;
                var jump = layout.EvaluateGlobal(d + (loopEvent.End - loopEvent.distance)).position - layout.EvaluateGlobal(d).position;
                var (mean, block) = Compare(camera.position, camera.rotation, camera.position + jump, camera.rotation, $"wrap{iteration}");
                var ok = block < 0.06f;
                failed |= !ok;
                report.Append($"  шов в момент переноса {iteration}: средняя разница {mean:0.0000}, худший блок {block:0.000} в {worstAt} {(ok ? "✓" : "✗")}\n");
            }

            private static void Plain()
            {
                foreach (var type in new[] { typeof(Vesper.Visuals.MetroVolumetrics), typeof(Vesper.Visuals.PuddleReflections), typeof(Vesper.Visuals.AirParticles), typeof(Vesper.Visuals.LocationGrade) })
                {
                    if (UnityEngine.Object.FindFirstObjectByType(type) is Behaviour behaviour)
                        UnityEngine.Object.Destroy(behaviour);
                }
            }

            private void SeamTest()
            {
                report.Append("Шов петли (кадр в точке переноса d и в точке d − длина модуля):\n");
                var period = loopEvent.End - loopEvent.distance;
                foreach (var before in new[] { loopEvent.End - 0.6f, loopEvent.End - 0.2f })
                {
                    foreach (var back in new[] { false, true })
                    {
                        var a = layout.EvaluateGlobal(before);
                        var b = layout.EvaluateGlobal(before - period);
                        var ra = Quaternion.Euler(0f, a.yaw + (back ? 180f : 0f), 0f);
                        var rb = Quaternion.Euler(0f, b.yaw + (back ? 180f : 0f), 0f);
                        var (mean, block) = Compare(a.position + a.FlatRotation * eyeOffset, ra, b.position + b.FlatRotation * eyeOffset, rb,
                            $"seam_{before - loopEvent.distance:00.0}_{(back ? "back" : "fwd")}");
                        var ok = block < 0.06f;
                        failed |= !ok;
                        report.Append($"  {before - loopEvent.distance:0.0} м от начала, {(back ? "назад" : "вперёд")}: средняя {mean:0.0000}, худший блок {block:0.000} в {worstAt} {(ok ? "✓" : "✗")}\n");
                    }
                }
            }

            private static void HideEditorGizmos()
            {
                foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (renderer.CompareTag("EditorOnly"))
                        renderer.enabled = false;
                }
            }

            private List<Renderer> HideDraisine()
            {
                var hidden = mover.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
                foreach (var renderer in hidden)
                    renderer.enabled = false;
                return hidden;
            }

            private int LitLoopLamps() => UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.name.StartsWith("LoopLamp") && l.enabled);

            private void CreateProbe()
            {
                var main = Camera.main;
                var go = new GameObject("LoopProbeCamera");
                UnityEngine.Object.DontDestroyOnLoad(go);
                probe = go.AddComponent<Camera>();
                probe.CopyFrom(main);
                probe.enabled = false;
                var data = probe.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;
                target = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
                probe.targetTexture = target;
                readback = new Texture2D(640, 360, TextureFormat.RGBA32, false);
            }

            private Color[] Render(Vector3 position, Quaternion rotation, bool post = true)
            {
                probe.GetUniversalAdditionalCameraData().renderPostProcessing = post;
                probe.transform.SetPositionAndRotation(position, rotation);
                probe.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                readback.Apply(false);
                RenderTexture.active = previous;
                return readback.GetPixels();
            }

            private void Shot(Vector3 position, Quaternion rotation, string name)
            {
                Render(position, rotation);
                File.WriteAllBytes(Path.Combine(output, name + ".png"), readback.EncodeToPNG());
            }

            private (float mean, float block) Compare(Vector3 pa, Quaternion ra, Vector3 pb, Quaternion rb, string name)
            {
                var hidden = HideDraisine();
                var fog = Vesper.Visuals.MetroVolumetrics.Instance;
                var air = UnityEngine.Object.FindFirstObjectByType<Vesper.Visuals.AirParticles>();
                var dust = air != null ? air.GetComponentInChildren<ParticleSystemRenderer>() : null;
                if (dust != null)
                    dust.enabled = false;
                fog?.Preview(pa, ra, Vector3.zero);
                report.Append($"    лампы а:{fog?.DescribeLamps(pa)}\n");
                var a = Render(pa, ra, false);
                File.WriteAllBytes(Path.Combine(output, name + "_a.png"), readback.EncodeToPNG());
                fog?.Preview(pb, rb, pb - pa);
                report.Append($"    лампы б:{fog?.DescribeLamps(pb)}\n");
                var b = Render(pb, rb, false);
                if (dust != null)
                    dust.enabled = true;
                File.WriteAllBytes(Path.Combine(output, name + "_b.png"), readback.EncodeToPNG());
                foreach (var renderer in hidden)
                    renderer.enabled = true;
                const int size = 20;
                var w = target.width;
                var h = target.height;
                var total = 0f;
                var worst = 0f;
                for (var by = 0; by < h / size; by++)
                for (var bx = 0; bx < w / size; bx++)
                {
                    var sum = 0f;
                    for (var y = by * size; y < (by + 1) * size; y++)
                    for (var x = bx * size; x < (bx + 1) * size; x++)
                    {
                        var i = y * w + x;
                        sum += (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b)) / 3f;
                    }

                    sum /= size * size;
                    total += sum;
                    if (sum > worst)
                    {
                        worst = sum;
                        worstAt = new Vector2Int(bx * size + size / 2, h - (by * size + size / 2));
                    }
                }

                return (total / ((w / size) * (h / size)), worst);
            }

            private void Done(int code, string message)
            {
                EditorApplication.update -= Tick;
                Debug.Log(report.ToString());
                Finish(code, message);
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Vesper.Debugging;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class GlintProbe
    {
        private const string ActiveKey = "Vesper.GlintProbe.Active";
        private const string StartKey = "Vesper.GlintProbe.Start";
        private const string LabelKey = "Vesper.GlintProbe.Label";
        private const float TimeoutSeconds = 900f;

        private const int Size = 1440;
        private const int Block = 24;
        private const int Blocks = Size / Block;
        private const float Fov = 90f;
        private const int SweepFrames = 17;
        private const float YawStep = 0.06f;
        private const float MoveStep = 0.02f;
        private const int EyeWidth = 2064;
        private const int EyeHeight = 2208;
        private const int TimingFrames = 45;

        private static readonly float[] Distances = { 300f, 100f, 20f };

        private static Runner runner;

        static GlintProbe()
        {
            if (!SessionState.GetBool(ActiveKey, false))
                return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Watchdog;
        }

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-label");
            var label = index >= 0 && index + 1 < args.Length ? args[index + 1] : "run";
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
            EditorApplication.Exit(code);
        }

        private struct Variant
        {
            public string name;
            public Func<Action> apply;
        }

        private struct SweepResult
        {
            public float groundMean;
            public float groundP99;
            public float groundMax;
            public int groundHot;
            public float otherMean;
            public float haloMean;
            public float haloP99;
            public float haloMax;
            public int haloHot;
            public float[] perBlock;
        }

        private sealed class Runner
        {
            private readonly StringBuilder text = new StringBuilder();
            private readonly List<string> errors = new List<string>();
            private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            private readonly string label;
            private readonly string folder;
            private bool done;
            private bool? peaceful;

            public Runner(string label)
            {
                this.label = label;
                folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "auto", $"glint_{label}");
                Directory.CreateDirectory(folder);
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
                Finish(code);
            }

            public void Flush(string status)
            {
                if (peaceful.HasValue)
                {
                    Vesper.Enemies.PeacefulMode.Enabled = peaceful.Value;
                    peaceful = null;
                }

                var report = new StringBuilder($"# GlintProbe {label}: {status}\n\n");
                report.Append(text);
                report.Append($"\nОшибок в логе: {errors.Count}\n");
                for (var i = 0; i < errors.Count && i < 15; i++)
                    report.Append("  ! ").Append(errors[i]).Append('\n');
                File.WriteAllText(Path.Combine(folder, "report.md"), report.ToString(), new UTF8Encoding(false));
                Debug.Log($"[GlintProbe] {label}: {status}\n{report}");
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

                var layout = GrayboxKit.LoadLayout();
                var path = BaseGraybox.PathPoints(layout);
                var pathLength = 0f;
                for (var i = 0; i + 1 < path.Count; i++)
                    pathLength += Vector3.Distance(path[i], path[i + 1]);

                var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var rendererData = RendererData(asset);
                text.Append("## Условия\n\n");
                text.Append($"- GPU: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, reversed-Z {SystemInfo.usesReversedZBuffer}\n");
                if (asset != null)
                    text.Append($"- URP {asset.name}: путь рендера {(rendererData != null ? rendererData.renderingMode.ToString() : "?")}, лимит доп. огней на объект {asset.maxAdditionalLightsCount}, " +
                                $"MSAA {asset.msaaSampleCount}x, тени {asset.shadowDistance} м / {asset.shadowCascadeCount} каскада / карта {asset.mainLightShadowmapResolution}, доп. тени {asset.supportsAdditionalLightShadows}\n");
                text.Append($"- Кадр анализа {Size}×{Size}, FOV {Fov}°, MSAA 4x, блок {Block} px; проход: {SweepFrames} кадров, шаг поворота {YawStep}°, шаг движения {MoveStep * 100f:0} см\n");
                text.Append($"- Дёрганье = среднее |L[t-1] − 2·L[t] + L[t+1]| средней яркости блока, в уровнях из 255 (плавное изменение даёт ≈0, скачок даёт много)\n");
                text.Append($"- Тропа от буфера до ворот: {pathLength:0.0} м; «до базы» = расстояние до ворот вдоль пути и тропы\n\n");

                mover.PlaceAt(layout.TotalLength - 60f);
                yield return WaitFor(() => SceneManager.GetSceneByName(layout.baseScene).isLoaded && BaseLights.Instance != null, 40f);
                yield return Wait(2f);
                if (BaseLights.Instance == null)
                {
                    text.Append("База не загрузилась.\n");
                    yield break;
                }

                AppendLights();
                AppendCoplanar(BaseLights.Instance.Center);

                foreach (var d in Distances)
                {
                    Vector3 eye;
                    Quaternion look;
                    string where;
                    if (d > pathLength)
                    {
                        var global = layout.TotalLength - (d - pathLength);
                        mover.PlaceAt(global);
                        yield return Wait(1.5f);
                        eye = Camera.main.transform.position;
                        var flat = BaseLights.Instance.Center - eye;
                        flat.y = 0f;
                        look = Quaternion.LookRotation(flat.normalized) * Quaternion.Euler(8f, 0f, 0f);
                        where = $"на дрезине, {global:0.0} м пути ({layout.TotalLength - global:0.0} м до буфера)";
                    }
                    else
                    {
                        if (!FinaleEvents.Arrived)
                        {
                            mover.PlaceAt(layout.TotalLength - 40f);
                            mover.SetTargetSpeed(9f);
                            yield return WaitFor(() => FinaleEvents.Arrived, 40f);
                            yield return Wait(1f);
                            var dismount = mover.GetComponent<DraisineDismount>();
                            if (dismount != null)
                                dismount.TryDismount();
                            yield return Wait(0.5f);
                        }

                        var left = d;
                        var index = path.Count - 1;
                        var point = path[index];
                        var direction = (path[index] - path[index - 1]).normalized;
                        while (index > 0)
                        {
                            var step = Vector3.Distance(path[index], path[index - 1]);
                            if (step >= left)
                            {
                                point = Vector3.Lerp(path[index], path[index - 1], left / step);
                                direction = (path[index] - path[index - 1]).normalized;
                                break;
                            }

                            left -= step;
                            index--;
                        }

                        if (Physics.Raycast(point + Vector3.up * 4f, Vector3.down, out var floor, 10f, ~0, QueryTriggerInteraction.Ignore))
                            point = floor.point;
                        eye = point + Vector3.up * 1.65f;
                        direction.y = 0f;
                        look = Quaternion.LookRotation(direction.normalized) * Quaternion.Euler(10f, 0f, 0f);
                        var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                        if (origin != null)
                        {
                            origin.transform.position += eye - Camera.main.transform.position;
                            Physics.SyncTransforms();
                        }

                        yield return Wait(1.5f);
                        where = "пешком на тропе";
                    }

                    text.Append($"## {d:0} м до базы — {where}\n\n");
                    text.Append($"- Глаз {eye.x:0.0}, {eye.y:0.0}, {eye.z:0.0}; до центра базы {Vector3.Distance(eye, BaseLights.Instance.Center):0} м; яркость огней BaseLights {BaseLights.Instance.Level:0.00}\n");
                    Measure($"{d:0}", eye, look);
                    yield return null;
                }

                BaseGraybox.Frame(layout, out _, out var frameRotation);
                var yardEye = BaseGraybox.FramePoint(layout, new Vector3(0f, BaseGraybox.FloorTop + 1.65f, BaseGraybox.YardZ0(layout) + 5f));
                var rig = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (rig != null)
                {
                    rig.transform.position += yardEye - Camera.main.transform.position;
                    Physics.SyncTransforms();
                }

                yield return Wait(1.5f);
                text.Append("## Во дворе — пешком, 5 м за воротами, взгляд на бункер\n\n");
                text.Append($"- Глаз {yardEye.x:0.0}, {yardEye.y:0.0}, {yardEye.z:0.0}; до центра базы {Vector3.Distance(yardEye, BaseLights.Instance.Center):0} м; яркость огней BaseLights {BaseLights.Instance.Level:0.00}\n");
                Measure("yard", yardEye, frameRotation * Quaternion.Euler(14f, 0f, 0f));
            }

            private static UniversalRendererData RendererData(UniversalRenderPipelineAsset asset) =>
                asset != null && asset.rendererDataList.Length > 0 ? asset.rendererDataList[0] as UniversalRendererData : null;

            private static string PathOf(Transform t)
            {
                var parts = new List<string>();
                for (var p = t; p != null && parts.Count < 4; p = p.parent)
                    parts.Insert(0, p.name);
                return string.Join("/", parts);
            }

            private static List<Light> RealLights()
            {
                var list = new List<Light>();
                foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light.isActiveAndEnabled && light.type != LightType.Directional && light.lightmapBakeType != LightmapBakeType.Baked && light.intensity > 0.001f)
                        list.Add(light);
                }

                return list;
            }

            private static List<Renderer> Halos() => UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "Vesper/Glow")
                .ToList();

            private static float HaloSize(Renderer renderer) => renderer.sharedMaterial.HasProperty("_Size") ? renderer.sharedMaterial.GetFloat("_Size") : 1f;

            private static bool[] HaloMask(Camera camera, Plane[] planes, out int visible, out int culled)
            {
                var mask = new bool[Blocks * Blocks];
                visible = 0;
                culled = 0;
                foreach (var halo in Halos())
                {
                    var size = HaloSize(halo);
                    var center = halo.bounds.center;
                    if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(center, Vector3.one * size)))
                        continue;
                    visible++;
                    if (!GeometryUtility.TestPlanesAABB(planes, halo.bounds))
                        culled++;
                    var view = camera.WorldToViewportPoint(center);
                    if (view.z <= 0f)
                        continue;
                    var edge = camera.WorldToViewportPoint(center + camera.transform.right * size * 0.5f);
                    var r = Mathf.Abs(edge.x - view.x) * Blocks + 1f;
                    var cx = view.x * Blocks;
                    var cy = view.y * Blocks;
                    for (var by = Mathf.Max(0, Mathf.FloorToInt(cy - r)); by <= Mathf.Min(Blocks - 1, Mathf.CeilToInt(cy + r)); by++)
                    {
                        for (var bx = Mathf.Max(0, Mathf.FloorToInt(cx - r)); bx <= Mathf.Min(Blocks - 1, Mathf.CeilToInt(cx + r)); bx++)
                            mask[by * Blocks + bx] = true;
                    }
                }

                return mask;
            }

            private static bool Reaches(Light light, Vector3 point)
            {
                var to = point - light.transform.position;
                if (to.sqrMagnitude > light.range * light.range)
                    return false;
                if (light.type != LightType.Spot)
                    return true;
                return Vector3.Angle(light.transform.forward, to) <= light.spotAngle * 0.5f;
            }

            private void AppendLights()
            {
                var all = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var real = RealLights();
                var glows = 0;
                foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    var material = renderer.sharedMaterial;
                    if (renderer.enabled && material != null && material.shader != null && material.shader.name == "Vesper/Glow")
                        glows++;
                }

                var baked = 0;
                foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 65534)
                        baked++;
                }

                text.Append("## Источники света (загружены Core + Base)\n\n");
                text.Append($"- Компонентов Light всего {all.Length}, из них включённых realtime точечных/прожекторов {real.Count}, направленных включённых {all.Count(l => l.isActiveAndEnabled && l.type == LightType.Directional)}\n");
                text.Append($"- Ореолов без света (шейдер Vesper/Glow): {glows}; огней в BaseLights: {BaseLights.Instance.Total}\n");
                var halos = Halos();
                var cut = 0;
                var flat = 0;
                foreach (var halo in halos)
                {
                    var radius = HaloSize(halo) * 0.5f;
                    if (Physics.CheckSphere(halo.bounds.center, radius, ~0, QueryTriggerInteraction.Ignore))
                        cut++;
                    var extents = halo.bounds.extents;
                    if (Mathf.Min(extents.x, Mathf.Min(extents.y, extents.z)) < radius * 0.99f)
                        flat++;
                }

                text.Append($"- Ореолов, чей диск свечения пересекает коллайдеры: {cut} из {halos.Count}; ореолов с bounds тоньше диска свечения: {flat} из {halos.Count}\n");
                text.Append($"- Лайтмапы: {LightmapSettings.lightmaps.Length}, рендереров с лайтмапой {baked}; light probes: {(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}; " +
                            $"reflection probes: {UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Length}\n\n");
                text.Append("| Свет | Тип | Дальность, м | Яркость | Тени | Высота над центром базы, м |\n|---|---|---|---|---|---|\n");
                var center = BaseLights.Instance.Center;
                foreach (var light in real.OrderBy(l => Vector3.Distance(l.transform.position, center)))
                    text.Append($"| {PathOf(light.transform)} | {light.type} | {light.range:0.#} | {light.intensity:0.##} | {light.shadows} | {light.transform.position.y - center.y:0.0} |\n");
                text.Append('\n');
            }

            private void AppendCoplanar(Vector3 center)
            {
                const float radius = 70f;
                const float step = 1.5f;
                var hits = new RaycastHit[32];
                var pairs = new Dictionary<string, int>();
                var points = 0;
                var affected = 0;
                for (var x = -radius; x <= radius; x += step)
                {
                    for (var z = -radius; z <= radius; z += step)
                    {
                        var from = center + new Vector3(x, 40f, z);
                        var count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 90f, ~0, QueryTriggerInteraction.Ignore);
                        if (count == 0)
                            continue;
                        points++;
                        var surfaces = new List<RaycastHit>();
                        for (var i = 0; i < count; i++)
                        {
                            var renderer = hits[i].collider.GetComponent<Renderer>();
                            if (renderer != null && renderer.enabled && hits[i].normal.y > 0.7f)
                                surfaces.Add(hits[i]);
                        }

                        surfaces.Sort((a, b) => a.point.y.CompareTo(b.point.y));
                        var any = false;
                        for (var i = 0; i + 1 < surfaces.Count; i++)
                        {
                            if (Mathf.Abs(surfaces[i + 1].point.y - surfaces[i].point.y) > 0.004f)
                                continue;
                            any = true;
                            var key = $"{PathOf(surfaces[i].collider.transform)} ↔ {PathOf(surfaces[i + 1].collider.transform)}";
                            pairs[key] = pairs.TryGetValue(key, out var n) ? n + 1 : 1;
                        }

                        if (any)
                            affected++;
                    }
                }

                text.Append("## Наложенные плоскости (z-fighting)\n\n");
                text.Append($"- Сетка {step} м в радиусе {radius} м от центра базы, луч вниз, считаются видимые поверхности с нормалью вверх и разницей высот ≤ 4 мм\n");
                text.Append($"- Точек с поверхностью {points}, из них с совпадающими плоскостями {affected} (≈ {affected * step * step:0} м²)\n");
                foreach (var pair in pairs.OrderByDescending(p => p.Value).Take(12))
                    text.Append($"  - {pair.Value} точек (≈ {pair.Value * step * step:0} м²): {pair.Key}\n");
                text.Append('\n');
            }

            private void Measure(string name, Vector3 eye, Quaternion look)
            {
                var go = new GameObject("GlintCamera");
                var camera = go.AddComponent<Camera>();
                var main = Camera.main;
                if (main != null)
                    camera.CopyFrom(main);
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                camera.fieldOfView = Fov;
                camera.aspect = 1f;
                camera.enabled = false;
                var data = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
                camera.targetTexture = rt;
                go.transform.SetPositionAndRotation(eye, look);
                text.Append($"- Камера: near {camera.nearClipPlane}, far {camera.farClipPlane}\n");

                var ground = new bool[Blocks * Blocks];
                var groundPoint = new Vector3[Blocks * Blocks];
                var groundOwner = new string[Blocks * Blocks];
                var real = RealLights();
                var perPoint = new List<int>();
                var perRenderer = new Dictionary<Renderer, int>();
                var touching = new HashSet<Light>();
                for (var by = 0; by < Blocks; by++)
                {
                    for (var bx = 0; bx < Blocks; bx++)
                    {
                        var ray = camera.ViewportPointToRay(new Vector3((bx + 0.5f) / Blocks, (by + 0.5f) / Blocks, 0f));
                        if (!Physics.Raycast(ray, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.5f || hit.collider.gameObject.scene.name == "Core")
                            continue;
                        var index = by * Blocks + bx;
                        ground[index] = true;
                        groundPoint[index] = hit.point;
                        groundOwner[index] = PathOf(hit.collider.transform);
                        var count = 0;
                        foreach (var light in real)
                        {
                            if (!Reaches(light, hit.point))
                                continue;
                            count++;
                            touching.Add(light);
                        }

                        perPoint.Add(count);
                        var renderer = hit.collider.GetComponent<Renderer>();
                        if (renderer != null && !perRenderer.ContainsKey(renderer))
                        {
                            var n = 0;
                            foreach (var light in real)
                            {
                                if (renderer.bounds.SqrDistance(light.transform.position) <= light.range * light.range)
                                    n++;
                            }

                            perRenderer[renderer] = n;
                        }
                    }
                }

                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                var inFrustum = real.Count(l => GeometryUtility.TestPlanesAABB(planes, new Bounds(l.transform.position, Vector3.one * (l.range * 2f))));
                text.Append($"- Realtime-огней в кадре (сфера дальности в пирамиде видимости): {inFrustum} из {real.Count}\n");
                var haloMask = HaloMask(camera, planes, out var halosVisible, out var halosCulled);
                text.Append($"- Ореолов в кадре: {halosVisible}, из них отсекается по bounds при видимом свечении: {halosCulled}; блоков с ореолами {haloMask.Count(b => b)}\n");
                if (perPoint.Count > 0)
                {
                    perPoint.Sort();
                    text.Append($"- Земля в кадре: {perPoint.Count} точек; огней, достающих до точки земли: макс. {perPoint[perPoint.Count - 1]}, среднее {perPoint.Average():0.00}, " +
                                $"точек без огней {perPoint.Count(c => c == 0) * 100 / perPoint.Count}%, с 1–4 {perPoint.Count(c => c >= 1 && c <= 4) * 100 / perPoint.Count}%, больше 4 — {perPoint.Count(c => c > 4)}, больше 8 — {perPoint.Count(c => c > 8)}\n");
                    text.Append($"- Разных огней, достающих до видимой земли: {touching.Count}{(touching.Count > 0 ? " (" + string.Join(", ", touching.Select(l => l.name).Take(10)) + ")" : "")}\n");
                    var worst = perRenderer.OrderByDescending(p => p.Value).Take(4).Select(p => $"{PathOf(p.Key.transform)} — {p.Value}");
                    text.Append($"- Огней на объект земли (по bounds, это число важно для обычного Forward): {string.Join("; ", worst)}\n");
                }
                else
                {
                    text.Append("- Земли в кадре нет.\n");
                }

                var variants = Variants(data);
                text.Append("\n| Вариант | Поворот: земля сред. / p99 / макс. | Блоков земли > 2 ур. | Поворот: не земля сред. | Движение: земля сред. / p99 / макс. | Блоков земли > 2 ур. | Поворот: ореолы сред. / p99 / макс. (> 2 ур.) | Движение: ореолы сред. / p99 / макс. (> 2 ур.) |\n|---|---|---|---|---|---|---|---|\n");
                SweepResult baseline = default;
                for (var v = 0; v < variants.Count; v++)
                {
                    var restore = variants[v].apply();
                    try
                    {
                        var still = variants[v].name == "как есть" ? Sweep(camera, rt, tex, eye, look, 0f, 0f, ground, haloMask) : default;
                        var yaw = Sweep(camera, rt, tex, eye, look, YawStep, 0f, ground, haloMask);
                        var move = Sweep(camera, rt, tex, eye, look, 0f, MoveStep, ground, haloMask);
                        if (v == 0)
                        {
                            baseline = yaw;
                            text.Append($"| камера неподвижна (шум кадра) | {still.groundMean:0.000} / {still.groundP99:0.00} / {still.groundMax:0.00} | {still.groundHot} | {still.otherMean:0.000} | — | — | {Halo(still)} | — |\n");
                            Save(camera, rt, tex, eye, look, Path.Combine(folder, $"frame_{name}.png"));
                        }

                        text.Append($"| {variants[v].name} | {yaw.groundMean:0.000} / {yaw.groundP99:0.00} / {yaw.groundMax:0.00} | {yaw.groundHot} | {yaw.otherMean:0.000} | {move.groundMean:0.000} / {move.groundP99:0.00} / {move.groundMax:0.00} | {move.groundHot} | {Halo(yaw)} | {Halo(move)} |\n");
                    }
                    finally
                    {
                        restore();
                    }
                }

                if (baseline.perBlock != null)
                {
                    var order = Enumerable.Range(0, Blocks * Blocks).Where(i => ground[i]).OrderByDescending(i => baseline.perBlock[i]).Take(8).ToList();
                    text.Append("\nСамые дёрганые блоки земли (поворот, как есть):\n\n");
                    foreach (var i in order)
                    {
                        var lights = real.Where(l => Reaches(l, groundPoint[i])).Select(l => l.name).ToList();
                        text.Append($"- {baseline.perBlock[i]:0.00} ур.: {groundOwner[i]}, {Vector3.Distance(eye, groundPoint[i]):0.0} м от глаза, блок {i % Blocks},{i / Blocks}, огней {lights.Count}{(lights.Count > 0 ? " (" + string.Join(", ", lights.Take(5)) + ")" : "")}\n");
                    }

                    SaveHeat(baseline.perBlock, ground, Path.Combine(folder, $"heat_{name}.png"));
                }

                text.Append($"\n- Время кадра одного глаза {EyeWidth}×{EyeHeight}, MSAA 4x, пост-эффекты вкл.: {Timing(camera, eye, look)}\n\n");

                camera.targetTexture = null;
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(tex);
                UnityEngine.Object.Destroy(go);
            }

            private static List<Variant> Variants(UniversalAdditionalCameraData data)
            {
                var list = new List<Variant>
                {
                    new Variant { name = "как есть", apply = () => () => { } },
                    new Variant
                    {
                        name = "без realtime-огней",
                        apply = () =>
                        {
                            var lights = RealLights();
                            foreach (var light in lights)
                                light.enabled = false;
                            return () =>
                            {
                                foreach (var light in lights)
                                    light.enabled = true;
                            };
                        }
                    },
                    new Variant
                    {
                        name = "без теней луны",
                        apply = () =>
                        {
                            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).ToList();
                            var modes = lights.Select(l => l.shadows).ToList();
                            foreach (var light in lights)
                                light.shadows = LightShadows.None;
                            return () =>
                            {
                                for (var i = 0; i < lights.Count; i++)
                                    lights[i].shadows = modes[i];
                            };
                        }
                    },
                    new Variant
                    {
                        name = "без пост-эффектов",
                        apply = () =>
                        {
                            data.renderPostProcessing = false;
                            return () => data.renderPostProcessing = true;
                        }
                    },
                    new Variant { name = "без SSAO", apply = () => ToggleSsao() },
                    new Variant { name = "без ореолов", apply = () => HideShader("Vesper/Glow") },
                    new Variant { name = "без стелющегося тумана", apply = () => HideShader("Vesper/GroundFog") },
                    new Variant { name = "без серой земли подхода (Approach/Ground)", apply = () => HideNamed("Approach", "Ground") },
                    new Variant { name = "без плит двора (Walkable/Yard)", apply = () => HideNamed("Walkable", "Yard") },
                    new Variant { name = "без тропы (Footpath)", apply = () => HideNamed(BaseGraybox.RootName, "Footpath") },
                    new Variant { name = "без мелких деталей (Small*, декали)", apply = () => HideSmall() }
                };
                return list;
            }

            private static Action ToggleSsao()
            {
                var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var features = new List<ScriptableRendererFeature>();
                if (asset != null && asset.rendererDataList.Length > 0 && asset.rendererDataList[0] != null)
                {
                    foreach (var feature in asset.rendererDataList[0].rendererFeatures)
                    {
                        if (feature != null && feature.isActive && feature.GetType().Name == "ScreenSpaceAmbientOcclusion")
                            features.Add(feature);
                    }
                }

                foreach (var feature in features)
                    feature.SetActive(false);
                return () =>
                {
                    foreach (var feature in features)
                        feature.SetActive(true);
                };
            }

            private static Action Hide(Func<Renderer, bool> match)
            {
                var hidden = new List<Renderer>();
                foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (renderer.enabled && match(renderer))
                    {
                        renderer.enabled = false;
                        hidden.Add(renderer);
                    }
                }

                return () =>
                {
                    foreach (var renderer in hidden)
                    {
                        if (renderer != null)
                            renderer.enabled = true;
                    }
                };
            }

            private static Action HideShader(string shader) =>
                Hide(r => r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == shader);

            private static Action HideNamed(string ancestor, string parent) => Hide(r =>
            {
                var found = false;
                for (var t = r.transform; t != null; t = t.parent)
                {
                    if (t.name == parent && t.parent != null && (t.parent.name == ancestor || t.parent.parent != null && t.parent.parent.name == ancestor))
                        found = true;
                }

                return found;
            });

            private static Action HideSmall() => Hide(r =>
            {
                for (var t = r.transform; t != null; t = t.parent)
                {
                    if (t.name.StartsWith("Small") || t.name == "Decals" || t.name == "Detail_Extra")
                        return true;
                }

                return false;
            });

            private static void Read(Camera camera, RenderTexture rt, Texture2D tex)
            {
                camera.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                RenderTexture.active = null;
            }

            private static void Save(Camera camera, RenderTexture rt, Texture2D tex, Vector3 eye, Quaternion look, string path)
            {
                camera.transform.SetPositionAndRotation(eye, look);
                Read(camera, rt, tex);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }

            private static void SaveHeat(float[] perBlock, bool[] ground, string path)
            {
                var heat = new Texture2D(Blocks, Blocks, TextureFormat.RGB24, false);
                for (var i = 0; i < perBlock.Length; i++)
                {
                    var k = Mathf.Clamp01(perBlock[i] / 6f);
                    heat.SetPixel(i % Blocks, i / Blocks, ground[i] ? new Color(k, k * 0.5f, 0.15f) : new Color(0f, 0f, k));
                }

                heat.Apply();
                File.WriteAllBytes(path, heat.EncodeToPNG());
                UnityEngine.Object.Destroy(heat);
            }

            private static string Halo(SweepResult r) => $"{r.haloMean:0.000} / {r.haloP99:0.00} / {r.haloMax:0.00} ({r.haloHot})";

            private static SweepResult Sweep(Camera camera, RenderTexture rt, Texture2D tex, Vector3 eye, Quaternion look, float yawStep, float moveStep, bool[] ground, bool[] halo)
            {
                var count = Blocks * Blocks;
                var frames = new float[SweepFrames][];
                var forward = look * Vector3.forward;
                forward.y = 0f;
                forward.Normalize();
                for (var f = 0; f < SweepFrames; f++)
                {
                    var k = f - SweepFrames / 2;
                    camera.transform.SetPositionAndRotation(eye + forward * (k * moveStep), Quaternion.Euler(0f, k * yawStep, 0f) * look);
                    Read(camera, rt, tex);
                    var raw = tex.GetRawTextureData<byte>();
                    var sums = new float[count];
                    for (var y = 0; y < Size; y++)
                    {
                        var row = y / Block * Blocks;
                        var offset = y * Size * 3;
                        for (var x = 0; x < Size; x++)
                        {
                            var p = offset + x * 3;
                            sums[row + x / Block] += raw[p] * 0.2126f + raw[p + 1] * 0.7152f + raw[p + 2] * 0.0722f;
                        }
                    }

                    for (var i = 0; i < count; i++)
                        sums[i] /= Block * Block;
                    frames[f] = sums;
                }

                var result = new SweepResult { perBlock = new float[count] };
                var groundValues = new List<float>();
                var haloValues = new List<float>();
                var otherSum = 0f;
                var otherCount = 0;
                for (var i = 0; i < count; i++)
                {
                    var s = 0f;
                    for (var f = 1; f + 1 < SweepFrames; f++)
                        s += Mathf.Abs(frames[f - 1][i] - 2f * frames[f][i] + frames[f + 1][i]);
                    s /= SweepFrames - 2;
                    result.perBlock[i] = s;
                    if (halo[i])
                        haloValues.Add(s);
                    if (ground[i])
                    {
                        groundValues.Add(s);
                    }
                    else
                    {
                        otherSum += s;
                        otherCount++;
                    }
                }

                if (groundValues.Count > 0)
                {
                    groundValues.Sort();
                    result.groundMean = groundValues.Average();
                    result.groundP99 = groundValues[Mathf.Min(groundValues.Count - 1, Mathf.FloorToInt(groundValues.Count * 0.99f))];
                    result.groundMax = groundValues[groundValues.Count - 1];
                    result.groundHot = groundValues.Count(v => v > 2f);
                }

                if (haloValues.Count > 0)
                {
                    haloValues.Sort();
                    result.haloMean = haloValues.Average();
                    result.haloP99 = haloValues[Mathf.Min(haloValues.Count - 1, Mathf.FloorToInt(haloValues.Count * 0.99f))];
                    result.haloMax = haloValues[haloValues.Count - 1];
                    result.haloHot = haloValues.Count(v => v > 2f);
                }

                result.otherMean = otherCount > 0 ? otherSum / otherCount : 0f;
                return result;
            }

            private static string Timing(Camera camera, Vector3 eye, Quaternion look)
            {
                var previous = camera.targetTexture;
                var rt = new RenderTexture(EyeWidth, EyeHeight, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                camera.targetTexture = rt;
                camera.aspect = (float)EyeWidth / EyeHeight;
                var times = new List<double>();
                var watch = new System.Diagnostics.Stopwatch();
                for (var i = 0; i < TimingFrames; i++)
                {
                    camera.transform.SetPositionAndRotation(eye, Quaternion.Euler(0f, (i % 9 - 4) * 0.5f, 0f) * look);
                    watch.Restart();
                    camera.Render();
                    RenderTexture.active = rt;
                    pixel.ReadPixels(new Rect(EyeWidth / 2, EyeHeight / 2, 1, 1), 0, 0);
                    RenderTexture.active = null;
                    watch.Stop();
                    if (i >= 8)
                        times.Add(watch.Elapsed.TotalMilliseconds);
                }

                camera.targetTexture = previous;
                camera.aspect = 1f;
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(pixel);
                times.Sort();
                var median = times[times.Count / 2];
                return $"медиана {median:0.00} мс ({1000.0 / median:0} кадров/с на глаз), мин. {times[0]:0.00}, 90% {times[Mathf.FloorToInt(times.Count * 0.9f)]:0.00} мс";
            }
        }
    }
}

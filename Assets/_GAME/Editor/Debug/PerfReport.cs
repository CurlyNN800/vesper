using System;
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
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorDebug
{
    internal static class PerfReport
    {
        private static readonly string[] SceneNames = { "Core", "Forest", "Metro", "Base" };
        private const float SampleStep = 10f;
        private const float EyeFov = 96f;
        private const float EyeAspect = 1.05f;

        private class SceneStats
        {
            public string name;
            public int meshRenderers;
            public int skinnedRenderers;
            public int otherRenderers;
            public int inactiveRenderers;
            public long triangles;
            public int drawItems;
            public int shadowCasters;
            public int batchingStatic;
            public int lodGroups;
            public int terrains;
            public readonly HashSet<Material> materials = new HashSet<Material>();
            public readonly HashSet<Shader> shaders = new HashSet<Shader>();
            public int instancedMaterials;
            public int sceneMaterials;
            public int duplicateMaterials;
            public int lights;
            public int realtimeLights;
            public int shadowLights;
            public float maxLightRange;
            public readonly List<string> shadowLightNames = new List<string>();
            public readonly List<string> cameras = new List<string>();
            public int volumes;
            public int realtimeProbes;
            public int particleSystems;
        }

        private struct Sample
        {
            public float distance;
            public string scenes;
            public int renderers;
            public int drawItems;
            public long triangles;
            public int shadowDraws;
            public int lights;
            public int shadowLights;
            public int beyond;
        }

        private const float FarCheck = 600f;

        [MenuItem("Vesper/Debug/Performance Report", priority = 203)]
        private static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var text = Run();
            Write("menu", text);
            Debug.Log(text);
        }

        public static void Batch()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                var index = Array.IndexOf(args, "-label");
                var label = index >= 0 && index + 1 < args.Length ? args[index + 1] : "report";
                var text = Run();
                var path = Write(label, text);
                Debug.Log($"[Perf] Отчёт записан в {path}\n{text}");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static string Write(string label, string text)
        {
            var folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "auto");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"perf_{label}.md");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return path;
        }

        private static string Run()
        {
            var layout = GrayboxKit.LoadLayout();
            var scenes = new Dictionary<string, Scene>();
            for (var i = 0; i < SceneNames.Length; i++)
                scenes[SceneNames[i]] = EditorSceneManager.OpenScene(GrayboxKit.ScenePath(SceneNames[i]), i == 0 ? OpenSceneMode.Single : OpenSceneMode.Additive);

            var text = new StringBuilder();
            text.AppendLine("# Vesper — отчёт производительности (editor)");
            text.AppendLine();
            AppendPipeline(text);
            text.AppendLine();
            text.AppendLine("## Сцены");
            text.AppendLine();
            text.AppendLine("| Сцена | Рендереров (Mesh/Skinned/прочие) | Выключено | Треугольников | Draw-элементов | Теней отбрасывают | Материалов | Шейдеров | Мат. в сцене | Дубли мат. | Instancing | Batching Static | LOD | Terrain | Частиц |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var stats = SceneNames.Select(n => Collect(scenes[n])).ToList();
            foreach (var s in stats)
            {
                text.AppendLine($"| {s.name} | {s.meshRenderers + s.skinnedRenderers + s.otherRenderers} ({s.meshRenderers}/{s.skinnedRenderers}/{s.otherRenderers}) | {s.inactiveRenderers} | {s.triangles:N0} | {s.drawItems} | {s.shadowCasters} | {s.materials.Count} | {s.shaders.Count} | {s.sceneMaterials} | {s.duplicateMaterials} | {s.instancedMaterials} | {s.batchingStatic} | {s.lodGroups} | {s.terrains} | {s.particleSystems} |");
            }

            text.AppendLine();
            text.AppendLine("| Сцена | Источников света | Realtime | С тенями | Макс. дальность, м | Камер (вкл.) | Volume | Realtime-проб |");
            text.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var s in stats)
                text.AppendLine($"| {s.name} | {s.lights} | {s.realtimeLights} | {s.shadowLights} | {s.maxLightRange:0.#} | {s.cameras.Count} | {s.volumes} | {s.realtimeProbes} |");

            text.AppendLine();
            foreach (var s in stats)
            {
                if (s.shadowLightNames.Count > 0)
                    text.AppendLine($"- {s.name}, свет с тенями: {string.Join("; ", s.shadowLightNames.Take(12))}{(s.shadowLightNames.Count > 12 ? $" … ещё {s.shadowLightNames.Count - 12}" : "")}");
                if (s.cameras.Count > 0)
                    text.AppendLine($"- {s.name}, камеры: {string.Join("; ", s.cameras)}");
            }

            text.AppendLine();
            AppendPath(text, layout, scenes);
            return text.ToString();
        }

        private static void AppendPipeline(StringBuilder text)
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var xrFar = 0f;
            foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (camera.CompareTag("MainCamera") && camera.gameObject.activeInHierarchy)
                    xrFar = camera.farClipPlane;
            }

            text.AppendLine("## Конвейер");
            text.AppendLine();
            if (asset == null)
            {
                text.AppendLine("URP-ассет не найден.");
                return;
            }

            var ssao = "нет";
            var renderer = asset.rendererDataList != null && asset.rendererDataList.Length > 0 ? asset.rendererDataList[0] : null;
            if (renderer != null)
            {
                foreach (var feature in renderer.rendererFeatures)
                {
                    if (feature == null || !feature.isActive || feature.GetType().Name != "ScreenSpaceAmbientOcclusion")
                        continue;
                    var settings = new SerializedObject(feature).FindProperty("m_Settings");
                    ssao = $"да, downsample {Value(settings, "Downsample")}, after opaque {Value(settings, "AfterOpaque")}, blur {Value(settings, "BlurQuality")}, samples {Value(settings, "Samples")}, intensity {Value(settings, "Intensity")}";
                }
            }

            var serialized = new SerializedObject(asset);
            text.AppendLine($"- URP: {asset.name}, render scale {asset.renderScale:0.##}, MSAA {asset.msaaSampleCount}x, HDR {asset.supportsHDR}, depth texture {asset.supportsCameraDepthTexture}, opaque texture {asset.supportsCameraOpaqueTexture}");
            text.AppendLine($"- Тени: дистанция {asset.shadowDistance} м, каскадов {asset.shadowCascadeCount}, карта {asset.mainLightShadowmapResolution}, мягкие {asset.supportsSoftShadows} (качество {serialized.FindProperty("m_SoftShadowQuality").intValue}), доп. тени {asset.supportsAdditionalLightShadows}");
            text.AppendLine($"- SRP Batcher {asset.useSRPBatcher}, GPU Resident Drawer {serialized.FindProperty("m_GPUResidentDrawerMode").intValue}, SSAO: {ssao}");
            text.AppendLine($"- Главная камера в Core: far {xrFar} м");
        }

        private static SceneStats Collect(Scene scene)
        {
            var s = new SceneStats { name = scene.name };
            var signatures = new Dictionary<string, HashSet<Material>>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    {
                        s.inactiveRenderers++;
                        continue;
                    }

                    var mesh = MeshOf(renderer);
                    if (renderer is MeshRenderer)
                        s.meshRenderers++;
                    else if (renderer is SkinnedMeshRenderer)
                        s.skinnedRenderers++;
                    else
                        s.otherRenderers++;
                    s.triangles += Triangles(mesh);
                    s.drawItems += DrawItems(renderer, mesh);
                    if (renderer.shadowCastingMode != ShadowCastingMode.Off)
                        s.shadowCasters++;
                    if (GameObjectUtility.AreStaticEditorFlagsSet(renderer.gameObject, StaticEditorFlags.BatchingStatic))
                        s.batchingStatic++;
                    foreach (var material in renderer.sharedMaterials)
                    {
                        if (material == null || !s.materials.Add(material))
                            continue;
                        if (material.shader != null)
                            s.shaders.Add(material.shader);
                        if (material.enableInstancing)
                            s.instancedMaterials++;
                        if (!AssetDatabase.Contains(material))
                            s.sceneMaterials++;
                        var key = Signature(material);
                        if (!signatures.TryGetValue(key, out var set))
                            signatures[key] = set = new HashSet<Material>();
                        set.Add(material);
                    }
                }

                s.lodGroups += root.GetComponentsInChildren<LODGroup>(true).Length;
                s.terrains += root.GetComponentsInChildren<Terrain>(true).Length;
                s.particleSystems += root.GetComponentsInChildren<ParticleSystem>(true).Length;
                s.volumes += root.GetComponentsInChildren<Volume>(true).Length;
                foreach (var probe in root.GetComponentsInChildren<ReflectionProbe>(true))
                {
                    if (probe.mode == ReflectionProbeMode.Realtime)
                        s.realtimeProbes++;
                }

                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (camera.enabled && camera.gameObject.activeInHierarchy)
                        s.cameras.Add($"{HierarchyPath(camera.transform)} (far {camera.farClipPlane:0})");
                }

                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    s.lights++;
                    if (light.lightmapBakeType == LightmapBakeType.Baked)
                        continue;
                    s.realtimeLights++;
                    if (light.type != LightType.Directional)
                        s.maxLightRange = Mathf.Max(s.maxLightRange, light.range);
                    if (light.shadows != LightShadows.None)
                    {
                        s.shadowLights++;
                        s.shadowLightNames.Add($"{light.name} ({light.type}, {(light.type == LightType.Directional ? "∞" : light.range.ToString("0.#") + " м")}{(light.gameObject.activeInHierarchy && light.enabled ? "" : ", выкл.")})");
                    }
                }
            }

            foreach (var set in signatures.Values)
            {
                if (set.Count > 1)
                    s.duplicateMaterials += set.Count - 1;
            }

            return s;
        }

        private static void AppendPath(StringBuilder text, LevelLayout layout, Dictionary<string, Scene> scenes)
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var shadowDistance = asset != null ? asset.shadowDistance : 40f;
            var cascades = asset != null ? asset.shadowCascadeCount : 1;
            var far = 1000f;
            foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (camera.CompareTag("MainCamera") && camera.gameObject.activeInHierarchy)
                    far = camera.farClipPlane;
            }

            var lodOf = new Dictionary<Renderer, (LODGroup group, int level)>();
            var perScene = new Dictionary<string, List<Renderer>>();
            var lights = new Dictionary<string, List<Light>>();
            foreach (var pair in scenes)
            {
                var list = new List<Renderer>();
                var lightList = new List<Light>();
                foreach (var root in pair.Value.GetRootGameObjects())
                {
                    foreach (var group in root.GetComponentsInChildren<LODGroup>(false))
                    {
                        var levels = group.GetLODs();
                        for (var level = 0; level < levels.Length; level++)
                        {
                            foreach (var r in levels[level].renderers)
                            {
                                if (r != null && !lodOf.ContainsKey(r))
                                    lodOf[r] = (group, level);
                            }
                        }
                    }

                    foreach (var renderer in root.GetComponentsInChildren<Renderer>(false))
                    {
                        if (renderer.enabled && !(renderer is ParticleSystemRenderer))
                            list.Add(renderer);
                    }

                    foreach (var light in root.GetComponentsInChildren<Light>(false))
                    {
                        if (light.enabled && light.lightmapBakeType != LightmapBakeType.Baked)
                            lightList.Add(light);
                    }
                }

                perScene[pair.Key] = list;
                lights[pair.Key] = lightList;
            }

            var cameraGo = new GameObject("PerfProbeCamera") { hideFlags = HideFlags.HideAndDontSave };
            var probe = cameraGo.AddComponent<Camera>();
            probe.enabled = false;
            probe.fieldOfView = EyeFov;
            probe.aspect = EyeAspect;
            probe.nearClipPlane = 0.05f;
            var samples = new List<Sample>();
            try
            {
                foreach (var probeFar in new[] { far })
                {
                    probe.farClipPlane = probeFar;
                    for (var d = 0f; d <= layout.TotalLength; d += SampleStep)
                    {
                        var index = layout.Locate(d, out var local);
                        var length = layout.GetSegment(index).length;
                        var loaded = new List<string> { "Core", layout.GetSceneName(index) };
                        if (index + 1 < LevelLayout.LocationCount && local >= length - layout.streamPreloadDistance)
                            loaded.Add(layout.GetSceneName(index + 1));
                        if (index > 0 && local < layout.streamUnloadDistance)
                            loaded.Add(layout.GetSceneName(index - 1));

                        var pose = layout.EvaluateGlobal(d);
                        var eye = pose.position + pose.FlatRotation * (GrayboxDraisine.RigAnchorLocal + Vector3.up * 1.15f);
                        probe.transform.SetPositionAndRotation(eye, pose.FlatRotation);
                        var planes = GeometryUtility.CalculateFrustumPlanes(probe);
                        var sample = new Sample { distance = d, scenes = string.Join("+", loaded.Skip(1)) };
                        foreach (var name in loaded)
                        {
                            if (!perScene.TryGetValue(name, out var list))
                                continue;
                            foreach (var renderer in list)
                            {
                                if (renderer == null)
                                    continue;
                                if (lodOf.TryGetValue(renderer, out var lod) && ActiveLod(lod.group, eye) != lod.level)
                                    continue;
                                var bounds = renderer.bounds;
                                if (renderer.shadowCastingMode != ShadowCastingMode.Off && bounds.SqrDistance(eye) <= shadowDistance * shadowDistance)
                                    sample.shadowDraws += DrawItems(renderer, MeshOf(renderer)) * Mathf.Max(1, CascadesHit(bounds, eye, shadowDistance, cascades));
                                if (!GeometryUtility.TestPlanesAABB(planes, bounds))
                                    continue;
                                var mesh = MeshOf(renderer);
                                sample.renderers++;
                                if (bounds.SqrDistance(eye) > FarCheck * FarCheck)
                                    sample.beyond++;
                                sample.drawItems += DrawItems(renderer, mesh);
                                sample.triangles += Triangles(mesh);
                            }

                            foreach (var light in lights[name])
                            {
                                if (light == null)
                                    continue;
                                var visible = light.type == LightType.Directional ||
                                              GeometryUtility.TestPlanesAABB(planes, new Bounds(light.transform.position, Vector3.one * (light.range * 2f)));
                                if (!visible)
                                    continue;
                                sample.lights++;
                                if (light.shadows != LightShadows.None)
                                    sample.shadowLights++;
                            }
                        }

                        samples.Add(sample);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraGo);
            }

            text.AppendLine($"## Точки пути (шаг {SampleStep:0} м, глаз на сиденье, FOV {EyeFov}° × {EyeAspect}, far {far:0} м, без окклюзии)");
            text.AppendLine();
            text.AppendLine("Draw-элементы = видимые рендереры × материалы, до SRP Batcher (он уменьшает SetPass, а не число draw-элементов). Тени: отбрасывающие тень в радиусе дистанции теней × задетые каскады — верхняя оценка для главного света.");
            text.AppendLine();
            text.AppendLine($"LOD учтён: из LODGroup считается только уровень, активный на этом расстоянии (lodBias {QualitySettings.lodBias}). «Дальше {FarCheck:0} м» — видимые рендереры, ближайшая точка которых дальше {FarCheck:0} м.");
            text.AppendLine();
            text.AppendLine($"| Участок | Точек | Draw-элементов (сред./макс.) | Треугольников макс. | Теневых draw макс. | Света в кадре макс. (с тенями) | Дальше {FarCheck:0} м, макс. | Худшая точка, м |");
            text.AppendLine("|---|---|---|---|---|---|---|---|");
            for (var i = 0; i < LevelLayout.LocationCount; i++)
            {
                var name = layout.GetSceneName(i);
                var offset = layout.GetSegmentOffset(i);
                var part = samples.Where(x => x.distance >= offset && x.distance < offset + layout.GetSegment(i).length + (i == LevelLayout.LocationCount - 1 ? 1f : 0f)).ToList();
                if (part.Count == 0)
                    continue;
                var worst = part.OrderByDescending(x => x.drawItems + x.shadowDraws).First();
                text.AppendLine($"| {name} | {part.Count} | {part.Average(x => x.drawItems):0} / {part.Max(x => x.drawItems)} | {part.Max(x => x.triangles):N0} | {part.Max(x => x.shadowDraws)} | {part.Max(x => x.lights)} ({part.Max(x => x.shadowLights)}) | {part.Max(x => x.beyond)} | {worst.distance:0} ({worst.scenes}) |");
            }

            text.AppendLine();
            text.AppendLine("Пять худших точек (draw + теневые draw):");
            text.AppendLine();
            foreach (var x in samples.OrderByDescending(x => x.drawItems + x.shadowDraws).Take(5))
                text.AppendLine($"- {x.distance:0} м ({x.scenes}): рендереров {x.renderers}, draw {x.drawItems}, теневых {x.shadowDraws}, треугольников {x.triangles:N0}, света {x.lights} ({x.shadowLights} с тенями)");
        }

        private static int ActiveLod(LODGroup group, Vector3 eye)
        {
            var lods = group.GetLODs();
            var scale = group.transform.lossyScale;
            var size = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            var distance = Mathf.Max(0.01f, Vector3.Distance(eye, group.transform.TransformPoint(group.localReferencePoint)));
            var relative = size / (2f * distance * Mathf.Tan(EyeFov * 0.5f * Mathf.Deg2Rad)) * QualitySettings.lodBias;
            for (var i = 0; i < lods.Length; i++)
            {
                if (relative >= lods[i].screenRelativeTransitionHeight)
                    return i;
            }

            return -1;
        }

        private static int CascadesHit(Bounds bounds, Vector3 eye, float shadowDistance, int cascades)
        {
            if (cascades <= 1)
                return 1;
            var near = Mathf.Sqrt(bounds.SqrDistance(eye));
            var farEdge = Vector3.Distance(eye, bounds.center) + bounds.extents.magnitude;
            var splits = cascades switch
            {
                2 => new[] { 0.25f, 1f },
                3 => new[] { 0.1f, 0.3f, 1f },
                _ => new[] { 0.067f, 0.2f, 0.467f, 1f }
            };
            var hit = 0;
            var start = 0f;
            foreach (var split in splits)
            {
                var end = split * shadowDistance;
                if (farEdge >= start && near <= end)
                    hit++;
                start = end;
            }

            return hit;
        }

        private static Mesh MeshOf(Renderer renderer) => renderer switch
        {
            MeshRenderer => renderer.GetComponent<MeshFilter>() != null ? renderer.GetComponent<MeshFilter>().sharedMesh : null,
            SkinnedMeshRenderer skinned => skinned.sharedMesh,
            _ => null
        };

        private static long Triangles(Mesh mesh)
        {
            if (mesh == null)
                return 0;
            long count = 0;
            for (var i = 0; i < mesh.subMeshCount; i++)
            {
                if (mesh.GetTopology(i) == MeshTopology.Triangles)
                    count += mesh.GetIndexCount(i) / 3;
            }

            return count;
        }

        private static int DrawItems(Renderer renderer, Mesh mesh)
        {
            var materials = renderer.sharedMaterials.Length;
            return mesh != null ? Mathf.Max(1, Mathf.Max(materials, mesh.subMeshCount)) : Mathf.Max(1, materials);
        }

        private static string Signature(Material material)
        {
            var shader = material.shader;
            if (shader == null)
                return material.name;
            var key = new StringBuilder(shader.name);
            for (var i = 0; i < shader.GetPropertyCount(); i++)
            {
                var id = shader.GetPropertyNameId(i);
                key.Append('|');
                switch (shader.GetPropertyType(i))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Color:
                        key.Append(material.GetColor(id));
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Vector:
                        key.Append(material.GetVector(id));
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Float:
                    case UnityEngine.Rendering.ShaderPropertyType.Range:
                        key.Append(material.GetFloat(id).ToString("0.###"));
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Texture:
                        var texture = material.GetTexture(id);
                        key.Append(texture != null ? texture.GetInstanceID().ToString() : "-");
                        break;
                }
            }

            key.Append('|').Append(string.Join(",", material.shaderKeywords.OrderBy(k => k)));
            return key.ToString();
        }

        private static string Value(SerializedProperty parent, string name)
        {
            var p = parent?.FindPropertyRelative(name);
            if (p == null)
                return "?";
            return p.propertyType switch
            {
                SerializedPropertyType.Boolean => p.boolValue.ToString(),
                SerializedPropertyType.Enum => p.enumValueIndex >= 0 && p.enumValueIndex < p.enumDisplayNames.Length ? p.enumDisplayNames[p.enumValueIndex] : p.intValue.ToString(),
                SerializedPropertyType.Float => p.floatValue.ToString("0.##"),
                _ => p.intValue.ToString()
            };
        }

        private static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent) + "/" + t.name;
    }
}

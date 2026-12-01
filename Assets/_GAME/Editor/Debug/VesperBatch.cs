using System;
using System.Text;
using UnityEditor;
using UnityEngine;
using Vesper.Detail;
using Vesper.Graybox;
using Vesper.Level;

namespace Vesper.EditorDebug
{
    internal static class VesperBatch
    {
        public static void BuildAll()
        {
            var ok = false;
            try
            {
                var forest = GrayboxKit.OpenScene(ForestGraybox.SceneName, false);
                var metro = GrayboxKit.OpenScene(MetroGraybox.SceneName, true);
                var baseScene = GrayboxKit.OpenScene(BaseGraybox.SceneName, true);
                var layout = GrayboxKit.LoadLayout();
                ForestGraybox.Build(forest, layout);
                MetroGraybox.Build(metro, layout);
                BaseGraybox.Build(baseScene, layout);
                DetailLayer.Apply(forest, layout);
                DetailLayer.Apply(metro, layout);
                DetailLayer.Apply(baseScene, layout);
                DetailLayer.SyncCore();
                Vesper.EditorEvents.TrackEventBuilder.Rebuild();
                Vesper.EditorCutscenes.CutsceneBuilder.RebuildAll();
                Vesper.EditorNotes.NoteBuilder.RebuildAll();
                Vesper.EditorFinale.BaseFinaleBuilder.Rebuild();
                Vesper.Detail.ExtraDetail.RebuildAll();
                Vesper.EditorStory.StoryDressing.RebuildAll();
                Vesper.EditorNotes.NoteBuilder.RebuildAll();
                AssetDatabase.SaveAssets();
                Debug.Log("[Batch] Build All: готово.");
                ok = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void Steps()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-steps");
            var steps = index >= 0 && index + 1 < args.Length ? args[index + 1].Split(',') : Array.Empty<string>();
            var ok = true;
            try
            {
                foreach (var step in steps)
                {
                    Debug.Log($"[Batch] Шаг {step}");
                    switch (step.Trim())
                    {
                        case "forest":
                        {
                            var layout = GrayboxKit.LoadLayout();
                            var forest = GrayboxKit.OpenScene(ForestGraybox.SceneName, false);
                            ForestGraybox.Build(forest, layout);
                            DetailLayer.Apply(forest, layout);
                            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(forest);
                            Vesper.EditorEvents.TrackEventBuilder.Rebuild();
                            Vesper.EditorCutscenes.CutsceneBuilder.RebuildAll();
                            Vesper.EditorNotes.NoteBuilder.RebuildAll();
                            Vesper.Detail.ExtraDetail.RebuildAll();
                            break;
                        }
                        case "metrodetail":
                            DetailLayer.Apply(GrayboxKit.OpenScene(MetroGraybox.SceneName, false), GrayboxKit.LoadLayout());
                            break;
                        case "basedetail":
                            DetailLayer.Apply(GrayboxKit.OpenScene(BaseGraybox.SceneName, false), GrayboxKit.LoadLayout());
                            break;
                        case "forestbehind":
                        {
                            var layout = GrayboxKit.LoadLayout();
                            var forest = GrayboxKit.OpenScene(ForestGraybox.SceneName, false);
                            var settings = GrayboxDetailSettings.Load();
                            ok &= ForestGraybox.RefreshBehind(forest, layout);
                            var details = settings.Wants(forest.name);
                            if (details)
                                ok &= ForestDetail.RefreshBehind(forest, layout, settings);
                            ForestDetail.SetGrayboxTrees(forest, !details);
                            DetailMaterials.SwapGraybox(forest, settings.buildDetails && settings.texturedMaterials);
                            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(forest);
                            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(forest);
                            break;
                        }
                        case "halos":
                            foreach (var name in new[] { "Core", "Forest", "Metro", "Base" })
                                GrayboxKit.RefreshHalos(GrayboxKit.OpenScene(name, false));
                            break;
                        case "baseground":
                            ok &= BaseGraybox.RefreshApproachGround(GrayboxKit.OpenScene(BaseGraybox.SceneName, false), GrayboxKit.LoadLayout());
                            break;
                        case "events":
                            Vesper.EditorEvents.TrackEventBuilder.Rebuild();
                            break;
                        case "cutscenes":
                            Vesper.EditorCutscenes.CutsceneBuilder.RebuildAll();
                            break;
                        case "notes":
                            Vesper.EditorNotes.NoteBuilder.RebuildAll();
                            break;
                        case "all":
                            Vesper.EditorNotes.NoteBuilder.RebuildAll();
                            Vesper.EditorFinale.BaseFinaleBuilder.Rebuild();
                            Vesper.EditorCutscenes.CutsceneBuilder.RebuildAll();
                            ok &= Vesper.EditorSetup.CoreSceneSetup.Setup();
                            break;
                        case "extra":
                            Vesper.Detail.ExtraDetail.RebuildAll();
                            break;
                        case "mutant":
                            Vesper.EditorEnemies.MutantPrefabBuilder.Build();
                            break;
                        case "story":
                            Vesper.EditorStory.StoryDressing.RebuildAll();
                            Vesper.EditorNotes.NoteBuilder.RebuildAll();
                            break;
                        case "finale":
                            Vesper.EditorFinale.BaseFinaleBuilder.Rebuild();
                            break;
                        case "visuals":
                            ok &= VisualsBuilder.Build();
                            break;
                        case "operator":
                            ok &= Vesper.EditorSetup.CoreSceneSetup.ApplyOperatorSetup();
                            break;
                        case "video":
                            ok &= Vesper.EditorCutscenes.VideoCutsceneBuilder.RebuildInCore(Array.IndexOf(args, "-forceStubs") >= 0);
                            break;
                        case "draisinecolliders":
                            ok &= DraisineModel.RebuildCollidersInCore();
                            break;
                        case "pistol":
                            ok &= Vesper.EditorCombat.PistolBuilder.RebuildInCore();
                            break;
                        case "forestdetail":
                            DetailLayer.Apply(GrayboxKit.OpenScene(ForestGraybox.SceneName, false), GrayboxKit.LoadLayout());
                            break;
                        case "draisine":
                            ok &= DraisineModel.RebuildInCore();
                            break;
                        case "core":
                            ok &= Vesper.EditorSetup.CoreSceneSetup.Setup();
                            break;
                        case "grave":
                        {
                            var forest = GrayboxKit.OpenScene(ForestGraybox.SceneName, false);
                            ok &= ForestStops.RebuildGrave(forest, GrayboxKit.LoadLayout());
                            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(forest);
                            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(forest);
                            break;
                        }
                        case "flashback":
                            ok &= Vesper.EditorFlashback.FlashbackBuilder.RebuildInMetro();
                            break;
                        case "realitybreaks":
                            ok &= Vesper.EditorVisuals.RealityBreaksBuilder.RebuildInCore();
                            break;
                        case "resavecore":
                            ok &= ResaveCore();
                            break;
                        default:
                            Debug.LogError($"[Batch] Неизвестный шаг {step}");
                            ok = false;
                            break;
                    }
                }

                AssetDatabase.SaveAssets();
                Debug.Log($"[Batch] Шаги {string.Join(",", steps)}: {(ok ? "готово" : "с ошибками")}.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ok = false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool ResaveCore()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_GAME/Scenes/Core.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var missing = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (count == 0)
                        continue;
                    missing += count;
                    Debug.LogError($"[Batch] Missing script: {AnimationUtility.CalculateTransformPath(t, null)} ({count})");
                }
            Debug.Log($"[Batch] Core.unity: missing scripts {missing}");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            return missing == 0;
        }

        [MenuItem("Vesper/Debug/Track Roughness Report", priority = 202)]
        private static void RoughnessMenu() => Debug.Log(RoughnessReport(GrayboxKit.LoadLayout()));

        public static void Roughness()
        {
            try
            {
                Debug.Log(RoughnessReport(GrayboxKit.LoadLayout()));
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static string RoughnessReport(LevelLayout layout)
        {
            const float step = 0.05f;
            const float halfWheelbase = 0.8f;
            var text = new StringBuilder("[Track] Неровности пути (дрезина, база 1.6 м)\n");
            var zones = layout.roughZones;
            var names = new string[zones.Count + 1];
            var pitch = new float[names.Length];
            var roll = new float[names.Length];
            var heave = new float[names.Length];
            var rate = new float[names.Length];
            names[zones.Count] = "Спокойный путь";
            for (var i = 0; i < zones.Count; i++)
                names[i] = zones[i].name;

            var previous = layout.SampleVehicle(0f, halfWheelbase);
            var loopZero = true;
            var metroOffset = layout.forest.length;
            for (var d = step; d < layout.TotalLength; d += step)
            {
                var tilt = layout.SampleVehicle(d, halfWheelbase);
                var index = zones.Count;
                for (var i = 0; i < zones.Count; i++)
                {
                    if (d >= zones[i].from && d <= zones[i].to)
                        index = i;
                }

                if (index == zones.Count && layout.Roughness(d) > layout.roughCalm + 0.02f)
                {
                    previous = tilt;
                    continue;
                }

                pitch[index] = Mathf.Max(pitch[index], Mathf.Abs(tilt.bumpPitch));
                roll[index] = Mathf.Max(roll[index], Mathf.Abs(tilt.roll));
                heave[index] = Mathf.Max(heave[index], Mathf.Abs(tilt.heave));
                var change = Mathf.Max(Mathf.Abs(tilt.bumpPitch - previous.bumpPitch), Mathf.Abs(tilt.roll - previous.roll)) / step;
                rate[index] = Mathf.Max(rate[index], change);
                previous = tilt;

                var local = d - metroOffset;
                var inside = local > layout.MetroLoopZoneStart + halfWheelbase && local < layout.MetroLoopZoneEnd - halfWheelbase;
                if (inside && (Mathf.Abs(tilt.bumpPitch) > 1e-4f || Mathf.Abs(tilt.roll) > 1e-4f || Mathf.Abs(tilt.heave) > 1e-5f))
                    loopZero = false;
            }

            for (var i = 0; i < names.Length; i++)
                text.Append($"  {names[i],-22} тангаж ±{pitch[i]:0.00}°  крен ±{roll[i]:0.00}°  подъём ±{heave[i] * 100f:0.0} см  " +
                            $"макс. скорость смены {rate[i]:0.00}°/м ({rate[i] * 8f:0.0}°/с на 8 м/с)\n");
            text.Append(loopZero ? "  Зона повтора петли метро: ровно 0 ✓\n" : "  Зона повтора петли метро: ЕСТЬ неровности ✗\n");
            return text.ToString();
        }
    }
}

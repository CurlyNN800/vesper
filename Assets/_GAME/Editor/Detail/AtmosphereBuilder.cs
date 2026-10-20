using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;
using Vesper.Graybox;

namespace Vesper.Detail
{
    internal static class AtmosphereBuilder
    {
        public const string RootName = "Atmosphere";
        public const string Folder = GrayboxKit.DataFolder + "/Atmosphere";
        public const string ProfileFolder = Folder + "/Profiles";
        public const string SkyMaterialPath = DetailMaterials.Folder + "/NightSky.mat";
        public const string ReflectionPath = Folder + "/NightReflection.cubemap";

        public static TimeOfDayPreset Dusk => Preset("Dusk", DuskValues);
        public static TimeOfDayPreset Night => Preset("Night", NightValues);
        public static TimeOfDayPreset DeadHour => Preset("DeadHour", DeadHourValues);

        public static void EnsurePresets(GrayboxDetailSettings settings)
        {
            var dusk = Dusk;
            var night = Night;
            var deadHour = DeadHour;
            var changed = false;
            if (settings.corePreset == null) { settings.corePreset = night; changed = true; }
            if (settings.forestPreset == null) { settings.forestPreset = night; changed = true; }
            if (settings.metroPreset == null) { settings.metroPreset = night; changed = true; }
            if (settings.basePreset == null) { settings.basePreset = night; changed = true; }
            if (dusk == null || deadHour == null)
                Debug.LogError("[Atmosphere] Не удалось создать пресеты.");
            if (!changed)
                return;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        private static TimeOfDayPreset Preset(string name, AtmosphereValues values)
        {
            var path = $"{Folder}/TimeOfDay_{name}.asset";
            var preset = AssetDatabase.LoadAssetAtPath<TimeOfDayPreset>(path);
            if (preset != null)
                return preset;

            GrayboxKit.EnsureFolder(Folder);
            preset = ScriptableObject.CreateInstance<TimeOfDayPreset>();
            preset.values = values;
            AssetDatabase.CreateAsset(preset, path);
            return preset;
        }

        private static AtmosphereValues DuskValues => new AtmosphereValues
        {
            skyZenith = new Color(0.08f, 0.11f, 0.22f),
            skyHorizon = new Color(0.45f, 0.3f, 0.25f),
            skyGround = new Color(0.08f, 0.07f, 0.06f),
            skyExposure = 1f,
            starDensity = 0.15f,
            starBrightness = 0.4f,
            moonColor = new Color(0.9f, 0.85f, 0.8f),
            moonSize = 0.03f,
            lightPitch = 8f,
            lightYaw = -40f,
            lightColor = new Color(1f, 0.6f, 0.4f),
            lightIntensity = 1f,
            shadowStrength = 0.8f,
            fogColor = new Color(0.3f, 0.24f, 0.24f),
            fogDensity = 0.012f,
            ambientSky = new Color(0.38f, 0.38f, 0.5f),
            ambientEquator = new Color(0.34f, 0.27f, 0.25f),
            ambientGround = new Color(0.1f, 0.09f, 0.08f),
            reflectionIntensity = 0.4f,
            postExposure = 0.6f,
            contrast = 8f,
            saturation = -15f,
            colorFilter = new Color(1f, 0.95f, 0.9f),
            temperature = 10f,
            tint = 0f,
            vignette = 0.3f,
            grain = 0.15f,
            bloomIntensity = 0.5f,
            bloomThreshold = 1f
        };

        private static AtmosphereValues NightValues => new AtmosphereValues
        {
            skyZenith = new Color(0.02f, 0.03f, 0.07f),
            skyHorizon = new Color(0.07f, 0.085f, 0.115f),
            skyGround = new Color(0.02f, 0.022f, 0.028f),
            skyExposure = 1f,
            starDensity = 0.5f,
            starBrightness = 1.2f,
            moonColor = new Color(1.1f, 1.2f, 1.5f),
            moonSize = 0.035f,
            lightPitch = 35f,
            lightYaw = -30f,
            lightColor = new Color(0.55f, 0.65f, 0.9f),
            lightIntensity = 0.6f,
            shadowStrength = 0.85f,
            fogColor = new Color(0.06f, 0.075f, 0.1f),
            fogDensity = 0.02f,
            ambientSky = new Color(0.28f, 0.31f, 0.42f),
            ambientEquator = new Color(0.17f, 0.19f, 0.25f),
            ambientGround = new Color(0.07f, 0.075f, 0.09f),
            reflectionIntensity = 0.15f,
            postExposure = 1.2f,
            contrast = 12f,
            saturation = -35f,
            colorFilter = new Color(0.85f, 0.92f, 1f),
            temperature = -20f,
            tint = 0f,
            vignette = 0.38f,
            grain = 0.25f,
            bloomIntensity = 0.45f,
            bloomThreshold = 0.9f
        };

        private static AtmosphereValues DeadHourValues => new AtmosphereValues
        {
            skyZenith = new Color(0.008f, 0.008f, 0.014f),
            skyHorizon = new Color(0.03f, 0.025f, 0.03f),
            skyGround = new Color(0.008f, 0.008f, 0.008f),
            skyExposure = 1f,
            starDensity = 0.05f,
            starBrightness = 0.3f,
            moonColor = new Color(0.7f, 0.25f, 0.2f),
            moonSize = 0.045f,
            lightPitch = 12f,
            lightYaw = 150f,
            lightColor = new Color(0.5f, 0.3f, 0.3f),
            lightIntensity = 0.12f,
            shadowStrength = 1f,
            fogColor = new Color(0.025f, 0.02f, 0.025f),
            fogDensity = 0.045f,
            ambientSky = new Color(0.11f, 0.1f, 0.12f),
            ambientEquator = new Color(0.07f, 0.065f, 0.075f),
            ambientGround = new Color(0.03f, 0.03f, 0.03f),
            reflectionIntensity = 0.05f,
            postExposure = 0.6f,
            contrast = 20f,
            saturation = -60f,
            colorFilter = new Color(0.9f, 0.85f, 0.85f),
            temperature = -10f,
            tint = 5f,
            vignette = 0.5f,
            grain = 0.4f,
            bloomIntensity = 0.3f,
            bloomThreshold = 0.8f
        };

        public static Material SkyMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (material != null)
                return material;

            var shader = Shader.Find("Vesper/NightSky");
            if (shader == null)
            {
                Debug.LogError("[Atmosphere] Не найден шейдер Vesper/NightSky.");
                return null;
            }

            GrayboxKit.EnsureFolder(DetailMaterials.Folder);
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, SkyMaterialPath);
            return material;
        }

        public static Cubemap Reflection()
        {
            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
            if (cubemap != null)
                return cubemap;

            GrayboxKit.EnsureFolder(Folder);
            const int size = 16;
            cubemap = new Cubemap(size, TextureFormat.RGBA32, false);
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
            {
                if (face == CubemapFace.Unknown)
                    continue;
                var pixels = new Color[size * size];
                for (var y = 0; y < size; y++)
                {
                    var up = face == CubemapFace.PositiveY ? 1f : face == CubemapFace.NegativeY ? 0f : 1f - (float)y / size;
                    var color = Color.Lerp(new Color(0.02f, 0.02f, 0.025f), new Color(0.12f, 0.14f, 0.2f), up);
                    for (var x = 0; x < size; x++)
                        pixels[y * size + x] = color;
                }

                cubemap.SetPixels(pixels, face);
            }

            cubemap.Apply(false);
            AssetDatabase.CreateAsset(cubemap, ReflectionPath);
            return cubemap;
        }

        private static VolumeProfile PreviewProfile(string sceneName)
        {
            var path = $"{ProfileFolder}/{sceneName}_Preview.asset";
            GrayboxKit.EnsureFolder(ProfileFolder);
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null)
                AssetDatabase.DeleteAsset(path);

            var profile = AtmosphereApplier.CreateProfile();
            AssetDatabase.CreateAsset(profile, path);
            foreach (var component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            return profile;
        }

        public static void BuildLocation(Scene scene, GrayboxDetailSettings settings)
        {
            var preset = PresetFor(scene.name, settings);
            var tuning = TuningFor(scene.name, settings);
            var outdoor = scene.name == ForestGraybox.SceneName;

            var root = GrayboxKit.BeginRoot(scene, RootName);
            Light moon = null;
            if (outdoor)
            {
                var moonGo = GrayboxKit.Group(root.transform, "Moon");
                moon = moonGo.AddComponent<Light>();
                moon.type = LightType.Directional;
                moon.shadows = LightShadows.Soft;
                moon.shadowBias = 0.05f;
                moon.shadowNormalBias = 0.4f;
                SetGrayboxSun(scene, false);
            }

            var volumeGo = GrayboxKit.Group(root.transform, "Preview_Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            var profile = PreviewProfile(scene.name);
            volume.sharedProfile = profile;

            var location = root.AddComponent<LocationAtmosphere>();
            location.Setup(preset, tuning, moon, SkyMaterial(), Reflection(), volume);
            location.ApplyPreview();
            EditorUtility.SetDirty(profile);
            foreach (var component in profile.components)
                EditorUtility.SetDirty(component);
            DynamicGI.UpdateEnvironment();

            GrayboxKit.EndRoot(scene, root);
        }

        public static void ClearLocation(Scene scene)
        {
            var removed = DetailKit.RemoveRoot(scene, RootName);
            var sun = SetGrayboxSun(scene, true);
            var previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            var dressed = removed || (RenderSettings.skybox != null && RenderSettings.skybox.shader != null && RenderSettings.skybox.shader.name == "Vesper/NightSky");
            if (dressed)
            {
                RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                RenderSettings.reflectionIntensity = 1f;
                RenderSettings.sun = sun;
                DynamicGI.UpdateEnvironment();
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if (previous.IsValid() && previous.isLoaded)
                SceneManager.SetActiveScene(previous);
        }

        private static Light SetGrayboxSun(Scene scene, bool active)
        {
            var graybox = DetailKit.FindGraybox(scene, ForestGraybox.RootName);
            var sun = graybox != null ? graybox.Find("Sun") : null;
            if (sun == null)
                return null;

            if (sun.gameObject.activeSelf != active)
            {
                Undo.RecordObject(sun.gameObject, "Toggle Graybox Sun");
                sun.gameObject.SetActive(active);
            }

            return sun.GetComponent<Light>();
        }

        public static void BuildCore(Scene scene, GrayboxDetailSettings settings)
        {
            var previous = SceneManager.GetActiveScene();
            var root = GrayboxKit.BeginRoot(scene, RootName);
            var controller = root.AddComponent<TimeOfDayController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("dusk").objectReferenceValue = Dusk;
            serialized.FindProperty("night").objectReferenceValue = Night;
            serialized.FindProperty("deadHour").objectReferenceValue = DeadHour;
            serialized.FindProperty("startPreset").objectReferenceValue = settings.corePreset != null ? settings.corePreset : Night;
            serialized.FindProperty("skyMaterial").objectReferenceValue = SkyMaterial();
            serialized.FindProperty("reflection").objectReferenceValue = Reflection();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var start = settings.corePreset != null ? settings.corePreset : Night;
            AtmosphereApplier.ApplyRender(start.values, SkyMaterial(), null, Reflection());
            GrayboxKit.EndRoot(scene, root);
            if (previous.IsValid() && previous.isLoaded)
                SceneManager.SetActiveScene(previous);
        }

        public static void ClearCore(Scene scene)
        {
            ClearLocation(scene);
        }

        private static TimeOfDayPreset PresetFor(string sceneName, GrayboxDetailSettings settings)
        {
            var preset = sceneName switch
            {
                ForestGraybox.SceneName => settings.forestPreset,
                MetroGraybox.SceneName => settings.metroPreset,
                BaseGraybox.SceneName => settings.basePreset,
                _ => settings.corePreset
            };
            return preset != null ? preset : Night;
        }

        private static LocationTuning TuningFor(string sceneName, GrayboxDetailSettings settings) => sceneName switch
        {
            ForestGraybox.SceneName => settings.forestTuning,
            MetroGraybox.SceneName => settings.metroTuning,
            BaseGraybox.SceneName => settings.baseTuning,
            _ => LocationTuning.Outdoor
        };
    }
}

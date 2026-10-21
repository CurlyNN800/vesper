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
            skyZenith = new Color(0.1f, 0.13f, 0.24f),
            skyHorizon = new Color(0.44f, 0.31f, 0.27f),
            skyGround = new Color(0.08f, 0.07f, 0.065f),
            skyExposure = 1f,
            starDensity = 0.05f,
            starBrightness = 0.25f,
            moonColor = new Color(0.9f, 0.85f, 0.8f),
            moonSize = 0.03f,
            lightPitch = 11f,
            lightYaw = -40f,
            lightColor = new Color(1f, 0.68f, 0.48f),
            lightIntensity = 0.95f,
            shadowStrength = 0.75f,
            moonRim = 0.5f,
            fogColor = new Color(0.27f, 0.23f, 0.24f),
            fogDensity = 0.017f,
            groundFog = 0.45f,
            ambientSky = new Color(0.44f, 0.44f, 0.55f),
            ambientEquator = new Color(0.37f, 0.31f, 0.29f),
            ambientGround = new Color(0.11f, 0.1f, 0.09f),
            reflectionIntensity = 0.32f,
            postExposure = 0.85f,
            contrast = 12f,
            saturation = -25f,
            colorFilter = new Color(0.97f, 0.94f, 0.91f),
            temperature = 0f,
            tint = 0f,
            vignette = 0.3f,
            grain = 0.18f,
            bloomIntensity = 0.4f,
            bloomThreshold = 1f
        };

        private static AtmosphereValues NightValues => new AtmosphereValues
        {
            skyZenith = new Color(0.012f, 0.018f, 0.04f),
            skyHorizon = new Color(0.05f, 0.06f, 0.08f),
            skyGround = new Color(0.015f, 0.017f, 0.022f),
            skyExposure = 0.7f,
            starDensity = 0.3f,
            starBrightness = 0.8f,
            moonColor = new Color(0.9f, 1f, 1.25f),
            moonSize = 0.03f,
            lightPitch = 35f,
            lightYaw = -30f,
            lightColor = new Color(0.55f, 0.65f, 0.9f),
            lightIntensity = 0.55f,
            shadowStrength = 0.9f,
            moonRim = 1f,
            fogColor = new Color(0.05f, 0.06f, 0.075f),
            fogDensity = 0.028f,
            groundFog = 0.75f,
            ambientSky = new Color(0.24f, 0.27f, 0.36f),
            ambientEquator = new Color(0.15f, 0.16f, 0.21f),
            ambientGround = new Color(0.055f, 0.06f, 0.07f),
            reflectionIntensity = 0.12f,
            postExposure = 1.5f,
            contrast = 18f,
            saturation = -50f,
            colorFilter = new Color(0.82f, 0.9f, 1f),
            temperature = -25f,
            tint = 0f,
            vignette = 0.45f,
            grain = 0.3f,
            bloomIntensity = 0.5f,
            bloomThreshold = 0.9f
        };

        private static AtmosphereValues DeadHourValues => new AtmosphereValues
        {
            skyZenith = new Color(0.004f, 0.004f, 0.008f),
            skyHorizon = new Color(0.02f, 0.017f, 0.02f),
            skyGround = new Color(0.005f, 0.005f, 0.005f),
            skyExposure = 0.6f,
            starDensity = 0.02f,
            starBrightness = 0.2f,
            moonColor = new Color(0.6f, 0.2f, 0.16f),
            moonSize = 0.045f,
            lightPitch = 12f,
            lightYaw = 150f,
            lightColor = new Color(0.5f, 0.3f, 0.3f),
            lightIntensity = 0.14f,
            shadowStrength = 1f,
            moonRim = 0.45f,
            fogColor = new Color(0.02f, 0.017f, 0.02f),
            fogDensity = 0.05f,
            groundFog = 1f,
            ambientSky = new Color(0.11f, 0.1f, 0.12f),
            ambientEquator = new Color(0.07f, 0.064f, 0.074f),
            ambientGround = new Color(0.022f, 0.022f, 0.022f),
            reflectionIntensity = 0.05f,
            postExposure = 1.1f,
            contrast = 24f,
            saturation = -70f,
            colorFilter = new Color(0.88f, 0.84f, 0.85f),
            temperature = -15f,
            tint = 6f,
            vignette = 0.55f,
            grain = 0.42f,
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
            var outdoor = scene.name == ForestGraybox.SceneName || scene.name == BaseGraybox.SceneName;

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

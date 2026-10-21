using UnityEditor;
using UnityEngine;
using Vesper.Atmosphere;
using Vesper.Graybox;

namespace Vesper.Detail
{
    public class GrayboxDetailSettings : ScriptableObject
    {
        public const string AssetPath = GrayboxKit.DataFolder + "/GrayboxDetailSettings.asset";

        [Header("Слои (выкл. — чистый graybox)")]
        public bool buildDetails = true;
        public bool forest = true;
        public bool metro = true;
        public bool baseDetails = true;
        public bool buildAtmosphere = true;
        [Tooltip("Процедурные текстуры на graybox вместо плоских цветов")]
        public bool texturedMaterials = true;

        [Header("Генерация")]
        public int seed = 4242;
        [Range(0.2f, 2f)] public float density = 1f;
        [Tooltip("Размер процедурных текстур. Изменение — Vesper/Detail/Bake Textures")]
        public int textureSize = 512;

        [Header("Метро")]
        public string stationName = "ЗАРЕЧНАЯ";
        [Min(5f)] public float lampSpacing = 20f;
        [Tooltip("Доля ламп с настоящим Point Light, остальные — только свечение")]
        [Range(0f, 1f)] public float lampLightRatio = 1f;
        [Range(0f, 1f)] public float flickerChance = 0.2f;
        [Min(1f)] public float lampRange = 10f;
        [Min(0f)] public float lampIntensity = 4f;

        [Header("Атмосфера: пресет по умолчанию")]
        public TimeOfDayPreset corePreset;
        public TimeOfDayPreset forestPreset;
        public TimeOfDayPreset metroPreset;
        public TimeOfDayPreset basePreset;

        [Header("Атмосфера: поправки локаций")]
        public LocationTuning forestTuning = new LocationTuning
        {
            skyScale = 0.85f,
            lightScale = 1.1f,
            ambientScale = 1.05f,
            fogColorScale = 1.15f,
            fogDensityScale = 0.95f,
            exposureOffset = 0f,
            vignetteOffset = 0.05f,
            groundFogScale = 1f
        };
        public LocationTuning metroTuning = new LocationTuning
        {
            skyScale = 0f,
            lightScale = 0f,
            ambientScale = 0.6f,
            fogColorScale = 0.4f,
            fogDensityScale = 1.8f,
            exposureOffset = -0.1f,
            vignetteOffset = 0.1f,
            groundFogScale = 0f
        };
        public LocationTuning baseTuning = new LocationTuning
        {
            skyScale = 1f,
            lightScale = 1f,
            ambientScale = 0.9f,
            fogColorScale = 1f,
            fogDensityScale = 0.28f,
            exposureOffset = 0f,
            vignetteOffset = 0.05f,
            groundFogScale = 1f
        };

        public static GrayboxDetailSettings Load()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GrayboxDetailSettings>(AssetPath);
            if (settings != null)
                return settings;

            GrayboxKit.EnsureFolder(GrayboxKit.DataFolder);
            settings = CreateInstance<GrayboxDetailSettings>();
            AssetDatabase.CreateAsset(settings, AssetPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        public bool Wants(string sceneName)
        {
            if (!buildDetails)
                return false;
            return sceneName switch
            {
                ForestGraybox.SceneName => forest,
                MetroGraybox.SceneName => metro,
                BaseGraybox.SceneName => baseDetails,
                _ => false
            };
        }
    }
}

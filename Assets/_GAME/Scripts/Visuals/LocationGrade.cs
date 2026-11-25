using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Vesper.Atmosphere;

namespace Vesper.Visuals
{
    public class LocationGrade : MonoBehaviour
    {
        [Serializable]
        public struct Grade
        {
            public string scene;
            public Color shadows;
            public Color midtones;
            public Color highlights;
            public Color splitShadows;
            public Color splitHighlights;
            [Range(-1f, 1f)] public float vignetteAdd;
            public Color vignetteColor;
            [Range(-1f, 1f)] public float grainAdd;

            public static Grade Lerp(in Grade a, in Grade b, float t) => new Grade
            {
                scene = b.scene,
                shadows = Color.Lerp(a.shadows, b.shadows, t),
                midtones = Color.Lerp(a.midtones, b.midtones, t),
                highlights = Color.Lerp(a.highlights, b.highlights, t),
                splitShadows = Color.Lerp(a.splitShadows, b.splitShadows, t),
                splitHighlights = Color.Lerp(a.splitHighlights, b.splitHighlights, t),
                vignetteAdd = Mathf.Lerp(a.vignetteAdd, b.vignetteAdd, t),
                vignetteColor = Color.Lerp(a.vignetteColor, b.vignetteColor, t),
                grainAdd = Mathf.Lerp(a.grainAdd, b.grainAdd, t)
            };
        }

        [SerializeField, Min(0.1f)] private float blendSeconds = 4f;
        [SerializeField, Range(0f, 1f)] private float weight = 1f;
        [SerializeField] private Grade[] grades =
        {
            new Grade
            {
                scene = "Forest",
                shadows = new Color(0.97f, 1f, 1.04f), midtones = new Color(1f, 0.99f, 0.97f), highlights = new Color(1.03f, 1f, 0.95f),
                splitShadows = new Color(0.44f, 0.5f, 0.56f), splitHighlights = new Color(0.55f, 0.5f, 0.44f),
                vignetteAdd = 0f, vignetteColor = Color.black, grainAdd = 0.02f
            },
            new Grade
            {
                scene = "Metro",
                shadows = new Color(0.96f, 1.02f, 1f), midtones = new Color(0.99f, 1.01f, 0.98f), highlights = new Color(1.05f, 1f, 0.9f),
                splitShadows = new Color(0.42f, 0.53f, 0.5f), splitHighlights = new Color(0.58f, 0.52f, 0.4f),
                vignetteAdd = 0.04f, vignetteColor = new Color(0.01f, 0.015f, 0.01f), grainAdd = 0.06f
            },
            new Grade
            {
                scene = "Base",
                shadows = new Color(0.97f, 0.99f, 1.05f), midtones = new Color(1.02f, 1f, 0.97f), highlights = new Color(1.07f, 1.01f, 0.9f),
                splitShadows = new Color(0.42f, 0.48f, 0.58f), splitHighlights = new Color(0.6f, 0.52f, 0.4f),
                vignetteAdd = -0.04f, vignetteColor = new Color(0.01f, 0.01f, 0.02f), grainAdd = -0.02f
            }
        };

        private Volume volume;
        private VolumeProfile profile;
        private ShadowsMidtonesHighlights tones;
        private SplitToning split;
        private Vignette vignette;
        private FilmGrain grain;
        private Grade from;
        private Grade current;
        private Grade target;
        private float time;
        private bool has;

        public static LocationGrade Instance { get; private set; }

        public string CurrentScene => has ? target.scene : null;
        public float Weight => volume != null ? volume.weight : 0f;
        public VolumeProfile Profile => profile;

        private void Awake()
        {
            Instance = this;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "LocationGrade";
            tones = profile.Add<ShadowsMidtonesHighlights>();
            split = profile.Add<SplitToning>();
            vignette = profile.Add<Vignette>();
            grain = profile.Add<FilmGrain>();
            var go = new GameObject("LocationGrade_Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 15f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
        }

        private void OnDisable()
        {
            if (volume != null)
                volume.weight = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Destroy(profile);
        }

        private bool Find(string sceneName, out Grade grade)
        {
            foreach (var g in grades)
            {
                if (g.scene != sceneName)
                    continue;
                grade = g;
                return true;
            }

            grade = default;
            return false;
        }

        private void Update()
        {
            var active = ActiveLocation.Name;
            if ((!has || target.scene != active) && Find(active, out var next))
            {
                from = has ? current : next;
                target = next;
                time = has ? 0f : blendSeconds;
                has = true;
            }

            volume.weight = has && GraphicsQuality.On(GraphicsQuality.Feature.Grade) ? weight : 0f;
            if (!has)
                return;
            if (volume.weight <= 0f)
            {
                current = target;
                time = blendSeconds;
                return;
            }

            time += Time.unscaledDeltaTime;
            current = Grade.Lerp(from, target, Mathf.SmoothStep(0f, 1f, time / blendSeconds));
            tones.shadows.Override(Tone(current.shadows));
            tones.midtones.Override(Tone(current.midtones));
            tones.highlights.Override(Tone(current.highlights));
            split.shadows.Override(current.splitShadows);
            split.highlights.Override(current.splitHighlights);
            split.balance.Override(0f);

            var controller = TimeOfDayController.Instance;
            if (controller == null)
                return;
            var location = LocationAtmosphere.ForScene(SceneManager.GetActiveScene());
            var values = controller.Current.ForLocation(location != null ? location.Tuning : LocationTuning.Outdoor);
            vignette.color.Override(current.vignetteColor);
            vignette.intensity.Override(Mathf.Clamp(values.vignette + current.vignetteAdd, 0f, 0.6f));
            grain.intensity.Override(Mathf.Clamp(values.grain + current.grainAdd, 0f, 0.5f));
        }

        private static Vector4 Tone(Color c) => new Vector4(c.r, c.g, c.b, 0f);
    }
}

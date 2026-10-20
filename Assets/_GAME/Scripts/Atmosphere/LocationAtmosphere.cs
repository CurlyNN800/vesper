using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Vesper.Atmosphere
{
    public class LocationAtmosphere : MonoBehaviour
    {
        [SerializeField] private TimeOfDayPreset defaultPreset;
        [SerializeField] private LocationTuning tuning = LocationTuning.Outdoor;

        [Header("Ссылки")]
        [SerializeField] private Light moon;
        [SerializeField] private Material skyMaterial;
        [SerializeField] private Texture reflection;
        [SerializeField] private Volume previewVolume;

        private static readonly List<LocationAtmosphere> Instances = new List<LocationAtmosphere>();

        public static event Action Changed;

        public static IReadOnlyList<LocationAtmosphere> All => Instances;

        public TimeOfDayPreset DefaultPreset => defaultPreset;
        public LocationTuning Tuning => tuning;
        public Light Moon => moon;

        public static LocationAtmosphere ForScene(Scene scene)
        {
            foreach (var instance in Instances)
            {
                if (instance != null && instance.gameObject.scene == scene)
                    return instance;
            }

            return null;
        }

        public void Setup(TimeOfDayPreset preset, LocationTuning locationTuning, Light moonLight, Material sky, Texture reflectionTexture, Volume volume)
        {
            defaultPreset = preset;
            tuning = locationTuning;
            moon = moonLight;
            skyMaterial = sky;
            reflection = reflectionTexture;
            previewVolume = volume;
        }

        public void ApplyPreview()
        {
            var values = (defaultPreset != null ? defaultPreset.values : AtmosphereValues.Default).ForLocation(tuning);
            AtmosphereApplier.ApplyRender(values, skyMaterial, moon, reflection);
            if (previewVolume != null)
                AtmosphereApplier.ApplyProfile(previewVolume.sharedProfile, values);
        }

        public void SetControlled(bool controlled)
        {
            if (previewVolume != null)
                previewVolume.enabled = !controlled;
        }

        public void SetMoonActive(bool active)
        {
            if (moon != null && !active)
                moon.enabled = false;
        }

        private void OnEnable()
        {
            Instances.Add(this);
            SetControlled(TimeOfDayController.Instance != null);
            Changed?.Invoke();
        }

        private void Start()
        {
            if (TimeOfDayController.Instance == null)
                AtmosphereApplier.ApplyGlobals((defaultPreset != null ? defaultPreset.values : AtmosphereValues.Default).ForLocation(tuning));
        }

        private void OnDisable()
        {
            Instances.Remove(this);
            Changed?.Invoke();
        }
    }
}

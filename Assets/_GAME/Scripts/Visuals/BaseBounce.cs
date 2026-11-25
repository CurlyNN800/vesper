using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Finale;

namespace Vesper.Visuals
{
    public class BaseBounce : MonoBehaviour
    {
        private const string BaseScene = "Base";
        private const float RebuildSeconds = 1f;

        private struct Pair
        {
            public Light source;
            public Light bounce;
        }

        [Tooltip("Отражённый от земли и пола свет: доля яркости лампы")]
        [SerializeField, Range(0f, 1f)] private float gain = 0.3f;
        [SerializeField, Range(1f, 3f)] private float rangeScale = 1.5f;
        [SerializeField, Min(0.1f)] private float drop = 1.8f;
        [SerializeField] private Color groundTint = new Color(1f, 0.86f, 0.7f);
        [SerializeField, Range(1, 48)] private int maxLights = 24;
        [SerializeField, Min(5f)] private float viewDistance = 130f;
        [SerializeField, Min(1f)] private float minSpacing = 3f;

        private readonly List<Pair> pairs = new List<Pair>();
        private Scene scene;
        private float nextBuild;

        public static BaseBounce Instance { get; private set; }

        public int Count => pairs.Count;

        public int Lit
        {
            get
            {
                var n = 0;
                foreach (var pair in pairs)
                {
                    if (pair.bounce != null && pair.bounce.enabled)
                        n++;
                }

                return n;
            }
        }

        private void Awake() => Instance = this;

        private void OnDisable() => Darken();

        private void Darken()
        {
            foreach (var pair in pairs)
            {
                if (pair.bounce != null)
                    pair.bounce.enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void LateUpdate()
        {
            var lights = BaseLights.Instance;
            if (lights == null || lights.Total <= 0)
            {
                if (pairs.Count > 0)
                    Clear();
                return;
            }

            if (!GraphicsQuality.On(GraphicsQuality.Feature.BaseLight))
            {
                Darken();
                return;
            }

            if (scene != lights.gameObject.scene || pairs.Count == 0 && Time.unscaledTime >= nextBuild)
            {
                nextBuild = Time.unscaledTime + RebuildSeconds;
                Build(lights);
            }

            var eye = Camera.main;
            if (eye == null)
                return;
            foreach (var pair in pairs)
            {
                if (pair.source == null)
                {
                    pair.bounce.enabled = false;
                    continue;
                }

                var distance = (pair.source.transform.position - eye.transform.position).magnitude;
                var fade = Mathf.Clamp01((viewDistance - distance) / 15f);
                pair.bounce.enabled = pair.source.isActiveAndEnabled && fade > 0f;
                pair.bounce.intensity = pair.source.intensity * gain * fade;
            }
        }

        private void Clear()
        {
            foreach (var pair in pairs)
            {
                if (pair.bounce != null)
                    Destroy(pair.bounce.gameObject);
            }

            pairs.Clear();
        }

        private void Build(BaseLights lights)
        {
            Clear();
            scene = lights.gameObject.scene;
            if (scene.name != BaseScene)
                return;
            var sources = new List<Light>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light.type == LightType.Directional || !light.isActiveAndEnabled)
                        continue;
                    var c = light.color;
                    if (c.r > 2.5f * Mathf.Max(c.g, c.b))
                        continue;
                    sources.Add(light);
                }
            }

            sources.Sort((a, b) => (b.intensity * b.range).CompareTo(a.intensity * a.range));
            foreach (var source in sources)
            {
                if (pairs.Count >= maxLights)
                    break;
                if (pairs.Exists(p => (p.source.transform.position - source.transform.position).sqrMagnitude < minSpacing * minSpacing))
                    continue;
                var go = new GameObject("BaseBounce_" + source.name);
                go.transform.SetParent(transform, false);
                var down = source.type == LightType.Spot ? source.transform.forward : Vector3.down;
                var distance = source.type == LightType.Spot ? Mathf.Min(source.range * 0.5f, 5f) : drop;
                if (Physics.Raycast(source.transform.position + down * 0.3f, down, out var hit, distance + 1f, ~0, QueryTriggerInteraction.Ignore))
                    distance = Mathf.Max(0.2f, hit.distance * 0.5f);
                go.transform.position = source.transform.position + down * distance;
                var bounce = go.AddComponent<Light>();
                bounce.type = LightType.Point;
                bounce.shadows = LightShadows.None;
                bounce.color = source.color * groundTint;
                bounce.range = Mathf.Min(18f, source.range * rangeScale);
                bounce.enabled = false;
                pairs.Add(new Pair { source = source, bounce = bounce });
            }
        }
    }
}

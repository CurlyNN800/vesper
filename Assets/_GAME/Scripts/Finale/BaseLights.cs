using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Vesper.Audio;

namespace Vesper.Finale
{
    public class BaseLights : MonoBehaviour
    {
        private class Unit
        {
            public Vector3 anchor;
            public readonly List<Light> lights = new List<Light>();
            public readonly List<Renderer> glows = new List<Renderer>();
            public readonly List<Renderer> covers = new List<Renderer>();
            public bool lit = true;
        }

        [SerializeField] private Renderer[] halos = new Renderer[0];
        [SerializeField] private Light[] lamps = new Light[0];
        [Tooltip("Тёмные накладки на потолочные светильники: включаются, когда светильник гаснет")]
        [SerializeField] private Renderer[] covers = new Renderer[0];
        [Tooltip("Разбитые лампы: огни рядом с этими точками не горят с самого начала")]
        [SerializeField] private Vector3[] broken = new Vector3[0];
        [SerializeField] private Vector3 center;
        [Tooltip("Огни дальше этого от центра базы не трогаются, м")]
        [SerializeField, Min(10f)] private float radius = 135f;

        [Header("Чем ближе, тем ярче")]
        [SerializeField, Min(1f)] private float farDistance = 320f;
        [SerializeField, Min(1f)] private float nearDistance = 35f;
        [SerializeField, Range(0.1f, 1f)] private float farLevel = 0.55f;
        [SerializeField, Range(1f, 3f)] private float nearLevel = 1.5f;
        [SerializeField, Range(0f, 0.3f)] private float breathe = 0.07f;
        [SerializeField, Min(0.1f)] private float breathePeriod = 5f;

        [Header("Гаснут по одному")]
        [SerializeField, Range(0f, 1f)] private float clickVolume = 0.5f;

        public const string GlowGroup = "Glows";

        private const float ClusterRadius = 1.6f;
        private const float BrokenRadius = 1.5f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly List<Unit> units = new List<Unit>();
        private readonly Dictionary<Material, Material> instances = new Dictionary<Material, Material>();
        private readonly List<Color> instanceColors = new List<Color>();
        private readonly List<Material> instanceList = new List<Material>();
        private float[] lampIntensity;
        private Coroutine routine;

        public static BaseLights Instance { get; private set; }

        public int Total { get; private set; }
        public int Lit { get; private set; }
        public int BrokenCount { get; private set; }
        public int HaloCount => halos.Length;
        public float Level { get; private set; } = 1f;
        public bool Extinguishing => routine != null;
        public Vector3 Center => center;

        public void Setup(Renderer[] haloRenderers, Light[] lampLights, Renderer[] coverRenderers, Vector3[] brokenPoints, Vector3 baseCenter)
        {
            halos = haloRenderers;
            lamps = lampLights;
            covers = coverRenderers;
            broken = brokenPoints;
            center = baseCenter;
        }

        private void Awake()
        {
            Instance = this;
            foreach (var halo in halos)
            {
                if (halo == null || halo.sharedMaterial == null)
                    continue;
                var source = halo.sharedMaterial;
                if (!instances.TryGetValue(source, out var copy))
                {
                    copy = new Material(source);
                    instances[source] = copy;
                    instanceList.Add(copy);
                    instanceColors.Add(source.GetColor(ColorId));
                }

                halo.sharedMaterial = copy;
            }

            lampIntensity = new float[lamps.Length];
            for (var i = 0; i < lamps.Length; i++)
                lampIntensity[i] = lamps[i] != null ? lamps[i].intensity : 0f;
        }

        private void Start()
        {
            Collect();
            foreach (var unit in units)
            {
                foreach (var point in broken)
                {
                    if ((unit.anchor - point).sqrMagnitude > BrokenRadius * BrokenRadius)
                        continue;
                    Switch(unit, false);
                    BrokenCount++;
                    break;
                }
            }

            Total = units.Count - BrokenCount;
            Lit = Total;
            Debug.Log($"[BaseLights] Огней базы {Total}, разбитых {BrokenCount}, тёплых гирлянд и фонарей {halos.Length}", this);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            foreach (var copy in instanceList)
                Destroy(copy);
        }

        private Unit UnitAt(Vector3 position)
        {
            foreach (var unit in units)
            {
                if ((unit.anchor - position).sqrMagnitude <= ClusterRadius * ClusterRadius)
                    return unit;
            }

            var created = new Unit { anchor = position };
            units.Add(created);
            return created;
        }

        private bool Inside(Vector3 position) => (position - center).sqrMagnitude <= radius * radius;

        private void Collect()
        {
            units.Clear();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light.type == LightType.Directional || !light.enabled || !light.gameObject.activeInHierarchy || !Inside(light.transform.position))
                        continue;
                    UnitAt(light.transform.position).lights.Add(light);
                }
            }

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || !Inside(renderer.bounds.center))
                        continue;
                    var material = renderer.sharedMaterial;
                    var glow = material != null && material.shader != null && material.shader.name == "Vesper/Glow";
                    var parent = renderer.transform.parent != null ? renderer.transform.parent.name : null;
                    var fixture = (parent == "Lights" || parent == GlowGroup) && !(renderer is ParticleSystemRenderer);
                    var beacon = renderer.GetComponent<Vesper.Atmosphere.BeaconBlink>() != null;
                    if (glow || fixture || beacon)
                        UnitAt(renderer.bounds.center).glows.Add(renderer);
                }
            }

            foreach (var cover in covers)
            {
                if (cover == null)
                    continue;
                cover.enabled = false;
                UnitAt(cover.bounds.center).covers.Add(cover);
            }
        }

        private static void Switch(Unit unit, bool on)
        {
            unit.lit = on;
            foreach (var light in unit.lights)
            {
                if (light != null)
                    light.enabled = on;
            }

            foreach (var glow in unit.glows)
            {
                if (glow != null)
                    glow.enabled = on;
            }

            foreach (var cover in unit.covers)
            {
                if (cover != null)
                    cover.enabled = !on;
            }
        }

        public void Extinguish(float seconds)
        {
            if (routine != null)
                return;
            routine = StartCoroutine(ExtinguishRoutine(seconds));
        }

        private IEnumerator ExtinguishRoutine(float seconds)
        {
            var camera = Camera.main;
            var eye = camera != null ? camera.transform.position : center;
            var order = new List<Unit>();
            foreach (var unit in units)
            {
                if (unit.lit)
                    order.Add(unit);
            }

            order.Sort((a, b) => (b.anchor - eye).sqrMagnitude.CompareTo((a.anchor - eye).sqrMagnitude));
            var started = Time.time;
            for (var i = 0; i < order.Count; i++)
            {
                var at = started + seconds * (i + 1) / order.Count;
                while (Time.time < at)
                    yield return null;
                Switch(order[i], false);
                Lit = order.Count - i - 1;
                if (clickVolume > 0f)
                    AudioManager.PlayAt(AudioManager.Click, order[i].anchor, clickVolume, Random.Range(0.8f, 1.1f));
            }

            Lit = 0;
            Debug.Log($"[BaseLights] Погасло огней: {order.Count} за {Time.time - started:0.0} с", this);
        }

        private void Update()
        {
            var camera = Camera.main;
            if (camera == null)
                return;
            var distance = Vector3.Distance(camera.transform.position, center);
            var k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(farDistance, nearDistance, distance));
            var wave = 1f + breathe * k * Mathf.Sin(Time.time * Mathf.PI * 2f / breathePeriod);
            Level = Mathf.Lerp(farLevel, nearLevel, k) * wave;
            for (var i = 0; i < instanceList.Count; i++)
                instanceList[i].SetColor(ColorId, instanceColors[i] * Level);
            for (var i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] != null)
                    lamps[i].intensity = lampIntensity[i] * Level;
            }
        }
    }
}

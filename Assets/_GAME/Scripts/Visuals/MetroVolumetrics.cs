using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vesper.Events;

namespace Vesper.Visuals
{
    [DefaultExecutionOrder(500)]
    public class MetroVolumetrics : MonoBehaviour
    {
        public const string FogMaterialPath = "Visuals/MetroFog";
        public const string LensMaterialPath = "Visuals/HeadlightLens";

        private const string MetroScene = "Metro";
        private const int MaxLamps = 6;
        private const float TeleportDistance = 12f;

        [Header("Туман")]
        [SerializeField, Range(0f, 1f)] private float fogWeight = 1f;
        [SerializeField, Min(0.1f)] private float fadeSeconds = 2.5f;
        [SerializeField, Min(5f)] private float boxSize = 60f;
        [SerializeField, Min(5f)] private float lampDistance = 19f;
        [SerializeField, Range(0f, 2f)] private float lampGain = 0.35f;

        [Header("Фара дрезины")]
        [SerializeField] private Vector3 headlightOffset = new Vector3(0f, 0.95f, 1.25f);
        [SerializeField, Range(-20f, 30f)] private float headlightPitch = 4f;
        [SerializeField] private Color headlightColor = new Color(1f, 0.83f, 0.6f);
        [SerializeField, Min(0f)] private float headlightIntensity = 60f;
        [SerializeField, Min(1f)] private float headlightRange = 32f;
        [SerializeField, Range(10f, 120f)] private float headlightAngle = 52f;
        [SerializeField, Range(0f, 2f)] private float beamGain = 0.5f;

        private static readonly int OffsetId = Shader.PropertyToID("_VesperMetroFogOffset");
        private static readonly int WeightId = Shader.PropertyToID("_VesperMetroFogWeight");
        private static readonly int BeamPositionId = Shader.PropertyToID("_VesperBeamPosition");
        private static readonly int BeamDirectionId = Shader.PropertyToID("_VesperBeamDirection");
        private static readonly int BeamColorId = Shader.PropertyToID("_VesperBeamColor");
        private static readonly int LampPositionId = Shader.PropertyToID("_VesperLampPosition");
        private static readonly int LampColorId = Shader.PropertyToID("_VesperLampColor");
        private static readonly int LampCountId = Shader.PropertyToID("_VesperLampCount");

        private readonly List<Light> lamps = new List<Light>();
        private readonly Vector4[] lampPositions = new Vector4[MaxLamps];
        private readonly Vector4[] lampColors = new Vector4[MaxLamps];
        private readonly float[] lampScores = new float[MaxLamps];
        private Renderer box;
        private Light headlight;
        private Renderer lens;
        private Transform draisine;
        private Vector3 offset;
        private Vector3 lastEye;
        private bool hasEye;
        private Scene lampScene;
        private float lanternBase;
        private float nextLookup;
        private bool failed;

        public static MetroVolumetrics Instance { get; private set; }

        public float Weight { get; private set; }
        public bool FogVisible => box != null && box.enabled;
        public Light Headlight => headlight;
        public int LampCount { get; private set; }
        public Vector3 NoiseOffset => offset;

        private void Awake()
        {
            Instance = this;
            SceneManager.activeSceneChanged += OnScene;
        }

        private void OnDisable()
        {
            Weight = 0f;
            LampCount = 0;
            if (box != null)
                box.enabled = false;
            if (headlight != null)
                headlight.enabled = false;
            if (lens != null)
                lens.enabled = false;
            Shader.SetGlobalFloat(WeightId, 0f);
            Shader.SetGlobalFloat(LampCountId, 0f);
            Shader.SetGlobalVector(BeamColorId, Vector4.zero);
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnScene;
            if (Instance == this)
                Instance = null;
        }

        private void OnScene(Scene previous, Scene next) => nextLookup = 0f;

        private void LateUpdate()
        {
            var eyeCamera = Camera.main;
            if (eyeCamera == null)
                return;

            var metro = ActiveLocation.Name == MetroScene;
            var wanted = metro ? fogWeight : 0f;
            Weight = GraphicsQuality.On(GraphicsQuality.Feature.Fog) ? Mathf.MoveTowards(Weight, wanted, Time.unscaledDeltaTime / fadeSeconds) : 0f;
            TrackJumps(eyeCamera.transform.position);
            if (Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 1f;
                Lookup(metro);
            }

            if (headlight != null)
                headlight.transform.SetLocalPositionAndRotation(headlightOffset, Quaternion.Euler(headlightPitch, 0f, 0f));
            UpdateHeadlight();
            UpdateLamps(eyeCamera.transform.position);
            UpdateBox(eyeCamera.transform);
        }

        public void Preview(Vector3 eye, Quaternion rotation, Vector3 jump)
        {
            var kept = offset;
            offset += jump;
            if (headlight != null)
            {
                var t = headlight.transform;
                var lensVisible = lens != null && lens.enabled;
                t.SetPositionAndRotation(eye, rotation);
                UpdateHeadlight();
                if (lens != null)
                    lens.enabled = lensVisible;
                UpdateLamps(eye);
            }

            if (box != null)
                box.transform.position = eye;
            Shader.SetGlobalVector(OffsetId, offset);
            offset = kept;
        }

        public string DescribeLamps(Vector3 eye)
        {
            var text = "";
            for (var i = 0; i < LampCount; i++)
                text += $" [{((Vector3)lampPositions[i] - eye).magnitude:0.0} м, {((Vector4)lampColors[i]).magnitude:0.00}]";
            return text;
        }

        private void TrackJumps(Vector3 eye)
        {
            var delta = eye - lastEye;
            if (hasEye && delta.sqrMagnitude > TeleportDistance * TeleportDistance)
                offset += delta;
            lastEye = eye;
            hasEye = true;
        }

        private void Lookup(bool metro)
        {
            if (draisine == null && EventDirector.Instance != null)
                draisine = (EventDirector.Instance.Progress as Component)?.transform;

            var scene = SceneManager.GetActiveScene();
            if (!metro)
            {
                lamps.Clear();
                lampScene = default;
                return;
            }

            if (scene == lampScene && lamps.Count > 0)
                return;
            lampScene = scene;
            lamps.Clear();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var lamp in root.GetComponentsInChildren<Light>(true))
                {
                    if (lamp.type != LightType.Directional)
                        lamps.Add(lamp);
                }
            }
        }

        private void BuildHeadlight()
        {
            var go = new GameObject("DraisineHeadlight");
            go.transform.SetParent(draisine, false);
            go.transform.localPosition = headlightOffset;
            go.transform.localRotation = Quaternion.Euler(headlightPitch, 0f, 0f);
            headlight = go.AddComponent<Light>();
            headlight.type = LightType.Spot;
            headlight.shadows = LightShadows.None;
            headlight.enabled = false;

            var material = Resources.Load<Material>(LensMaterialPath);
            if (material == null)
                return;
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Lens";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(go.transform, false);
            sphere.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            sphere.transform.localScale = new Vector3(0.17f, 0.17f, 0.07f);
            lens = sphere.GetComponent<Renderer>();
            lens.sharedMaterial = material;
            lens.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private float LanternLevel()
        {
            var dark = DarkHourDirector.Instance;
            if (dark == null || dark.Lantern == null)
                return 1f;
            if (!dark.Lantern.enabled)
                return 0f;
            lanternBase = Mathf.Max(lanternBase, dark.Lantern.intensity);
            return lanternBase > 0f ? dark.Lantern.intensity / lanternBase : 1f;
        }

        private void UpdateHeadlight()
        {
            if (headlight == null)
            {
                if (draisine == null)
                {
                    Shader.SetGlobalVector(BeamColorId, Vector4.zero);
                    return;
                }

                BuildHeadlight();
            }

            var level = GraphicsQuality.On(GraphicsQuality.Feature.Fog) && ActiveLocation.Name == MetroScene ? LanternLevel() : 0f;
            headlight.enabled = level > 0.001f;
            headlight.color = headlightColor;
            headlight.intensity = headlightIntensity * level;
            headlight.range = headlightRange;
            headlight.spotAngle = headlightAngle;
            headlight.innerSpotAngle = headlightAngle * 0.35f;
            if (lens != null)
                lens.enabled = headlight.enabled;

            var outer = Mathf.Cos(headlightAngle * 0.5f * Mathf.Deg2Rad);
            var inner = Mathf.Cos(headlightAngle * 0.175f * Mathf.Deg2Rad);
            var t = headlight.transform;
            Vector4 position = t.position;
            position.w = 1f / headlightRange;
            Vector4 direction = t.forward;
            direction.w = outer;
            Vector4 color = headlightColor.linear * (level * beamGain);
            color.w = 1f / Mathf.Max(0.01f, inner - outer);
            Shader.SetGlobalVector(BeamPositionId, position);
            Shader.SetGlobalVector(BeamDirectionId, direction);
            Shader.SetGlobalVector(BeamColorId, color);
        }

        private void UpdateLamps(Vector3 eye)
        {
            LampCount = 0;
            if (Weight > 0f || GraphicsQuality.On(GraphicsQuality.Feature.Particles))
            {
                foreach (var lamp in lamps)
                {
                    if (lamp == null || !lamp.isActiveAndEnabled || lamp.intensity <= 0.01f)
                        continue;
                    var d2 = (lamp.transform.position - eye).sqrMagnitude;
                    if (d2 < lampDistance * lampDistance)
                        Insert(lamp, d2);
                }
            }

            Shader.SetGlobalFloat(LampCountId, LampCount);
            if (LampCount == 0)
                return;
            Shader.SetGlobalVectorArray(LampPositionId, lampPositions);
            Shader.SetGlobalVectorArray(LampColorId, lampColors);
        }

        private void Insert(Light lamp, float score)
        {
            var index = LampCount < MaxLamps ? LampCount++ : MaxLamps;
            while (index > 0 && lampScores[index - 1] > score)
            {
                if (index < MaxLamps)
                {
                    lampScores[index] = lampScores[index - 1];
                    lampPositions[index] = lampPositions[index - 1];
                    lampColors[index] = lampColors[index - 1];
                }

                index--;
            }

            if (index >= MaxLamps)
                return;
            lampScores[index] = score;
            Vector4 position = lamp.transform.position;
            position.w = 1f / Mathf.Max(1f, lamp.range * lamp.range);
            lampPositions[index] = position;
            var fade = Mathf.Clamp01((lampDistance - Mathf.Sqrt(score)) / (lampDistance * 0.35f));
            lampColors[index] = lamp.color.linear * (lamp.intensity * lampGain * fade);
        }

        private void UpdateBox(Transform eye)
        {
            var visible = Weight > 0.001f;
            if (visible && box == null && !failed)
                BuildBox();
            if (box == null)
                return;
            box.enabled = visible;
            box.transform.position = eye.position;
            Shader.SetGlobalFloat(WeightId, Weight);
            Shader.SetGlobalVector(OffsetId, offset);
        }

        private void BuildBox()
        {
            var material = Resources.Load<Material>(FogMaterialPath);
            if (material == null)
            {
                Debug.LogWarning($"[Visuals] Нет материала Resources/{FogMaterialPath}: тумана в метро не будет.", this);
                failed = true;
                return;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "MetroFogBox";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * boxSize;
            box = go.GetComponent<Renderer>();
            box.sharedMaterial = material;
            box.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            box.receiveShadows = false;
        }
    }
}

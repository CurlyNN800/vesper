using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vesper.Events;

namespace Vesper.Visuals
{
    [DefaultExecutionOrder(500)]
    public class PuddleReflections : MonoBehaviour
    {
        [SerializeField, Range(32, 256)] private int resolution = 128;
        [SerializeField, Min(1f)] private float refreshDistance = 8f;
        [SerializeField, Min(0.2f)] private float refreshSeconds = 3f;
        [SerializeField, Min(1)] private int framesPerFace = 3;
        [SerializeField, Min(5f)] private float farPlane = 55f;
        [SerializeField, Min(0f)] private float ahead = 5f;
        [SerializeField, Min(0.1f)] private float blendSeconds = 0.6f;

        private static readonly int CubeId = Shader.PropertyToID("_VesperPuddleCube");
        private static readonly int PreviousId = Shader.PropertyToID("_VesperPuddleCubePrevious");
        private static readonly int WeightId = Shader.PropertyToID("_VesperPuddleWeight");
        private static readonly int BlendId = Shader.PropertyToID("_VesperPuddleBlend");

        private readonly RenderTexture[] cubes = new RenderTexture[3];
        private Camera probe;
        private Transform draisine;
        private int front;
        private int face = -1;
        private int wait;
        private int captures;
        private float blend = 1f;
        private float lastTime = -100f;
        private Vector3 lastPosition;
        private Vector3 capturePosition;

        public static PuddleReflections Instance { get; private set; }

        public int Captures => captures;
        public float Weight { get; private set; }

        private void Awake() => Instance = this;

        private void OnDisable() => SetWeight(0f);

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Shader.SetGlobalFloat(WeightId, 0f);
            Shader.SetGlobalTexture(CubeId, (Texture)null);
            Shader.SetGlobalTexture(PreviousId, (Texture)null);
            foreach (var cube in cubes)
            {
                if (cube == null)
                    continue;
                cube.Release();
                Destroy(cube);
            }
        }

        private void LateUpdate()
        {
            var eye = Camera.main;
            if (eye == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            if (!GraphicsQuality.On(GraphicsQuality.Feature.Reflections))
            {
                SetWeight(0f);
                captures = 0;
                face = -1;
                return;
            }

            if (draisine == null && EventDirector.Instance != null)
                draisine = (EventDirector.Instance.Progress as Component)?.transform;
            if (probe == null)
                Build();

            blend = Mathf.MoveTowards(blend, 1f, Time.unscaledDeltaTime / blendSeconds);
            Shader.SetGlobalFloat(BlendId, blend);
            SetWeight(captures > 0 ? 1f : 0f);

            if (face < 0)
            {
                var position = Point(eye.transform);
                var moved = (position - lastPosition).sqrMagnitude > refreshDistance * refreshDistance;
                var due = Time.unscaledTime - lastTime > refreshSeconds;
                if (captures > 0 && !moved && !due || blend < 1f)
                    return;
                capturePosition = position;
                face = 0;
                wait = 0;
            }

            if (wait-- > 0)
                return;
            wait = framesPerFace - 1;
            RenderFace();
        }

        private Vector3 Point(Transform eye)
        {
            var near = draisine != null && (draisine.position - eye.position).sqrMagnitude < 9f;
            var forward = near ? draisine.forward : Vector3.zero;
            var position = eye.position + forward * ahead;
            position.y = eye.position.y - 0.4f;
            return position;
        }

        private void RenderFace()
        {
            var back = (front + 1) % cubes.Length;
            probe.transform.position = capturePosition;
            probe.backgroundColor = RenderSettings.fogColor;
            SetWeightForCapture(0f);
            probe.RenderToCubemap(cubes[back], 1 << face);
            SetWeightForCapture(Weight);
            face++;
            if (face < 6)
                return;

            face = -1;
            Shader.SetGlobalTexture(PreviousId, captures > 0 ? cubes[front] : cubes[back]);
            front = back;
            Shader.SetGlobalTexture(CubeId, cubes[front]);
            blend = captures > 0 ? 0f : 1f;
            Shader.SetGlobalFloat(BlendId, blend);
            captures++;
            lastPosition = capturePosition;
            lastTime = Time.unscaledTime;
        }

        private static void SetWeightForCapture(float value) => Shader.SetGlobalFloat(WeightId, value);

        private void SetWeight(float value)
        {
            Weight = value;
            Shader.SetGlobalFloat(WeightId, value);
        }

        private void Build()
        {
            for (var i = 0; i < cubes.Length; i++)
            {
                cubes[i] = new RenderTexture(resolution, resolution, 16, RenderTextureFormat.ARGBHalf)
                {
                    name = "PuddleCube" + i,
                    dimension = TextureDimension.Cube,
                    useMipMap = false,
                    filterMode = FilterMode.Bilinear
                };
                cubes[i].Create();
            }

            var go = new GameObject("PuddleProbe");
            go.transform.SetParent(transform, false);
            probe = go.AddComponent<Camera>();
            probe.enabled = false;
            probe.stereoTargetEye = StereoTargetEyeMask.None;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = farPlane;
            probe.allowMSAA = false;
            probe.useOcclusionCulling = false;
            probe.clearFlags = CameraClearFlags.Skybox;
            probe.cullingMask &= ~LayerMask.GetMask("UI");
            var data = probe.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.On;
            data.allowXRRendering = false;
        }
    }
}

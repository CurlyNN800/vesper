using UnityEngine;
using UnityEngine.UI;

namespace Vesper.Debugging
{
    public class FpsOverlay : MonoBehaviour
    {
        private const float Window = 0.5f;

        private static readonly Vector3 Offset = new Vector3(-0.2f, -0.24f, 0.9f);

        private Canvas canvas;
        private Text label;
        private Material material;
        private float time;
        private int frames;
        private float worst;

        public static FpsOverlay Instance { get; private set; }

        public bool Shown => canvas != null && canvas.gameObject.activeInHierarchy;

        public string Line => label != null ? label.text : "";

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (material != null)
                Destroy(material);
        }

        private void Update()
        {
            if (!FpsSettings.Visible)
            {
                if (canvas != null && canvas.gameObject.activeSelf)
                    canvas.gameObject.SetActive(false);
                time = 0f;
                frames = 0;
                worst = 0f;
                return;
            }

            var dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
                return;
            time += dt;
            frames++;
            worst = Mathf.Max(worst, dt);
            if (time < Window)
                return;
            if (Place())
                label.text = $"{frames / time:0} FPS  мин {1f / worst:0}  {time / frames * 1000f:0.0} мс";
            time = 0f;
            frames = 0;
            worst = 0f;
        }

        private bool Place()
        {
            var camera = Camera.main;
            if (camera == null)
                return false;
            if (canvas == null)
                Build(camera.transform);
            else if (canvas.transform.parent != camera.transform)
                canvas.transform.SetParent(camera.transform, false);
            if (!canvas.gameObject.activeSelf)
                canvas.gameObject.SetActive(true);
            return true;
        }

        private void Build(Transform head)
        {
            var go = new GameObject("FpsOverlay_Canvas", typeof(RectTransform));
            go.transform.SetParent(head, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(420f, 48f);
            rect.localScale = Vector3.one * 0.0006f;
            rect.localPosition = Offset;
            rect.localRotation = Quaternion.LookRotation(Offset);
            var child = new GameObject("Label", typeof(RectTransform));
            child.transform.SetParent(go.transform, false);
            ((RectTransform)child.transform).sizeDelta = rect.sizeDelta;
            label = child.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 32;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = new Color(0.75f, 1f, 0.75f);
            label.raycastTarget = false;
            var shader = Shader.Find("Vesper/Overlay");
            if (shader == null)
                return;
            if (material == null)
            {
                material = new Material(shader) { renderQueue = 4006 };
                material.SetColor("_Color", Color.white);
                material.SetFloat("_UseAlpha", 1f);
            }

            label.material = material;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
                return;
            var go = new GameObject("FpsOverlay");
            DontDestroyOnLoad(go);
            go.AddComponent<FpsOverlay>();
        }
    }
}

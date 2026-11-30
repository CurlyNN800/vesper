using System;
using UnityEngine;
using UnityEngine.UI;

namespace Vesper.UI
{
    public class FpsOverlay : MonoBehaviour
    {
        private const string PrefsKey = "Vesper.FpsOverlay";

        [SerializeField, Min(0.1f)] private float refresh = 0.5f;
        [SerializeField] private Vector3 offset = new Vector3(-0.14f, 0.11f, 0.7f);
        [SerializeField, Min(0.0001f)] private float scale = 0.0005f;
        [SerializeField] private Vector2 size = new Vector2(420f, 56f);

        private static bool? visible;
        private static FpsOverlay instance;

        private Camera target;
        private GameObject panel;
        private Text text;
        private Font font;
        private Material backMaterial;
        private Material textMaterial;
        private int frames;
        private float elapsed;
        private float worst;

        public static float Fps { get; private set; }

        public static float WorstFrameMs { get; private set; }

        public static event Action<bool> Changed;

        public static bool Visible
        {
            get
            {
                visible ??= PlayerPrefs.GetInt(PrefsKey, 0) == 1;
                return visible.Value;
            }
            set
            {
                if (Visible == value)
                    return;
                visible = value;
                PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(value);
            }
        }

        public static string Label => $"Счётчик FPS: {(Visible ? "вкл" : "выкл")}";

        public static void Toggle() => Visible = !Visible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null)
                return;
            var go = new GameObject("FpsOverlay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FpsOverlay>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            visible = null;
            instance = null;
            Changed = null;
            Fps = 0f;
            WorstFrameMs = 0f;
        }

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
            if (panel != null)
                Destroy(panel);
            if (backMaterial != null)
                Destroy(backMaterial);
            if (textMaterial != null)
                Destroy(textMaterial);
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            frames++;
            elapsed += dt;
            worst = Mathf.Max(worst, dt);
            if (elapsed >= refresh)
            {
                Fps = frames / elapsed;
                WorstFrameMs = worst * 1000f;
                frames = 0;
                elapsed = 0f;
                worst = 0f;
                if (text != null)
                {
                    text.text = $"{Fps:0} FPS   {1000f / Mathf.Max(Fps, 0.01f):0.0} мс   пик {WorstFrameMs:0} мс";
                    text.color = Fps >= 70f ? new Color(0.6f, 1f, 0.6f) : Fps >= 55f ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.4f, 0.35f);
                }
            }

            if (!Visible)
            {
                if (panel != null && panel.activeSelf)
                    panel.SetActive(false);
                return;
            }

            var camera = Camera.main;
            if (camera == null)
                return;
            if (panel == null || target != camera)
                Build(camera);
            if (!panel.activeSelf)
                panel.SetActive(true);
        }

        private void Build(Camera camera)
        {
            if (panel != null)
                Destroy(panel);
            target = camera;
            panel = new GameObject("FpsOverlay_Canvas", typeof(RectTransform));
            panel.transform.SetParent(camera.transform, false);
            panel.transform.localPosition = offset;
            panel.transform.localRotation = Quaternion.identity;
            panel.transform.localScale = Vector3.one * scale;
            var canvas = panel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            ((RectTransform)panel.transform).sizeDelta = size;

            var backGo = new GameObject("Back", typeof(RectTransform));
            backGo.transform.SetParent(panel.transform, false);
            ((RectTransform)backGo.transform).sizeDelta = size;
            var back = backGo.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0.55f);
            back.raycastTarget = false;

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(panel.transform, false);
            ((RectTransform)textGo.transform).sizeDelta = size;
            text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = 32;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            text.color = Color.white;
            text.text = Fps > 0f ? $"{Fps:0} FPS" : "FPS";

            if (backMaterial == null)
            {
                var shader = Shader.Find("Vesper/Overlay");
                if (shader == null)
                    return;
                backMaterial = OverlayMaterial(shader, false, 4010);
                textMaterial = OverlayMaterial(shader, true, 4011);
            }

            back.material = backMaterial;
            text.material = textMaterial;
        }

        private static Material OverlayMaterial(Shader shader, bool alpha, int queue)
        {
            var material = new Material(shader) { renderQueue = queue };
            material.SetColor("_Color", Color.white);
            material.SetFloat("_UseAlpha", alpha ? 1f : 0f);
            return material;
        }
    }
}

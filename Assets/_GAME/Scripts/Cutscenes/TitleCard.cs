using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vesper.Cutscenes
{
    public class TitleCard : MonoBehaviour
    {
        private const float BloodWidth = 0.24f;
        private const float BloodWriteShare = 0.62f;
        private const float BloodBleedSeconds = 6f;
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");

        private static TitleCard instance;

        private Material shellMaterial;
        private Material textMaterial;
        private TextMesh text;
        private MeshRenderer textRenderer;
        private Font font;
        private Material dripMaterial;
        private readonly List<Transform> drips = new List<Transform>();
        private readonly List<Vector3> dripShape = new List<Vector3>();
        private string full;
        private float writeSeconds;
        private float writeStart;
        private float bleedStart;
        private MeshRenderer bloodRenderer;
        private Material bloodMaterial;
        private bool blood;

        public static bool Visible => instance != null && instance.gameObject.activeSelf;
        public static string Text => instance != null && instance.text != null ? instance.text.text : null;

        public static void Show(string title, Material shell, Material textMaterial) => Show(title, shell, textMaterial, new Color(0.86f, 0.84f, 0.8f));

        public static void Show(string title, Material shell, Material textMaterial, Color color) => Show(title, shell, textMaterial, color, 0f);

        public static void Show(string title, Material shell, Material textMaterial, Color color, float writeSeconds)
        {
            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogWarning("[TitleCard] Нет Camera.main — титр не показан.");
                return;
            }

            if (instance == null)
                instance = Create(shell, textMaterial);
            instance.Attach(camera.transform);
            instance.ClearDrips();
            instance.full = title;
            instance.writeSeconds = writeSeconds;
            instance.writeStart = Time.unscaledTime;
            instance.text.text = writeSeconds > 0f ? string.Empty : title;
            instance.text.color = color;
            instance.text.gameObject.SetActive(true);
            instance.gameObject.SetActive(true);
            instance.blood = writeSeconds > 0f && string.Equals(title, "vesper", System.StringComparison.OrdinalIgnoreCase) && instance.EnsureBlood();
            if (instance.blood)
            {
                instance.text.text = title;
                instance.text.gameObject.SetActive(false);
                instance.bloodMaterial.SetFloat(ProgressId, 0f);
            }

            if (instance.bloodRenderer != null)
                instance.bloodRenderer.gameObject.SetActive(instance.blood);
            instance.SyncTexture();
        }

        public static void Hide()
        {
            if (instance != null)
                instance.gameObject.SetActive(false);
        }

        public static void HideText()
        {
            if (instance != null && instance.text != null)
                instance.text.gameObject.SetActive(false);
            if (instance != null && instance.bloodRenderer != null)
                instance.bloodRenderer.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (blood)
            {
                AnimateBlood();
                return;
            }

            if (writeSeconds <= 0f || string.IsNullOrEmpty(full))
                return;
            if (text.text == full)
            {
                if (drips.Count == 0)
                    CreateDrips();
                GrowDrips();
                return;
            }

            var progress = (Time.unscaledTime - writeStart) / writeSeconds;
            var count = Mathf.Clamp(Mathf.FloorToInt(progress * full.Length) + 1, 1, full.Length);
            if (text.text.Length != count)
                text.text = full.Substring(0, count);
        }

        private void AnimateBlood()
        {
            var elapsed = Time.unscaledTime - writeStart;
            var progress = elapsed < writeSeconds
                ? BloodWriteShare * elapsed / writeSeconds
                : BloodWriteShare + (1f - BloodWriteShare) * Mathf.Clamp01((elapsed - writeSeconds) / BloodBleedSeconds);
            bloodMaterial.SetFloat(ProgressId, progress);
        }

        private bool EnsureBlood()
        {
            if (bloodRenderer != null)
                return true;

            var color = Resources.Load<Texture2D>("Title/Vesper_Blood");
            var timing = Resources.Load<Texture2D>("Title/Vesper_Blood_Time");
            var shader = Shader.Find("Vesper/OverlayBlood");
            if (color == null || timing == null || shader == null)
            {
                Debug.LogWarning("[TitleCard] Нет текстур или шейдера кровавого титра в Resources/Title — показан обычный текст.", this);
                return false;
            }

            bloodMaterial = new Material(shader) { renderQueue = 4001 };
            bloodMaterial.SetTexture("_MainTex", color);
            bloodMaterial.SetTexture("_TimeTex", timing);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "BloodTitle";
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            quad.transform.localScale = new Vector3(BloodWidth, BloodWidth * color.height / color.width, 1f);
            bloodRenderer = quad.GetComponent<MeshRenderer>();
            bloodRenderer.sharedMaterial = bloodMaterial;
            bloodRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bloodRenderer.receiveShadows = false;
            return true;
        }

        private void CreateDrips()
        {
            if (shellMaterial == null)
                return;
            if (dripMaterial == null)
                dripMaterial = new Material(shellMaterial) { renderQueue = 4001 };
            dripMaterial.SetColor("_Color", text.color);
            var bounds = textRenderer.localBounds;
            var width = bounds.size.x > 1e-4f ? bounds.size.x : 0.1f;
            var height = bounds.size.y > 1e-4f ? bounds.size.y : 0.03f;
            var minX = bounds.size.x > 1e-4f ? bounds.min.x : -width * 0.5f;
            var minY = bounds.size.y > 1e-4f ? bounds.min.y : -height * 0.5f;
            var count = Mathf.Clamp(full.Length + 1, 3, 9);
            for (var i = 0; i < count; i++)
            {
                var drip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(drip.GetComponent<Collider>());
                drip.name = "Drip";
                drip.transform.SetParent(text.transform, false);
                var x = minX + width * Mathf.Clamp01((i + 0.5f) / count + Random.Range(-0.04f, 0.04f));
                var top = minY + height * Random.Range(0.12f, 0.3f);
                var renderer = drip.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = dripMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                drips.Add(drip.transform);
                dripShape.Add(new Vector3(x, top, height * Random.Range(0.25f, 1.1f)));
                drip.transform.localScale = Vector3.zero;
            }

            bleedStart = Time.unscaledTime;
        }

        private void GrowDrips()
        {
            for (var i = 0; i < drips.Count; i++)
            {
                if (drips[i] == null)
                    continue;
                var shape = dripShape[i];
                var seconds = 2.5f + (i * 0.37f % 1f) * 3.5f;
                var length = shape.z * Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - bleedStart) / seconds);
                var thickness = Mathf.Max(shape.z * 0.06f, 0.0006f);
                drips[i].localScale = new Vector3(thickness, Mathf.Max(length, 1e-5f), 0.0002f);
                drips[i].localPosition = new Vector3(shape.x, shape.y - length * 0.5f, 0f);
            }
        }

        private void ClearDrips()
        {
            foreach (var drip in drips)
            {
                if (drip != null)
                    Destroy(drip.gameObject);
            }

            drips.Clear();
            dripShape.Clear();
        }

        private static TitleCard Create(Material shellSource, Material textSource)
        {
            var go = new GameObject("TitleCard");
            var card = go.AddComponent<TitleCard>();
            card.shellMaterial = shellSource != null ? new Material(shellSource) : null;
            card.textMaterial = textSource != null ? new Material(textSource) : null;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.name = "Shell";
            sphere.transform.SetParent(go.transform, false);
            sphere.transform.localScale = Vector3.one * 0.6f;
            var sphereRenderer = sphere.GetComponent<MeshRenderer>();
            sphereRenderer.sharedMaterial = card.shellMaterial;
            sphereRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sphereRenderer.receiveShadows = false;

            var label = new GameObject("Title");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            card.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            card.text = label.AddComponent<TextMesh>();
            card.text.font = card.font;
            card.text.fontSize = 96;
            card.text.characterSize = 0.0028f;
            card.text.anchor = TextAnchor.MiddleCenter;
            card.text.alignment = TextAlignment.Center;
            card.text.color = new Color(0.86f, 0.84f, 0.8f);
            card.textRenderer = label.GetComponent<MeshRenderer>();
            card.textRenderer.sharedMaterial = card.textMaterial;
            card.textRenderer.shadowCastingMode = ShadowCastingMode.Off;
            Font.textureRebuilt += card.OnFontRebuilt;
            return card;
        }

        private void Attach(Transform camera)
        {
            transform.SetParent(camera, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        private void OnFontRebuilt(Font rebuilt)
        {
            if (rebuilt == font)
                SyncTexture();
        }

        private void SyncTexture()
        {
            if (textMaterial != null && font != null && font.material != null)
                textMaterial.SetTexture("_MainTex", font.material.mainTexture);
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            if (instance == this)
                instance = null;
            if (shellMaterial != null)
                Destroy(shellMaterial);
            if (textMaterial != null)
                Destroy(textMaterial);
            if (dripMaterial != null)
                Destroy(dripMaterial);
            if (bloodMaterial != null)
                Destroy(bloodMaterial);
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace Vesper.Cutscenes
{
    public class TitleCard : MonoBehaviour
    {
        private static TitleCard instance;

        private Material shellMaterial;
        private Material textMaterial;
        private TextMesh text;
        private MeshRenderer textRenderer;
        private Font font;

        public static bool Visible => instance != null && instance.gameObject.activeSelf;
        public static string Text => instance != null && instance.text != null ? instance.text.text : null;

        public static void Show(string title, Material shell, Material textMaterial) => Show(title, shell, textMaterial, new Color(0.86f, 0.84f, 0.8f));

        public static void Show(string title, Material shell, Material textMaterial, Color color)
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
            instance.text.text = title;
            instance.text.color = color;
            instance.gameObject.SetActive(true);
            instance.SyncTexture();
        }

        public static void Hide()
        {
            if (instance != null)
                instance.gameObject.SetActive(false);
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
        }
    }
}

using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vesper.Cutscenes
{
    public class SubtitleCard : MonoBehaviour
    {
        private const float Distance = 1.5f;
        private const float Drop = 0.32f;
        private const float CharacterSize = 0.0085f;
        private const int FontSize = 64;
        private const int LineLength = 34;
        private const int PanelQueue = 4005;
        private const int TextQueue = 4006;
        private static readonly Vector2 Padding = new Vector2(0.07f, 0.045f);

        private static SubtitleCard instance;

        private TextMesh text;
        private MeshRenderer textRenderer;
        private Transform panel;
        private Material textMaterial;
        private Material panelMaterial;
        private Font font;
        private float hideAt;

        public static int Shown { get; private set; }
        public static bool Visible => instance != null && instance.gameObject.activeSelf;
        public static string Current => Visible ? instance.text.text : null;

        public static void Show(string line, float seconds)
        {
            var camera = Camera.main;
            if (camera == null || string.IsNullOrEmpty(line))
                return;
            if (instance == null)
                instance = Create();
            if (instance == null)
                return;

            var t = instance.transform;
            t.SetParent(camera.transform, false);
            t.localPosition = new Vector3(0f, -Drop, Distance);
            t.localRotation = Quaternion.identity;
            instance.text.text = Wrap(line);
            instance.hideAt = Time.time + seconds;
            instance.gameObject.SetActive(true);
            instance.SyncTexture();
            Shown++;
        }

        [Serializable]
        private sealed class TimedLine
        {
            public float time;
            public string text;
        }

        [Serializable]
        private sealed class VoiceTrack
        {
            public string id;
            public TimedLine[] lines;
        }

        [Serializable]
        private sealed class VoiceIndex
        {
            public VoiceTrack[] tracks;
        }

        private static VoiceIndex voiceIndex;

        public static Coroutine PlayTimed(MonoBehaviour owner, string id, string fallback, float duration)
        {
            if (voiceIndex == null)
            {
                var asset = Resources.Load<TextAsset>("VoiceSubtitles");
                if (asset != null)
                    voiceIndex = JsonUtility.FromJson<VoiceIndex>(asset.text);
            }

            var track = voiceIndex?.tracks == null ? null : Array.Find(voiceIndex.tracks, entry => entry.id == id);
            if (track?.lines == null || track.lines.Length == 0)
            {
                Show(fallback, duration);
                return null;
            }

            return owner.StartCoroutine(ShowTimed(track.lines, duration));
        }

        private static IEnumerator ShowTimed(TimedLine[] lines, float duration)
        {
            var start = Time.time;
            for (var i = 0; i < lines.Length && lines[i].time < duration; i++)
            {
                var line = lines[i];
                while (Time.time - start < line.time)
                    yield return null;
                var end = i + 1 == lines.Length ? duration : Mathf.Min(duration, lines[i + 1].time);
                Show(line.text, Mathf.Max(.1f, end - (Time.time - start)));
            }
        }

        public static void Hide()
        {
            if (instance != null)
                instance.gameObject.SetActive(false);
        }

        private static string Wrap(string line)
        {
            var result = new StringBuilder();
            var length = 0;
            foreach (var word in line.Split(' '))
            {
                if (length > 0 && length + word.Length + 1 > LineLength)
                {
                    result.Append('\n');
                    length = 0;
                }
                else if (length > 0)
                {
                    result.Append(' ');
                    length++;
                }

                result.Append(word);
                length += word.Length;
            }

            return result.ToString();
        }

        private static SubtitleCard Create()
        {
            var shader = Shader.Find("Vesper/Overlay");
            if (shader == null)
            {
                Debug.LogWarning("[Subtitles] Нет шейдера Vesper/Overlay — субтитры не показаны.");
                return null;
            }

            var go = new GameObject("SubtitleCard");
            var card = go.AddComponent<SubtitleCard>();

            card.panelMaterial = new Material(shader) { renderQueue = PanelQueue };
            card.panelMaterial.SetColor("_Color", new Color(0f, 0f, 0f, 0.6f));
            card.panelMaterial.SetFloat("_UseAlpha", 0f);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "Panel";
            quad.transform.SetParent(go.transform, false);
            card.panel = quad.transform;
            var panelRenderer = quad.GetComponent<MeshRenderer>();
            panelRenderer.sharedMaterial = card.panelMaterial;
            panelRenderer.shadowCastingMode = ShadowCastingMode.Off;
            panelRenderer.receiveShadows = false;

            card.textMaterial = new Material(shader) { renderQueue = TextQueue };
            card.textMaterial.SetColor("_Color", Color.white);
            card.textMaterial.SetFloat("_UseAlpha", 1f);
            var label = new GameObject("Text");
            label.transform.SetParent(go.transform, false);
            card.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            card.text = label.AddComponent<TextMesh>();
            card.text.font = card.font;
            card.text.fontSize = FontSize;
            card.text.characterSize = CharacterSize;
            card.text.anchor = TextAnchor.MiddleCenter;
            card.text.alignment = TextAlignment.Center;
            card.text.color = new Color(0.95f, 0.93f, 0.88f);
            card.textRenderer = label.GetComponent<MeshRenderer>();
            card.textRenderer.sharedMaterial = card.textMaterial;
            card.textRenderer.shadowCastingMode = ShadowCastingMode.Off;
            card.textRenderer.receiveShadows = false;
            Font.textureRebuilt += card.OnFontRebuilt;
            return card;
        }

        private void Update()
        {
            if (Time.time >= hideAt)
                gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            var size = textRenderer.localBounds.size;
            panel.localScale = new Vector3(size.x + Padding.x * 2f, size.y + Padding.y * 2f, 1f);
        }

        private void OnFontRebuilt(Font rebuilt)
        {
            if (rebuilt == font)
                SyncTexture();
        }

        private void SyncTexture()
        {
            if (font != null && font.material != null)
                textMaterial.SetTexture("_MainTex", font.material.mainTexture);
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            if (instance == this)
                instance = null;
            if (textMaterial != null)
                Destroy(textMaterial);
            if (panelMaterial != null)
                Destroy(panelMaterial);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Shown = 0;
    }
}

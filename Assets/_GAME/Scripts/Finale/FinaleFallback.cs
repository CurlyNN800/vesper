using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Vesper.Cutscenes;
using Vesper.UI;

namespace Vesper.Finale
{
    public class FinaleFallback : MonoBehaviour
    {
        [Tooltip("Пауза после включения передатчика до начала засветки, с")]
        [SerializeField, Min(0f)] private float delay = 4f;
        [Tooltip("Сколько свет заливает всё, с")]
        [SerializeField, Min(0.1f)] private float flood = 6f;
        [Tooltip("Сколько держится белый экран, с")]
        [SerializeField, Min(0f)] private float hold = 2f;
        [SerializeField] private Color floodColor = new Color(1f, 0.98f, 0.92f, 1f);

        private Coroutine routine;
        private GameObject sphere;
        private Material material;

        public static FinaleFallback Instance { get; private set; }

        public bool Running => routine != null;
        public float Flood { get; private set; }

        private void Awake() => Instance = this;

        private void OnEnable()
        {
            FinaleEvents.FinaleStarted += OnFinaleStarted;
            GameFlow.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            FinaleEvents.FinaleStarted -= OnFinaleStarted;
            GameFlow.StateChanged -= OnStateChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Clear();
        }

        private void OnFinaleStarted()
        {
            var cutscenes = CutscenePlayer.Instance;
            if (cutscenes != null && !cutscenes.IsDisabled("Finale"))
                return;
            if (routine == null)
                routine = StartCoroutine(Routine());
        }

        private void OnStateChanged(GameFlow.State state)
        {
            if (state == GameFlow.State.Playing)
                return;
            if (routine != null)
                StopCoroutine(routine);
            routine = null;
            Clear();
        }

        private IEnumerator Routine()
        {
            Debug.Log("[Finale] Заглушка финала: засветка, затем «Конец» (видео автора позже)", this);
            yield return new WaitForSeconds(delay);
            Build();
            for (var t = 0f; t < flood; t += Time.deltaTime)
            {
                Set(Mathf.SmoothStep(0f, 1f, t / flood));
                yield return null;
            }

            Set(1f);
            yield return new WaitForSeconds(hold);
            routine = null;
            FinaleEvents.RaiseEnded();
        }

        private void Build()
        {
            var camera = Camera.main;
            var shader = Shader.Find("Vesper/Overlay");
            if (camera == null || shader == null)
                return;
            material = new Material(shader) { renderQueue = 4001 };
            material.SetFloat("_UseAlpha", 0f);
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "FinaleLight";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(camera.transform, false);
            sphere.transform.localScale = Vector3.one * 0.6f;
            var renderer = sphere.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Set(0f);
        }

        private void Set(float value)
        {
            Flood = value;
            if (material == null)
                return;
            var c = floodColor;
            c.a = value;
            material.SetColor("_Color", c);
        }

        private void Clear()
        {
            if (sphere != null)
                Destroy(sphere);
            if (material != null)
                Destroy(material);
            sphere = null;
            material = null;
        }
    }
}

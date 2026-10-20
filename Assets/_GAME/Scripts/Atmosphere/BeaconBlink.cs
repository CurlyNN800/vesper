using UnityEngine;

namespace Vesper.Atmosphere
{
    public class BeaconBlink : MonoBehaviour
    {
        [SerializeField] private Renderer glow;
        [SerializeField] private Light beaconLight;
        [SerializeField, ColorUsage(false, true)] private Color glowColor = new Color(12f, 0.6f, 0.4f);
        [Tooltip("Полный цикл мигания, с")]
        [SerializeField, Min(0.2f)] private float period = 2.4f;
        [Tooltip("Доля цикла, когда огонь горит")]
        [SerializeField, Range(0.05f, 0.95f)] private float onFraction = 0.35f;
        [SerializeField, Range(0f, 1f)] private float minLevel = 0.04f;
        [SerializeField] private Renderer halo;
        [SerializeField, ColorUsage(false, true)] private Color haloColor = new Color(6f, 0.35f, 0.2f);

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock block;
        private float baseIntensity;

        public void Setup(Renderer glowRenderer, Light light, Color color, Renderer haloRenderer = null, Color haloTint = default)
        {
            glow = glowRenderer;
            beaconLight = light;
            glowColor = color;
            halo = haloRenderer;
            if (haloRenderer != null)
                haloColor = haloTint;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            baseIntensity = beaconLight != null ? beaconLight.intensity : 1f;
        }

        private void Update()
        {
            var phase = Mathf.Repeat(Time.time / period, 1f);
            var level = phase < onFraction ? Mathf.Sin(phase / onFraction * Mathf.PI) : 0f;
            level = Mathf.Lerp(minLevel, 1f, level);

            if (beaconLight != null)
                beaconLight.intensity = baseIntensity * level;
            if (glow != null)
            {
                glow.GetPropertyBlock(block);
                block.SetColor(EmissionId, glowColor * level);
                glow.SetPropertyBlock(block);
            }

            if (halo != null)
            {
                halo.GetPropertyBlock(block);
                block.SetColor(ColorId, haloColor * level);
                halo.SetPropertyBlock(block);
            }
        }
    }
}

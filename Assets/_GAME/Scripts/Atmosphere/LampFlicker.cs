using UnityEngine;

namespace Vesper.Atmosphere
{
    public class LampFlicker : MonoBehaviour
    {
        [SerializeField] private Light lampLight;
        [SerializeField] private Renderer glow;
        [SerializeField, ColorUsage(false, true)] private Color glowColor = new Color(2f, 1.6f, 1.1f);
        [SerializeField, Min(0f)] private float activeDistance = 45f;
        [SerializeField, Range(0f, 1f)] private float dropChance = 0.08f;
        [SerializeField] private int seed;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock block;
        private float baseIntensity;
        private float level = 1f;
        private float targetLevel = 1f;
        private float nextChange;
        private float nextDistanceCheck;
        private bool near;
        private System.Random random;

        public Renderer Glow => glow;

        public void Setup(Light light, Renderer glowRenderer, Color color, int randomSeed)
        {
            lampLight = light;
            glow = glowRenderer;
            glowColor = color;
            seed = randomSeed;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            baseIntensity = lampLight != null ? lampLight.intensity : 1f;
            random = new System.Random(seed);
        }

        private void Update()
        {
            var now = Time.time;
            if (now >= nextDistanceCheck)
            {
                nextDistanceCheck = now + 0.5f;
                var camera = Camera.main;
                near = camera != null && (camera.transform.position - transform.position).sqrMagnitude < activeDistance * activeDistance;
            }

            if (!near)
                return;

            if (now >= nextChange)
            {
                var roll = (float)random.NextDouble();
                if (roll < dropChance)
                {
                    targetLevel = (float)random.NextDouble() * 0.15f;
                    nextChange = now + 0.05f + (float)random.NextDouble() * 0.25f;
                }
                else
                {
                    targetLevel = 0.75f + (float)random.NextDouble() * 0.25f;
                    nextChange = now + 0.04f + (float)random.NextDouble() * 0.6f;
                }
            }

            level = Mathf.MoveTowards(level, targetLevel, Time.deltaTime * 12f);
            if (lampLight != null)
                lampLight.intensity = baseIntensity * level;
            if (glow != null)
            {
                glow.GetPropertyBlock(block);
                block.SetColor(EmissionId, glowColor * level);
                glow.SetPropertyBlock(block);
            }
        }
    }
}

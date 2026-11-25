using System;
using UnityEngine;

namespace Vesper.Visuals
{
    [DefaultExecutionOrder(500)]
    public class AirParticles : MonoBehaviour
    {
        public const string MaterialPath = "Visuals/AirParticle";

        [Serializable]
        public struct Air
        {
            public string scene;
            [Min(0)] public int count;
            public Vector2 size;
            public Color color;
            public Vector3 drift;
            [Min(0f)] public float turbulence;
        }

        [SerializeField] private Vector3 box = new Vector3(16f, 7f, 16f);
        [SerializeField] private Air[] airs =
        {
            new Air { scene = "Forest", count = 260, size = new Vector2(0.012f, 0.035f), color = new Color(0.55f, 0.52f, 0.5f, 0.55f), drift = new Vector3(0.25f, -0.28f, 0.1f), turbulence = 0.35f },
            new Air { scene = "Metro", count = 340, size = new Vector2(0.006f, 0.016f), color = new Color(0.8f, 0.76f, 0.68f, 0.5f), drift = new Vector3(0.04f, -0.03f, 0.05f), turbulence = 0.12f },
            new Air { scene = "Base", count = 240, size = new Vector2(0.01f, 0.028f), color = new Color(0.6f, 0.56f, 0.52f, 0.5f), drift = new Vector3(0.5f, -0.16f, 0.2f), turbulence = 0.3f }
        };

        private ParticleSystem system;
        private ParticleSystem.Particle[] particles = Array.Empty<ParticleSystem.Particle>();
        private Vector3[] velocities = Array.Empty<Vector3>();
        private byte[] alphas = Array.Empty<byte>();
        private Air current;
        private string scene;
        private bool failed;
        private Vector3 lastEye;
        private bool hasEye;

        private const float TeleportDistance = 12f;
        private const float EdgeFade = 0.2f;

        public static AirParticles Instance { get; private set; }

        public int Alive { get; private set; }
        public string CurrentScene => scene;

        public Vector3 RelativeOf(int index) => particles[index].position - lastEye;

        private void Awake() => Instance = this;

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void LateUpdate()
        {
            var eye = Camera.main;
            if (eye == null || failed)
                return;

            var active = ActiveLocation.Name;
            if (!GraphicsQuality.On(GraphicsQuality.Feature.Particles))
            {
                Clear();
                return;
            }

            if (active != scene)
                Switch(active, eye.transform.position);
            if (Alive == 0)
                return;
            Move(eye.transform.position, Time.deltaTime);
        }

        private void Clear()
        {
            if (Alive > 0 && system != null)
                system.Clear();
            Alive = 0;
            scene = null;
            hasEye = false;
        }

        private void Build()
        {
            var material = Resources.Load<Material>(MaterialPath);
            if (material == null)
            {
                Debug.LogWarning($"[Visuals] Нет материала Resources/{MaterialPath}: пыли не будет.", this);
                failed = true;
                return;
            }

            var go = new GameObject("AirParticles");
            go.transform.SetParent(transform, false);
            system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1e6f;
            main.startSpeed = 0f;
            main.maxParticles = 1024;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.alignment = ParticleSystemRenderSpace.Facing;
            renderer.allowRoll = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Switch(string next, Vector3 eye)
        {
            var found = false;
            foreach (var air in airs)
            {
                if (air.scene != next)
                    continue;
                current = air;
                found = true;
            }

            if (!found)
            {
                Clear();
                return;
            }

            if (system == null)
                Build();
            if (failed)
                return;
            scene = next;
            Alive = current.count;
            particles = new ParticleSystem.Particle[Alive];
            velocities = new Vector3[Alive];
            alphas = new byte[Alive];
            var random = new System.Random(7);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            for (var i = 0; i < Alive; i++)
            {
                particles[i] = new ParticleSystem.Particle
                {
                    position = eye + new Vector3(Next(-0.5f, 0.5f) * box.x, Next(-0.5f, 0.5f) * box.y, Next(-0.5f, 0.5f) * box.z),
                    startSize = Next(current.size.x, current.size.y),
                    startColor = current.color * new Color(1f, 1f, 1f, Next(0.4f, 1f)),
                    startLifetime = 1e6f,
                    remainingLifetime = 1e6f
                };
                alphas[i] = particles[i].startColor.a;
                velocities[i] = new Vector3(Next(-1f, 1f), Next(-0.6f, 0.6f), Next(-1f, 1f));
            }

            system.Play();
            system.SetParticles(particles, Alive);
        }

        private void Move(Vector3 eye, float dt)
        {
            var t = Time.time;
            var jump = eye - lastEye;
            if (!hasEye || jump.sqrMagnitude < TeleportDistance * TeleportDistance)
                jump = Vector3.zero;
            lastEye = eye;
            hasEye = true;
            for (var i = 0; i < Alive; i++)
            {
                var v = velocities[i];
                var p = particles[i].position + jump;
                p += (current.drift + v * (current.turbulence * (0.6f + 0.4f * Mathf.Sin(t * 0.8f + i)))) * dt;
                var local = p - eye;
                local.x = Wrap(local.x, box.x);
                local.y = Wrap(local.y, box.y);
                local.z = Wrap(local.z, box.z);
                particles[i].position = eye + local;
                var color = particles[i].startColor;
                color.a = (byte)(alphas[i] * Mathf.Clamp01((0.5f - Mathf.Abs(local.y) / box.y) / EdgeFade));
                particles[i].startColor = color;
                particles[i].remainingLifetime = 1e6f;
            }

            system.SetParticles(particles, Alive);
        }

        private static float Wrap(float value, float size) => Mathf.Repeat(value + size * 0.5f, size) - size * 0.5f;
    }
}

using UnityEngine;
using Vesper.Visuals;

namespace Vesper.Enemies
{
    public class MutantFx : MonoBehaviour
    {
        private static MutantFx instance;

        private ParticleSystem blood;
        private ParticleSystem ash;
        private Material material;

        public static int HitBursts { get; private set; }
        public static int DeathBursts { get; private set; }
        public static int Alive => instance != null ? instance.blood.particleCount + instance.ash.particleCount : 0;

        public static void Hit(Vector3 point, Vector3 direction, float strength)
        {
            HitBursts++;
            if (!GraphicsQuality.On(GraphicsQuality.Feature.Particles))
                return;
            Ensure().Burst(instance.blood, point, direction, Mathf.RoundToInt(Mathf.Lerp(6f, 16f, strength)));
        }

        public static void Death(Vector3 point, Vector3 direction)
        {
            DeathBursts++;
            if (!GraphicsQuality.On(GraphicsQuality.Feature.Particles))
                return;
            Ensure().Burst(instance.blood, point, direction, 26);
            instance.Burst(instance.ash, point, Vector3.up, 34);
        }

        private static MutantFx Ensure()
        {
            if (instance != null)
                return instance;
            instance = new GameObject("MutantFx").AddComponent<MutantFx>();
            instance.Build();
            return instance;
        }

        private void Build()
        {
            material = Resources.Load<Material>("Visuals/MutantFx");
            blood = System("Blood", new Color(0.22f, 0.01f, 0.01f, 0.95f), new Vector2(0.03f, 0.09f), new Vector2(1.5f, 4.5f), new Vector2(0.25f, 0.6f), 1.4f, 22f);
            ash = System("Ash", new Color(0.09f, 0.075f, 0.07f, 0.55f), new Vector2(0.12f, 0.4f), new Vector2(0.2f, 1.1f), new Vector2(0.9f, 2.2f), -0.04f, 70f);
        }

        private ParticleSystem System(string childName, Color color, Vector2 size, Vector2 speed, Vector2 life, float gravity, float angle)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = color;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.maxParticles = 240;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.12f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.alignment = ParticleSystemRenderSpace.Facing;
            renderer.allowRoll = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private void Burst(ParticleSystem ps, Vector3 point, Vector3 direction, int count)
        {
            ps.transform.position = point;
            ps.transform.rotation = direction.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(direction) : Quaternion.LookRotation(Vector3.up);
            ps.Emit(count);
        }

        private void LateUpdate()
        {
            if (GraphicsQuality.On(GraphicsQuality.Feature.Particles) || Alive == 0)
                return;
            blood.Clear();
            ash.Clear();
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            HitBursts = 0;
            DeathBursts = 0;
        }
    }
}

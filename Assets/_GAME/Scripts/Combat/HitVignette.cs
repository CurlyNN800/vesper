using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vesper.Combat
{
    public class HitVignette : MonoBehaviour
    {
        [SerializeField] private Color color = new Color(0.55f, 0.02f, 0.02f);
        [SerializeField, Range(0f, 1f)] private float intensity = 0.55f;
        [SerializeField, Min(0.01f)] private float attack = 0.05f;
        [SerializeField, Min(0.05f)] private float decay = 0.7f;
        [Tooltip("Постоянная виньетка при низком здоровье")]
        [SerializeField, Range(0f, 1f)] private float lowHealthWeight = 0.45f;

        private Volume volume;
        private VolumeProfile profile;
        private float pulse;
        private float rising;

        public float Weight => volume != null ? volume.weight : 0f;

        private void Awake()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "HitVignette_Profile";
            var vignette = profile.Add<Vignette>(true);
            vignette.color.Override(color);
            vignette.intensity.Override(intensity);
            vignette.smoothness.Override(0.85f);
            vignette.rounded.Override(true);
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.saturation.Override(-35f);
            adjust.colorFilter.Override(new Color(1f, 0.82f, 0.82f));

            var go = new GameObject("HitVignette_Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 900f;
            volume.sharedProfile = profile;
            volume.weight = 0f;
        }

        private void OnEnable() => PlayerHealth.PlayerHit += OnHit;

        private void OnDisable() => PlayerHealth.PlayerHit -= OnHit;

        private void OnDestroy()
        {
            if (profile != null)
                Destroy(profile);
        }

        private void OnHit(PlayerHitInfo info)
        {
            rising = Mathf.Max(rising, Mathf.Lerp(0.55f, 1f, info.strength));
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (rising > 0f)
            {
                pulse = Mathf.MoveTowards(pulse, rising, dt / attack);
                if (pulse >= rising - 1e-3f)
                    rising = 0f;
            }
            else
            {
                pulse = Mathf.MoveTowards(pulse, 0f, dt / decay);
            }

            var health = PlayerHealth.Instance;
            var low = health != null ? (1f - health.Health / health.MaxHealth) * lowHealthWeight : 0f;
            volume.weight = Mathf.Clamp01(Mathf.Max(pulse, low));
        }
    }
}

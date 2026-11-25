using UnityEngine;
using Vesper.Level;

namespace Vesper.Audio
{
    public class DraisineSounds : MonoBehaviour
    {
        public const string SquealId = "rail_squeal";
        public const string CreakId = "draisine_creak";
        public const string WindId = "wind_ride";

        private const float CurvatureSpan = 2f;
        private const float CurvatureInterval = 0.1f;
        private const float MaxRoughBoost = 0.4f;

        [Header("Визг колёс в повороте и при торможении")]
        [SerializeField, Range(0f, 1f)] private float squealVolume = 0.4f;
        [Tooltip("Скорость, с которой визг начинается, и скорость полного визга, м/с")]
        [SerializeField] private Vector2 squealSpeed = new Vector2(2f, 9f);
        [Tooltip("Кривизна пути (1/м), с которой визг начинается, и кривизна полного визга")]
        [SerializeField] private Vector2 squealCurvature = new Vector2(0.0006f, 0.0026f);
        [Tooltip("Доля визга от тормоза")]
        [SerializeField, Range(0f, 1f)] private float brakeSqueal = 0.75f;
        [SerializeField] private Vector2 brakeSpeed = new Vector2(0.6f, 5f);
        [SerializeField, Min(0.1f)] private float squealAttack = 1.6f;
        [SerializeField, Min(0.1f)] private float squealRelease = 2.5f;

        [Header("Скрип дрезины")]
        [SerializeField, Range(0f, 1f)] private float creakVolume = 0.3f;
        [Tooltip("Скрипов в секунду на тихом ходу и на полном")]
        [SerializeField] private Vector2 creakRate = new Vector2(0.1f, 0.6f);
        [SerializeField, Min(0.1f)] private float creakFullSpeed = 8f;
        [Tooltip("Не чаще, с")]
        [SerializeField, Min(0.1f)] private float creakGap = 0.8f;

        [Header("Ветер на ходу")]
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.35f;
        [SerializeField] private Vector2 windSpeed = new Vector2(2.5f, 12f);
        [Tooltip("Доля ветра в тоннеле")]
        [SerializeField, Range(0f, 1f)] private float windInTunnel = 0.3f;

        private Soundscape scape;
        private TunnelReverb reverb;
        private AudioSource squeal;
        private AudioSource creak;
        private AudioSource wind;
        private float nextCurvature;
        private float creakPhase;
        private float creakAt = 1f;
        private float lastCreak = -10f;

        public float Curvature { get; private set; }

        public float Squeal { get; private set; }

        public float SquealVolume => squeal != null ? squeal.volume : 0f;

        public float Wind { get; private set; }

        public float CreakRate { get; private set; }

        public int Creaks { get; private set; }

        private void Awake()
        {
            scape = GetComponent<Soundscape>();
            reverb = GetComponent<TunnelReverb>();
        }

        private void OnEnable() => DrivingEvents.LeverPushed += OnLever;

        private void OnDisable() => DrivingEvents.LeverPushed -= OnLever;

        private void Update()
        {
            var progress = scape != null ? scape.Progress : null;
            if (progress == null)
                return;
            var draisine = scape.Draisine;
            EnsureSources(draisine.transform);

            var speed = scape.Audible && !scape.OnFoot ? Mathf.Abs(progress.Speed) : 0f;
            UpdateSqueal(progress, draisine, speed);
            UpdateCreak(speed);
            UpdateWind(speed);
        }

        private void EnsureSources(Transform parent)
        {
            if (squeal == null)
                squeal = Soundscape.MakeLoop(SquealId, parent, 0.6f, 0.8f);
            if (wind == null)
                wind = Soundscape.MakeLoop(WindId, transform, 0f, 0f);
            if (creak != null)
                return;
            var go = new GameObject("Creak");
            go.transform.SetParent(parent, false);
            creak = go.AddComponent<AudioSource>();
            creak.playOnAwake = false;
            creak.spatialBlend = 0.8f;
            creak.rolloffMode = AudioRolloffMode.Linear;
            creak.minDistance = 2f;
            creak.maxDistance = 25f;
            creak.dopplerLevel = 0f;
            creak.spread = 40f;
        }

        private void UpdateSqueal(ITrackProgress progress, Component draisine, float speed)
        {
            if (Time.unscaledTime >= nextCurvature)
            {
                nextCurvature = Time.unscaledTime + CurvatureInterval;
                Curvature = SampleCurvature(scape.Layout, progress.GlobalDistance);
            }

            var brake = DrivingEvents.Brake;
            if (draisine is ITrackDrive drive)
                brake = Mathf.Max(brake, drive.BrakeAmount);
            var turning = Mathf.InverseLerp(squealSpeed.x, squealSpeed.y, speed) * Mathf.InverseLerp(squealCurvature.x, squealCurvature.y, Mathf.Abs(Curvature));
            var braking = brakeSqueal * brake * Mathf.InverseLerp(brakeSpeed.x, brakeSpeed.y, speed);
            var wanted = Mathf.Max(turning, braking);
            Squeal = Mathf.MoveTowards(Squeal, wanted, Time.unscaledDeltaTime * (wanted > Squeal ? squealAttack : squealRelease));
            if (squeal == null)
                return;
            var flutter = 0.65f + 0.35f * Mathf.PerlinNoise(Time.time * 0.9f, 17.3f);
            var pitch = Mathf.Lerp(0.82f, 1.08f, Mathf.Clamp01(speed / squealSpeed.y)) - (braking > turning ? 0.1f : 0f);
            squeal.pitch = Mathf.MoveTowards(squeal.pitch, pitch, Time.unscaledDeltaTime * 0.4f);
            Drive(squeal, Squeal * flutter * squealVolume * AudioManager.MasterVolume);
        }

        public static float SampleCurvature(LevelLayout layout, float distance)
        {
            if (layout == null)
                return 0f;
            var from = Mathf.Max(0f, distance - CurvatureSpan);
            var to = Mathf.Min(layout.TotalLength, distance + CurvatureSpan);
            if (to - from < 0.1f)
                return 0f;
            return Mathf.DeltaAngle(layout.EvaluateGlobal(from).yaw, layout.EvaluateGlobal(to).yaw) * Mathf.Deg2Rad / (to - from);
        }

        private void UpdateCreak(float speed)
        {
            if (speed < 0.2f)
            {
                CreakRate = 0f;
                return;
            }

            var surface = TrackSurface.Active;
            var rough = surface != null ? Mathf.Clamp01(surface.Tilt.roughness) : 0f;
            CreakRate = Mathf.Lerp(creakRate.x, creakRate.y, Mathf.Clamp01(speed / creakFullSpeed)) * (1f + rough * MaxRoughBoost);
            creakPhase += CreakRate * Time.deltaTime;
            if (creakPhase < creakAt)
                return;
            creakPhase = 0f;
            creakAt = Random.Range(0.7f, 1.3f);
            Creak(Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(speed / creakFullSpeed)));
        }

        private void OnLever(float impulse)
        {
            if (scape != null && scape.Audible)
                Creak(Mathf.Lerp(0.5f, 0.9f, Mathf.Clamp01(impulse)));
        }

        private void Creak(float scale)
        {
            if (creak == null || Time.time - lastCreak < creakGap || !AudioManager.Has(CreakId))
                return;
            lastCreak = Time.time;
            Creaks++;
            if (!creak.isPlaying)
                creak.transform.localPosition = new Vector3(Random.Range(-0.6f, 0.6f), 0.4f, Random.Range(-0.9f, 0.9f));
            creak.pitch = Random.Range(0.85f, 1.1f);
            creak.PlayOneShot(AudioManager.ClipFor(CreakId), creakVolume * scale * AudioManager.MasterVolume);
        }

        private void UpdateWind(float speed)
        {
            var k = Mathf.InverseLerp(windSpeed.x, windSpeed.y, speed);
            if (reverb != null)
                k *= Mathf.Lerp(1f, windInTunnel, reverb.Current.tunnel + reverb.Current.station);
            Wind = Mathf.MoveTowards(Wind, k, Time.unscaledDeltaTime * 0.8f);
            if (wind == null)
                return;
            wind.pitch = Mathf.Lerp(0.85f, 1.1f, Wind);
            Drive(wind, Wind * windVolume * AudioManager.MasterVolume);
        }

        private static void Drive(AudioSource source, float volume)
        {
            source.volume = volume;
            if (volume > 0.001f && !source.isPlaying)
                source.Play();
            else if (volume <= 0.001f && source.isPlaying)
                source.Pause();
        }
    }
}

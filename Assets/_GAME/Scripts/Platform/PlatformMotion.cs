using UnityEngine;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.UI;

namespace Vesper.Platform
{
    public class PlatformMotion : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour outputBehaviour;
        [SerializeField] private PlatformEmulatorKeyboard keyboard;

        [Header("Наклон пути")]
        [SerializeField, Range(0f, 2f)] private float trackScale = 1f;
        [Tooltip("Сглаживание, 1/с. 0 — без сглаживания")]
        [SerializeField, Min(0f)] private float smoothing = 4f;
        [Tooltip("Убирать наклон пути на экранах безопасности, меню и паузы")]
        [SerializeField] private bool levelWhenNotPlaying = true;
        [Tooltip("Убирать наклон пути, пока игрок пешком, во время провала, с белой вспышки финала и после него")]
        [SerializeField] private bool levelWhenIdle = true;

        [Header("Покачивание в катсценах (PlatformTilt)")]
        [SerializeField, Range(0f, 4f)] private float cueAmplitude = 2f;
        [SerializeField, Min(0.05f)] private float cueAttack = 0.6f;
        [SerializeField, Min(0.05f)] private float cueRelease = 1.6f;

        [Header("Тряска глухого часа")]
        [SerializeField, Range(0f, MaxTremor)] private float tremorAmplitude = 2f;
        [SerializeField, Min(0.05f)] private float tremorFrequency = 1.1f;
        [SerializeField, Min(0.05f)] private float tremorAttack = 1.5f;
        [SerializeField, Min(0.05f)] private float tremorRelease = 3f;

        private const float MaxTremor = 3f;

        private IPlatformOutput output;
        private Vector2 track;
        private DraisineDismount dismount;
        private bool finished;
        private float cueTime = float.PositiveInfinity;
        private Vector2 cueDirection;

        public bool Idle => finished || Failing || OnFoot;

        public float PeakTremor { get; private set; }

        public void ResetPeakTremor() => PeakTremor = 0f;

        private static bool Failing => PlayerHealth.Instance != null && PlayerHealth.Instance.Failing;

        private bool OnFoot
        {
            get
            {
                if (dismount == null && EventDirector.Instance != null && EventDirector.Instance.Progress is Component source)
                    dismount = source.GetComponent<DraisineDismount>();
                return dismount != null && dismount.OnFoot;
            }
        }

        private void Awake()
        {
            output = outputBehaviour as IPlatformOutput ?? GetComponent<IPlatformOutput>();
            if (output == null)
            {
                Debug.LogError("[PlatformMotion] Не найден выход IPlatformOutput.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (keyboard != null)
                keyboard.DriveOutput = false;
            FinaleEvents.FinaleEnded += OnFinaleEnded;
            FinaleEvents.Flooding += OnFinaleEnded;
            CutsceneEvents.PlatformTilt += OnCue;
        }

        private void OnDisable()
        {
            FinaleEvents.FinaleEnded -= OnFinaleEnded;
            FinaleEvents.Flooding -= OnFinaleEnded;
            CutsceneEvents.PlatformTilt -= OnCue;
            if (keyboard != null)
                keyboard.DriveOutput = true;
            output?.SetTargetTilt(0f, 0f);
        }

        private void OnFinaleEnded() => finished = true;

        private void OnCue(string id)
        {
            cueTime = 0f;
            cueDirection = new Vector2(-1f, Random.value < 0.5f ? -0.7f : 0.7f);
        }

        private Vector2 Cue()
        {
            if (float.IsInfinity(cueTime))
                return Vector2.zero;
            cueTime += Time.unscaledDeltaTime;
            float envelope;
            if (cueTime < cueAttack)
                envelope = Mathf.SmoothStep(0f, 1f, cueTime / cueAttack);
            else if (cueTime < cueAttack + cueRelease)
                envelope = Mathf.SmoothStep(1f, 0f, (cueTime - cueAttack) / cueRelease);
            else
            {
                cueTime = float.PositiveInfinity;
                return Vector2.zero;
            }

            return cueDirection * (cueAmplitude * envelope * PlatformSettings.Intensity);
        }

        private Vector2 Tremor()
        {
            if (!DarkHourEvents.Active)
                return Vector2.zero;
            var elapsed = DarkHourEvents.Duration - DarkHourEvents.Remaining;
            var envelope = Mathf.Min(Mathf.SmoothStep(0f, 1f, elapsed / tremorAttack), Mathf.SmoothStep(0f, 1f, DarkHourEvents.Remaining / tremorRelease));
            var t = Time.time * tremorFrequency;
            var shake = new Vector2(Mathf.PerlinNoise(t, 11.3f) - 0.5f, Mathf.PerlinNoise(t, 23.9f) - 0.5f) * 2f;
            var tremor = Vector2.ClampMagnitude(shake * (tremorAmplitude * envelope * PlatformSettings.Intensity), MaxTremor);
            PeakTremor = Mathf.Max(PeakTremor, tremor.magnitude);
            return tremor;
        }

        private void Update()
        {
            var target = Vector2.zero;
            var playing = GameFlow.Instance == null || GameFlow.Instance.Current == GameFlow.State.Playing;
            var surface = TrackSurface.Active;
            var idle = levelWhenIdle && Idle;
            if (surface != null && (playing || !levelWhenNotPlaying) && !idle)
            {
                var tilt = surface.Tilt;
                target = new Vector2(tilt.pitch, tilt.roll) * (trackScale * PlatformSettings.Intensity);
            }

            var cue = Cue();
            if (playing && !finished && !Failing)
                target += cue + Tremor();

            track = smoothing > 0f
                ? Vector2.Lerp(track, target, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime))
                : target;

            var manual = keyboard != null ? keyboard.Offset : Vector2.zero;
            output.SetTargetTilt(track.x + manual.x, track.y + manual.y);
        }
    }
}

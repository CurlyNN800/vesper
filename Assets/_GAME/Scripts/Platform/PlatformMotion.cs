using System.Collections.Generic;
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

        [Header("Метки видео-катсцен (CutsceneMotionTrack)")]
        [SerializeField, Range(0f, 15f)] private float videoMaxTilt = 12f;
        [SerializeField, Min(0.02f)] private float videoAttack = 0.25f;
        [SerializeField, Min(0.02f)] private float videoRelease = 0.8f;

        private const float MaxTremor = 3f;

        private IPlatformOutput output;
        private Vector2 track;
        private DraisineDismount dismount;
        private bool finished;
        private float cueTime = float.PositiveInfinity;
        private Vector2 cueDirection;
        private readonly List<VideoMark> videoMarks = new List<VideoMark>();
        private Vector2 holdFrom;
        private Vector2 holdTo;
        private float holdTime = float.PositiveInfinity;
        private float holdDuration = 1f;

        private struct VideoMark
        {
            public CutsceneMotionMark mark;
            public float age;
        }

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
            CutsceneEvents.Motion += OnMotion;
            CutsceneEvents.Ended += OnCutsceneEnded;
        }

        private void OnDisable()
        {
            FinaleEvents.FinaleEnded -= OnFinaleEnded;
            FinaleEvents.Flooding -= OnFinaleEnded;
            CutsceneEvents.PlatformTilt -= OnCue;
            CutsceneEvents.Motion -= OnMotion;
            CutsceneEvents.Ended -= OnCutsceneEnded;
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

        public Vector2 VideoOffset { get; private set; }
        public float PeakVideo { get; private set; }

        public void ResetPeakVideo() => PeakVideo = 0f;

        private void OnMotion(string id, CutsceneMotionMark mark)
        {
            var s = mark.strength > 0f ? mark.strength : 1f;
            var current = Hold();
            switch (mark.kind)
            {
                case CutsceneMotionKind.Fall:
                    StartHold(current, new Vector2(mark.pitch, mark.roll) * s, mark.duration > 0f ? mark.duration : 0.3f);
                    return;
                case CutsceneMotionKind.Level:
                    StartHold(current, Vector2.zero, mark.duration > 0f ? mark.duration : 1.5f);
                    videoMarks.RemoveAll(m => m.mark.kind == CutsceneMotionKind.Tilt || m.mark.kind == CutsceneMotionKind.Shake);
                    return;
                case CutsceneMotionKind.Gunshot:
                    if (mark.pitch == 0f && mark.roll == 0f)
                        mark.pitch = -3f;
                    if (mark.duration <= 0f)
                        mark.duration = 0.4f;
                    mark.kind = CutsceneMotionKind.Jolt;
                    break;
                case CutsceneMotionKind.Pulse:
                    if (mark.pitch == 0f && mark.roll == 0f)
                        mark.pitch = -1.2f;
                    if (mark.duration <= 0f)
                        mark.duration = 0.25f;
                    mark.kind = CutsceneMotionKind.Jolt;
                    break;
            }

            mark.strength = s;
            videoMarks.Add(new VideoMark { mark = mark });
        }

        private void OnCutsceneEnded(string id)
        {
            videoMarks.Clear();
            StartHold(Hold(), Vector2.zero, videoRelease * 2f);
        }

        private void StartHold(Vector2 from, Vector2 to, float seconds)
        {
            holdFrom = from;
            holdTo = to;
            holdTime = 0f;
            holdDuration = Mathf.Max(0.02f, seconds);
        }

        private Vector2 Hold()
        {
            if (float.IsInfinity(holdTime))
                return holdTo;
            return Vector2.Lerp(holdFrom, holdTo, Mathf.SmoothStep(0f, 1f, holdTime / holdDuration));
        }

        private Vector2 Video()
        {
            var dt = Time.unscaledDeltaTime;
            if (!float.IsInfinity(holdTime))
            {
                holdTime += dt;
                if (holdTime >= holdDuration)
                    holdTime = float.PositiveInfinity;
            }

            var sum = Hold();
            for (var i = videoMarks.Count - 1; i >= 0; i--)
            {
                var v = videoMarks[i];
                v.age += dt;
                var m = v.mark;
                var amplitude = new Vector2(m.pitch, m.roll) * m.strength;
                var length = Mathf.Max(0.05f, m.duration);
                float envelope;
                switch (m.kind)
                {
                    case CutsceneMotionKind.Jolt:
                        envelope = v.age < 0.06f ? v.age / 0.06f : Mathf.Exp(-4f * (v.age - 0.06f) / length);
                        if (v.age > 0.06f + length * 1.5f)
                            envelope = -1f;
                        sum += amplitude * Mathf.Max(0f, envelope);
                        break;
                    case CutsceneMotionKind.Shake:
                        envelope = Mathf.Min(Mathf.Clamp01(v.age / videoAttack), Mathf.Clamp01((length - v.age) / videoRelease));
                        if (v.age > length)
                            envelope = -1f;
                        var t = v.age * 9f;
                        var noise = new Vector2(Mathf.PerlinNoise(t, 3.1f) - 0.5f, Mathf.PerlinNoise(t, 7.7f) - 0.5f) * 2f;
                        sum += Vector2.Scale(noise, new Vector2(Mathf.Abs(amplitude.x), Mathf.Abs(amplitude.y))) * Mathf.Max(0f, envelope);
                        break;
                    default:
                        if (v.age < videoAttack)
                            envelope = Mathf.SmoothStep(0f, 1f, v.age / videoAttack);
                        else if (v.age < videoAttack + length)
                            envelope = 1f;
                        else if (v.age < videoAttack + length + videoRelease)
                            envelope = Mathf.SmoothStep(1f, 0f, (v.age - videoAttack - length) / videoRelease);
                        else
                            envelope = -1f;
                        sum += amplitude * Mathf.Max(0f, envelope);
                        break;
                }

                if (envelope < 0f)
                    videoMarks.RemoveAt(i);
                else
                    videoMarks[i] = v;
            }

            var result = Vector2.ClampMagnitude(sum * PlatformSettings.Intensity, videoMaxTilt);
            PeakVideo = Mathf.Max(PeakVideo, result.magnitude);
            return result;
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

            var video = Video();
            VideoOffset = Failing ? Vector2.zero : video;

            var manual = keyboard != null ? keyboard.Offset : Vector2.zero;
            output.SetTargetTilt(track.x + VideoOffset.x + manual.x, track.y + VideoOffset.y + manual.y);
        }
    }
}

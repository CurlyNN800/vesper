using System.Collections.Generic;
using UnityEngine;
using Vesper.Combat;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Events;
using Vesper.Finale;
using Vesper.Level;
using Vesper.Turret;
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

        [Header("Motion cueing")]
        [SerializeField] private MotionCueing cueing = new MotionCueing();
        [Tooltip("Нужен для кривизны пути. Пусто — берётся у BaseArrival")]
        [SerializeField] private LevelLayout layout;

        private const float MaxTremor = 3f;
        private const float CurvatureSpan = 1.5f;
        private const float GamePitchMin = -FuturiftOutput.OfficialPitchMax;
        private const float GamePitchMax = -FuturiftOutput.OfficialPitchMin;
        private const float GameRollLimit = FuturiftOutput.OfficialRollLimit;

        private static readonly string[] CueingNames = { "surge", "curve", "joints", "mutantHit", "turret", "playerHit" };

        private IPlatformOutput output;
        private Vector2 track;
        private Vector2 pathTerm;
        private Vector2 cueTerm;
        private Vector2 tremorTerm;
        private Vector2 travelTerm;
        private Vector3 previousWalkingPosition;
        private bool walkingSampled;
        private float walkingPhase;
        private Vector2 cueingTerm;
        private Vector2 manualTerm;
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

        public MotionCueing Cueing => cueing;

        public Vector2 TrackTiltOutput => track;

        public Vector2 Output { get; private set; }

        public float Curvature { get; private set; }

        public bool Idle => finished || Failing || OnFoot;

        public float PeakTremor { get; private set; }

        public void ResetPeakTremor() => PeakTremor = 0f;

        public void GetTerms(List<KeyValuePair<string, Vector2>> into)
        {
            into.Clear();
            into.Add(new KeyValuePair<string, Vector2>("path", pathTerm));
            into.Add(new KeyValuePair<string, Vector2>("travel", travelTerm));
            into.Add(new KeyValuePair<string, Vector2>("cue", cueTerm));
            into.Add(new KeyValuePair<string, Vector2>("tremor", tremorTerm));
            into.Add(new KeyValuePair<string, Vector2>("video", VideoOffset));
            var cueingSum = Vector2.zero;
            for (var i = 0; i < MotionCueing.TermCount; i++)
            {
                var value = cueing.ValueOf((MotionCueing.Term)i);
                cueingSum += value;
                into.Add(new KeyValuePair<string, Vector2>(CueingNames[i], value));
            }

            into.Add(new KeyValuePair<string, Vector2>("cueingLimit", cueingTerm - cueingSum));
            into.Add(new KeyValuePair<string, Vector2>("operator", manualTerm));
            into.Add(new KeyValuePair<string, Vector2>("clamp", Output - (track + VideoOffset + cueingTerm + manualTerm)));
        }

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
            Mutant.HitDraisine += OnMutantHit;
            DraisineTurret.TurretFired += OnTurretFired;
            PlayerHealth.PlayerHit += OnPlayerHit;
        }

        private void OnDisable()
        {
            FinaleEvents.FinaleEnded -= OnFinaleEnded;
            FinaleEvents.Flooding -= OnFinaleEnded;
            CutsceneEvents.PlatformTilt -= OnCue;
            CutsceneEvents.Motion -= OnMotion;
            CutsceneEvents.Ended -= OnCutsceneEnded;
            Mutant.HitDraisine -= OnMutantHit;
            DraisineTurret.TurretFired -= OnTurretFired;
            PlayerHealth.PlayerHit -= OnPlayerHit;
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

        private static Transform Draisine => EventDirector.Instance != null ? (EventDirector.Instance.Progress as Component)?.transform : null;

        private static Vector2 TiltToward(Vector3 localPush) => new Vector2(-localPush.z, localPush.x);

        private void OnMutantHit(DraisineHitInfo hit)
        {
            var draisine = Draisine;
            if (draisine == null || OnFoot)
                return;
            var push = draisine.InverseTransformDirection(hit.direction);
            if (Mathf.Abs(push.x) + Mathf.Abs(push.z) < 0.01f)
                push = Vector3.left * hit.side;
            cueing.Kick(MotionCueing.Term.MutantHit, TiltToward(push), cueing.mutantHitDegrees);
        }

        private void OnTurretFired(TurretShot shot)
        {
            var draisine = Draisine;
            if (draisine == null || OnFoot)
                return;
            cueing.Kick(MotionCueing.Term.Turret, TiltToward(draisine.InverseTransformDirection(-shot.direction)), cueing.turretDegrees);
        }

        private void OnPlayerHit(PlayerHitInfo hit)
        {
            if (OnFoot)
                return;
            cueing.Kick(MotionCueing.Term.PlayerHit, TiltToward(hit.localDirection), cueing.playerHitDegrees * Mathf.Lerp(0.5f, 1f, hit.strength));
        }

        private float SampleCurvature(float distance)
        {
            if (layout == null)
            {
                var arrival = FindFirstObjectByType<BaseArrival>();
                layout = arrival != null ? arrival.Layout : null;
                if (layout == null)
                    return 0f;
            }

            var from = Mathf.Max(0f, distance - CurvatureSpan);
            var to = Mathf.Min(layout.TotalLength, distance + CurvatureSpan);
            if (to - from < 0.1f)
                return 0f;
            return Mathf.DeltaAngle(layout.EvaluateGlobal(from).yaw, layout.EvaluateGlobal(to).yaw) * Mathf.Deg2Rad / (to - from);
        }

        private Vector2 StepCueing(bool active)
        {
            var progress = EventDirector.Instance != null ? EventDirector.Instance.Progress : null;
            var surface = TrackSurface.Active;
            if (progress == null)
                return cueing.Step(Time.unscaledDeltaTime, false, 0f, 0f, 0f, 0f, 0f);
            Curvature = SampleCurvature(progress.GlobalDistance);
            return cueing.Step(Time.unscaledDeltaTime, active, progress.GlobalDistance, progress.Speed, Curvature,
                surface != null ? surface.Tilt.roughness : 0f, PlatformSettings.Intensity);
        }

        private Vector2 TravelMotion(bool active)
        {
            if (!active)
            {
                walkingSampled = false;
                return Vector2.zero;
            }

            var walking = OnFoot ? dismount.WalkingRig : null;
            if (walking != null)
            {
                var position = walking.position;
                var distance = walkingSampled ? Vector3.ProjectOnPlane(position - previousWalkingPosition, Vector3.up).magnitude : 0f;
                previousWalkingPosition = position;
                walkingSampled = true;
                if (distance > 0.18f || distance < 0.0005f || Time.deltaTime <= 0f)
                    return Vector2.zero;
                walkingPhase = Mathf.Repeat(walkingPhase + distance * 6.6f, Mathf.PI * 2f);
                var strength = Mathf.Clamp01(distance / Time.deltaTime / 1.6f);
                return new Vector2(0.65f * Mathf.Cos(walkingPhase * 2f), 1.3f * Mathf.Sin(walkingPhase)) * strength;
            }

            walkingSampled = false;
            var progress = EventDirector.Instance?.Progress;
            if (progress == null || progress.Speed <= 0.12f)
                return Vector2.zero;
            var strengthAtSpeed = Mathf.Clamp01(progress.Speed / 4f);
            var phase = progress.GlobalDistance;
            return new Vector2(1.05f * Mathf.Sin(phase * 0.62f), 1.7f * Mathf.Sin(phase * 0.43f)) * strengthAtSpeed;
        }

        private void Update()
        {
            var path = Vector2.zero;
            var playing = GameFlow.Instance == null || GameFlow.Instance.Current == GameFlow.State.Playing;
            var surface = TrackSurface.Active;
            var idle = levelWhenIdle && Idle;
            if (surface != null && (playing || !levelWhenNotPlaying) && !idle)
            {
                var tilt = surface.Tilt;
                path = new Vector2(tilt.pitch, tilt.roll) * (trackScale * PlatformSettings.Intensity);
            }

            var cue = Cue();
            var tremor = Vector2.zero;
            if (playing && !finished && !Failing)
                tremor = Tremor();
            else
                cue = Vector2.zero;

            var blend = smoothing > 0f ? 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime) : 1f;
            pathTerm = Vector2.Lerp(pathTerm, path, blend);
            cueTerm = Vector2.Lerp(cueTerm, cue, blend);
            tremorTerm = Vector2.Lerp(tremorTerm, tremor, blend);
            var travel = TravelMotion(playing && !finished && !Failing && VideoCutscene.Active == null);
            travelTerm = Vector2.Lerp(travelTerm, travel * PlatformSettings.Intensity, blend);
            track = pathTerm + cueTerm + tremorTerm + travelTerm;

            var video = Video();
            VideoOffset = Failing ? Vector2.zero : video;

            cueingTerm = StepCueing(playing && !Idle);

            manualTerm = keyboard != null ? keyboard.Offset : Vector2.zero;
            var sum = track + VideoOffset + cueingTerm + manualTerm;
            Output = new Vector2(Mathf.Clamp(sum.x, GamePitchMin, GamePitchMax), Mathf.Clamp(sum.y, -GameRollLimit, GameRollLimit));
            output.SetTargetTilt(Output.x, Output.y);
        }
    }
}

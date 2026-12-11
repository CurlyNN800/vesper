using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;
using Vesper.Level;

namespace Vesper.Debugging
{
    public class DraisineDebugMover : MonoBehaviour, ITrackProgress, ITrackSpeedLimit, ITrackTeleport, ITrackSurface, ITrackDrive, ITrackCruise, ITrackSway
    {
        [Header("Путь")]
        [SerializeField] private LevelLayout layout;

        [Header("Скорость")]
        [SerializeField, Min(0f)] private float maxSpeed = 25f;
        [Tooltip("Скорость, с которой дрезина трогается сама после старта. 0 — стоять до PageUp.")]
        [SerializeField, Min(0f)] private float startSpeed = 3f;
        [SerializeField, Min(0.1f)] private float speedStep = 1f;
        [SerializeField, Min(0.1f)] private float acceleration = 1.5f;
        [SerializeField, Min(0.1f)] private float brakeDeceleration = 4f;
        [Tooltip("Заглушка рычага: на сколько м/с поднимает цель скорости один толчок силы 1")]
        [SerializeField, Min(0f)] private float pushSpeed = 1f;

        [Header("Клавиши")]
        [SerializeField] private Key fasterKey = Key.PageUp;
        [SerializeField] private Key slowerKey = Key.PageDown;
        [SerializeField] private Key brakeKey = Key.End;

        [Header("Неровности пути")]
        [Tooltip("Расстояние от центра дрезины до оси колёс, м (половина базы)")]
        [SerializeField, Min(0.1f)] private float halfWheelbase = 0.8f;
        [Tooltip("Качать вместе с дрезиной и игрока. Выключите, если на платформе наклон должна давать только сама платформа.")]
        [SerializeField] private bool shakeRig = true;

        [Header("Подсказка")]
        [SerializeField] private bool showHint = true;

        private readonly SplineContainer[] tracks = new SplineContainer[LevelLayout.LocationCount];
        private readonly Dictionary<object, float> limits = new Dictionary<object, float>();
        private float distance;
        private float speed;
        private float targetSpeed;
        private bool braking;
        private float brakeAmount;
        private float brake;
        private bool launched;
        private float nextLookupTime;
        private GUIStyle hintStyle;
        private DraisineSeat seat;
        private DraisineDismount dismount;
        private TrackTilt tilt;
        private Transform rigAnchor;
        private Vector3 rigPosition;
        private Quaternion rigRotation;
        private float swayPitch;
        private float swayRoll;

        public float GlobalDistance => distance;

        public float CruiseSpeed => Mathf.Min(startSpeed, maxSpeed);

        public void SetSway(float pitch, float roll)
        {
            swayPitch = pitch;
            swayRoll = roll;
        }

        public float Speed => speed;

        public TrackTilt Tilt => tilt;

        public float LocalPitch => tilt.bumpPitch;

        public float LocalRoll => tilt.roll;

        public TrackTilt SampleTrack(float globalDistance) => layout != null ? layout.SampleTrack(globalDistance) : default;

        public float BrakeAmount => brakeAmount;

        public void Push(float impulse)
        {
            if (impulse <= 0f)
                return;
            launched = true;
            targetSpeed = Mathf.Clamp(targetSpeed + impulse * pushSpeed, 0f, maxSpeed);
            DrivingEvents.RaiseLeverPushed(impulse);
        }

        public void SetBrake(float amount) => brakeAmount = Mathf.Clamp01(amount);

        public float SpeedLimit
        {
            get
            {
                var limit = maxSpeed;
                foreach (var value in limits.Values)
                    limit = Mathf.Min(limit, value);
                return limit;
            }
        }

        public void SetSpeedLimit(object source, float limit)
        {
            if (source != null)
                limits[source] = Mathf.Max(0f, limit);
        }

        public void ClearSpeedLimit(object source)
        {
            if (source != null)
                limits.Remove(source);
        }

        public void Teleport(float globalDistance)
        {
            distance = Mathf.Clamp(globalDistance, 0f, layout != null ? layout.TotalLength : 0f);
            nextLookupTime = 0f;
            ApplyPose();
        }

        public void SetTargetSpeed(float value)
        {
            launched = true;
            targetSpeed = Mathf.Clamp(value, 0f, maxSpeed);
        }

        public void PlaceAt(float globalDistance)
        {
            distance = Mathf.Clamp(globalDistance, 0f, layout != null ? layout.TotalLength : 0f);
            speed = 0f;
            targetSpeed = 0f;
            nextLookupTime = 0f;
            ApplyPose();
        }

        private void Awake()
        {
            if (layout == null)
            {
                Debug.LogError("[DraisineDebugMover] Не задан LevelLayout.", this);
                enabled = false;
                return;
            }

            layout.Recalculate();
        }

        private void OnEnable() => TrackSurface.Register(this);

        private void OnDisable() => TrackSurface.Unregister(this);

        private void Start()
        {
            EnsureSeat();
            EnsureDismount();
            ApplyPose();
        }

        private void Update()
        {
            if (!launched)
            {
                launched = true;
                targetSpeed = Mathf.Min(startSpeed, maxSpeed);
            }

            ReadInput();
            if (dismount != null && dismount.OnFoot)
            {
                targetSpeed = 0f;
                braking = true;
                brake = 1f;
            }

            var limit = SpeedLimit;
            var wanted = braking ? 0f : Mathf.Min(targetSpeed, limit);
            var rate = braking ? brakeDeceleration * Mathf.Max(brake, 0.1f) : speed > limit ? brakeDeceleration : acceleration;
            speed = Mathf.MoveTowards(speed, wanted, rate * Time.deltaTime);
            distance += speed * Time.deltaTime;

            if (distance < 0f)
            {
                distance = 0f;
                speed = 0f;
            }

            if (distance >= layout.TotalLength)
            {
                distance = layout.TotalLength;
                speed = 0f;
                targetSpeed = 0f;
            }

            ApplyPose();
        }

        private void ReadInput()
        {
            var keyboard = Keyboard.current;
            if (WasPressed(keyboard, fasterKey))
                targetSpeed = Mathf.Min(maxSpeed, targetSpeed + speedStep);
            if (WasPressed(keyboard, slowerKey))
                targetSpeed = Mathf.Max(0f, targetSpeed - speedStep);

            brake = Mathf.Max(IsPressed(keyboard, brakeKey) ? 1f : 0f, brakeAmount);
            braking = brake > 0f;
            if (braking)
                targetSpeed = 0f;
            DrivingEvents.RaiseBrakeChanged(brake);
        }

        private void ApplyPose()
        {
            if (layout == null)
                return;

            var index = layout.Locate(distance, out var local);
            var track = FindTrack(index);

            if (track != null && track.Spline != null && track.Spline.Count > 1)
            {
                var length = track.Spline.GetLength();
                var t = track.Spline.ConvertIndexUnit(Mathf.Min(local, length), PathIndexUnit.Distance, PathIndexUnit.Normalized);
                if (track.Evaluate(t, out float3 position, out float3 tangent, out float3 up) && math.lengthsq(tangent) > 1e-6f)
                {
                    SetPose(position, Quaternion.LookRotation(tangent, up));
                    return;
                }
            }

            var pose = layout.Evaluate(layout.GetSegment(index), local);
            SetPose(pose.position, pose.Rotation);
        }

        private void SetPose(Vector3 position, Quaternion rotation)
        {
            tilt = layout.SampleVehicle(distance, halfWheelbase);
            tilt.gradePitch = -Mathf.DeltaAngle(0f, rotation.eulerAngles.x);
            tilt.pitch = tilt.gradePitch + tilt.bumpPitch;
            var bump = Quaternion.Euler(-tilt.bumpPitch - swayPitch, 0f, -tilt.roll - swayRoll);
            transform.SetPositionAndRotation(position + rotation * Vector3.up * tilt.heave, rotation * bump);
            KeepRigLevel(bump);
        }

        private void KeepRigLevel(Quaternion bump)
        {
            if (rigAnchor == null)
            {
                if (seat == null || seat.transform == transform)
                    return;
                rigAnchor = seat.transform;
                rigPosition = rigAnchor.localPosition;
                rigRotation = rigAnchor.localRotation;
            }

            if (shakeRig)
            {
                rigAnchor.localPosition = rigPosition;
                rigAnchor.localRotation = rigRotation;
                return;
            }

            var inverse = Quaternion.Inverse(bump);
            rigAnchor.localRotation = inverse * rigRotation;
            rigAnchor.localPosition = inverse * (rigPosition - Vector3.up * tilt.heave);
        }

        private SplineContainer FindTrack(int index)
        {
            if (tracks[index] != null)
                return tracks[index];

            if (Time.unscaledTime < nextLookupTime)
                return null;

            nextLookupTime = Time.unscaledTime + 0.5f;
            var trackName = layout.GetSegment(index).trackName;
            foreach (var container in FindObjectsByType<SplineContainer>(FindObjectsSortMode.None))
            {
                if (container.name == trackName)
                {
                    tracks[index] = container;
                    return container;
                }
            }

            return null;
        }

        private void EnsureSeat()
        {
            seat = GetComponentInChildren<DraisineSeat>(true);
            if (seat != null)
                return;

            var anchor = transform.Find("RigAnchor");
            seat = (anchor != null ? anchor : transform).gameObject.AddComponent<DraisineSeat>();
            Debug.LogWarning("[DraisineDebugMover] На дрезине не было DraisineSeat — добавлен в Play. Перезапустите Vesper → Setup Core, чтобы сохранить его в сцене.", this);
        }

        private void EnsureDismount()
        {
            dismount = GetComponent<DraisineDismount>();
            if (dismount != null)
                return;

            dismount = gameObject.AddComponent<DraisineDismount>();
            Debug.LogWarning("[DraisineDebugMover] На дрезине не было DraisineDismount — добавлен в Play. Перезапустите Vesper → Setup Core, чтобы сохранить его в сцене.", this);
        }

        private void OnGUI()
        {
            if (!showHint || !OperatorOverlay.Visible || layout == null)
                return;

            hintStyle ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                padding = new RectOffset(8, 8, 6, 6)
            };

            var index = layout.Locate(distance, out var local);
            var segment = layout.GetSegment(index);
            var source = tracks[index] != null ? "сплайн" : "LevelLayout";
            var limitText = limits.Count > 0 ? $" ≤{SpeedLimit:0.#}" : "";
            var text = $"Дрезина: {speed:0.0} м/с (цель {targetSpeed:0}{limitText}){(braking ? brake < 1f ? $"  ТОРМОЗ {brake:P0}" : "  ТОРМОЗ" : "")}\n" +
                       $"{segment.trackName}: {local:0} / {segment.length:0} м ({source})\n" +
                       $"Всего: {distance:0} / {layout.TotalLength:0} м\n" +
                       $"{fasterKey} / {slowerKey} — скорость, {brakeKey} — тормоз\n" +
                       $"Наклон: {tilt}\n" +
                       $"Игрок: {SeatStatus()}\n" +
                       DismountStatus();
            GUI.Box(new Rect(Screen.width - 330f, 10f, 320f, 166f), text, hintStyle);
        }

        private string SeatStatus()
        {
            if (seat == null)
                return "нет DraisineSeat";
            if (!seat.IsMounted)
                return "пешком";
            return seat.ReattachCount > 0 ? $"на дрезине (возвращён {seat.ReattachCount} раз)" : "на дрезине";
        }

        private string DismountStatus()
        {
            if (dismount == null)
                return "";

            var message = dismount.Message;
            var status = dismount.Current switch
            {
                DraisineDismount.State.ReadyToDismount => "Можно сойти: правый стик",
                DraisineDismount.State.Riding => "Сойти можно только на остановке",
                DraisineDismount.State.CanMount => "Правый стик — сесть на дрезину",
                _ => ""
            };

            if (dismount.OnFoot)
            {
                var leash = !dismount.LeashEnabled
                    ? $"Поводок снят ({dismount.LeashDistance:0.0} м)"
                    : dismount.InFreeZone
                    ? $"Поводок: зона базы, без ограничения ({dismount.LeashDistance:0.0} м)"
                    : $"Поводок: {dismount.LeashDistance:0.0} / {dismount.LeashRadius:0} м";
                status = string.IsNullOrEmpty(status) ? leash : $"{leash}\n{status}";
            }

            return string.IsNullOrEmpty(message) ? status : $"{status}\n{message}";
        }

        private static bool IsPressed(Keyboard keyboard, Key key) => keyboard != null && key != Key.None && keyboard[key].isPressed;

        private static bool WasPressed(Keyboard keyboard, Key key) => keyboard != null && key != Key.None && keyboard[key].wasPressedThisFrame;
    }
}

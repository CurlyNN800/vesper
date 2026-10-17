using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;
using Vesper.Level;

namespace Vesper.Debugging
{
    public class DraisineDebugMover : MonoBehaviour, ITrackProgress
    {
        [Header("Путь")]
        [SerializeField] private LevelLayout layout;

        [Header("Скорость")]
        [SerializeField, Min(0f)] private float maxSpeed = 8f;
        [Tooltip("Скорость, с которой дрезина трогается сама после старта. 0 — стоять до PageUp.")]
        [SerializeField, Min(0f)] private float startSpeed = 3f;
        [SerializeField, Min(0.1f)] private float speedStep = 1f;
        [SerializeField, Min(0.1f)] private float acceleration = 1.5f;
        [SerializeField, Min(0.1f)] private float brakeDeceleration = 4f;

        [Header("Клавиши")]
        [SerializeField] private Key fasterKey = Key.PageUp;
        [SerializeField] private Key slowerKey = Key.PageDown;
        [SerializeField] private Key brakeKey = Key.End;

        [Header("Подсказка")]
        [SerializeField] private bool showHint = true;

        private readonly SplineContainer[] tracks = new SplineContainer[LevelLayout.LocationCount];
        private float distance;
        private float speed;
        private float targetSpeed;
        private bool braking;
        private bool launched;
        private float nextLookupTime;
        private GUIStyle hintStyle;
        private DraisineSeat seat;

        public float GlobalDistance => distance;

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

        private void Start()
        {
            EnsureSeat();
            ApplyPose();
        }

        private void Update()
        {
            if (!launched)
            {
                // Не в Start: LevelStreamer.Start → PlaceAt обнуляет скорость.
                launched = true;
                targetSpeed = Mathf.Min(startSpeed, maxSpeed);
            }

            ReadInput();
            var rate = braking ? brakeDeceleration : acceleration;
            speed = Mathf.MoveTowards(speed, targetSpeed, rate * Time.deltaTime);
            distance += speed * Time.deltaTime;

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
            if (keyboard == null)
                return;

            if (WasPressed(keyboard, fasterKey))
                targetSpeed = Mathf.Min(maxSpeed, targetSpeed + speedStep);
            if (WasPressed(keyboard, slowerKey))
                targetSpeed = Mathf.Max(0f, targetSpeed - speedStep);

            braking = IsPressed(keyboard, brakeKey);
            if (braking)
                targetSpeed = 0f;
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
                    transform.SetPositionAndRotation(position, Quaternion.LookRotation(tangent, up));
                    return;
                }
            }

            var pose = layout.Evaluate(layout.GetSegment(index), local);
            transform.SetPositionAndRotation(pose.position, pose.Rotation);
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

        private void OnGUI()
        {
            if (!showHint || layout == null)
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
            var text = $"Дрезина: {speed:0.0} м/с (цель {targetSpeed:0}){(braking ? "  ТОРМОЗ" : "")}\n" +
                       $"{segment.trackName}: {local:0} / {segment.length:0} м ({source})\n" +
                       $"Всего: {distance:0} / {layout.TotalLength:0} м\n" +
                       $"{fasterKey} / {slowerKey} — скорость, {brakeKey} — тормоз\n" +
                       $"Игрок: {SeatStatus()}";
            GUI.Box(new Rect(Screen.width - 330f, 10f, 320f, 100f), text, hintStyle);
        }

        private string SeatStatus()
        {
            if (seat == null)
                return "нет DraisineSeat";
            if (!seat.IsMounted)
                return "пешком";
            return seat.ReattachCount > 0 ? $"на дрезине (возвращён {seat.ReattachCount} раз)" : "на дрезине";
        }

        private static bool IsPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].isPressed;

        private static bool WasPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].wasPressedThisFrame;
    }
}

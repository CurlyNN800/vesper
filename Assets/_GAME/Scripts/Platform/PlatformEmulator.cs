using UnityEngine;
using Vesper.Debugging;

namespace Vesper.Platform
{
    public class PlatformEmulator : MonoBehaviour, IPlatformOutput
    {
        [Header("Пределы FutuRift, градусы (в системе игры: + нос вверх, + крен вправо)")]
        [Tooltip("Наклон носом вниз. Официально платформа: +21° вперёд")]
        [SerializeField, Range(-21f, 0f)] private float pitchMin = -21f;
        [Tooltip("Наклон носом вверх. Официально платформа: −15° назад")]
        [SerializeField, Range(0f, 15f)] private float pitchMax = 15f;
        [SerializeField, Range(0f, 18f)] private float rollLimit = 18f;

        [Header("Динамика")]
        [SerializeField, Min(0.01f)] private float maxSpeed = 30f;
        [SerializeField, Min(0f)] private float maxAcceleration = 120f;

        [Header("Предупреждения")]
        [SerializeField, Min(0f)] private float warningInterval = 1f;

        [Header("Индикатор")]
        [SerializeField] private bool showOverlay = true;
        [SerializeField] private Vector2 overlayPosition = new Vector2(10f, 10f);
        [SerializeField, Range(0.5f, 3f)] private float overlayScale = 1f;

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.65f);
        private static readonly Color ViewColor = new Color(0.12f, 0.12f, 0.14f, 0.9f);
        private static readonly Color HorizonColor = new Color(0.5f, 0.5f, 0.5f, 0.8f);
        private static readonly Color LimitColor = new Color(0.9f, 0.3f, 0.3f, 0.5f);
        private static readonly Color TargetColor = new Color(1f, 0.85f, 0.2f, 0.9f);
        private static readonly Color CapsuleColor = new Color(0.3f, 0.8f, 1f, 1f);
        private static readonly Color PedestalColor = new Color(0.35f, 0.35f, 0.38f, 1f);
        private static readonly Color WarningTextColor = new Color(1f, 0.45f, 0.45f, 1f);

        private Axis pitch;
        private Axis roll;
        private float requestedPitch;
        private float requestedRoll;
        private float nextWarningTime;
        private GUIStyle labelStyle;
        private float labelStyleScale;

        public float CurrentPitch => pitch.Current;
        public float CurrentRoll => roll.Current;
        public float TargetPitch => pitch.Target;
        public float TargetRoll => roll.Target;
        public float PitchMin => pitchMin;
        public float PitchMax => pitchMax;
        public float RollLimit => rollLimit;

        public void SetTargetTilt(float pitchDegrees, float rollDegrees)
        {
            if (!float.IsFinite(pitchDegrees) || !float.IsFinite(rollDegrees))
            {
                Debug.LogWarning($"[PlatformEmulator] Некорректный наклон: pitch={pitchDegrees}, roll={rollDegrees}. Команда проигнорирована.", this);
                return;
            }

            if (PlatformSettings.InvertPitch)
                pitchDegrees = -pitchDegrees;
            if (PlatformSettings.InvertRoll)
                rollDegrees = -rollDegrees;
            requestedPitch = pitchDegrees;
            requestedRoll = rollDegrees;

            bool pitchOut = pitchDegrees < pitchMin || pitchDegrees > pitchMax;
            bool rollOut = Mathf.Abs(rollDegrees) > rollLimit;
            if ((pitchOut || rollOut) && Time.unscaledTime >= nextWarningTime)
            {
                nextWarningTime = Time.unscaledTime + warningInterval;
                Debug.LogWarning(
                    $"[PlatformEmulator] Наклон за пределами: pitch={pitchDegrees:0.0}° ({pitchMin:0.#}…{pitchMax:0.#}°), roll={rollDegrees:0.0}° (±{rollLimit:0.0}°). Значение обрезано.",
                    this);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            FuturiftOutput futurift = FuturiftOutput.Instance;
            Vector2 request = futurift != null && futurift.isActiveAndEnabled && futurift.IsRunning
                ? futurift.GameTarget
                : new Vector2(requestedPitch, requestedRoll);
            pitch.Target = Mathf.Clamp(request.x, pitchMin, pitchMax);
            roll.Target = Mathf.Clamp(request.y, -rollLimit, rollLimit);

            pitch.Step(dt, maxSpeed, maxAcceleration);
            roll.Step(dt, maxSpeed, maxAcceleration);

            pitch.Current = Mathf.Clamp(pitch.Current, pitchMin, pitchMax);
            roll.Current = Mathf.Clamp(roll.Current, -rollLimit, rollLimit);
        }

        private void OnGUI()
        {
            if (!showOverlay || !OperatorOverlay.Visible || Event.current.type != EventType.Repaint)
                return;

            float s = overlayScale;
            float pad = 10f * s;
            float view = 150f * s;
            float lineHeight = 18f * s;

            EnsureLabelStyle(s);

            float width = pad * 3f + view * 2f;
            float height = pad + lineHeight + view + lineHeight * 3f + lineHeight + pad;
            Rect panel = new Rect(overlayPosition.x, overlayPosition.y, width, height);
            DrawRect(panel, PanelColor);

            float top = panel.y + pad;
            Rect pitchTitle = new Rect(panel.x + pad, top, view, lineHeight);
            Rect rollTitle = new Rect(pitchTitle.xMax + pad, top, view, lineHeight);
            DrawLabel(pitchTitle, "Тангаж (+ нос вверх)", Color.white);
            DrawLabel(rollTitle, "Крен (+ вправо), сзади", Color.white);

            Rect pitchView = new Rect(pitchTitle.x, pitchTitle.yMax, view, view);
            Rect rollView = new Rect(rollTitle.x, rollTitle.yMax, view, view);
            DrawView(pitchView, -pitch.Current, -pitch.Target, -pitchMax, -pitchMin, true);
            DrawView(rollView, roll.Current, roll.Target, -rollLimit, rollLimit, false);

            DrawNumbers(new Rect(pitchView.x, pitchView.yMax, view, lineHeight), pitch, requestedPitch, pitchMin, pitchMax);
            DrawNumbers(new Rect(rollView.x, rollView.yMax, view, lineHeight), roll, requestedRoll, -rollLimit, rollLimit);

            Rect footer = new Rect(panel.x + pad, pitchView.yMax + lineHeight * 3f, width - pad * 2f, lineHeight);
            DrawLabel(footer, $"Скорость ≤ {maxSpeed:0}°/с, ускорение ≤ {(maxAcceleration > 0f ? $"{maxAcceleration:0}°/с²" : "∞")}", HorizonColor);
        }

        private void DrawNumbers(Rect line, Axis axis, float requested, float min, float max)
        {
            DrawLabel(line, $"тек.  {FormatAngle(axis.Current)}", CapsuleColor);
            line.y += line.height;
            DrawLabel(line, $"цель {FormatAngle(axis.Target)}  ({min:0.#}…{max:0.#}°)", TargetColor);
            line.y += line.height;
            if (requested < min || requested > max)
                DrawLabel(line, $"запрос {FormatAngle(requested)} обрезан", WarningTextColor);
        }

        private void DrawView(Rect area, float currentScreenAngle, float targetScreenAngle, float limitA, float limitB, bool sideView)
        {
            DrawRect(area, ViewColor);

            float size = area.width;
            Vector2 pivot = area.center;

            Rect pedestal = new Rect(pivot.x - size * 0.03f, pivot.y, size * 0.06f, size * 0.32f);
            DrawRect(pedestal, PedestalColor);
            DrawRect(new Rect(pivot.x - size * 0.2f, pedestal.yMax - size * 0.03f, size * 0.4f, size * 0.03f), PedestalColor);

            Rect horizon = new Rect(area.x + size * 0.05f, pivot.y - 0.5f, size * 0.9f, 1f);
            DrawRect(horizon, HorizonColor);

            Rect limitLine = new Rect(pivot.x - size * 0.45f, pivot.y - 0.5f, size * 0.9f, 1f);
            DrawRotated(limitLine, pivot, limitA, LimitColor);
            DrawRotated(limitLine, pivot, limitB, LimitColor);

            float bodyWidth = size * 0.6f;
            float bodyHeight = size * 0.14f;
            Rect body = new Rect(pivot.x - bodyWidth * 0.5f, pivot.y - bodyHeight * 0.5f, bodyWidth, bodyHeight);

            float cabinWidth = size * (sideView ? 0.22f : 0.26f);
            float cabinHeight = size * 0.1f;
            float cabinX = sideView ? body.xMax - cabinWidth - size * 0.04f : pivot.x - cabinWidth * 0.5f;
            Rect cabin = new Rect(cabinX, body.y - cabinHeight, cabinWidth, cabinHeight);

            Matrix4x4 saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(currentScreenAngle, pivot);
            DrawRect(body, CapsuleColor);
            DrawRect(cabin, CapsuleColor * 0.8f);
            GUI.matrix = saved;

            Rect targetLine = new Rect(pivot.x - size * 0.42f, pivot.y - 1f, size * 0.84f, 2f);
            DrawRotated(targetLine, pivot, targetScreenAngle, TargetColor);
        }

        private void EnsureLabelStyle(float scale)
        {
            if (labelStyle != null && Mathf.Approximately(labelStyleScale, scale))
                return;

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12f * scale),
                clipping = TextClipping.Overflow,
                wordWrap = false
            };
            labelStyle.normal.textColor = Color.white;
            labelStyleScale = scale;
        }

        private void DrawLabel(Rect rect, string text, Color color)
        {
            Color saved = GUI.color;
            GUI.color = color;
            GUI.Label(rect, text, labelStyle);
            GUI.color = saved;
        }

        private static void DrawRotated(Rect rect, Vector2 pivot, float angle, Color color)
        {
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, pivot);
            DrawRect(rect, color);
            GUI.matrix = saved;
        }

        private static void DrawRect(Rect rect, Color color)
        {
            Color saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        private static string FormatAngle(float value) => $"{value:+0.0;-0.0;0.0}°";

        private struct Axis
        {
            public float Current;
            public float Velocity;
            public float Target;

            public void Step(float dt, float maxSpeed, float maxAcceleration)
            {
                float error = Target - Current;
                float direction = error > 0f ? 1f : error < 0f ? -1f : 0f;

                if (maxAcceleration > 0f)
                {
                    float brakingSpeed = Mathf.Sqrt(2f * maxAcceleration * Mathf.Abs(error));
                    float desired = direction * Mathf.Min(maxSpeed, brakingSpeed);
                    Velocity = Mathf.MoveTowards(Velocity, desired, maxAcceleration * dt);
                }
                else
                {
                    Velocity = direction * maxSpeed;
                }

                float next = Current + Velocity * dt;
                if (direction != 0f && error * (Target - next) <= 0f)
                {
                    Current = Target;
                    Velocity = 0f;
                }
                else
                {
                    Current = next;
                }
            }
        }
    }
}

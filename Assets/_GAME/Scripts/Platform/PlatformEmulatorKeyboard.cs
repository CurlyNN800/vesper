using UnityEngine;
using Vesper.Debugging;
using UnityEngine.InputSystem;

namespace Vesper.Platform
{
    public class PlatformEmulatorKeyboard : MonoBehaviour
    {
        private enum Preset
        {
            None,
            Shake,
            Recoil,
            Fall
        }

        [SerializeField] private MonoBehaviour outputBehaviour;
        [Tooltip("Слать наклон в выход самому. Выключите, когда наклон собирает слой событий: он читает Offset и прибавляет к своему")]
        [SerializeField] private bool driveOutput = true;

        [Header("Ручное управление")]
        [SerializeField, Min(0f)] private float manualSpeed = 20f;
        [SerializeField, Min(0f)] private float manualRange = 20f;

        [Header("Клавиши")]
        [SerializeField] private Key pitchForwardKey = Key.UpArrow;
        [SerializeField] private Key pitchBackKey = Key.DownArrow;
        [SerializeField] private Key rollLeftKey = Key.LeftArrow;
        [SerializeField] private Key rollRightKey = Key.RightArrow;
        [SerializeField] private Key resetKey = Key.Backspace;
        [SerializeField] private Key shakeKey = Key.J;
        [SerializeField] private Key recoilKey = Key.K;
        [SerializeField] private Key fallKey = Key.L;

        [Header("Тряска")]
        [SerializeField, Min(0f)] private float shakeDuration = 0.5f;
        [SerializeField, Min(0f)] private float shakeAmplitude = 3f;
        [SerializeField, Min(0.01f)] private float shakeInterval = 0.04f;

        [Header("Отдача")]
        [SerializeField] private float recoilPitch = 6f;
        [SerializeField, Min(0f)] private float recoilHold = 0.1f;

        [Header("Падение")]
        [SerializeField] private float fallPitch = -12f;
        [SerializeField] private float fallRoll = 8f;
        [SerializeField, Min(0f)] private float fallHold = 2f;

        [Header("Подсказка")]
        [SerializeField] private bool showHint = true;

        private IPlatformOutput output;
        private float manualPitch;
        private float manualRoll;
        private Preset preset;
        private float presetTime;
        private float nextShakeTime;
        private Vector2 shakeOffset;
        private bool dirty;
        private Vector2 offset;
        private GUIStyle hintStyle;

        public Vector2 Offset => offset;

        public bool DriveOutput
        {
            get => driveOutput;
            set
            {
                driveOutput = value;
                dirty = true;
            }
        }

        private void OnValidate()
        {
            if (outputBehaviour == null || outputBehaviour is IPlatformOutput)
                return;

            outputBehaviour = outputBehaviour.GetComponent<IPlatformOutput>() as MonoBehaviour;
            if (outputBehaviour == null)
                Debug.LogWarning("[PlatformEmulatorKeyboard] На объекте нет компонента, реализующего IPlatformOutput.", this);
        }

        private void Awake()
        {
            output = outputBehaviour as IPlatformOutput ?? GetComponent<IPlatformOutput>();
            if (output == null)
            {
                Debug.LogError("[PlatformEmulatorKeyboard] Не найден выход IPlatformOutput. Укажите его в поле Output Behaviour.", this);
                enabled = false;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
                HandleKeys(keyboard, dt);

            bool presetActive = preset != Preset.None;
            Vector2 presetOffset = EvaluatePreset(dt);
            offset = new Vector2(manualPitch + presetOffset.x, manualRoll + presetOffset.y);

            if (driveOutput && (presetActive || dirty))
                output.SetTargetTilt(offset.x, offset.y);
            dirty = false;
        }

        private void HandleKeys(Keyboard keyboard, float dt)
        {
            float pitchInput = (IsPressed(keyboard, pitchBackKey) ? 1f : 0f) - (IsPressed(keyboard, pitchForwardKey) ? 1f : 0f);
            float rollInput = (IsPressed(keyboard, rollRightKey) ? 1f : 0f) - (IsPressed(keyboard, rollLeftKey) ? 1f : 0f);

            if (pitchInput != 0f || rollInput != 0f)
            {
                manualPitch = Mathf.Clamp(manualPitch + pitchInput * manualSpeed * dt, -manualRange, manualRange);
                manualRoll = Mathf.Clamp(manualRoll + rollInput * manualSpeed * dt, -manualRange, manualRange);
                dirty = true;
            }

            if (WasPressed(keyboard, resetKey))
            {
                manualPitch = 0f;
                manualRoll = 0f;
                preset = Preset.None;
                dirty = true;
            }

            if (WasPressed(keyboard, shakeKey))
                StartPreset(Preset.Shake);
            if (WasPressed(keyboard, recoilKey))
                StartPreset(Preset.Recoil);
            if (WasPressed(keyboard, fallKey))
                StartPreset(Preset.Fall);
        }

        private void StartPreset(Preset value)
        {
            preset = value;
            presetTime = 0f;
            nextShakeTime = 0f;
            dirty = true;
        }

        private Vector2 EvaluatePreset(float dt)
        {
            if (preset == Preset.None)
                return Vector2.zero;

            presetTime += dt;

            switch (preset)
            {
                case Preset.Shake:
                    if (presetTime >= shakeDuration)
                        return FinishPreset();
                    if (presetTime >= nextShakeTime)
                    {
                        float fade = 1f - presetTime / shakeDuration;
                        shakeOffset = Random.insideUnitCircle * (shakeAmplitude * fade);
                        nextShakeTime = presetTime + shakeInterval;
                    }
                    return shakeOffset;

                case Preset.Recoil:
                    if (presetTime >= recoilHold)
                        return FinishPreset();
                    return new Vector2(recoilPitch, 0f);

                case Preset.Fall:
                    if (presetTime >= fallHold)
                        return FinishPreset();
                    return new Vector2(fallPitch, fallRoll);

                default:
                    return FinishPreset();
            }
        }

        private Vector2 FinishPreset()
        {
            preset = Preset.None;
            dirty = true;
            return Vector2.zero;
        }

        private void OnGUI()
        {
            if (!showHint || !OperatorOverlay.Visible || Event.current.type != EventType.Repaint)
                return;

            hintStyle ??= new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false
            };

            string text = $"Платформа: {pitchForwardKey}/{pitchBackKey} тангаж, {rollLeftKey}/{rollRightKey} крен, " +
                          $"{resetKey} сброс, {shakeKey} тряска, {recoilKey} отдача, {fallKey} падение";
            Vector2 size = hintStyle.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(10f, Screen.height - size.y - 10f, size.x, size.y), text, hintStyle);
        }

        private static bool IsPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].isPressed;

        private static bool WasPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].wasPressedThisFrame;
    }
}

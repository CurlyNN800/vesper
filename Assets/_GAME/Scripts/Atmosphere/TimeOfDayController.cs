using System;
using System.Collections;
using UnityEngine;
using Vesper.Debugging;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Vesper.Atmosphere
{
    [DefaultExecutionOrder(-50)]
    public class TimeOfDayController : MonoBehaviour
    {
        [Header("Пресеты")]
        [SerializeField] private TimeOfDayPreset dusk;
        [SerializeField] private TimeOfDayPreset night;
        [SerializeField] private TimeOfDayPreset deadHour;
        [SerializeField] private TimeOfDayPreset startPreset;

        [Header("Ресурсы")]
        [SerializeField] private Material skyMaterial;
        [SerializeField] private Texture reflection;

        [Header("Плавная смена")]
        [SerializeField, Min(0f)] private float blendSeconds = 6f;
        [Tooltip("При смене активной локации плавно переходить на её пресет (лес — вечер, метро и база — ночь)")]
        [SerializeField] private bool followLocationPresets = true;

        [Header("Моргание")]
        [SerializeField, Min(0f)] private float blinkFadeOut = 0.4f;
        [SerializeField, Min(0f)] private float blinkHold = 0.3f;
        [SerializeField, Min(0f)] private float blinkFadeIn = 0.8f;

        [Header("Тестовые клавиши (Shift — через моргание)")]
        [SerializeField] private Key duskKey = Key.F5;
        [SerializeField] private Key nightKey = Key.F6;
        [SerializeField] private Key deadHourKey = Key.F7;

        [Header("Подсказка")]
        [SerializeField] private bool showHint = true;

        public static TimeOfDayController Instance { get; private set; }

        public event Action<TimeOfDayPreset> PresetChanged;

        public TimeOfDayPreset Dusk => dusk;
        public TimeOfDayPreset Night => night;
        public TimeOfDayPreset DeadHour => deadHour;
        public TimeOfDayPreset Target => target;
        public AtmosphereValues Current => current;
        public bool IsBlending => blendTime < blendDuration;
        public bool IsBlinking => blinkRoutine != null;
        public float FadeAmount => fadeVolume != null ? fadeVolume.weight : 0f;

        private Volume volume;
        private Volume fadeVolume;
        private VolumeProfile profile;
        private VolumeProfile fadeProfile;
        private Material skyInstance;
        private AtmosphereValues from;
        private AtmosphereValues current;
        private TimeOfDayPreset target;
        private float blendTime;
        private float blendDuration;
        private bool dirty = true;
        private Coroutine blinkRoutine;
        private Camera lastCamera;
        private GUIStyle hintStyle;

        public void BlendTo(TimeOfDayPreset preset) => BlendTo(preset, blendSeconds);

        public void BlendTo(TimeOfDayPreset preset, float seconds)
        {
            if (preset == null)
                return;

            from = current;
            target = preset;
            blendDuration = Mathf.Max(0f, seconds);
            blendTime = 0f;
            if (blendDuration <= 0f)
                current = preset.values;
            dirty = true;
            PresetChanged?.Invoke(preset);
        }

        public void SetImmediate(TimeOfDayPreset preset) => BlendTo(preset, 0f);

        public void BlinkTo(TimeOfDayPreset preset, Action onDark = null) =>
            BlinkTo(preset, blinkFadeOut, blinkHold, blinkFadeIn, onDark);

        public void BlinkTo(TimeOfDayPreset preset, float fadeOut, float hold, float fadeIn, Action onDark = null)
        {
            if (preset == null)
                return;

            Blink(() =>
            {
                SetImmediate(preset);
                onDark?.Invoke();
            }, fadeOut, hold, fadeIn);
        }

        public void FadeTo(float weight, float seconds)
        {
            if (blinkRoutine != null)
                StopCoroutine(blinkRoutine);
            blinkRoutine = StartCoroutine(FadeRoutine(Mathf.Clamp01(weight), seconds));
        }

        private IEnumerator FadeRoutine(float weight, float seconds)
        {
            yield return Fade(fadeVolume.weight, weight, seconds);
            blinkRoutine = null;
        }

        public void Blink(Action onDark, float fadeOut, float hold, float fadeIn)
        {
            if (blinkRoutine != null)
                StopCoroutine(blinkRoutine);
            blinkRoutine = StartCoroutine(BlinkRoutine(onDark, fadeOut, hold, fadeIn));
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[TimeOfDay] Второй TimeOfDayController отключён.", this);
                enabled = false;
                return;
            }

            Instance = this;
            profile = AtmosphereApplier.CreateProfile();
            fadeProfile = AtmosphereApplier.CreateFadeProfile();
            volume = CreateVolume("Atmosphere_Volume", profile, 10f, 1f);
            fadeVolume = CreateVolume("Blink_Volume", fadeProfile, 1000f, 0f);
            if (skyMaterial != null)
                skyInstance = new Material(skyMaterial) { name = skyMaterial.name + " (Runtime)" };

            target = startPreset != null ? startPreset : night;
            current = target != null ? target.values : AtmosphereValues.Default;
            from = current;

            foreach (var location in LocationAtmosphere.All)
                location.SetControlled(true);

            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            LocationAtmosphere.Changed += MarkDirty;
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            Instance = null;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            LocationAtmosphere.Changed -= MarkDirty;
            foreach (var location in LocationAtmosphere.All)
                location.SetControlled(false);

            Destroy(profile);
            Destroy(fadeProfile);
            if (skyInstance != null)
                Destroy(skyInstance);
        }

        public bool FollowLocationPresets
        {
            get => followLocationPresets;
            set => followLocationPresets = value;
        }

        private void OnActiveSceneChanged(Scene previous, Scene next)
        {
            dirty = true;
            if (!followLocationPresets)
                return;
            var location = LocationAtmosphere.ForScene(next);
            if (location != null && location.DefaultPreset != null && location.DefaultPreset != target)
                BlendTo(location.DefaultPreset);
        }

        private void MarkDirty() => dirty = true;

        private void Update()
        {
            HandleKeys();

            if (blendTime < blendDuration && target != null)
            {
                blendTime += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, blendTime / blendDuration);
                current = AtmosphereValues.Lerp(from, target.values, t);
                dirty = true;
            }

            EnsureCameraPostProcessing();

            if (dirty)
                Apply();
        }

        private void Apply()
        {
            dirty = false;
            var location = LocationAtmosphere.ForScene(SceneManager.GetActiveScene());
            var tuning = location != null ? location.Tuning : LocationTuning.Outdoor;
            var values = current.ForLocation(tuning);

            foreach (var other in LocationAtmosphere.All)
            {
                if (other != location)
                    other.SetMoonActive(false);
            }

            AtmosphereApplier.ApplyRender(values, skyInstance, location != null ? location.Moon : null, reflection);
            AtmosphereApplier.ApplyProfile(profile, values);
        }

        private Volume CreateVolume(string objectName, VolumeProfile volumeProfile, float priority, float weight)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = priority;
            v.weight = weight;
            v.sharedProfile = volumeProfile;
            return v;
        }

        private void EnsureCameraPostProcessing()
        {
            var camera = Camera.main;
            if (camera == null || camera == lastCamera)
                return;

            lastCamera = camera;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data != null && !data.renderPostProcessing)
            {
                data.renderPostProcessing = true;
                Debug.Log($"[TimeOfDay] Включён пост-процессинг на камере {camera.name} (нужен для атмосферы и моргания).", camera);
            }
        }

        private IEnumerator BlinkRoutine(Action onDark, float fadeOut, float hold, float fadeIn)
        {
            yield return Fade(fadeVolume.weight, 1f, fadeOut);
            onDark?.Invoke();
            Apply();
            if (hold > 0f)
                yield return new WaitForSecondsRealtime(hold);
            yield return Fade(1f, 0f, fadeIn);
            blinkRoutine = null;
        }

        private IEnumerator Fade(float a, float b, float duration)
        {
            if (duration <= 0f)
            {
                fadeVolume.weight = b;
                yield break;
            }

            for (var time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                fadeVolume.weight = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, time / duration));
                yield return null;
            }

            fadeVolume.weight = b;
        }

        private void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            var blink = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            if (WasPressed(keyboard, duskKey))
                Switch(dusk, blink);
            else if (WasPressed(keyboard, nightKey))
                Switch(night, blink);
            else if (WasPressed(keyboard, deadHourKey))
                Switch(deadHour, blink);
        }

        private void Switch(TimeOfDayPreset preset, bool blink)
        {
            if (preset == null)
                return;

            if (blink)
                BlinkTo(preset);
            else
                BlendTo(preset);
            Debug.Log($"[TimeOfDay] {(blink ? "Моргание" : "Плавно")} → {preset.name}", this);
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

            var state = target != null ? target.name : "—";
            if (IsBlending)
                state += $" ({blendTime / blendDuration:P0})";
            var text = $"Время суток: {state}. {duskKey}/{nightKey}/{deadHourKey} — плавно, Shift+ — через моргание";
            var size = hintStyle.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(Screen.width - size.x - 10f, 120f, size.x, size.y), text, hintStyle);
        }

        private static bool WasPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].wasPressedThisFrame;
    }
}

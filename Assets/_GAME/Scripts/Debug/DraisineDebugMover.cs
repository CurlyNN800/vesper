using System.Collections.Generic;
using Unity.Mathematics;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;

namespace Vesper.Debugging
{
    public class DraisineDebugMover : MonoBehaviour
    {
        [Header("Пути (по порядку)")]
        [SerializeField] private string[] trackNames = { "Forest_Track", "Metro_Track", "Base_Track" };
        [SerializeField, Min(0f)] private float startDistance;

        [Header("Скорость")]
        [SerializeField, Min(0f)] private float maxSpeed = 8f;
        [SerializeField, Min(0.1f)] private float speedStep = 1f;
        [SerializeField, Min(0.1f)] private float acceleration = 1.5f;
        [SerializeField, Min(0.1f)] private float brakeDeceleration = 4f;

        [Header("Клавиши")]
        [SerializeField] private Key fasterKey = Key.PageUp;
        [SerializeField] private Key slowerKey = Key.PageDown;
        [SerializeField] private Key brakeKey = Key.End;

        [Header("Наездник")]
        [SerializeField] private Transform rigAnchor;
        [SerializeField] private bool attachXROrigin = true;
        [SerializeField] private GameObject fallbackCamera;

        [Header("Подсказка")]
        [SerializeField] private bool showHint = true;

        private readonly List<SplineContainer> tracks = new List<SplineContainer>();
        private readonly List<float> lengths = new List<float>();
        private int trackIndex;
        private float distance;
        private float speed;
        private float targetSpeed;
        private bool braking;
        private GUIStyle hintStyle;

        private void Start()
        {
            ResolveTracks();
            distance = startDistance;
            AttachRider();
            Advance(0f);
            ApplyPose();
        }

        private void Update()
        {
            ReadInput();
            var rate = braking ? brakeDeceleration : acceleration;
            speed = Mathf.MoveTowards(speed, targetSpeed, rate * Time.deltaTime);
            Advance(speed * Time.deltaTime);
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

        private void ResolveTracks()
        {
            tracks.Clear();
            lengths.Clear();

            var found = FindObjectsByType<SplineContainer>(FindObjectsSortMode.None);
            foreach (var trackName in trackNames)
            {
                SplineContainer match = null;
                foreach (var container in found)
                {
                    if (container.name == trackName && container.Spline != null && container.Spline.Count > 1)
                    {
                        match = container;
                        break;
                    }
                }

                if (match == null)
                    break;

                tracks.Add(match);
                lengths.Add(match.Spline.GetLength());
            }

            if (tracks.Count == 0)
                Debug.LogWarning("[DraisineDebugMover] Не найден ни один путь. Откройте сцену Forest (и при желании Metro, Base).", this);

            trackIndex = Mathf.Clamp(trackIndex, 0, Mathf.Max(0, tracks.Count - 1));
        }

        private void Advance(float delta)
        {
            if (tracks.Count == 0)
                return;

            distance += delta;
            while (distance > lengths[trackIndex])
            {
                if (trackIndex + 1 >= tracks.Count)
                    ResolveTracks();

                if (trackIndex + 1 >= tracks.Count)
                {
                    distance = lengths[trackIndex];
                    speed = 0f;
                    targetSpeed = 0f;
                    return;
                }

                distance -= lengths[trackIndex];
                trackIndex++;
            }
        }

        private void ApplyPose()
        {
            if (tracks.Count == 0 || tracks[trackIndex] == null)
                return;

            var track = tracks[trackIndex];
            var t = track.Spline.ConvertIndexUnit(distance, PathIndexUnit.Distance, PathIndexUnit.Normalized);
            if (!track.Evaluate(t, out float3 position, out float3 tangent, out float3 up))
                return;

            Vector3 forward = tangent;
            if (forward.sqrMagnitude < 1e-6f)
                return;

            transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
        }

        private void AttachRider()
        {
            var anchor = rigAnchor != null ? rigAnchor : transform;

            if (attachXROrigin)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null)
                {
                    origin.transform.SetParent(anchor, false);
                    origin.transform.localPosition = Vector3.zero;
                    origin.transform.localRotation = Quaternion.identity;
                    if (fallbackCamera != null)
                        fallbackCamera.SetActive(false);
                    return;
                }
            }

            if (fallbackCamera != null)
                fallbackCamera.SetActive(Camera.main == null);
        }

        private void OnGUI()
        {
            if (!showHint)
                return;

            hintStyle ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                padding = new RectOffset(8, 8, 6, 6)
            };

            var trackLabel = tracks.Count > 0 && tracks[trackIndex] != null ? tracks[trackIndex].name : "нет пути";
            var trackLength = tracks.Count > 0 ? lengths[trackIndex] : 0f;
            var text = $"Дрезина: {speed:0.0} м/с (цель {targetSpeed:0}){(braking ? "  ТОРМОЗ" : "")}\n" +
                       $"{trackLabel}: {distance:0} / {trackLength:0} м\n" +
                       $"{fasterKey} / {slowerKey} — скорость, {brakeKey} — тормоз";
            GUI.Box(new Rect(Screen.width - 330f, 10f, 320f, 64f), text, hintStyle);
        }

        private static bool IsPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].isPressed;

        private static bool WasPressed(Keyboard keyboard, Key key) => key != Key.None && keyboard[key].wasPressedThisFrame;
    }
}

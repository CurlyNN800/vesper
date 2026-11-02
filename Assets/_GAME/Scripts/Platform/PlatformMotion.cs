using UnityEngine;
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

        private IPlatformOutput output;
        private Vector2 track;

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
        }

        private void OnDisable()
        {
            if (keyboard != null)
                keyboard.DriveOutput = true;
            output?.SetTargetTilt(0f, 0f);
        }

        private void Update()
        {
            var target = Vector2.zero;
            var playing = GameFlow.Instance == null || GameFlow.Instance.Current == GameFlow.State.Playing;
            var surface = TrackSurface.Active;
            if (surface != null && (playing || !levelWhenNotPlaying))
            {
                var tilt = surface.Tilt;
                target = new Vector2(tilt.pitch, tilt.roll) * (trackScale * PlatformSettings.Intensity);
            }

            track = smoothing > 0f
                ? Vector2.Lerp(track, target, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime))
                : target;

            var manual = keyboard != null ? keyboard.Offset : Vector2.zero;
            output.SetTargetTilt(track.x + manual.x, track.y + manual.y);
        }
    }
}

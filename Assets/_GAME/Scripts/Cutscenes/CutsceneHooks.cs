using UnityEngine;
using Vesper.Atmosphere;

namespace Vesper.Cutscenes
{
    public class CutsceneHooks : MonoBehaviour
    {
        [SerializeField] private string cutsceneId = "Cutscene";
        [SerializeField] private string title = "VESPER";
        [SerializeField, Min(0f)] private float fadeOutSeconds = 0.25f;
        [SerializeField, Min(0f)] private float fadeInSeconds = 1.8f;
        [SerializeField] private Material shellMaterial;
        [SerializeField] private Material textMaterial;

        public string Id => cutsceneId;

        public void Setup(string id, Material shell, Material text)
        {
            cutsceneId = id;
            shellMaterial = shell;
            textMaterial = text;
        }

        public void Heartbeat() => CutsceneEvents.RaiseHeartbeat(cutsceneId);

        public void Gunshot() => CutsceneEvents.RaiseGunshot(cutsceneId);

        public void PlatformTilt() => CutsceneEvents.RaisePlatformTilt(cutsceneId);

        public void Blink() => TimeOfDayController.Instance?.Blink(null, 0.15f, 0.12f, 0.45f);

        public void Black() => TimeOfDayController.Instance?.FadeTo(1f, 0f);

        public void FadeOut() => TimeOfDayController.Instance?.FadeTo(1f, fadeOutSeconds);

        public void FadeIn() => TimeOfDayController.Instance?.FadeTo(0f, fadeInSeconds);

        public void TitleOn()
        {
            TitleCard.Show(title, shellMaterial, textMaterial);
            TimeOfDayController.Instance?.FadeTo(0f, 0f);
            CutsceneEvents.RaiseTitleShown(cutsceneId);
        }

        public void TitleOff() => TitleCard.Hide();

        public void HoldDraisine() => CutscenePlayer.Instance?.Hold(true);

        public void ReleaseDraisine() => CutscenePlayer.Instance?.Hold(false);
    }
}

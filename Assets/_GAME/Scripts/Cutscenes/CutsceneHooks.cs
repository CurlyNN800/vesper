using UnityEngine;
using Vesper.Atmosphere;
using Vesper.Finale;

namespace Vesper.Cutscenes
{
    public class CutsceneHooks : MonoBehaviour
    {
        [SerializeField] private string cutsceneId = "Cutscene";
        [SerializeField] private string title = "VESPER";
        [SerializeField] private Color titleColor = new Color(0.86f, 0.84f, 0.8f);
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

        public void SetTitle(string text, Color color)
        {
            title = text;
            titleColor = color;
        }

        public void Heartbeat() => CutsceneEvents.RaiseHeartbeat(cutsceneId);

        public void Gunshot() => CutsceneEvents.RaiseGunshot(cutsceneId);

        public void PlatformTilt() => CutsceneEvents.RaisePlatformTilt(cutsceneId);

        public void FinaleShot()
        {
            CutsceneEvents.RaiseFinaleShot(cutsceneId);
            CutsceneEvents.RaiseGunshot(cutsceneId);
        }

        public void Pulse()
        {
            CutsceneEvents.RaisePulse(cutsceneId);
            CutsceneEvents.RaiseHeartbeat(cutsceneId);
        }

        public void RadioBeep()
        {
            CutsceneEvents.RaiseRadioBeep(cutsceneId);
            CutsceneEvents.RaiseCue("beep");
        }

        public void Silence() => CutsceneEvents.RaiseSilence(cutsceneId);

        public void Struggle()
        {
            CutsceneEvents.RaiseStruggle(cutsceneId);
            CutsceneEvents.RaiseCue("struggle");
        }

        public void Growl() => CutsceneEvents.RaiseCue("growl");

        public void Voice() => CutsceneEvents.RaiseCue("voice");

        public void RadioStatic() => CutsceneEvents.RaiseCue("static");

        public void MemoryOn()
        {
            MemoryLook.FadeTo(1f, 0.6f);
            CutsceneEvents.RaiseMemoryStarted(cutsceneId);
        }

        public void MemoryOff()
        {
            MemoryLook.FadeTo(0f, 1.2f);
            CutsceneEvents.RaiseMemoryEnded(cutsceneId);
        }

        public void Blink() => TimeOfDayController.Instance?.Blink(null, 0.15f, 0.12f, 0.45f);

        public void Black() => TimeOfDayController.Instance?.FadeTo(1f, 0f);

        public void FadeOut() => TimeOfDayController.Instance?.FadeTo(1f, fadeOutSeconds);

        public void FadeIn() => TimeOfDayController.Instance?.FadeTo(0f, fadeInSeconds);

        public void TitleOn()
        {
            TitleCard.Show(title, shellMaterial, textMaterial, titleColor);
            TimeOfDayController.Instance?.FadeTo(0f, 0f);
            CutsceneEvents.RaiseTitleShown(cutsceneId);
            if (cutsceneId == "Finale")
                FinaleEvents.RaiseEnded();
        }

        public void TitleOff() => TitleCard.Hide();

        public void HoldDraisine() => CutscenePlayer.Instance?.Hold(true);

        public void ReleaseDraisine() => CutscenePlayer.Instance?.Hold(false);
    }
}

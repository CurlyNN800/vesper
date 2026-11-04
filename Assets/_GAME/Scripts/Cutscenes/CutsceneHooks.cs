using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Vesper.Atmosphere;
using Vesper.Finale;
using Vesper.Glitch;
using Vesper.Level;
using Vesper.Visuals;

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
        [SerializeField, Min(0f)] private float titleWriteSeconds;

        [Header("Отравление")]
        [SerializeField, Min(1)] private int poisonSteps = 14;

        [Header("Субтитры")]
        [SerializeField] private string[] subtitleLines = new string[0];
        [SerializeField] private float[] subtitleSeconds = new float[0];

        [Header("Симуляция")]
        [SerializeField] private string[] revealLines = new string[0];
        [SerializeField] private Color revealColor = new Color(0.75f, 0.9f, 0.8f);
        [SerializeField, Min(0.05f)] private float revealSeconds = 0.35f;
        [SerializeField, Min(1f)] private float decayRadius = 14f;
        [SerializeField, Min(0.1f)] private float decaySize = 3f;
        [SerializeField, Min(1)] private int decayPieces = 10;

        private int poisonCount;
        private int revealIndex;
        private int subtitleIndex;
        private Coroutine reveal;

        public string Id => cutsceneId;

        public void Setup(string id, Material shell, Material text)
        {
            cutsceneId = id;
            shellMaterial = shell;
            textMaterial = text;
        }

        public void SetTitle(string text, Color color, float writeSeconds = 0f)
        {
            title = text;
            titleColor = color;
            titleWriteSeconds = writeSeconds;
        }

        public void SetReveal(params string[] lines) => revealLines = lines;

        public void SetSubtitles(string[] lines, float[] seconds)
        {
            subtitleLines = lines;
            subtitleSeconds = seconds;
        }

        private void OnEnable()
        {
            CutsceneEvents.Started += OnStarted;
            CutsceneEvents.Ended += OnEnded;
        }

        private void OnDisable()
        {
            CutsceneEvents.Started -= OnStarted;
            CutsceneEvents.Ended -= OnEnded;
        }

        private void OnDestroy() => GlitchKit.RestoreAll(this);

        private void OnStarted(string id)
        {
            if (id != cutsceneId)
                return;
            poisonCount = 0;
            revealIndex = 0;
            subtitleIndex = 0;
            GlitchKit.RestoreAll(this);
        }

        private void OnEnded(string id)
        {
            if (id != cutsceneId)
                return;
            GlitchKit.RestoreAll(this);
            SubtitleCard.Hide();
        }

        public void Heartbeat() => CutsceneEvents.RaiseHeartbeat(cutsceneId);

        public void Gunshot() => CutsceneEvents.RaiseGunshot(cutsceneId);

        public void PlatformTilt() => CutsceneEvents.RaisePlatformTilt(cutsceneId);

        public void FinaleShot()
        {
            poisonCount = 0;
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

        public void Shovel() => CutsceneEvents.RaiseCue("shovel");

        public void Subtitle()
        {
            if (subtitleIndex >= subtitleLines.Length)
                return;
            var seconds = subtitleIndex < subtitleSeconds.Length ? subtitleSeconds[subtitleIndex] : 3f;
            SubtitleCard.Show(subtitleLines[subtitleIndex], seconds);
            subtitleIndex++;
        }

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

        public void PoisonBeep()
        {
            poisonCount++;
            CutsceneEvents.RaisePoison(cutsceneId, Mathf.Clamp01(poisonCount / (float)poisonSteps));
        }

        public void Glitch()
        {
            GlitchLook.Pulse(0.45f, 0.9f);
            CutsceneEvents.RaiseCue("glitch");
        }

        public void GlitchHard()
        {
            GlitchLook.Pulse(1f, 2.2f);
            CutsceneEvents.RaiseCue("glitch");
        }

        public void Reveal()
        {
            if (revealLines == null || revealLines.Length == 0)
                return;
            var line = revealLines[Mathf.Min(revealIndex, revealLines.Length - 1)];
            revealIndex++;
            if (reveal != null)
                StopCoroutine(reveal);
            reveal = StartCoroutine(RevealRoutine(line));
        }

        private IEnumerator RevealRoutine(string line)
        {
            GlitchLook.Pulse(0.9f, 0.6f);
            CutsceneEvents.RaiseCue("glitch");
            TitleCard.Show(line, shellMaterial, textMaterial, revealColor);
            yield return new WaitForSecondsRealtime(revealSeconds);
            TitleCard.Hide();
            reveal = null;
        }

        public void Decay()
        {
            GlitchLook.Pulse(1f, 2.5f);
            CutsceneEvents.RaiseCue("glitch");
            var camera = Camera.main;
            if (camera == null)
                return;
            var eye = camera.transform.position;
            var rig = camera.transform.root;
            var candidates = new List<Renderer>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.isPartOfStaticBatch || r.transform.IsChildOf(rig) || r.transform.IsChildOf(transform))
                    continue;
                if (r.GetComponentInParent<DraisineDismount>() != null || r.GetComponentInParent<TitleCard>() != null)
                    continue;
                var bounds = r.bounds;
                if (bounds.size.magnitude > decaySize || (bounds.center - eye).sqrMagnitude > decayRadius * decayRadius)
                    continue;
                candidates.Add(r);
            }

            for (var i = 0; i < decayPieces && candidates.Count > 0; i++)
            {
                var index = Random.Range(0, candidates.Count);
                var target = candidates[index].transform;
                candidates.RemoveAt(index);
                var lift = Vector3.up * Random.Range(0.4f, 1.6f) + Random.insideUnitSphere * 0.4f;
                GlitchKit.Shift(this, target, lift, Random.Range(1.5f, 3.5f));
                GlitchKit.Spin(this, target, Random.onUnitSphere, Random.Range(15f, 60f));
                if (Random.value < 0.3f)
                    GlitchKit.SetVisible(this, target.gameObject, false);
            }
        }

        public void TitleOn()
        {
            TitleCard.Show(title, shellMaterial, textMaterial, titleColor, titleWriteSeconds);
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

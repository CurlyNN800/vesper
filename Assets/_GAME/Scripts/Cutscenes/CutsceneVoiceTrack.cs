using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Cutscenes
{
    [Serializable]
    public struct CutsceneVoiceLine
    {
        [Tooltip("Время от начала видео, с")]
        [Min(0f)] public float time;
        [Tooltip("Клип реплики. Пусто — Resources/Audio/<resourceId>, нет и его — заглушка")]
        public AudioClip clip;
        public string resourceId;
        [Tooltip("Субтитр. Текст только из STORY.md, иначе заглушка [ТЕКСТ: …]")]
        public string subtitle;
        [Tooltip("Длина заглушки, с")]
        [Min(0.5f)] public float stubSeconds;
        [Range(0f, 1f)] public float volume;
    }

    [CreateAssetMenu(menuName = "Vesper/Cutscene Voice Track", fileName = "Voice_")]
    public class CutsceneVoiceTrack : ScriptableObject
    {
        public List<CutsceneVoiceLine> lines = new List<CutsceneVoiceLine>();

        public void Sort() => lines.Sort((a, b) => a.time.CompareTo(b.time));

        private void OnValidate() => Sort();
    }
}

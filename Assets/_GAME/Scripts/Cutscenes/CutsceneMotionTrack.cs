using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Cutscenes
{
    public enum CutsceneMotionKind
    {
        Tilt,
        Jolt,
        Shake,
        Fall,
        Level,
        Gunshot,
        Pulse
    }

    [Serializable]
    public struct CutsceneMotionMark
    {
        [Tooltip("Время от начала видео, с")]
        [Min(0f)] public float time;
        public CutsceneMotionKind kind;
        [Tooltip("Тангаж, градусы (+ назад)")]
        public float pitch;
        [Tooltip("Крен, градусы (+ вправо)")]
        public float roll;
        [Tooltip("Длительность, с: наклон держится, рывок затухает, тряска идёт, выравнивание длится")]
        [Min(0f)] public float duration;
        [Range(0f, 1f)] public float strength;
        [Tooltip("Пометка для автора, в игре не показывается")]
        public string label;
    }

    [CreateAssetMenu(menuName = "Vesper/Cutscene Motion Track", fileName = "Motion_")]
    public class CutsceneMotionTrack : ScriptableObject
    {
        public List<CutsceneMotionMark> marks = new List<CutsceneMotionMark>();

        public void Sort() => marks.Sort((a, b) => a.time.CompareTo(b.time));

        private void OnValidate() => Sort();
    }
}

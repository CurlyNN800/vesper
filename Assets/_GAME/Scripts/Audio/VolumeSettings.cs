using System;
using UnityEngine;

namespace Vesper.Audio
{
    public static class VolumeSettings
    {
        private const string Key = "Vesper.Volume";

        public const float Step = 0.1f;

        private static float? volume;

        public static event Action<float> Changed;

        public static float Value
        {
            get
            {
                volume ??= Snap(PlayerPrefs.GetFloat(Key, 1f));
                return volume.Value;
            }
            set
            {
                var snapped = Snap(value);
                if (Mathf.Approximately(Value, snapped))
                    return;
                volume = snapped;
                PlayerPrefs.SetFloat(Key, snapped);
                PlayerPrefs.Save();
                Apply();
                Changed?.Invoke(snapped);
            }
        }

        public static string Label => $"Громкость: {Value * 100f:0}%";

        private static float Snap(float raw) => Mathf.Clamp01(Mathf.Round(raw / Step) * Step);

        private static void Apply() => AudioListener.volume = Application.isBatchMode ? 0f : Value;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init() => Apply();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            volume = null;
            Changed = null;
        }
    }
}

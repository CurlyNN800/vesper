using UnityEngine;

namespace Vesper.Decay
{
    [RequireComponent(typeof(AudioSource))]
    public class AudioDull : MonoBehaviour
    {
        public const float MaxCut = 0.38f;
        private const float OpenCutoff = 22000f;
        private const float ClosedCutoff = 1900f;

        private AudioLowPassFilter lowPass;
        private volatile float gain = 1f;

        public float Amount { get; private set; }

        public static AudioDull Attach(AudioSource source)
        {
            if (source == null)
                return null;
            var dull = source.GetComponent<AudioDull>();
            return dull != null ? dull : source.gameObject.AddComponent<AudioDull>();
        }

        private void Awake()
        {
            lowPass = GetComponent<AudioLowPassFilter>();
            if (lowPass == null)
                lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.lowpassResonanceQ = 1f;
            Apply(0f);
        }

        public void Apply(float amount)
        {
            Amount = Mathf.Clamp01(amount);
            gain = 1f - MaxCut * Amount;
            if (lowPass == null)
                return;
            lowPass.enabled = Amount > 0.01f;
            lowPass.cutoffFrequency = Mathf.Lerp(OpenCutoff, ClosedCutoff, Amount * Amount);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var g = gain;
            if (g >= 0.999f)
                return;
            for (var i = 0; i < data.Length; i++)
                data[i] *= g;
        }
    }
}

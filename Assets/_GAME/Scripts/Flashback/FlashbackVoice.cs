using UnityEngine;

namespace Vesper.Flashbacks
{
    public static class FlashbackVoice
    {
        private const int Rate = 22050;

        private struct Resonator
        {
            private float r;
            private float a1;
            private float a2;
            private float y1;
            private float y2;

            public Resonator(float frequency, float bandwidth)
            {
                r = Mathf.Exp(-Mathf.PI * bandwidth / Rate);
                a1 = 2f * r * Mathf.Cos(2f * Mathf.PI * frequency / Rate);
                a2 = r * r;
                y1 = 0f;
                y2 = 0f;
            }

            public float Step(float x)
            {
                var y = (1f - r) * x + a1 * y1 - a2 * y2;
                y2 = y1;
                y1 = y;
                return y;
            }
        }

        private struct Shape
        {
            public float seconds;
            public float from;
            public float peak;
            public float to;
            public float rise;
            public float breathiness;
            public float rough;
            public Vector3 formants;
            public float attack;
            public int seed;
        }

        private static AudioClip[] screams;
        private static AudioClip[] cries;
        private static AudioClip grunt;
        private static AudioClip breath;

        public static bool Ready => breath != null;

        public static AudioClip Breath
        {
            get
            {
                Prepare();
                return breath;
            }
        }

        public static AudioClip Grunt
        {
            get
            {
                Prepare();
                return grunt;
            }
        }

        public static AudioClip Scream()
        {
            Prepare();
            return screams[Random.Range(0, screams.Length)];
        }

        public static AudioClip Cry()
        {
            Prepare();
            return cries[Random.Range(0, cries.Length)];
        }

        public static void Prepare()
        {
            if (breath != null && grunt != null && screams != null && screams[0] != null && cries != null && cries[0] != null)
                return;
            screams = new[]
            {
                Voice("flashback_scream_1", new Shape { seconds = 1.7f, from = 190f, peak = 360f, to = 240f, rise = 0.2f, breathiness = 0.22f, rough = 0.35f, formants = new Vector3(820f, 1320f, 2600f), attack = 0.05f, seed = 11 }),
                Voice("flashback_scream_2", new Shape { seconds = 1.3f, from = 230f, peak = 410f, to = 300f, rise = 0.15f, breathiness = 0.18f, rough = 0.45f, formants = new Vector3(880f, 1400f, 2700f), attack = 0.04f, seed = 23 }),
                Voice("flashback_scream_3", new Shape { seconds = 2.1f, from = 170f, peak = 320f, to = 150f, rise = 0.3f, breathiness = 0.28f, rough = 0.3f, formants = new Vector3(760f, 1220f, 2500f), attack = 0.08f, seed = 37 })
            };
            cries = new[]
            {
                Voice("flashback_cry_1", new Shape { seconds = 0.55f, from = 210f, peak = 290f, to = 170f, rise = 0.3f, breathiness = 0.3f, rough = 0.3f, formants = new Vector3(600f, 1050f, 2450f), attack = 0.03f, seed = 41 }),
                Voice("flashback_cry_2", new Shape { seconds = 0.8f, from = 180f, peak = 260f, to = 140f, rise = 0.25f, breathiness = 0.35f, rough = 0.4f, formants = new Vector3(650f, 1150f, 2500f), attack = 0.03f, seed = 53 })
            };
            grunt = Voice("flashback_grunt", new Shape { seconds = 0.45f, from = 150f, peak = 175f, to = 110f, rise = 0.2f, breathiness = 0.45f, rough = 0.55f, formants = new Vector3(520f, 950f, 2350f), attack = 0.02f, seed = 67 });
            breath = Breathing("flashback_breath", 4, 0.95f, 79);
        }

        private static AudioClip Voice(string name, Shape s)
        {
            var count = Mathf.CeilToInt(s.seconds * Rate);
            var data = new float[count];
            var random = new System.Random(s.seed);
            var f1 = new Resonator(s.formants.x, 110f);
            var f2 = new Resonator(s.formants.y, 140f);
            var f3 = new Resonator(s.formants.z, 220f);
            var phase = 0f;
            var jitter = 0f;
            var shimmer = 1f;
            var peak = 1e-4f;
            for (var i = 0; i < count; i++)
            {
                var t = (float)i / count;
                var time = (float)i / Rate;
                var contour = t < s.rise ? Mathf.SmoothStep(s.from, s.peak, t / s.rise) : Mathf.Lerp(s.peak, s.to, (t - s.rise) / (1f - s.rise));
                if ((i & 63) == 0)
                {
                    jitter = Mathf.Clamp(jitter + ((float)random.NextDouble() - 0.5f) * 0.02f, -0.05f, 0.05f);
                    shimmer = 1f - s.rough * (float)random.NextDouble() * 0.5f;
                }

                var f0 = contour * (1f + jitter + 0.018f * Mathf.Sin(2f * Mathf.PI * 5.6f * time));
                phase += f0 / Rate;
                phase -= Mathf.Floor(phase);
                var glottal = phase < 0.6f ? Mathf.Sin(Mathf.PI * phase / 0.6f) : -0.35f * Mathf.Sin(Mathf.PI * (phase - 0.6f) / 0.4f);
                var noise = (float)random.NextDouble() * 2f - 1f;
                var source = glottal * shimmer * (1f - s.breathiness) + noise * s.breathiness;
                var voiced = f1.Step(source) + 0.7f * f2.Step(source) + 0.35f * f3.Step(source);
                var envelope = Mathf.Clamp01(time / s.attack) * Mathf.Clamp01((1f - t) / 0.3f);
                data[i] = voiced * envelope;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            return Make(name, data, 0.9f / peak);
        }

        private static AudioClip Breathing(string name, int cycles, float cycle, int seed)
        {
            var count = Mathf.CeilToInt(cycles * cycle * Rate);
            var data = new float[count];
            var random = new System.Random(seed);
            var inhale = new[] { new Resonator(900f, 400f), new Resonator(1900f, 600f), new Resonator(3200f, 900f) };
            var exhale = new[] { new Resonator(600f, 350f), new Resonator(1300f, 500f), new Resonator(2600f, 800f) };
            var peak = 1e-4f;
            var low = 0f;
            for (var i = 0; i < count; i++)
            {
                var time = (float)i / Rate;
                var c = time / cycle;
                var p = c - Mathf.Floor(c);
                var noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.25f;
                var n = noise * 0.6f + low * 0.8f;
                float value;
                if (p < 0.4f)
                {
                    var e = Mathf.Sin(Mathf.PI * p / 0.4f);
                    value = (inhale[0].Step(n) + 0.8f * inhale[1].Step(n) + 0.4f * inhale[2].Step(n)) * e * 0.55f;
                    exhale[0].Step(0f);
                    exhale[1].Step(0f);
                    exhale[2].Step(0f);
                }
                else if (p < 0.92f)
                {
                    var q = (p - 0.4f) / 0.52f;
                    var e = Mathf.Sin(Mathf.PI * Mathf.Pow(q, 0.6f)) * (1f - 0.3f * q);
                    value = (exhale[0].Step(n) + 0.7f * exhale[1].Step(n) + 0.3f * exhale[2].Step(n)) * e;
                    inhale[0].Step(0f);
                    inhale[1].Step(0f);
                    inhale[2].Step(0f);
                }
                else
                {
                    value = 0f;
                    for (var r = 0; r < 3; r++)
                    {
                        inhale[r].Step(0f);
                        exhale[r].Step(0f);
                    }
                }

                data[i] = value;
                peak = Mathf.Max(peak, Mathf.Abs(value));
            }

            return Make(name, data, 0.8f / peak);
        }

        private static AudioClip Make(string name, float[] data, float gain)
        {
            for (var i = 0; i < data.Length; i++)
                data[i] = Mathf.Clamp(data[i] * gain, -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

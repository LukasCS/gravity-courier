using UnityEngine;

namespace GravityCourier.Game
{
    /// <summary>Short sound effects made in code when the game starts, so the project has no audio files.</summary>
    public sealed class Sounds
    {
        const int Rate = 22050;
        public readonly AudioClip Flip, Pick, Deliver, Die, Finish;

        public Sounds()
        {
            Flip = Sweep("flip", 0.12f, 330f, 660f, 0.25f);
            Pick = Sweep("pick", 0.08f, 880f, 1180f, 0.2f);
            Deliver = Chord("deliver", 0.25f, new[] { 523.3f, 659.3f, 784.0f });
            Die = Noise("die", 0.3f);
            Finish = Chord("finish", 0.6f, new[] { 392.0f, 523.3f, 659.3f, 1046.5f });
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Env(int i, int n) => Mathf.Min(1f, i / 200f) * (1f - i / (float)n);

        static AudioClip Sweep(string name, float seconds, float f0, float f1, float vol)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float f = Mathf.Lerp(f0, f1, i / (float)n);
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = Mathf.Sign(Mathf.Sin(phase)) * vol * 0.5f * Env(i, n);
            }
            return Make(name, d);
        }

        static AudioClip Chord(string name, float seconds, float[] freqs)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float start = k * 0.05f;
                    if (t >= start) s += Mathf.Sin(2f * Mathf.PI * freqs[k] * (t - start));
                }
                d[i] = s / freqs.Length * 0.35f * Env(i, n);
            }
            return Make(name, d);
        }

        static AudioClip Noise(string name, float seconds)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            uint x = 12345;
            for (int i = 0; i < n; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                d[i] = ((x & 0xffff) / 32768f - 1f) * 0.3f * Env(i, n);
            }
            return Make(name, d);
        }
    }
}

using UnityEngine;

namespace GTA.Core
{
    /// <summary>
    /// Sounds synthesised in code (no downloaded files, no licences): engine loop, horn, street ambience, cash chime,
    /// impact. Loops use whole-number frequencies over 1 s (or noise cross-faded at the seam), so they repeat cleanly.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        // compared with Unity's null, not ??=: a clip destroyed when play mode ends is not a C# null, and would stay silent
        static AudioClip _engine, _horn, _ambience, _chime, _impact, _siren;

        public static AudioClip Engine => _engine != null ? _engine : _engine = Make("engine", 1f, true, (t, i, rng) =>
        {
            // 4-stroke rumble: firing pulses at 40 Hz with harmonics, plus a little mechanical noise
            double f = 40;
            double s = 0.55 * System.Math.Sin(2 * System.Math.PI * f * t) + 0.3 * System.Math.Sin(2 * System.Math.PI * f * 2 * t + 0.4)
                     + 0.18 * System.Math.Sin(2 * System.Math.PI * f * 3 * t + 1.1) + 0.1 * System.Math.Sin(2 * System.Math.PI * f * 5 * t);
            double pulse = System.Math.Pow(0.5 + 0.5 * System.Math.Sin(2 * System.Math.PI * 20 * t), 3);
            return (float)((s * (0.6 + 0.4 * pulse)) * 0.5 + (rng.NextDouble() - 0.5) * 0.06);
        });

        public static AudioClip Horn => _horn != null ? _horn : _horn = Make("horn", 1f, true, (t, i, rng) =>
        {
            double a = Soft(System.Math.Sin(2 * System.Math.PI * 415 * t)) + Soft(System.Math.Sin(2 * System.Math.PI * 494 * t));
            return (float)(a * 0.32);
        });

        public static AudioClip Ambience => _ambience != null ? _ambience : _ambience = MakeAmbience();

        public static AudioClip Chime => _chime != null ? _chime : _chime = Make("chime", 0.9f, false, (t, i, rng) =>
        {
            double e1 = System.Math.Exp(-t * 6), e2 = t > 0.12 ? System.Math.Exp(-(t - 0.12) * 5) : 0;
            return (float)(0.35 * e1 * System.Math.Sin(2 * System.Math.PI * 1318.5 * t) + 0.35 * e2 * System.Math.Sin(2 * System.Math.PI * 1760 * t));
        });

        public static AudioClip Impact => _impact != null ? _impact : _impact = Make("impact", 0.5f, false, (t, i, rng) =>
            (float)((rng.NextDouble() * 2 - 1) * System.Math.Exp(-t * 14) * 0.8 + System.Math.Sin(2 * System.Math.PI * 70 * t) * System.Math.Exp(-t * 10) * 0.6));

        /// <summary>Two-tone siren, 1.2 s loop (whole cycles in each half, so it loops without a click).</summary>
        public static AudioClip Siren => _siren != null ? _siren : _siren = Make("siren", 1.2f, true, (t, i, rng) =>
        {
            double u = t % 0.6, f = t < 0.6 ? 435 : 580;
            double edge = System.Math.Min(1, System.Math.Min(u, 0.6 - u) / 0.008);
            return (float)((Soft(System.Math.Sin(2 * System.Math.PI * f * u)) * 0.3 + 0.12 * System.Math.Sin(2 * System.Math.PI * f * 2 * u)) * edge);
        });

        static double Soft(double x) => System.Math.Tanh(x * 3) / System.Math.Tanh(3);

        delegate float Sample(double t, int i, System.Random rng);

        static AudioClip Make(string name, float seconds, bool loop, Sample f)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n]; var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float s = f((double)i / Rate, i, rng);
                if (!loop) { float fadeIn = Mathf.Clamp01(i / 200f), fadeOut = Mathf.Clamp01((n - i) / 2000f); s *= fadeIn * fadeOut; }
                data[i] = s;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>8 s of city: low traffic rumble (brown noise), wind hiss, and a few distant horns, seamless.</summary>
        static AudioClip MakeAmbience()
        {
            int n = Rate * 8, fade = Rate / 2;
            var raw = new float[n + fade]; var rng = new System.Random(11);
            double brown = 0, hp = 0, lastW = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                double w = rng.NextDouble() * 2 - 1;
                brown = (brown + 0.02 * w) / 1.02;
                hp = 0.97 * (hp + w - lastW); lastW = w;
                raw[i] = (float)(brown * 3.0 + hp * 0.015);
            }
            // distant horns
            foreach (var (start, f, len) in new[] { (1.3, 440.0, 0.35), (4.6, 392.0, 0.25), (4.95, 392.0, 0.25), (6.8, 523.0, 0.5) })
            {
                int s0 = (int)(start * Rate), l = (int)(len * Rate);
                for (int k = 0; k < l && s0 + k < raw.Length; k++)
                {
                    double t = (double)k / Rate, env = System.Math.Min(1, k / 800.0) * System.Math.Min(1, (l - k) / 1500.0);
                    raw[s0 + k] += (float)(Soft(System.Math.Sin(2 * System.Math.PI * f * t)) * 0.05 * env);
                }
            }
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < fade; i++) { float a = (float)i / fade; data[i] = data[i] * a + raw[n + i] * (1 - a); }
            var clip = AudioClip.Create("ambience", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

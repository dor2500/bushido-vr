using System;

namespace Bushido
{
    /// Offline DSP building blocks. No Unity types, so it runs on a worker thread and in a console harness.
    internal static class Synth
    {
        public const int Rate = 44100;

        public sealed class Rng
        {
            uint s;
            public Rng(int seed) { s = unchecked((uint)(seed * 2654435761L)) ^ 0x9E3779B9u; if (s == 0) s = 1; for (int i = 0; i < 4; i++) Next(); }
            uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
            public float Value => (Next() >> 8) * (1f / 16777216f);
            public float Signed => Value * 2f - 1f;
            public float Range(float a, float b) => a + (b - a) * Value;
            public int Int(int n) => (int)(Next() % (uint)n);
        }

        public enum Tap { Low, Band, High }

        /// Trapezoidal state-variable filter: stays stable while the cutoff sweeps.
        public struct Svf
        {
            float ic1, ic2, a1, a2, a3, k;
            public void Set(float hz, float q)
            {
                float g = MathF.Tan(MathF.PI * Math.Clamp(hz, 15f, Rate * 0.45f) / Rate);
                k = 1f / q; a1 = 1f / (1f + g * (g + k)); a2 = g * a1; a3 = g * a2;
            }
            public float Run(float x, Tap t)
            {
                float v3 = x - ic2, v1 = a1 * ic1 + a2 * v3, v2 = ic2 + a2 * ic1 + a3 * v3;
                ic1 = 2f * v1 - ic1; ic2 = 2f * v2 - ic2;
                return t == Tap.Low ? v2 : t == Tap.Band ? k * v1 : x - k * v1 - v2;
            }
        }

        public static int Samples(float seconds) => (int)(seconds * Rate);
        public static float[] Buffer(float seconds) => new float[Samples(seconds)];
        public static float Hz(float midi) => 440f * MathF.Pow(2f, (midi - 69f) / 12f);

        // Wraps past the end, so loops keep their tails; one-shots pass wrap = false
        static void Put(float[] b, int i, float v, bool wrap)
        {
            if (i < b.Length) b[i] += v;
            else if (wrap) b[i % b.Length] += v;
        }

        // Short fade at the end of every voice so nothing is cut off mid-wave
        static float Tail(int i, int n)
        {
            int left = n - i, k = Math.Min(400, n / 4);
            return left < k ? left / (float)k : 1f;
        }

        /// Filtered noise with a swept cutoff. attack and tau in seconds.
        public static void Noise(float[] b, Rng r, float at, float dur, float attack, float tau, Tap tap, float f0, float f1, float q, float gain)
        {
            int s = Samples(at), n = Samples(dur); var f = new Svf();
            for (int i = 0; i < n; i++)
            {
                if ((i & 15) == 0) f.Set(f0 * MathF.Pow(f1 / f0, i / (float)n), q);
                float t = i / (float)Rate;
                float e = t < attack ? t / attack : MathF.Exp(-(t - attack) / tau);
                Put(b, s + i, f.Run(r.Signed, tap) * e * Tail(i, n) * gain, false);
            }
        }

        /// Air moving past: a bell envelope instead of a struck one.
        public static void Swish(float[] b, Rng r, float at, float dur, float peak, float fLow, float fHigh, float q, float gain)
        {
            int s = Samples(at), n = Samples(dur); var f = new Svf(); var f2 = new Svf();
            for (int i = 0; i < n; i++)
            {
                float x = i / (float)n;
                float e = x < peak ? MathF.Sin(x / peak * MathF.PI / 2) : MathF.Cos((x - peak) / (1 - peak) * MathF.PI / 2);
                e = e * e * e;
                if ((i & 15) == 0) { float hz = fLow * MathF.Pow(fHigh / fLow, e); f.Set(hz, q); f2.Set(hz * 2.3f, q * 1.5f); }
                float w = r.Signed;
                Put(b, s + i, (f.Run(w, Tap.Band) + 0.4f * f2.Run(w, Tap.Band)) * e * gain, false);
            }
        }

        /// A struck resonance: decaying sine partials.
        public static void Modes(float[] b, Rng r, float at, float baseHz, float[] ratios, float[] gains, float[] taus, float gain, float detune = 0.004f, float attack = 0.0004f)
        {
            int s = Samples(at);
            for (int m = 0; m < ratios.Length; m++)
            {
                float hz = baseHz * ratios[m] * (1 + r.Signed * detune);
                if (hz > Rate * 0.45f) continue;
                double w = 2 * Math.PI * hz / Rate, ph = 0;
                int n = Math.Min(b.Length - s, Samples(taus[m] * 7f));
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    b[s + i] += (float)Math.Sin(ph) * MathF.Exp(-t / taus[m]) * Math.Min(1f, t / attack) * gains[m] * gain;
                    ph += w;
                }
            }
        }

        /// Many tiny noise ticks: fibres, splinters, shards. bias above 1 packs them near the start.
        public static void Grains(float[] b, Rng r, float at, float span, int count, float durMin, float durMax, float fMin, float fMax, float q, float bias, float gain)
        {
            for (int g = 0; g < count; g++)
            {
                float x = MathF.Pow(r.Value, bias), d = r.Range(durMin, durMax);
                float hz = fMin * MathF.Pow(fMax / fMin, r.Value);
                Noise(b, r, at + x * span, d, d * 0.06f, d * 0.28f, Tap.Band, hz, hz * 0.8f, q, gain * (1 - 0.75f * x) * r.Range(0.35f, 1f));
            }
        }

        /// Sine glide: bubbles, thumps, drum bodies.
        public static void Chirp(float[] b, int s, float dur, float f0, float f1, float bend, float attack, float tau, float gain, bool wrap = false)
        {
            int n = Samples(dur); double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                ph += 2 * Math.PI * (f1 + (f0 - f1) * MathF.Exp(-t / bend)) / Rate;
                float e = (t < attack ? t / attack : MathF.Exp(-(t - attack) / tau)) * Tail(i, n);
                Put(b, s + i, (float)Math.Sin(ph) * e * gain, wrap);
            }
        }

        /// Karplus-Strong string with a pick-position comb and an allpass for exact tuning.
        public static void Pluck(float[] b, Rng r, int at, float hz, float dur, float bright, float gain, bool wrap)
        {
            const float damp = 0.32f; // loop lowpass blend; its delay is close to damp samples
            float period = Rate / hz - damp;
            int len = (int)(period - 0.1f);
            float frac = period - len, ap = (1 - frac) / (1 + frac);
            var line = new float[len];
            var f = new Svf(); f.Set(900 + 7500 * bright, 0.7f);
            for (int i = 0; i < len; i++) line[i] = f.Run(r.Signed, Tap.Low);
            int pick = Math.Max(1, len / 7);
            var ex = new float[len];
            float mean = 0, peak = 1e-4f;
            for (int i = 0; i < len; i++) { ex[i] = line[i] - 0.85f * line[(i + len - pick) % len]; mean += ex[i]; }
            mean /= len;
            for (int i = 0; i < len; i++) { line[i] = ex[i] - mean; peak = Math.Max(peak, Math.Abs(line[i])); }
            for (int i = 0; i < len; i++) line[i] /= peak;

            float t60 = Math.Clamp(3.2f * MathF.Pow(220f / hz, 0.45f), 0.7f, 4.5f);
            float g = MathF.Pow(0.001f, 1f / (hz * t60));
            int n = Samples(dur), p = 0; float last = 0, apx = 0, apy = 0;
            for (int i = 0; i < n; i++)
            {
                float x = line[p];
                float lp = (1 - damp) * x + damp * last; last = x;
                float y = ap * lp + apx - ap * apy; apx = lp; apy = y;
                line[p] = y * g;
                if (++p == len) p = 0;
                Put(b, at + i, x * gain * Math.Min(1f, i / 24f) * Tail(i, n), wrap);
            }
        }

        /// Bamboo flute: weak harmonics, a scooped onset, late vibrato and breath tuned to the note.
        public static void Flute(float[] b, Rng r, int at, float hz, float dur, float breath, float gain, bool wrap)
        {
            int n = Samples(dur); double ph = 0; var n1 = new Svf(); var n2 = new Svf(); var air = new Svf();
            n1.Set(hz, 9); n2.Set(hz * 2, 7); air.Set(Math.Min(hz * 4.5f, 7000), 0.8f);
            float rel = Math.Min(0.35f, dur * 0.35f), vibHz = r.Range(4.4f, 5.4f), drift = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, left = dur - t;
                float e = Math.Min(1f, t / 0.09f); e = e * e * (3 - 2 * e);
                float o = Math.Clamp(left / rel, 0, 1); e *= o * o * (3 - 2 * o);
                float late = Math.Clamp((t - 0.35f) / 0.7f, 0, 1);
                float vib = MathF.Sin(2 * MathF.PI * vibHz * t) * late;
                drift += (r.Signed - drift) * 0.0004f;
                float cents = -70 * MathF.Exp(-t / 0.05f) + 16 * vib + 60 * drift - 25 * (1 - o);
                ph += 2 * Math.PI * hz * (1 + cents * 0.00057779f) / Rate;
                float w = r.Signed, amp = 0.85f + 0.15f * vib;
                float tone = (float)(Math.Sin(ph) + 0.30 * Math.Sin(2 * ph + 0.4) + 0.13 * Math.Sin(3 * ph + 1.1) + 0.04 * Math.Sin(4 * ph));
                float chuff = 1 + 2.2f * MathF.Exp(-t / 0.045f);
                float wind = (1.6f * n1.Run(w, Tap.Band) + 0.9f * n2.Run(w, Tap.Band) + 0.22f * air.Run(w, Tap.Band)) * breath * chuff;
                Put(b, at + i, (tone * 0.55f * amp + wind) * e * gain, wrap);
            }
        }

        /// Two detuned saws and a sub square through a closing lowpass.
        public static void AnalogBass(float[] b, int at, float hz, float dur, float open, float gain, bool wrap)
        {
            int n = Samples(dur); var f = new Svf(); var g = new Svf();
            float p1 = 0, p2 = 0.37f, p3 = 0, d1 = hz * 0.9965f / Rate, d2 = hz * 1.0035f / Rate;
            float d3 = hz * (hz < 60 ? 1f : 0.5f) / Rate; // a sub below 30 Hz only wastes headroom
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if ((i & 15) == 0)
                {
                    float c = hz * 1.6f + open * (0.25f + MathF.Exp(-t / 0.16f));
                    f.Set(c, 1.3f); g.Set(c * 1.4f, 0.6f);
                }
                float x = 0.5f * Saw(ref p1, d1) + 0.5f * Saw(ref p2, d2) + 0.45f * Square(ref p3, d3);
                float e = Math.Min(1f, t / 0.006f) * Math.Min(1f, (dur - t) / 0.05f) * (0.55f + 0.45f * MathF.Exp(-t / 0.3f));
                Put(b, at + i, MathF.Tanh(1.3f * g.Run(f.Run(x, Tap.Low), Tap.Low)) * e * gain, wrap);
            }
        }

        // PolyBLEP correction keeps the edges free of aliasing
        static float Blep(float p, float d)
        {
            if (p < d) { p /= d; return p + p - p * p - 1; }
            if (p > 1 - d) { p = (p - 1) / d; return p * p + p + p + 1; }
            return 0;
        }
        static float Saw(ref float p, float d) { float v = 2 * p - 1 - Blep(p, d); p += d; if (p >= 1) p -= 1; return v; }
        static float Square(ref float p, float d)
        {
            float q = p + 0.5f; if (q >= 1) q -= 1;
            float v = (p < 0.5f ? 1 : -1) + Blep(p, d) - Blep(q, d);
            p += d; if (p >= 1) p -= 1;
            return v;
        }

        public static void Drum(float[] b, Rng r, int at, float hz, float tau, float slap, float gain, bool wrap)
        {
            float d = Math.Min(tau * 6, 2.2f);
            Chirp(b, at, d, hz * 1.9f, hz, 0.028f, 0.0015f, tau, gain, wrap);
            Chirp(b, at, d * 0.5f, hz * 2.6f, hz * 1.59f, 0.02f, 0.001f, tau * 0.4f, gain * 0.35f, wrap);
            Chirp(b, at, d * 0.3f, hz * 3.6f, hz * 2.3f, 0.02f, 0.001f, tau * 0.2f, gain * 0.2f, wrap);
            int n = Samples(0.06f); var f = new Svf(); f.Set(1500, 0.8f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                Put(b, at + i, f.Run(r.Signed, Tap.Band) * Math.Min(1, t / 0.0006f) * MathF.Exp(-t / 0.011f) * Tail(i, n) * slap * gain, wrap);
            }
        }

        static readonly int[] CombLen = { 1557, 1617, 1491, 1422, 1277, 1356 }, AllpassLen = { 225, 556, 341 };

        /// Small mono room. A loop is run twice so the tail wraps without a seam.
        public static void Reverb(float[] b, float seconds, float wet, bool loop)
        {
            int nc = CombLen.Length, na = AllpassLen.Length;
            var comb = new float[nc][]; var cp = new int[nc]; var damp = new float[nc]; var fb = new float[nc];
            for (int c = 0; c < nc; c++) { comb[c] = new float[CombLen[c]]; fb[c] = MathF.Pow(0.001f, CombLen[c] / (seconds * Rate)); }
            var ap = new float[na][]; var pp = new int[na];
            for (int a = 0; a < na; a++) ap[a] = new float[AllpassLen[a]];
            for (int pass = loop ? 0 : 1; pass < 2; pass++)
                for (int i = 0; i < b.Length; i++)
                {
                    float x = b[i], y = 0;
                    for (int c = 0; c < nc; c++)
                    {
                        float o = comb[c][cp[c]]; y += o;
                        damp[c] += (o - damp[c]) * 0.55f;
                        comb[c][cp[c]] = x + damp[c] * fb[c];
                        if (++cp[c] == CombLen[c]) cp[c] = 0;
                    }
                    y *= 0.16f;
                    for (int a = 0; a < na; a++)
                    {
                        float o = ap[a][pp[a]], v = y + o * 0.5f;
                        ap[a][pp[a]] = v; y = o - v * 0.5f;
                        if (++pp[a] == AllpassLen[a]) pp[a] = 0;
                    }
                    if (pass == 1) b[i] = x + y * wet;
                }
        }

        public static void Peak(float[] b, float peak)
        {
            float m = 1e-6f;
            for (int i = 0; i < b.Length; i++) m = Math.Max(m, Math.Abs(b[i]));
            float g = peak / m;
            for (int i = 0; i < b.Length; i++) b[i] *= g;
        }

        /// One-shot mastering: no DC, both ends at zero, known peak.
        public static float[] Finish(float[] b, float peak, float drive = 0)
        {
            var hp = new Svf(); hp.Set(28, 0.7f);
            if (drive > 0) { Peak(b, 1); for (int i = 0; i < b.Length; i++) b[i] = MathF.Tanh(b[i] * (1 + drive)); }
            for (int i = 0; i < b.Length; i++) b[i] = hp.Run(b[i], Tap.High);
            int a = 20, z = Math.Min(b.Length / 4, 1300);
            for (int i = 0; i < a; i++) b[i] *= i / (float)a;
            for (int i = 0; i < z; i++) b[b.Length - 1 - i] *= i / (float)z;
            Peak(b, peak);
            return b;
        }
    }
}

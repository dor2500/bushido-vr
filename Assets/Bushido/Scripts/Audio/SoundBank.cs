using System;
using static Bushido.Synth;

namespace Bushido
{
    /// Recipes for every sound id in the contract, plus the private "air" loop for moving blades.
    internal static class SoundBank
    {
        public struct Entry { public string id; public int variations; public Entry(string i, int v) { id = i; variations = v; } }

        // Rendered in this order: what the first seconds of play need comes first
        public static readonly Entry[] All =
        {
            new Entry("ui", 3), new Entry("air", 1), new Entry("swing", 4), new Entry("cut_flesh", 4), new Entry("cut_straw", 4),
            new Entry("cut_wood", 4), new Entry("taiko", 3), new Entry("gong", 1), new Entry("launch", 3), new Entry("bounce", 3),
            new Entry("cut_glass", 3), new Entry("cut_plastic", 3), new Entry("cut_paper", 3), new Entry("cut_ink", 3),
            new Entry("cut_metal", 3), new Entry("parry", 4), new Entry("hurt", 2), new Entry("rank", 1),
        };

        static readonly float[] Steel = { 1f, 1.507f, 2.31f, 2.76f, 3.94f, 5.40f, 6.71f };
        static readonly float[] Gong = { 1f, 1.012f, 1.51f, 2.02f, 2.035f, 2.74f, 3.42f, 4.16f, 5.33f };
        static readonly float[] One = { 1f };

        // The clean edge every cut starts with, before the material answers
        static void Edge(float[] b, Rng r, float gain)
        {
            Noise(b, r, 0, 0.012f, 0.0004f, 0.003f, Tap.High, 5000, 5000, 0.7f, 0.9f * gain);
            Swish(b, r, 0, 0.11f, 0.12f, 3200, 9500, 1.6f, 0.9f * gain);
        }

        public static float[] Render(string id, int v)
        {
            int h = 17; foreach (char c in id) h = unchecked(h * 31 + c);
            var r = new Rng(unchecked(h * 101 + v * 7919));
            float k = 1 + (v - 1) * 0.06f; // each variation is also a slightly different size
            float[] b;
            switch (id)
            {
                case "air": return AirLoop(r);

                case "swing":
                    b = Synth.Buffer(0.34f + 0.03f * v);
                    Swish(b, r, 0, 0.32f + 0.03f * v, 0.45f, 260 * k, 1500 * k, 1.5f, 1f);
                    Swish(b, r, 0.05f, 0.22f, 0.5f, 1800, 5200 * k, 2.2f, 0.3f);
                    return Finish(b, 0.6f);

                case "launch":
                    b = Synth.Buffer(0.4f);
                    Chirp(b, 0, 0.25f, 210 * k, 85 * k, 0.05f, 0.004f, 0.06f, 0.8f);
                    Swish(b, r, 0.01f, 0.36f, 0.3f, 300, 1300 * k, 1.2f, 0.8f);
                    return Finish(b, 0.45f);

                case "cut_straw":
                    b = Synth.Buffer(0.45f); Edge(b, r, 0.8f);
                    Grains(b, r, 0.004f, 0.16f, 95, 0.003f, 0.013f, 1700 * k, 8500, 1.5f, 1.9f, 1.5f);
                    Noise(b, r, 0.002f, 0.2f, 0.002f, 0.045f, Tap.Band, 1500 * k, 700, 0.8f, 0.7f);
                    Chirp(b, 0, 0.16f, 190 * k, 95 * k, 0.02f, 0.001f, 0.035f, 0.55f);
                    Grains(b, r, 0.16f, 0.2f, 14, 0.004f, 0.012f, 2500, 7000, 2f, 1.2f, 0.35f);
                    return Finish(b, 0.8f, 0.5f);

                case "cut_wood":
                    b = Synth.Buffer(0.5f); Edge(b, r, 0.6f);
                    Modes(b, r, 0.001f, 410 * k, new[] { 1f, 2.42f, 3.9f, 5.8f }, new[] { 1f, 0.6f, 0.35f, 0.2f }, new[] { 0.045f, 0.028f, 0.018f, 0.01f }, 0.9f, 0.03f);
                    Modes(b, r, 0.014f, 640 * k, new[] { 1f, 2.1f }, new[] { 0.5f, 0.3f }, new[] { 0.03f, 0.015f }, 0.7f, 0.05f);
                    Grains(b, r, 0.006f, 0.12f, 26, 0.002f, 0.008f, 1200, 5200, 2.5f, 1.6f, 1.6f);
                    Chirp(b, 0, 0.2f, 240 * k, 120 * k, 0.015f, 0.001f, 0.04f, 0.6f);
                    return Finish(b, 0.8f, 0.6f);

                case "cut_glass":
                    b = Synth.Buffer(0.95f); Edge(b, r, 0.6f);
                    Noise(b, r, 0, 0.09f, 0.0005f, 0.016f, Tap.High, 3000, 3000, 0.7f, 0.9f);
                    Modes(b, r, 0, 2350 * k, new[] { 1f, 1.62f, 2.38f, 3.31f }, new[] { 0.5f, 0.45f, 0.3f, 0.2f }, new[] { 0.09f, 0.06f, 0.05f, 0.03f }, 0.7f, 0.05f);
                    for (int i = 0; i < 20; i++) // shards landing on each other
                    {
                        float x = MathF.Pow(r.Value, 1.7f);
                        Modes(b, r, 0.01f + x * 0.55f, r.Range(2700, 7600), new[] { 1f, 1.83f }, new[] { 1f, 0.5f }, new[] { r.Range(0.015f, 0.05f), 0.012f }, 0.3f * (1 - 0.8f * x), 0.1f);
                    }
                    return Finish(b, 0.7f, 0.3f);

                case "cut_plastic":
                    b = Synth.Buffer(0.5f); Edge(b, r, 0.6f);
                    Modes(b, r, 0, 330 * k, new[] { 1f, 1.7f, 2.9f }, new[] { 1f, 0.6f, 0.4f }, new[] { 0.022f, 0.016f, 0.01f }, 0.9f, 0.04f);
                    Grains(b, r, 0.003f, 0.07f, 22, 0.002f, 0.006f, 1400, 4500, 3f, 1.4f, 1.1f);
                    Wet(b, r, 0.02f, 0.3f, 14, 0.7f);
                    return Finish(b, 0.75f, 0.4f);

                case "cut_flesh": // fruit
                    b = Synth.Buffer(0.5f); Edge(b, r, 0.75f);
                    Noise(b, r, 0.002f, 0.14f, 0.002f, 0.028f, Tap.Low, 1900 * k, 500, 1.1f, 1.3f);
                    Grains(b, r, 0.003f, 0.05f, 24, 0.002f, 0.007f, 1100, 4200, 2f, 1.3f, 1.1f);
                    Chirp(b, 0, 0.16f, 260 * k, 90 * k, 0.018f, 0.001f, 0.035f, 0.8f);
                    Wet(b, r, 0.03f, 0.28f, 16, 0.6f);
                    return Finish(b, 0.8f, 0.5f);

                case "cut_metal":
                    b = Synth.Buffer(0.9f); Edge(b, r, 1f);
                    Modes(b, r, 0, 1480 * k, Steel, new[] { 0.5f, 0.6f, 0.5f, 0.4f, 0.35f, 0.25f, 0.2f }, new[] { 0.16f, 0.14f, 0.1f, 0.09f, 0.07f, 0.05f, 0.04f }, 0.6f, 0.02f);
                    Grains(b, r, 0.005f, 0.2f, 30, 0.002f, 0.006f, 4500, 12000, 2f, 1.5f, 0.8f);
                    Chirp(b, 0, 0.1f, 420, 160, 0.012f, 0.0008f, 0.02f, 0.5f);
                    return Finish(b, 0.7f, 0.4f);

                case "cut_paper":
                    b = Synth.Buffer(0.4f); Edge(b, r, 0.7f);
                    Grains(b, r, 0, 0.17f, 70, 0.002f, 0.007f, 2300 * k, 9000, 1.1f, 1.1f, 1.1f);
                    Noise(b, r, 0, 0.2f, 0.01f, 0.05f, Tap.Band, 2600 * k, 4300, 0.9f, 0.6f);
                    return Finish(b, 0.65f, 0.3f);

                case "cut_ink":
                    b = Synth.Buffer(0.85f); Edge(b, r, 0.9f);
                    Chirp(b, 0, 0.45f, 170 * k, 52 * k, 0.05f, 0.002f, 0.11f, 1.1f);
                    Noise(b, r, 0.004f, 0.5f, 0.012f, 0.1f, Tap.Low, 2600 * k, 260, 1f, 1.3f);
                    Swish(b, r, 0.05f, 0.55f, 0.25f, 300, 1700, 1.2f, 0.7f);
                    Wet(b, r, 0.12f, 0.5f, 18, 0.4f);
                    return Finish(b, 0.8f, 0.6f);

                case "parry":
                    b = Synth.Buffer(1.9f);
                    Noise(b, r, 0, 0.03f, 0.0003f, 0.005f, Tap.High, 3500, 3500, 0.7f, 1.1f);
                    Modes(b, r, 0, 1130 * k, Steel, new[] { 0.55f, 0.7f, 0.6f, 0.45f, 0.4f, 0.25f, 0.15f }, new[] { 0.5f, 0.42f, 0.33f, 0.26f, 0.17f, 0.11f, 0.08f }, 0.5f, 0.012f);
                    // The second blade rings a hair off the first, which makes the beating
                    Modes(b, r, 0.002f, 1147 * k, Steel, new[] { 0.45f, 0.5f, 0.4f, 0.3f, 0.2f, 0.1f, 0.1f }, new[] { 0.45f, 0.4f, 0.3f, 0.2f, 0.15f, 0.1f, 0.06f }, 0.5f, 0.012f);
                    Grains(b, r, 0.002f, 0.09f, 16, 0.002f, 0.006f, 5000, 11000, 2f, 1.6f, 0.7f);
                    Chirp(b, 0, 0.12f, 520, 190, 0.01f, 0.0008f, 0.025f, 0.7f);
                    Reverb(b, 1.3f, 0.35f, false);
                    return Finish(b, 0.75f, 0.4f);

                case "bounce":
                    b = Synth.Buffer(0.4f);
                    Chirp(b, 0, 0.2f, 330 * k, 130 * k, 0.012f, 0.001f, 0.04f, 1f);
                    Modes(b, r, 0, 720 * k, new[] { 1f, 1.51f, 2.4f }, new[] { 0.5f, 0.35f, 0.2f }, new[] { 0.05f, 0.035f, 0.02f }, 0.7f, 0.03f);
                    Noise(b, r, 0, 0.05f, 0.0006f, 0.01f, Tap.Low, 1800, 900, 0.8f, 0.8f);
                    return Finish(b, 0.6f, 0.3f);

                case "hurt":
                    b = Synth.Buffer(0.8f);
                    Chirp(b, 0, 0.6f, 150 * k, 46, 0.06f, 0.002f, 0.14f, 1f);
                    Noise(b, r, 0, 0.35f, 0.003f, 0.07f, Tap.Low, 1100, 160, 1f, 1.1f);
                    Modes(b, r, 0.01f, 146 * k, new[] { 1f, 1.06f, 2.0f }, new[] { 0.4f, 0.35f, 0.15f }, new[] { 0.2f, 0.2f, 0.1f }, 0.6f);
                    return Finish(b, 0.7f, 0.5f);

                case "ui": // hyoshigi clappers, very small
                    b = Synth.Buffer(0.16f);
                    Modes(b, r, 0, 1650 * (1 + 0.12f * v), new[] { 1f, 2.57f, 4.1f }, new[] { 1f, 0.35f, 0.15f }, new[] { 0.014f, 0.008f, 0.004f }, 0.8f);
                    Noise(b, r, 0, 0.012f, 0.0004f, 0.002f, Tap.Band, 4000, 4000, 1f, 0.4f);
                    return Finish(b, 0.4f);

                case "gong":
                    b = Synth.Buffer(4.5f);
                    // Upper partials bloom after the strike, as on a real tam
                    for (int i = 0; i < Gong.Length; i++)
                        Modes(b, r, 0, 88f * Gong[i], One, new[] { 0.9f / (1 + i * 0.32f) }, new[] { 1.15f / (1 + i * 0.16f) }, 0.5f, 0.002f, 0.004f + i * 0.02f);
                    Noise(b, r, 0, 2.2f, 0.12f, 0.45f, Tap.Band, 900, 420, 1.5f, 0.35f);
                    Chirp(b, 0, 0.4f, 150, 74, 0.03f, 0.003f, 0.08f, 0.6f);
                    Reverb(b, 2.2f, 0.3f, false);
                    return Finish(b, 0.7f);

                case "rank":
                    b = Synth.Buffer(2.2f);
                    int[] arp = { 62, 69, 70, 74, 81 };
                    for (int i = 0; i < arp.Length; i++) Pluck(b, r, Samples(0.001f + i * 0.055f), Hz(arp[i]), 1.7f, 0.75f, 0.55f, false);
                    Modes(b, r, 0.22f, Hz(86), new[] { 1f, 2.76f, 5.4f }, new[] { 0.3f, 0.15f, 0.06f }, new[] { 0.3f, 0.15f, 0.07f }, 0.6f);
                    Reverb(b, 1.6f, 0.4f, false);
                    return Finish(b, 0.55f);

                case "taiko":
                    b = Synth.Buffer(1.5f);
                    Drum(b, r, 0, 68 * k, 0.26f, 0.9f, 1f, false);
                    Reverb(b, 1.2f, 0.25f, false);
                    return Finish(b, 0.8f, 0.4f);
            }
            throw new ArgumentException("Unknown sound id " + id);
        }

        static void Wet(float[] b, Rng r, float at, float span, int drops, float gain)
        {
            for (int i = 0; i < drops; i++)
            {
                float x = MathF.Pow(r.Value, 1.5f), f = r.Range(420, 1500);
                Chirp(b, Samples(at + x * span), 0.05f, f, f * r.Range(1.4f, 2.1f), 0.02f, 0.003f, 0.012f, gain * 0.35f * (1 - 0.6f * x));
            }
            Noise(b, r, at, span, 0.02f, span * 0.3f, Tap.Band, 1500, 700, 0.8f, gain * 0.6f);
        }

        static float[] AirLoop(Rng r)
        {
            int n = Rate * 3 / 2, x = Rate / 4;
            var raw = new float[n + x]; var f = new Svf(); var g = new Svf(); f.Set(620, 0.9f); g.Set(2100, 1.4f);
            for (int i = -4000; i < raw.Length; i++)
            {
                float w = r.Signed, y = f.Run(w, Tap.Band) + 0.3f * g.Run(w, Tap.Band);
                if (i >= 0) raw[i] = y;
            }
            var b = new float[n];
            Array.Copy(raw, b, n);
            // Equal-power crossfade of the overhang into the start hides the seam
            for (int i = 0; i < x; i++)
            {
                float a = i / (float)x * MathF.PI / 2;
                b[i] = raw[i] * MathF.Sin(a) + raw[n + i] * MathF.Cos(a);
            }
            Peak(b, 0.6f);
            return b;
        }
    }
}

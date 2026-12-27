using System;
using static Bushido.Synth;

namespace Bushido
{
    /// Writes and renders the music. Notes come from seeded rules over Japanese pentatonic scales; nothing is quoted.
    /// Layers have different lengths (4, 8 and 12 bars), so the blend repeats only every 24 bars.
    internal static class Score
    {
        public const int Koto = 0, Lead = 1, Bass = 2, Drums = 3, Layers = 4;

        struct Mood { public float bpm; public int root, seed; public int[] scale, plan; public float drive; }

        static Mood For(int stage)
        {
            switch (stage)
            {
                case 1: // Bamboo forest: hirajoshi on A, open and slow
                    return new Mood { bpm = 76, root = 57, seed = 4021, scale = new[] { 0, 2, 3, 7, 8 }, plan = new[] { 0, 0, 3, 4 }, drive = 0.55f };
                case 2: // Moonlit rooftop: iwato on E, tense and quicker
                    return new Mood { bpm = 98, root = 52, seed = 733, scale = new[] { 0, 1, 5, 6, 10 }, plan = new[] { 0, 0, 2, 4 }, drive = 1f };
                default: // Dojo: miyako-bushi on D, formal
                    return new Mood { bpm = 86, root = 62, seed = 1187, scale = new[] { 0, 1, 5, 7, 8 }, plan = new[] { 0, 2, 3, 0 }, drive = 0.75f };
            }
        }

        static float Note(in Mood m, int degree)
        {
            int n = m.scale.Length, o = (int)MathF.Floor(degree / (float)n);
            return m.root + 12 * o + m.scale[degree - o * n];
        }

        public static float[] Render(int stage, int layer)
        {
            var m = For(stage);
            int bar = (int)Math.Round(Rate * 60.0 / m.bpm * 4.0);
            double step = bar / 16.0; // whole samples per bar keep layers of different length in step
            var b = new float[bar * (layer == Koto ? 8 : layer == Lead ? 12 : 4)];
            var r = new Rng(m.seed + layer * 131);
            switch (layer)
            {
                case Koto: WriteKoto(b, r, m, step); Reverb(b, 1.8f, 0.32f, true); break;
                case Lead: WriteLead(b, r, m, step); Reverb(b, 2.6f, 0.5f, true); break;
                case Bass: WriteBass(b, m, step); break;
                default: WriteDrums(b, r, m, step); Reverb(b, 1.4f, 0.2f, true); break;
            }
            Peak(b, 0.7f);
            return b;
        }

        static int At(int bar, float s, double step) => (int)Math.Round((bar * 16 + s) * step);

        static void WriteKoto(float[] b, Rng r, in Mood m, double step)
        {
            // One motif of rhythm and contour, answered, varied and brought back: A A' B A''
            int[][] rhythms = { new[] { 0, 3, 6, 8, 12 }, new[] { 0, 4, 6, 10, 11, 14 }, new[] { 0, 2, 3, 8, 11 }, new[] { 0, 6, 8, 9, 12, 14 } };
            var ra = rhythms[r.Int(4)]; var rb = rhythms[r.Int(4)];
            var ca = Contour(r, 6); var cb = Contour(r, 6);
            for (int bar = 0; bar < 8; bar++)
            {
                bool second = bar == 4 || bar == 5;
                var rh = second ? rb : ra; var co = second ? cb : ca;
                int chord = m.plan[bar & 3];
                Pluck(b, r, At(bar, 0, step), Hz(Note(m, chord - 5)), 3.4f, 0.35f, 0.75f, true);
                if ((bar & 1) == 1) Pluck(b, r, At(bar, 8, step), Hz(Note(m, chord - 3)), 2.8f, 0.4f, 0.45f, true);
                if (bar == 7) // a run that hands over to the repeat
                {
                    for (int i = 0; i < 8; i++)
                        Pluck(b, r, At(bar, 8 + i, step), Hz(Note(m, 8 - i)), 1.6f, 0.5f + 0.03f * i, 0.32f + 0.03f * i, true);
                    continue;
                }
                for (int i = 0; i < rh.Length; i++)
                {
                    int d = chord + co[i] + (bar == 2 || bar == 6 ? 1 : 0);
                    if (i == rh.Length - 1 && (bar & 1) == 1) d = chord;
                    float vel = (rh[i] % 8 == 0 ? 0.62f : 0.42f) * r.Range(0.88f, 1.05f);
                    int at = At(bar, rh[i], step) + (int)r.Range(0, 240); // a hand is never exactly on the grid
                    bool grace = i == 0 && r.Value < 0.45f;
                    if (grace) Pluck(b, r, at, Hz(Note(m, d + 1)), 0.12f, 0.8f, vel * 0.5f, true);
                    Pluck(b, r, at + (grace ? Samples(0.045f) : 0), Hz(Note(m, d)), 2.4f, 0.55f + 0.25f * vel, vel, true);
                    if (rh[i] == 8 && !second) Pluck(b, r, at + Samples(0.02f), Hz(Note(m, d + 5)), 1.8f, 0.7f, vel * 0.4f, true);
                }
            }
        }

        static int[] Contour(Rng r, int n)
        {
            var c = new int[n]; int d = r.Int(3);
            for (int i = 0; i < n; i++)
            {
                c[i] = d;
                d += r.Value < 0.7f ? (r.Value < 0.5f ? 1 : -1) : (r.Value < 0.5f ? 2 : -2);
                if (d > 5) d = 3; else if (d < -1) d = 1;
            }
            return c;
        }

        static void WriteLead(float[] b, Rng r, in Mood m, double step)
        {
            // Long breaths with real silence between them; the fourth phrase is left out on purpose
            float beat = (float)(step * 4 / Rate); int d = 5;
            for (int p = 0; p < 6; p++)
            {
                if (p == 3) continue;
                int bar = p * 2, chord = m.plan[bar & 3], peak = chord + 5 + r.Int(3);
                float s = p % 2 == 0 ? 2 : 4;
                float[] len = p % 2 == 0 ? new[] { 1f, 0.5f, 3f } : new[] { 1.5f, 2.5f };
                for (int i = 0; i < len.Length; i++)
                {
                    int target = i == len.Length - 1 ? chord + 5 : peak - i;
                    d += Math.Clamp(target - d, -3, 3);
                    Flute(b, r, At(bar, s, step), Hz(Note(m, d) + (m.root < 57 ? 12 : 0)), len[i] * beat + 0.06f, 0.34f, i == 0 ? 0.62f : 0.72f, true);
                    s += len[i] * 4;
                }
            }
        }

        static void WriteBass(float[] b, in Mood m, double step)
        {
            float sixteenth = (float)(step / Rate);
            bool busy = m.drive > 0.9f;
            int[] hits = busy ? new[] { 0, 2, 3, 6, 8, 10, 11, 14 } : m.drive > 0.7f ? new[] { 0, 3, 6, 8, 11, 14 } : new[] { 0, 6, 8 };
            for (int bar = 0; bar < 4; bar++)
            {
                float root = Note(m, m.plan[bar]);
                while (root > 43) root -= 12;
                for (int i = 0; i < hits.Length; i++)
                {
                    float next = i + 1 < hits.Length ? hits[i + 1] : 16;
                    float up = busy && (hits[i] == 3 || hits[i] == 11) ? 12 : 0;
                    AnalogBass(b, At(bar, hits[i], step), Hz(root + up), (next - hits[i]) * sixteenth * 0.86f, 260 + 520 * m.drive, hits[i] % 8 == 0 ? 0.8f : 0.58f, true);
                }
            }
        }

        static void WriteDrums(float[] b, Rng r, in Mood m, double step)
        {
            int[] low = m.drive > 0.9f ? new[] { 0, 6, 8, 14 } : m.drive > 0.7f ? new[] { 0, 6, 10 } : new[] { 0, 10 };
            for (int bar = 0; bar < 4; bar++)
            {
                foreach (int s in low) Drum(b, r, At(bar, s, step), 64, 0.24f, 0.55f, s == 0 ? 0.9f : 0.62f, true);
                for (int s = 4; s < 16; s += 8) Drum(b, r, At(bar, s, step), 118, 0.1f, 1f, 0.42f, true);
                for (int s = 2; s < 16; s += 2) // small high drum
                    if (s % 4 != 0 || m.drive > 0.7f) Drum(b, r, At(bar, s, step), 290, 0.035f, 1.4f, 0.13f * r.Range(0.7f, 1.1f), true);
                if (bar == 3) // roll into the top of the loop
                    for (int i = 0; i < 6; i++) Drum(b, r, At(bar, 13 + i * 0.5f, step), 96, 0.12f, 0.9f, 0.2f + 0.07f * i, true);
            }
        }
    }
}

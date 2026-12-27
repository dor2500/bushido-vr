using UnityEngine;

namespace Bushido
{
    /// Brush strokes behind moving blades: bristle lanes of uneven strength that dry out at different times.
    internal sealed class BladeTrails
    {
        const int Samples = 16, Sub = 3, Lanes = 7;
        const float Life = 0.17f, MinSpeed = 2.2f;
        static readonly float[] Strength = { 0.9f, 0.72f, 0.85f, 0.38f, 0.6f, 0.2f, 0f };
        static readonly float[] Stay = { 1f, 0.9f, 0.96f, 0.6f, 0.78f, 0.45f, 0.35f };

        class Trail
        {
            public Blade blade; public int row, count;
            public readonly Vector3[] tip = new Vector3[Samples], root = new Vector3[Samples];
            public readonly float[] age = new float[Samples], power = new float[Samples];
        }

        readonly Trail[] trails = { new Trail(), new Trail(), new Trail(), new Trail() };
        readonly int[] prev = new int[Lanes], cur = new int[Lanes];

        public void Update(FxPalette palette, float dt)
        {
            for (int b = 0; b < Services.Blades.Count; b++)
            {
                var blade = Services.Blades[b];
                if (blade != null && blade.def != null) Record(Find(blade), blade, palette);
            }
            foreach (var t in trails)
            {
                for (int i = 0; i < t.count; i++) t.age[i] += dt;
                while (t.count > 0 && t.age[t.count - 1] > Life) t.count--;
                if (t.count == 0 && (t.blade == null || !t.blade.isActiveAndEnabled)) t.blade = null;
            }
        }

        Trail Find(Blade blade)
        {
            Trail free = null;
            foreach (var t in trails) { if (t.blade == blade) return t; if (free == null && t.blade == null) free = t; }
            if (free == null) return null;
            free.blade = blade; free.count = 0;
            return free;
        }

        static void Record(Trail t, Blade blade, FxPalette palette)
        {
            if (t == null) return;
            float speed = blade.TipSpeed;
            if (t.count > 0 && (blade.Tip - t.tip[0]).sqrMagnitude > 2.2f) t.count = 0; // teleported
            float power = Mathf.Clamp01((speed - MinSpeed) / 7f);
            if (power <= 0 && (t.count == 0 || t.power[0] <= 0)) return;
            if (t.count > 0 && (blade.Tip - t.tip[0]).sqrMagnitude < 4e-6f) return;
            if (t.count == 0) t.row = palette.Row(blade.def.accent);

            int n = Mathf.Min(t.count, Samples - 1);
            for (int i = n; i > 0; i--) { t.tip[i] = t.tip[i - 1]; t.root[i] = t.root[i - 1]; t.age[i] = t.age[i - 1]; t.power[i] = t.power[i - 1]; }
            t.tip[0] = blade.Tip;
            t.root[0] = Vector3.Lerp(blade.Tip, blade.Base, 0.12f + 0.5f * power);
            t.age[0] = 0; t.power[0] = power;
            t.count = n + 1;
        }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));

        public void Draw(FxBatch g, int edgeRow)
        {
            foreach (var t in trails)
            {
                if (t.count < 2) continue;
                int steps = (t.count - 1) * Sub;
                if (!g.Room((steps + 1) * (Lanes + 2), steps * (Lanes * 6))) continue;
                int e0 = 0, e1 = 0;
                for (int s = 0; s <= steps; s++)
                {
                    int i = Mathf.Min(s / Sub, t.count - 2); float f = s / (float)Sub - i;
                    int h = Mathf.Max(i - 1, 0), j = i + 1, k = Mathf.Min(i + 2, t.count - 1);
                    Vector3 tip = Curve(t.tip[h], t.tip[i], t.tip[j], t.tip[k], f), root = Curve(t.root[h], t.root[i], t.root[j], t.root[k], f);
                    float age = Mathf.Lerp(t.age[i], t.age[j], f) / Life;
                    float power = Mathf.Lerp(t.power[i], t.power[j], f);
                    // The stroke starts at the blade already inked and thins toward its tail
                    root = Vector3.Lerp(root, tip, age * 0.5f);
                    for (int l = 0; l < Lanes; l++)
                    {
                        float a = Strength[l] * power * Mathf.Clamp01(1.15f - age / Stay[l]) * 0.85f;
                        cur[l] = g.V(Vector3.Lerp(tip, root, l / (Lanes - 1f)), FxPalette.UV(t.row, a));
                    }
                    float ea = power * Mathf.Clamp01(1 - age * 1.4f);
                    int c0 = g.V(tip, FxPalette.UV(edgeRow, ea)), c1 = g.V(Vector3.Lerp(tip, root, 0.09f), FxPalette.UV(edgeRow, 0));
                    if (s > 0)
                    {
                        for (int l = 0; l < Lanes - 1; l++) g.FaceQuad(prev[l], cur[l], cur[l + 1], prev[l + 1]);
                        g.FaceQuad(e0, c0, c1, e1);
                    }
                    e0 = c0; e1 = c1;
                    for (int l = 0; l < Lanes; l++) prev[l] = cur[l];
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Bushido
{
    /// All painted textures. Pixels are computed by pure functions, so a worker thread can prepare them
    /// during Warmup; only the upload touches Unity.
    static class TargetPaint
    {
        class Def
        {
            public int w, h;
            public Func<float, float, Color> f;
            public Lazy<Color32[]> pixels;
            public Texture2D tex;
        }

        static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();

        public static IEnumerable<string> Names => defs.Keys;
        public static bool Ready(string name) => defs[name].tex != null || defs[name].pixels.IsValueCreated;

        /// Runs on a worker thread.
        public static void Precompute()
        {
            foreach (var d in defs.Values) { var _ = d.pixels.Value; }
        }

        public static Texture2D Get(string name)
        {
            Def d = defs[name];
            if (d.tex != null) return d.tex;
            d.tex = new Texture2D(d.w, d.h, TextureFormat.RGBA32, true)
            {
                name = "Target/" + name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 2
            };
            d.tex.SetPixels32(d.pixels.Value);
            d.tex.Apply(true, true);
            d.pixels = NewPixels(d); // drops the CPU copy; recomputed only if the texture is ever lost
            return d.tex;
        }

        static Lazy<Color32[]> NewPixels(Def d) => new Lazy<Color32[]>(() =>
        {
            var px = new Color32[d.w * d.h];
            for (int y = 0; y < d.h; y++)
                for (int x = 0; x < d.w; x++)
                {
                    Color c = d.f((x + 0.5f) / d.w, (y + 0.5f) / d.h);
                    c.a = 1;
                    px[y * d.w + x] = c;
                }
            return px;
        }, LazyThreadSafetyMode.ExecutionAndPublication);

        static void Add(string name, int w, int h, Func<float, float, Color> f)
        {
            var d = new Def { w = w, h = h, f = f };
            d.pixels = NewPixels(d);
            defs[name] = d;
        }

        /// Cap texture: r is 1 at the skin, a is the angle.
        static void Cap(string name, Func<float, float, float, float, Color> f) =>
            Add(name, 256, 256, (u, v) =>
            {
                float x = u * 2 - 1, y = v * 2 - 1;
                return f(Mathf.Sqrt(x * x + y * y), Mathf.Atan2(y, x), x, y);
            });

        /// Fruit skin: d is the direction on the unit sphere, so noise has no seam.
        static void Skin(string name, Func<float, float, Vector3, Color> f) =>
            Add(name, 256, 256, (u, v) =>
            {
                float th = u * Mathf.PI * 2, ph = (v - 0.5f) * Mathf.PI, c = Mathf.Cos(ph);
                return f(u, v, new Vector3(Mathf.Cos(th) * c, Mathf.Sin(ph), Mathf.Sin(th) * c));
            });

        // ---------- Maths ----------
        static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1);
        static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);
        static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Frac(float x) => x - Mathf.Floor(x);
        static float Tri(float x) => Mathf.Abs(Frac(x) - 0.5f) * 2; // 1 at whole numbers, 0 halfway

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
            }
        }

        public static float Noise(float x, float y, float z)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float L(float a, float b, float t) => a + (b - a) * t;
            float Edge(int j, int k) => L(Hash(ix, j, k), Hash(ix + 1, j, k), fx);
            return L(L(Edge(iy, iz), Edge(iy + 1, iz), fy), L(Edge(iy, iz + 1), Edge(iy + 1, iz + 1), fy), fz);
        }

        static float Fbm(Vector3 p) => (Noise(p.x, p.y, p.z) * 4 + Noise(p.x * 2.1f + 9, p.y * 2.1f, p.z * 2.1f) * 2 + Noise(p.x * 4.3f, p.y * 4.3f + 5, p.z * 4.3f)) / 7;

        /// Noise on a cylinder: seamless in u.
        static float Wrap(float u, float v, float su, float sv, int seed = 0)
        {
            float a = u * Mathf.PI * 2, r = su / (Mathf.PI * 2);
            return Noise(Mathf.Cos(a) * r + seed * 13.7f, v * sv, Mathf.Sin(a) * r + 31.3f);
        }

        /// Cellular noise; wrap > 0 repeats every that many cells in x. Returns nearest and second nearest distance.
        static void Cells(float x, float y, int seed, int wrap, out float f1, out float f2, out float id)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            f1 = f2 = 9; id = 0;
            for (int j = iy - 1; j <= iy + 1; j++)
                for (int i = ix - 1; i <= ix + 1; i++)
                {
                    int k = wrap > 0 ? ((i % wrap) + wrap) % wrap : i;
                    float dx = i + 0.15f + 0.7f * Hash(k, j, seed) - x, dy = j + 0.15f + 0.7f * Hash(k, j, seed + 1) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < f1) { f2 = f1; f1 = d; id = Hash(k, j, seed + 2); }
                    else if (d < f2) f2 = d;
                }
        }

        /// 1 inside a ring of teardrop seeds around the centre.
        static float Seeds(float r, float a, float ring, int count, float len, float wide, float phase)
        {
            float t = a / (Mathf.PI * 2) * count + phase, id = Mathf.Floor(t);
            float jitter = (Hash(((int)id % count + count) % count, count, 5) - 0.5f) * len * 0.8f;
            float along = (r - ring - jitter) / len, across = (t - id - 0.5f) * Mathf.PI * 2 / count * ring / (wide * (0.75f + 0.35f * along));
            return 1 - Step(0.75f, 1.05f, along * along + across * across);
        }

        /// Distance to the nearest citrus membrane, in cap units.
        static float Segment(float r, float a, int count) => (1 - Tri(a / (Mathf.PI * 2) * count)) * 0 + (0.5f - Mathf.Abs(Frac(a / (Mathf.PI * 2) * count) - 0.5f)) * Mathf.PI * 2 / count * r;

        static float Line(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / Mathf.Max(dx * dx + dy * dy, 1e-9f));
            float ex = px - ax - dx * t, ey = py - ay - dy * t;
            return Mathf.Sqrt(ex * ex + ey * ey);
        }

        // ---------- Hebrew brush letters, as polylines in a unit box ----------
        // Painted straight into labels so the lettering is sliced with the bottle.
        static readonly Dictionary<char, float[][]> letters = new Dictionary<char, float[][]>
        {
            ['ח'] = new[] { new[] { .12f, 0, .12f, .92f, .88f, .92f, .88f, 0 } },
            ['ל'] = new[] { new[] { .15f, 1.35f, .15f, .92f, .85f, .92f, .85f, .55f, .4f, 0 } },
            ['ב'] = new[] { new[] { .1f, .92f, .78f, .92f, .78f, .06f }, new[] { 0, .06f, 1, .06f } },
            ['ע'] = new[] { new[] { .9f, .92f, .75f, .3f, .05f, 0 }, new[] { .2f, .92f, .45f, .16f } },
            ['נ'] = new[] { new[] { .35f, .92f, .75f, .92f, .75f, .06f, .2f, .06f } },
            ['ן'] = new[] { new[] { .3f, .92f, .62f, .92f, .62f, -.4f } },
            ['ת'] = new[] { new[] { .1f, .92f, .9f, .92f, .9f, 0 }, new[] { .26f, .92f, .26f, .06f, .05f, .06f } },
            ['ו'] = new[] { new[] { .3f, .92f, .62f, .92f, .62f, 0 } },
            ['ק'] = new[] { new[] { .1f, .92f, .9f, .92f, .9f, .5f, .55f, .1f }, new[] { .2f, .58f, .2f, -.4f } },
            ['פ'] = new[] { new[] { .48f, .5f, .15f, .5f, .15f, .92f, .85f, .92f, .85f, .06f, .1f, .06f } },
            ['ה'] = new[] { new[] { .1f, .92f, .9f, .92f, .9f, 0 }, new[] { .2f, .58f, .2f, 0 } },
            ['מ'] = new[] { new[] { .08f, .92f, .3f, .62f }, new[] { .05f, 0, .3f, .65f, .6f, .92f, .9f, .75f, .9f, .06f, .5f, .06f } },
            ['י'] = new[] { new[] { .35f, .92f, .65f, .92f, .65f, .5f } },
            ['ר'] = new[] { new[] { .1f, .92f, .75f, .92f, .9f, .75f, .9f, 0 } },
            ['ס'] = new[] { new[] { .05f, .92f, .95f, .92f }, new[] { .15f, .92f, .15f, .4f, .5f, .04f, .85f, .4f, .85f, .92f } },
        };

        static bool Narrow(char c) => c == 'ו' || c == 'ן' || c == 'י';

        static float WordWidth(string w)
        {
            float s = 0;
            foreach (char c in w) s += c == ' ' ? 0.6f : Narrow(c) ? 0.72f : 1.3f;
            return s;
        }

        /// Distance in letter heights from (x, y) to a word centred on the origin, read right to left.
        static float Word(string w, float x, float y)
        {
            float best = 9, pen = WordWidth(w) * 0.5f;
            foreach (char c in w)
            {
                if (c == ' ') { pen -= 0.6f; continue; }
                float adv = Narrow(c) ? 0.72f : 1.3f, left = pen - adv + (Narrow(c) ? -0.14f : 0.15f);
                pen -= adv;
                if (x < left - 0.3f || x > left + 1.3f) continue;
                foreach (var s in letters[c])
                    for (int i = 0; i + 3 < s.Length; i += 2)
                        best = Mathf.Min(best, Line(x - left, y + 0.46f, s[i], s[i + 1], s[i + 2], s[i + 3]));
            }
            return best;
        }

        static Color Lettering(Color under, Color ink, string w, float x, float y, float height)
        {
            float d = Word(w, x / height, y / height);
            return Mix(ink, under, Step(0.085f, 0.125f, d));
        }

        // ---------- Shared motifs ----------
        static Color WoodGrain(float u, float v, Color a, Color b)
        {
            float n = Wrap(u, v, 14, 1.6f, 3) + 0.35f * Wrap(u, v, 50, 4, 4);
            float line = Step(0.8f, 0.95f, Tri(n * 3.5f));
            return Mix(Mix(a, b, Step(0.45f, 0.6f, Frac(n * 1.7f)) * 0.5f), b, line * 0.75f);
        }

        static Color Rings(float r, float a, Color light, Color dark, Color bark, float count)
        {
            float wob = (Noise(Mathf.Cos(a) * 1.6f + 4, Mathf.Sin(a) * 1.6f + 4, r * 1.5f) - 0.5f) * 0.14f * r;
            float q = r + wob;
            float ring = Step(0.62f, 0.95f, Tri(q * count + Noise(q * 9, 0, 0) * 0.8f));
            Color c = Mix(Mix(dark, light, Step(0.1f, 0.5f, q)), dark, ring * 0.7f);
            float crack = Step(0.985f, 1f, Mathf.Cos(a * 5 + Noise(r * 6, 7, 0) * 1.5f)) * Step(0.05f, 0.2f, r) * (1 - Step(0.5f, 0.75f, r));
            c = Mix(c, dark * 0.6f, crack * 0.7f);
            return Mix(c, bark, Step(0.88f, 0.905f, r));
        }

        static Color Straw(float u, float v, int seed)
        {
            float stalk = Tri(v * 64), n = Wrap(u, v, 10, 90, seed), wide = Wrap(u, v, 5, 7, seed + 1);
            Color c = Mix(C(0xC9A94F), C(0xE3CC7C), Step(0.35f, 0.65f, n));
            c = Mix(c, C(0xA98A3A), Step(0.6f, 0.75f, wide) * 0.45f);
            return Mix(c, C(0x7A5F26), Step(0.8f, 0.98f, stalk) * 0.55f);
        }

        static Color Tatami(float u, float v, float guideAmp)
        {
            Color c = Straw(u, v, 1);
            foreach (float y in ties)
            {
                float d = Mathf.Abs(v - y);
                if (d < 0.017f) c = Mix(C(0xE9DDB8), C(0x5B4422), Mathf.Max(Step(0.6f, 0.9f, Tri(u * 26 + v * 90)), Step(0.011f, 0.015f, d)));
            }
            // The loose edge of the mat, a dark line down the back
            c = Mix(C(0x5B4422), c, Step(0.004f, 0.012f, Mathf.Abs(u - 0.25f + 0.004f * Mathf.Sin(v * 40))));
            if (guideAmp != 0)
            {
                // A slanted plane through a cylinder unrolls into a cosine
                float slope = guideAmp * Mathf.PI * 2 * Mathf.Sin(u * Mathf.PI * 2) / (0.31f / 0.85f);
                float d = Mathf.Abs(v - 0.5f - guideAmp * Mathf.Cos(u * Mathf.PI * 2)) / Mathf.Sqrt(1 + slope * slope);
                c = Mix(C(0xD42A1C), Mix(C(0xF4EBD2), c, Step(0.0085f, 0.0105f, d)), Step(0.0052f, 0.0068f, d));
            }
            return c;
        }

        static readonly float[] ties = { 0.07f, 0.31f, 0.69f, 0.93f };

        static Color Bamboo(float u, float v, Color a, Color b, Color node)
        {
            float f = Frac(v * 5);
            Color c = Mix(a, b, Step(0.4f, 0.62f, Wrap(u, v, 40, 3, 6)) * 0.55f);
            c = Mix(c, b, Step(0.55f, 0.75f, Wrap(u, v, 6, 12, 8)) * 0.5f);
            float d = f < 0.5f ? f : f - 1; // signed distance from the node, in internodes
            if (v > 0.05f && v < 0.95f)
            {
                c = Mix(c, C(0xEFEBD3), (1 - Step(0.02f, 0.07f, -d)) * (d < 0 ? 0.85f : 0)); // white bloom under the node
                c = Mix(node, c, Step(0.012f, 0.028f, Mathf.Abs(d)));
            }
            return c;
        }

        static Color Leaves(float u, float v, Color dark, Color mid, Color light, Color bark)
        {
            if (v < 0.1f) return Mix(bark, bark * 0.6f, Step(0.5f, 0.7f, Wrap(u, v, 12, 60, 2)));
            Cells(u * 12, v * 12, 40, 12, out float f1, out float f2, out float id);
            Color c = id < 0.33f ? dark : id < 0.75f ? mid : light;
            c = Mix(c, light, Step(0.55f, 0.8f, v) * 0.35f);
            return Mix(dark * 0.75f, c, Step(0.03f, 0.1f, f2 - f1));
        }

        static Color Citrus(float r, float a, int count, Color rind, Color pith, Color flesh, Color pale, float phase)
        {
            float d = Segment(r, a + phase, count);
            float fibre = Wrap(a / (Mathf.PI * 2), r, 60, 5, 9);
            Color c = Mix(flesh, pale, Step(0.55f, 0.75f, fibre) * 0.6f);
            c = Mix(c, flesh * 0.93f, Step(0.6f, 0.82f, r) * 0.5f);
            float wall = Mathf.Min(d, (0.85f - r) * 0.9f);
            c = Mix(pith, c, Step(0.016f, 0.034f, wall) * Step(0.09f, 0.12f, r));
            c = Mix(c, pith, Step(0.84f, 0.86f, r));
            float seed = count % 2 == 0 ? Seeds(r, a + phase, 0.27f, count, 0.075f, 0.03f, 0) * (Hash((int)(Frac((a + phase) / (Mathf.PI * 2) + 1) * count), 3, count) > 0.55f ? 1 : 0) : 0;
            c = Mix(c, C(0xF3E3AE), seed);
            return Mix(c, rind, Step(0.92f, 0.94f, r));
        }

        /// A paper label centred on (0, 0), sizes in metres.
        static Color Label(Color under, float x, float y, float w, float h, string word, Color paper, Color ink, Color accent)
        {
            float ex = Mathf.Abs(x) - w / 2, ey = Mathf.Abs(y) - h / 2, e = Mathf.Max(ex, ey);
            if (e > 0) return under;
            if (e > -0.0025f) return ink;
            float sx = x, sy = y - h * 0.2f;
            float sun = Mathf.Sqrt(sx * sx + sy * sy);
            Color c = Mix(accent, paper, Step(h * 0.2f, h * 0.215f, sun));
            // A cloud band across the sun
            float cloud = sy + h * 0.1f - 0.004f * Mathf.Abs(Mathf.Sin(sx * 160));
            c = Mix(paper, c, Step(0, 0.0012f, cloud));
            c = Mix(c, ink, 1 - Step(0.0006f, 0.0014f, Mathf.Abs(cloud)));
            return Lettering(c, ink, word, x, y + h * 0.27f, Mathf.Min(h * 0.24f, w * 0.88f / WordWidth(word)));
        }

        static void Milk(string name, Color milk, string word, Color ink, Color accent) =>
            Add("milk/" + name, 512, 256, (u, v) =>
            {
                // The texture spans the filled part of the bottle: 0.283 x 0.17 m, one label in front and one behind
                float x = (Frac(u * 2) - 0.5f) * 0.1415f, y = v * 0.17f - 0.078f;
                Color c = Mix(milk, milk * 0.88f, Step(0.55f, 0.7f, Wrap(u, v, 5, 2, 4)) * 0.4f);
                return Label(c, x, y, 0.105f, 0.095f, word, C(0xF6EFDC), ink, accent);
            });

        static float Star(float a, int points, float inner) => Mathf.Lerp(inner, 1, Mathf.Pow(Tri(a / (Mathf.PI * 2) * points), 1.3f));

        // ---------- The catalogue ----------
        static TargetPaint()
        {
            Color ink = C(0x17131F), vermilion = C(0xC9301E), bone = C(0xEFE6CF), indigo = C(0x27336B), gold = C(0xD9A93B);

            // Straw
            Add("tatami", 256, 512, (u, v) => Tatami(u, v, 0));
            Add("tatami/right", 256, 512, (u, v) => Tatami(u, v, 0.055f));
            Add("tatami/left", 256, 512, (u, v) => Tatami(u, v, -0.055f));
            Cap("tatami/cap", (r, a, x, y) =>
            {
                float turns = 7, s = Frac(r * turns - a / (Mathf.PI * 2));
                Cells(x * 34, y * 34, 3, 0, out float f1, out _, out float id);
                Color c = Mix(C(0xD8BF6B), C(0xF1E2A6), id);
                c = Mix(c, C(0x9B7C33), Step(0.32f, 0.5f, f1) * 0.7f);      // hollow stalk ends
                c = Mix(C(0x54401C), c, Step(0.05f, 0.17f, Mathf.Min(s, 1 - s))); // gap between the layers
                return Mix(c, C(0x7A5F26), Step(0.955f, 0.98f, r));
            });
            Add("rope", 128, 256, (u, v) => Rope(u, v, C(0xD8BE78), C(0xF0DFA6), C(0x7C602B)));
            Add("rope/festival", 128, 256, (u, v) =>
                Mathf.FloorToInt(Frac(u - v * 5) * 3) == 0 ? Rope(u, v, C(0xB92A1B), C(0xDD4A30), C(0x5E130D)) : Rope(u, v, C(0xE4DAC0), C(0xFBF5E4), C(0x8C7F66)));
            Cap("rope/cap", (r, a, x, y) =>
            {
                Cells(x * 11, y * 11, 8, 0, out float f1, out float f2, out float id);
                Color c = Mix(C(0x7C602B), Mix(C(0xD8BE78), C(0xF3E6B8), id), Step(0.02f, 0.14f, f2 - f1));
                return Mix(C(0x4E3A18), c, Step(0.02f, 0.07f, Segment(r, a + 0.5f, 3)));
            });

            // Bamboo
            Add("bamboo/green", 128, 512, (u, v) => Bamboo(u, v, C(0x6FA047), C(0x4C7F38), C(0x2C4A22)));
            Add("bamboo/gold", 128, 512, (u, v) => Bamboo(u, v, C(0xDDB651), C(0xB98B32), C(0x6B4A1C)));
            Add("bamboo/black", 128, 512, (u, v) => Bamboo(u, v, C(0x37303A), C(0x211B28), C(0x8C7A66)));
            Cap("bamboo/cap", (r, a, x, y) =>
            {
                Cells(x * 26, y * 26, 6, 0, out float f1, out _, out _);
                Color c = Mix(C(0xB08B4A), C(0xF0E3AE), Step(0.18f, 0.34f, f1 + (1 - r) * 0.25f)); // fibres crowd toward the skin
                c = Mix(C(0xF7F0D2), c, Step(0.55f, 0.72f, r));
                return Mix(c, C(0x4C7F38), Step(0.93f, 0.96f, r));
            });

            // Trees
            Add("bark/maple", 256, 256, (u, v) => Bark(u, v, C(0x7A6250), C(0x4A3730), 18, 3));
            Add("bark/pine", 256, 256, (u, v) =>
            {
                Cells(u * 7, v * 12 + Wrap(u, v, 8, 8), 21, 7, out float f1, out float f2, out float id);
                Color c = Mix(C(0x8A5638), C(0xB2744A), id);
                c = Mix(c, C(0x6B3F2A), Step(0.3f, 0.6f, f1) * 0.5f);
                return Mix(C(0x2E1C18), c, Step(0.05f, 0.16f, f2 - f1));
            });
            Add("bark/cherry", 256, 256, (u, v) =>
            {
                Color c = Mix(C(0x6E4A4A), C(0x8B6460), Step(0.4f, 0.6f, Wrap(u, v, 4, 40, 5)));
                float scar = Step(0.62f, 0.7f, Wrap(u, v, 5, 30, 11)) * Step(0.7f, 0.9f, Tri(v * 14)); // sideways lenticels
                return Mix(c, C(0xD2B098), scar);
            });
            Cap("wood/maple", (r, a, x, y) => Rings(r, a, C(0xF2DDB2), C(0xC48F55), C(0x4A3730), 9));
            Cap("wood/pine", (r, a, x, y) => Rings(r, a, C(0xF4D893), C(0xB8713A), C(0x5E3626), 7));
            Cap("wood/cherry", (r, a, x, y) => Rings(r, a, C(0xF0C9A4), C(0xA8553F), C(0x5B3A3A), 10));
            Add("leaves/maple", 256, 256, (u, v) => Leaves(u, v, C(0x9E1F1A), C(0xD8401F), C(0xF28A2E), C(0x5A4338)));
            Add("leaves/pine", 256, 256, (u, v) => Leaves(u, v, C(0x173A34), C(0x23594A), C(0x4B8A5C), C(0x5E3626)));
            Add("leaves/cherry", 256, 256, (u, v) => Leaves(u, v, C(0xD9789B), C(0xF3AFC4), C(0xFFE3EA), C(0x5B3A3A)));
            Add("leaves/bamboo", 64, 64, (u, v) => Mix(C(0x3F7A35), C(0x86B552), Step(0.05f, 0.2f, Mathf.Abs(u - 0.5f))));
            Add("wood/plank", 256, 256, (u, v) => WoodGrain(u, v, C(0x8A5F3C), C(0x4B2F20)));
            Add("moss", 128, 128, (u, v) => Mix(C(0x33492A), C(0x6C8440), Step(0.4f, 0.6f, Wrap(u, v, 14, 12, 3))));

            // Bottles
            Milk("plain", C(0xFBF7EC), "חלב ענן", indigo, vermilion);
            Milk("berry", C(0xF5AFC0), "תות ענן", C(0x8E1F3E), C(0xE8506E));
            Milk("coffee", C(0xBD8A5C), "קפה ענן", C(0x3D2215), gold);
            LiquidCap("milk/plain/cap", C(0xFFFBF0), C(0xE9E0CC), C(0xBFE0D8));
            LiquidCap("milk/berry/cap", C(0xF9BCCB), C(0xE98DA5), C(0xBFE0D8));
            LiquidCap("milk/coffee/cap", C(0xC99767), C(0xA06C40), C(0xBFE0D8));
            Cap("milk/lid", (r, a, x, y) =>
            {
                Color c = Mix(C(0xF3E9D0), vermilion, 1 - Step(0.38f, 0.42f, r));
                return Mix(c, indigo, Step(0.8f, 0.84f, r));
            });
            Add("water/moon", 512, 128, (u, v) => WaterLabel(u, v, "מי ירח", C(0x1C3F7C), C(0x0E1F45), C(0xF3E7B4), bone));
            Add("water/storm", 512, 128, (u, v) => WaterLabel(u, v, "מי סערה", C(0x1D6B5E), C(0x0D3A38), C(0xE96A3A), bone));
            LiquidCap("water/moon/cap", C(0xA9DDF4), C(0x6FBCE2), C(0xEAF8FF));
            LiquidCap("water/storm/cap", C(0xB4EBDC), C(0x76CDB9), C(0xEAFFF8));

            Fruit();

            // Metal
            Add("steel", 256, 256, (u, v) =>
            {
                float x = u * 2 - 1, y = v * 2 - 1, r = Mathf.Sqrt(x * x + y * y);
                float n = Fbm(new Vector3(x * 5, y * 5, 2));
                Color c = Mix(C(0x2B2E3B), C(0x4B5163), Step(0.45f, 0.6f, n));
                c = Mix(c, C(0x16171F), Step(0.62f, 0.7f, n) * 0.6f);
                return Mix(c, C(0x8D96AC), 1 - Step(0.012f, 0.03f, Mathf.Abs(r - 0.36f))); // engraved ring
            });
            Cap("steel/cap", (r, a, x, y) => Mix(C(0xDDE6F2), C(0xFFD9A0), Step(0.5f, 0.75f, Noise(x * 9, y * 2, 1)) * 0.6f));

            // Lanterns
            Lantern("lantern/red", C(0xD3341F), C(0x9A1D16), bone, 0);
            Lantern("lantern/white", C(0xF6E7BE), C(0xD9BC82), ink, 1);
            Lantern("lantern/indigo", C(0x34468E), C(0x202B60), gold, 2);
            Cap("lantern/cap", (r, a, x, y) => Mix(C(0xFFE7A8), C(0xF6C46A), Step(0.4f, 0.6f, Noise(x * 14, y * 14, 0))));

            // Candles
            Add("candle/red", 256, 128, (u, v) => Wax(u, v, C(0xC92C20), C(0x8F1816)));
            Add("candle/white", 256, 128, (u, v) => Wax(u, v, C(0xF7EED8), C(0xD8C6A0)));
            Add("candle/flower", 256, 256, (u, v) =>
            {
                Color c = Wax(u, v, C(0xF7EED8), C(0xDCCBA6));
                for (int i = 0; i < 6; i++)
                {
                    float dx = Frac(u - (i * 0.37f + 0.1f) + 0.5f) - 0.5f, dy = (v - 0.14f - i * 0.135f) * 1.35f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 0.12f, a = Mathf.Atan2(dy, dx) + i;
                    float petal = 0.62f + 0.38f * Mathf.Abs(Mathf.Cos(a * 2.5f));
                    c = Mix(Mix(C(0xE8506E), C(0xFBC3D0), Step(0.2f, 0.9f, r)), c, Step(petal - 0.05f, petal + 0.03f, r));
                    c = Mix(gold, c, Step(0.16f, 0.22f, r));
                }
                return c;
            });
            Cap("candle/red/cap", (r, a, x, y) => WaxCap(r, a, C(0xE25A44), C(0xC92C20)));
            Cap("candle/white/cap", (r, a, x, y) => WaxCap(r, a, C(0xFFF9E8), C(0xE6D7B4)));

            // Paper
            Add("scroll", 256, 512, (u, v) =>
            {
                float bx = Mathf.Min(u, 1 - u), by = Mathf.Min(v, 1 - v) * 2.1f;
                if (bx < 0.1f || by < 0.2f)
                {
                    float d = Mathf.Max(Step(0.7f, 0.85f, Tri(u * 12 + v * 25)), Step(0.7f, 0.85f, Tri(u * 12 - v * 25)));
                    return Mix(indigo, gold, d * 0.55f);
                }
                Color c = Mix(bone, C(0xDCCBA3), Fbm(new Vector3(u * 6, v * 12, 0)) * 0.7f);
                float sx = (u - 0.62f), sy = (v - 0.7f) * 2.1f;
                c = Mix(vermilion, c, Step(0.135f, 0.142f, Mathf.Sqrt(sx * sx + sy * sy)));
                float peak = 0.3f + 0.22f * Mathf.Exp(-Mathf.Abs(u - 0.4f) * 5) + 0.02f * Noise(u * 14, 0, 0);
                if (v < peak)
                {
                    float snow = peak - v - 0.05f - 0.03f * Tri(u * 9);
                    c = Mix(Mix(bone, ink, Step(0, 0.008f, snow)), bone, Step(0.03f, 0.26f, peak - v)); // ink fading into mist
                }
                for (int i = 0; i < 3; i++) // waves
                {
                    float w = v - (0.15f + i * 0.03f) - 0.008f * Mathf.Sin(u * 30 + i * 2);
                    c = Mix(ink, c, Step(0.0015f, 0.004f, Mathf.Abs(w)));
                }
                return c;
            });
            Add("talisman", 128, 256, (u, v) =>
            {
                float x = (u - 0.5f) * 0.1f, y = (v - 0.5f) * 0.28f;
                Color c = Mix(C(0xF3E3A9), C(0xDDC27A), Step(0.45f, 0.65f, Fbm(new Vector3(u * 5, v * 12, 3))) * 0.6f);
                float frame = Mathf.Abs(Mathf.Max(Mathf.Abs(x) - 0.041f, Mathf.Abs(y) - 0.13f));
                float d = frame - 0.001f;
                float eye = Mathf.Sqrt(x * x + (y - 0.07f) * (y - 0.07f));
                d = Mathf.Min(d, Mathf.Abs(eye - 0.025f) - 0.002f, eye - 0.008f);
                // An invented charm: a falling bolt through three bars
                d = Mathf.Min(d, Line(x, y, 0, 0.04f, -0.012f, 0) - 0.0028f, Line(x, y, -0.012f, 0, 0.012f, -0.02f) - 0.0028f);
                d = Mathf.Min(d, Line(x, y, 0.012f, -0.02f, 0, -0.105f) - 0.0025f);
                for (int i = 0; i < 3; i++) d = Mathf.Min(d, Line(x, y, -0.026f + i * 0.004f, -0.045f - i * 0.018f, 0.026f - i * 0.004f, -0.041f - i * 0.018f) - 0.002f);
                return Mix(vermilion, c, Step(0, 0.0012f, d));
            });
            Umbrella("umbrella/red", vermilion, C(0x8E1C16), bone);
            Umbrella("umbrella/indigo", indigo, C(0x161D45), gold);
            Cap("paper/cap", (r, a, x, y) => Mix(C(0xFFF8E4), C(0xDCCBA3), Step(0.5f, 0.7f, Noise(x * 20, y * 20, 0))));
        }

        static Color Rope(float u, float v, Color a, Color b, Color dark)
        {
            float t = u - v * 5; // matches the twist of the mesh
            Color c = Mix(a, b, Step(0.4f, 0.6f, Noise(Mathf.Cos(t * 6.2832f) * 5 + 9, Mathf.Sin(t * 6.2832f) * 5 + 9, v * 14)));
            c = Mix(c, dark, Step(0.75f, 0.95f, Tri(t * 18)) * 0.4f);
            return Mix(c, dark, Step(0.8f, 0.97f, Tri(t * 3)));
        }

        static Color Bark(float u, float v, Color a, Color b, float su, float sv)
        {
            float n = Wrap(u, v, su, sv, 7) * 0.7f + Wrap(u, v, su * 3, sv * 3, 9) * 0.3f;
            return Mix(Mix(a, b, Step(0.42f, 0.55f, n)), b * 0.55f, Step(0.62f, 0.7f, n));
        }

        static void LiquidCap(string name, Color c1, Color c2, Color glass) => Cap(name, (r, a, x, y) =>
        {
            float swirl = Tri(r * 2.2f + Noise(x * 2 + 5, y * 2 + 5, 1) * 1.6f + a / 6.2832f);
            Color c = Mix(c1, c2, Step(0.7f, 0.85f, swirl) * 0.7f);
            Cells(x * 5, y * 5, 14, 0, out float f1, out _, out float id);
            float ring = Mathf.Abs(f1 - 0.1f - id * 0.12f);
            c = Mix(Color.white, c, id > 0.6f ? Step(0.015f, 0.05f, ring) : 1);
            return Mix(c, glass, Step(0.9f, 0.93f, r));
        });

        static Color WaterLabel(float u, float v, string word, Color top, Color bottom, Color moon, Color text)
        {
            float x = (Frac(u * 2) - 0.5f) * 0.11f, y = (v - 0.5f) * 0.07f;
            Color c = Mix(bottom, top, Step(0.2f, 0.9f, v));
            float mx = x + 0.034f, my = y - 0.013f;
            c = Mix(moon, c, Step(0.0105f, 0.0113f, Mathf.Sqrt(mx * mx + my * my)));
            for (int i = 0; i < 3; i++)
            {
                float w = y + 0.02f + i * 0.005f - 0.0022f * Mathf.Sin(u * Mathf.PI * 2 * 12 + i * 1.7f);
                c = Mix(text, c, Step(0.0004f, 0.0011f, Mathf.Abs(w)));
            }
            c = Lettering(c, text, word, x - 0.008f, y - 0.002f, Mathf.Min(0.018f, 0.075f / WordWidth(word)));
            return Mix(text, c, Step(0.03f, 0.05f, Mathf.Min(v, 1 - v)));
        }

        static void Lantern(string name, Color a, Color b, Color mark, int emblem) => Add(name, 512, 256, (u, v) =>
        {
            Color c = Mix(a, b, Step(0.75f, 0.95f, Tri(v * 9)) * 0.8f);          // bamboo hoops under the paper
            c = Mix(c, a * 1.1f, Step(0.3f, 0.55f, 0.5f - Mathf.Abs(v - 0.5f)) * 0.4f);
            float x = (Frac(u * 2) - 0.5f) * 0.47f, y = (v - 0.5f) * 0.32f, r = Mathf.Sqrt(x * x + y * y), t = Mathf.Atan2(y, x);
            float d;
            if (emblem == 0) // sun over three waves
            {
                d = Mathf.Max(r - 0.075f, -(y + 0.012f));
                for (int i = 0; i < 3; i++)
                    d = Mathf.Min(d, Mathf.Max(Mathf.Abs(y + 0.03f + i * 0.02f - 0.005f * Mathf.Sin(x * 90 + i)) - 0.0045f, r - 0.085f));
            }
            else if (emblem == 1) // brush circle, thinning as the ink runs out
            {
                float turn = Frac(t / 6.2832f + 0.35f);
                d = Mathf.Abs(r - 0.07f) - Mathf.Lerp(0.017f, 0.003f, turn) + 0.006f * turn * Noise(t * 20, r * 300, 0);
            }
            else // five-petalled flower in a ring
            {
                float petal = 0.03f + 0.026f * Mathf.Abs(Mathf.Cos(t * 2.5f));
                d = Mathf.Min(Mathf.Max(r - petal, 0.012f - r), Mathf.Abs(r - 0.075f) - 0.005f);
            }
            return Mix(mark, c, Step(0, 0.002f, d));
        });

        static Color Wax(float u, float v, Color a, Color b)
        {
            float drip = 0.86f - 0.3f * Mathf.Pow(Wrap(u, 0, 14, 1, 3), 2.5f);
            Color c = Mix(a, b, Step(0.5f, 0.7f, Wrap(u, v, 6, 3, 1)) * 0.35f);
            c = Mix(c, Mix(a, Color.white, 0.25f), Step(drip, drip + 0.02f, v));
            return Mix(c, b, 1 - Step(0.008f, 0.025f, Mathf.Abs(v - drip)));
        }

        static Color WaxCap(float r, float a, Color light, Color skin)
        {
            Color c = Mix(light, skin, Step(0.8f, 0.95f, Tri(r * 5)) * 0.5f); // built up layer by layer
            c = Mix(c, skin, Step(0.88f, 0.92f, r));
            c = Mix(C(0xD9C08A), c, Step(0.16f, 0.2f, r));
            return Mix(C(0x3A2A1C), c, Step(0.06f, 0.1f, r));
        }

        static void Umbrella(string name, Color a, Color b, Color band) => Add(name, 512, 256, (u, v) =>
        {
            // v runs from the rim (0) to the top (1)
            Color c = Mix(a, b, Step(0.5f, 0.7f, Wrap(u, v, 20, 5, 2)) * 0.3f);
            c = Mix(c, band, 1 - Step(0.075f, 0.085f, Mathf.Abs(v - 0.45f)));
            c = Mix(c, band, 1 - Step(0.012f, 0.02f, Mathf.Abs(v - 0.06f)));
            float rib = (0.5f - Mathf.Abs(Frac(u * 24) - 0.5f)) / 24 * 2.64f * (1 - v); // metres from the rib
            c = Mix(b * 0.6f, c, Step(0.002f, 0.005f, rib));
            return Mix(C(0x1B1622), c, Step(0.9f, 0.915f, 1 - v + 0.82f));
        });

        // ---------- Fruit ----------
        static void Fruit()
        {
            Skin("watermelon", (u, v, d) =>
            {
                float wob = (Fbm(d * 7) - 0.5f) * 0.9f, s = Tri(u * 9 + wob * 0.55f);
                Color c = Mix(C(0x7DB24A), C(0x9CC95B), Fbm(d * 9));
                return Mix(c, C(0x1F4D2B), Step(0.42f, 0.52f, s));
            });
            Cap("watermelon/cap", (r, a, x, y) =>
            {
                Color c = Mix(C(0xE93A3F), C(0xF7646A), Step(0.4f, 0.62f, Noise(x * 6, y * 6, 1)) * 0.6f);
                c = Mix(c, C(0xFF8D86), 1 - Step(0.05f, 0.3f, r));
                float seed = Mathf.Max(Seeds(r, a, 0.42f, 9, 0.07f, 0.034f, 0.2f), Seeds(r, a, 0.66f, 14, 0.07f, 0.034f, 0));
                c = Mix(c, C(0x26161A), seed);
                c = Mix(c, C(0xFBE3C6), Step(0.82f, 0.86f, r));
                c = Mix(c, C(0xBBD98A), Step(0.89f, 0.93f, r));
                return Mix(c, C(0x1F4D2B), Step(0.955f, 0.97f, r));
            });

            Skin("orange", (u, v, d) => Peel(d, C(0xF58A1F), C(0xE2700F), C(0xFFB04A), v));
            Cap("orange/cap", (r, a, x, y) => Citrus(r, a, 10, C(0xF08218), C(0xFFF0CF), C(0xFB9A24), C(0xFFC05A), 0.2f));
            Skin("lemon", (u, v, d) => Peel(d, C(0xF7D930), C(0xE5BD18), C(0xFFF07C), v));
            Cap("lemon/cap", (r, a, x, y) => Citrus(r, a, 8, C(0xF2CF22), C(0xFFFBE2), C(0xF8E36A), C(0xFFF4A8), 0));

            Skin("apple", (u, v, d) =>
            {
                float streak = Wrap(u, v, 46, 3, 2);
                Color c = Mix(C(0xC41E24), C(0xE64A33), Step(0.5f, 0.72f, streak));
                c = Mix(c, C(0xE9C04A), Step(0.86f, 0.99f, v + streak * 0.1f)); // yellow around the stem
                Cells(u * 22, v * 14, 4, 22, out float f1, out _, out float id);
                return Mix(C(0xF6C98A), c, id > 0.5f ? Step(0.04f, 0.08f, f1) : 1);
            });
            Cap("apple/cap", (r, a, x, y) =>
            {
                Color c = Mix(C(0xFBF0C8), C(0xF1DDA0), Step(0.45f, 0.65f, Noise(x * 5, y * 5, 2)) * 0.6f);
                float star = 0.34f * Star(a, 5, 0.45f);
                c = Mix(C(0xE2C67E), c, Step(0.008f, 0.025f, Mathf.Abs(r - star)));
                c = Mix(c, C(0xEBD596), 1 - Step(star - 0.02f, star, r));
                c = Mix(c, C(0x4A2616), Seeds(r, a, 0.18f, 5, 0.075f, 0.036f, 0.5f));
                c = Mix(c, C(0xCFE08C), 1 - Step(0.006f, 0.016f, Mathf.Abs(r - 0.62f - 0.03f * Mathf.Cos(a * 5))));
                return Mix(c, C(0xC41E24), Step(0.955f, 0.97f, r));
            });

            Skin("kiwi", (u, v, d) =>
            {
                float n = Wrap(u, v, 90, 12, 3);
                Color c = Mix(C(0x7B5B33), C(0xA0793F), Step(0.45f, 0.7f, n));
                return Mix(c, C(0x4C3720), Step(0.93f, 0.98f, Mathf.Abs(d.y)));
            });
            Cap("kiwi/cap", (r, a, x, y) =>
            {
                float ray = Wrap(a / 6.2832f, r, 40, 1, 5);
                Color c = Mix(C(0x6FAF2C), C(0x9DD03F), Step(0.4f, 0.65f, ray));
                float core = 0.24f + 0.05f * ray;
                c = Mix(c, C(0xC8E57A), (1 - Step(core, core + 0.28f, r)) * 0.8f);
                c = Mix(C(0xF6F6D4), c, Step(core - 0.03f, core, r));
                float seed = Mathf.Max(Seeds(r, a, 0.42f, 30, 0.045f, 0.021f, 0), Seeds(r, a, 0.53f, 26, 0.045f, 0.021f, 0.4f));
                c = Mix(c, C(0x1C1712), seed);
                c = Mix(c, C(0x5C9626), Step(0.86f, 0.9f, r));
                return Mix(c, C(0x7B5B33), Step(0.955f, 0.97f, r));
            });

            Skin("pomegranate", (u, v, d) =>
            {
                float n = Fbm(d * 4);
                Color c = Mix(C(0xB3202E), C(0xD9493C), Step(0.45f, 0.6f, n));
                c = Mix(c, C(0xE8A25A), Step(0.62f, 0.75f, n) * 0.6f);
                return Mix(c, C(0x7A1522), Step(0.8f, 0.95f, Tri(u * 6)) * 0.3f);
            });
            Cap("pomegranate/cap", (r, a, x, y) =>
            {
                Cells(x * 7.5f, y * 7.5f, 17, 0, out float f1, out float f2, out float id);
                Color aril = Mix(C(0xB0122B), C(0xE0304A), id);
                aril = Mix(C(0xFF9AA5), aril, Step(0.1f, 0.22f, Mathf.Abs(f1 - 0.05f)));
                Color pith = C(0xF8E2B4), c = Mix(pith, aril, Step(0.05f, 0.14f, f2 - f1));
                float wall = Segment(r, a + 0.35f * Mathf.Sin(r * 5), 6);
                c = Mix(pith, c, Step(0.03f, 0.05f, wall) * Step(0.1f, 0.13f, r));
                c = Mix(c, pith, Step(0.84f, 0.88f, r));
                return Mix(c, C(0xB3202E), Step(0.94f, 0.96f, r));
            });

            Skin("pineapple", (u, v, d) =>
            {
                float p = u * 9 + v * 7, q = -u * 9 + v * 7, e = 1 - Mathf.Max(Tri(p), Tri(q));
                float cx = Frac(p) - 0.5f, cy = Frac(q) - 0.5f, eye = Mathf.Sqrt(cx * cx + cy * cy);
                Color c = Mix(C(0xE7A62E), C(0xB9772A), Step(0.45f, 0.65f, Fbm(d * 6)));
                c = Mix(c, C(0x7C8B33), Step(0.6f, 0.95f, v) * 0.7f);
                c = Mix(C(0x5A3517), c, Step(0.08f, 0.24f, e));
                return Mix(C(0x6B3F1C), c, Step(0.07f, 0.15f, eye));
            });
            Cap("pineapple/cap", (r, a, x, y) =>
            {
                float f = Wrap(a / 6.2832f, r, 55, 3, 7);
                Color c = Mix(C(0xF6C934), C(0xFFE57A), Step(0.4f, 0.6f, f));
                c = Mix(c, C(0xE0A61F), Step(0.8f, 0.95f, Tri(a / 6.2832f * 14 + r)) * Step(0.35f, 0.6f, r) * 0.6f);
                c = Mix(C(0xFFF0B0), c, Step(0.2f, 0.25f, r));
                float edge = r + 0.04f * Tri(a / 6.2832f * 16);
                c = Mix(c, C(0xFFE9A0), Step(0.86f, 0.9f, edge));
                return Mix(c, C(0x7A4A1C), Step(0.95f, 0.975f, edge));
            });

            Skin("coconut", (u, v, d) =>
            {
                float n = Wrap(u, v, 70, 5, 1);
                Color c = Mix(C(0x6A4326), C(0x94663A), Step(0.4f, 0.65f, n));
                c = Mix(c, C(0x3B2314), Step(0.7f, 0.8f, Wrap(u, v, 30, 3, 2)));
                for (int i = 0; i < 3; i++) // the three eyes
                {
                    float t = i * 2.0944f, ex = d.x - 0.2f * Mathf.Cos(t), ez = d.z - 0.2f * Mathf.Sin(t);
                    if (d.y > 0) c = Mix(C(0x21130C), c, Step(0.075f, 0.1f, Mathf.Sqrt(ex * ex + ez * ez)));
                }
                return c;
            });
            Cap("coconut/cap", (r, a, x, y) =>
            {
                Color c = Mix(C(0xFFFDF4), C(0xEDE7D4), Step(0.5f, 0.7f, Noise(x * 7, y * 7, 3)) * 0.6f);
                c = Mix(c, C(0x7A4B2A), Step(0.87f, 0.885f, r));
                return Mix(c, C(0x3B2314), Step(0.95f, 0.97f, r + 0.03f * Wrap(a / 6.2832f, 0, 60, 1)));
            });

            Skin("melon", (u, v, d) =>
            {
                Cells(u * 14, v * 9, 12, 14, out float f1, out float f2, out _);
                Color c = Mix(C(0xA8B768), C(0x8AA25A), Fbm(d * 4));
                c = Mix(c, C(0x5F7F45), Step(0.85f, 0.97f, Tri(u * 8)) * 0.8f);
                return Mix(C(0xEADFB6), c, Step(0.05f, 0.11f, f2 - f1)); // raised net
            });
            Cap("melon/cap", (r, a, x, y) =>
            {
                float n = Noise(x * 6, y * 6, 5);
                Color c = Mix(C(0xF7A04B), C(0xFDBE70), Step(0.4f, 0.65f, n));
                float hollow = 0.36f + 0.04f * Mathf.Cos(a * 3) + 0.03f * n;
                c = Mix(C(0xE07A2B), c, Step(hollow - 0.02f, hollow + 0.02f, r));
                float seed = r < hollow + 0.03f ? Mathf.Max(Seeds(r, a, 0.27f, 13, 0.065f, 0.03f, 0), Seeds(r, a, 0.14f, 7, 0.06f, 0.03f, 0.4f)) : 0;
                c = Mix(c, C(0xFBE9BC), seed);
                c = Mix(c, C(0xCFD98A), Step(0.8f, 0.92f, r));
                return Mix(c, C(0x7E9552), Step(0.95f, 0.965f, r));
            });

            Skin("peach", (u, v, d) =>
            {
                float blush = Step(0.35f, 0.75f, Fbm(d * 2.2f + Vector3.one * 3) * 0.7f + 0.3f * (0.5f + 0.5f * d.x));
                Color c = Mix(C(0xFBC27A), C(0xF0665A), blush);
                return Mix(c, C(0xFFE0B8), Step(0.6f, 0.8f, Noise(d.x * 24, d.y * 24, d.z * 24)) * 0.25f);
            });
            Cap("peach/cap", (r, a, x, y) =>
            {
                float ray = Wrap(a / 6.2832f, r, 34, 2, 6), pit = 0.33f + 0.03f * Mathf.Cos(a * 2);
                Color c = Mix(C(0xFFC45C), C(0xFFDC90), Step(0.45f, 0.65f, ray));
                c = Mix(C(0xD8353A), c, Step(pit + 0.02f, pit + 0.12f + 0.16f * ray, r)); // red bleeding from the stone
                float groove = Noise(x * 11, y * 5, 8);
                c = Mix(Mix(C(0x8A4B2C), C(0x4E2517), Step(0.5f, 0.58f, groove)), c, Step(pit - 0.01f, pit + 0.01f, r));
                return Mix(c, C(0xEE6A58), Step(0.95f, 0.97f, r));
            });

            Skin("dragon", (u, v, d) =>
            {
                // Overlapping scales with green tips
                float rows = v * 6, row = Mathf.Floor(rows), fy = rows - row;
                float fx = Mathf.Abs(Frac(u * 7 + (((int)row & 1) == 0 ? 0 : 0.5f)) - 0.5f) * 2;
                float tip = fy + fx * 0.85f;
                Color c = Mix(C(0xE02A78), C(0xF45E9A), Step(0.4f, 0.6f, Fbm(d * 5)));
                c = Mix(c, C(0x9A1656), Step(0.93f, 1.02f, tip) * (1 - Step(1.05f, 1.2f, tip)));
                return Mix(c, C(0xA7CF4E), Step(0.62f, 0.72f, fy) * (1 - Step(0.86f, 0.95f, tip)));
            });
            Cap("dragon/cap", (r, a, x, y) =>
            {
                Cells(x * 15, y * 15, 23, 0, out float f1, out _, out float id);
                Color c = Mix(C(0xFFFDF8), C(0xEFE6EA), Step(0.45f, 0.65f, Noise(x * 5, y * 5, 4)) * 0.6f);
                c = Mix(C(0x1B151A), c, id > 0.22f && r < 0.82f ? Step(0.13f, 0.2f, f1) : 1);
                c = Mix(c, C(0xF786B4), Step(0.85f, 0.88f, r));
                return Mix(c, C(0xD81F70), Step(0.91f, 0.94f, r));
            });
            Add("stem", 64, 64, (u, v) => Mix(C(0x5B7F34), C(0x86A94A), Step(0.04f, 0.2f, Mathf.Abs(u - 0.5f))));
        }

        static Color Peel(Vector3 d, Color a, Color dark, Color light, float v)
        {
            Color c = Mix(a, dark, Step(0.45f, 0.65f, Fbm(d * 2.5f)) * 0.5f);
            float pore = Noise(d.x * 26, d.y * 26, d.z * 26);
            c = Mix(c, dark * 0.9f, Step(0.7f, 0.82f, pore) * 0.7f);
            c = Mix(c, light, (1 - Step(0.16f, 0.26f, pore)) * 0.5f);
            return Mix(C(0x6E7A2C), c, Step(0.02f, 0.045f, 1 - v)); // the button where it hung
        }
    }
}

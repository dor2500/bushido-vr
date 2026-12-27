using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    // Procedural, tileable, cached and shared. Do not destroy what these return.
    public static partial class Look
    {
        static readonly Dictionary<(int, float, int), Texture2D> noises = new Dictionary<(int, float, int), Texture2D>();
        static readonly Dictionary<(int, int), Texture2D> brushes = new Dictionary<(int, int), Texture2D>();
        static readonly Dictionary<(int, int), Texture2D> papers = new Dictionary<(int, int), Texture2D>();
        static Texture2D softDot, stroke, paint;

        /// Cloudy noise, 0..1 in all four channels. scale = blobs across the texture.
        public static Texture2D Noise(int size, float scale, int seed)
        {
            var key = (size, scale, seed);
            if (noises.TryGetValue(key, out var t) && t) return t;
            int p = Mathf.Max(1, Mathf.RoundToInt(scale));
            var v = Field(size, (x, y) => Fbm(x, y, p, p, 4, seed));
            return noises[key] = Build("Noise", size, true, i => Grey(v[i], v[i]));
        }

        /// Pale dry-brush strokes along U, a colour map for Toon.
        public static Texture2D Brush(int size, int seed)
        {
            var key = (size, seed);
            if (brushes.TryGetValue(key, out var t) && t) return t;
            var v = Field(size, (x, y) => Strokes(x, y, seed));
            return brushes[key] = Build("Brush", size, true, i => Grey(0.74f + 0.26f * v[i], 1));
        }

        /// Handmade paper with fibres and grain, a colour map for Toon.
        public static Texture2D Paper(int size, int seed)
        {
            var key = (size, seed);
            if (papers.TryGetValue(key, out var t) && t) return t;
            var v = Field(size, (x, y) =>
            {
                float warp = Fbm(x, y, 5, 5, 2, seed) * 0.12f;
                float fibre = Mathf.Abs(Fbm(x + warp, y - warp, 9, 14, 2, seed + 1) - 0.5f);
                return 0.6f * Fbm(x, y, 48, 48, 2, seed + 2) + 0.4f * Mathf.Clamp01(fibre * 9);
            });
            return papers[key] = Build("Paper", size, true, i => Grey(0.86f + 0.14f * v[i], 1));
        }

        /// White round blob with soft alpha, for particles and glows.
        public static Texture2D SoftDot => softDot ? softDot : softDot = Build("SoftDot", 64, true, i =>
        {
            float x = (i % 64 + 0.5f) / 32f - 1, y = (i / 64 + 0.5f) / 32f - 1;
            float a = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y));
            return Grey(1, a * a * (3 - 2 * a));
        }, TextureWrapMode.Clamp);

        /// White brush stroke along U with a dry, tapering tail, for speed lines, trails and slashes.
        public static Texture2D Stroke => stroke ? stroke : stroke = Build("Stroke", 128, true, i =>
        {
            float u = (i % 128 + 0.5f) / 128f, v = (i / 128 + 0.5f) / 128f;
            float half = 0.44f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)), 0.7f);
            float body = Mathf.Clamp01((half - Mathf.Abs(v - 0.5f)) * 22);
            float dry = Fbm(u, v, 3, 40, 2, 77) - Mathf.Lerp(0, 0.62f, u * u);
            return Grey(1, body * Mathf.Clamp01(0.5f + dry * 6));
        }, TextureWrapMode.Clamp);

        /// Shared by every shader: R strokes, G noise, B paper grain, A hatch lines. Linear.
        static Texture2D Paint()
        {
            if (paint) return paint;
            const int size = 256;
            var r = Field(size, (x, y) => Strokes(x, y, 11));
            var g = Field(size, (x, y) => Fbm(x, y, 5, 5, 4, 23));
            var b = Field(size, (x, y) => Fbm(x, y, 96, 96, 1, 31));
            var a = Field(size, (x, y) =>
            {
                float t = y * 20 + x * 8 + (Fbm(x, y, 4, 4, 2, 41) - 0.5f) * 1.6f;
                float d = Mathf.Abs(t - Mathf.Floor(t) - 0.5f) * 2;
                float thick = 0.25f + 0.45f * Fbm(x, y, 7, 7, 2, 43);
                return Mathf.Clamp01((thick - d) * 4 + 0.5f);
            }, false);
            paint = Build("Paint", size, false, i => new Color32(Byte(r[i]), Byte(g[i]), Byte(b[i]), Byte(a[i])));
            paint.anisoLevel = 2;
            return paint;
        }

        static float Strokes(float x, float y, int seed)
        {
            float bend = (Fbm(x, y, 3, 3, 2, seed + 5) - 0.5f) * 0.05f;
            return 0.65f * Fbm(x, y + bend, 3, 36, 3, seed) + 0.35f * Fbm(x, y + bend, 6, 90, 1, seed + 9);
        }

        // ---------- Helpers ----------

        /// Fills size*size values and, by default, stretches them to the full 0..1 range so shader thresholds hold.
        static float[] Field(int size, Func<float, float, float> f, bool stretch = true)
        {
            var v = new float[size * size];
            float lo = float.MaxValue, hi = float.MinValue;
            for (int y = 0, i = 0; y < size; y++)
                for (int x = 0; x < size; x++, i++)
                {
                    float n = v[i] = f((x + 0.5f) / size, (y + 0.5f) / size);
                    if (n < lo) lo = n;
                    if (n > hi) hi = n;
                }
            if (stretch)
                for (int i = 0; i < v.Length; i++) v[i] = (v[i] - lo) / Mathf.Max(hi - lo, 1e-5f);
            return v;
        }

        static Texture2D Build(string name, int size, bool srgb, Func<int, Color32> pixel, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = pixel(i);
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, !srgb)
            {
                name = "Look " + name, wrapMode = wrap, filterMode = FilterMode.Trilinear
            };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static byte Byte(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);
        static Color32 Grey(float v, float a) { byte b = Byte(v); return new Color32(b, b, b, Byte(a)); }

        /// Value noise in 0..1 that tiles over the unit square; px and py are lattice cells per axis.
        static float Fbm(float x, float y, int px, int py, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, total = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Value(x * px, y * py, px, py, seed + o * 101);
                total += amp;
                amp *= 0.5f; px *= 2; py *= 2;
            }
            return sum / total;
        }

        static float Value(float x, float y, int px, int py, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int x0 = Wrap(ix, px), x1 = Wrap(ix + 1, px), y0 = Wrap(iy, py), y1 = Wrap(iy + 1, py);
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx),
                              Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }

        static int Wrap(int i, int n) { i %= n; return i < 0 ? i + n : i; }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}

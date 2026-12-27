using UnityEngine;

namespace Bushido
{
    /// One small texture per weapon: blade (temper line, grain), grip pattern, colour swatches.
    static class WeaponPaint
    {
        public const int W = 512, H = 128;
        const int BladeRows = 72, GripRows = 40, Pad = 4; // padding keeps the mip levels from bleeding
        public const int Metal = 0, Trim = 1, Wrap = 2, Accent = 5;
        const int Swatches = 8;

        public static Vector2 BladeUV(float t, float v) =>
            new Vector2(Mathf.Lerp(2f / W, 1 - 2f / W, t), (Pad + v * (BladeRows - 2 * Pad)) / H);
        public static Vector2 GripUV(float t, float v) =>
            new Vector2(Mathf.Lerp(2f / W, 1 - 2f / W, t), (BladeRows + Pad + v * (GripRows - 2 * Pad)) / H);
        public static Vector2 Swatch(int i) => new Vector2((i + 0.5f) / Swatches, 1 - 8f / H);

        public static Color32[] Pixels(WeaponDef d, WeaponStyle s)
        {
            var px = new Color32[W * H];
            int seed = 17;
            foreach (char c in d.id) seed = unchecked(seed * 31 + c) & 0xffff;
            Color[] sw = { s.guardColor, s.trim, s.wrap, s.under, Color.black, d.accent, Color.white, Color.white };
            for (int x = 0; x < W; x++)
            {
                float t = Mathf.Clamp01((x - 2f) / (W - 4f));
                float line = TemperLine(s.hamon, t * d.bladeLength, seed);
                for (int y = 0; y < BladeRows; y++)
                    px[y * W + x] = BladePixel(d, s, t, Mathf.Clamp01((y + 0.5f - Pad) / (BladeRows - 2f * Pad)), line, seed);
                for (int y = 0; y < GripRows; y++)
                    px[(BladeRows + y) * W + x] = GripPixel(s, t, Mathf.Clamp01((y + 0.5f - Pad) / (GripRows - 2f * Pad)), seed);
                for (int y = BladeRows + GripRows; y < H; y++)
                    px[y * W + x] = sw[x * Swatches / W];
            }
            return px;
        }

        /// Height of the hamon as a share of the blade's width, m metres from the base.
        static float TemperLine(WeaponHamon h, float m, int seed)
        {
            float n = Noise(m * 60, 3.7f, seed);
            switch (h)
            {
                case WeaponHamon.Straight: return 0.24f + 0.02f * n;
                case WeaponHamon.Wave: return 0.27f + 0.08f * Mathf.Sin(m * 105) * (0.5f + n) + 0.05f * n;
                case WeaponHamon.Scallop: return 0.18f + 0.17f * Mathf.Abs(Mathf.Sin(m * 120 + n));
                case WeaponHamon.Clove:
                    return 0.2f + 0.12f * Mathf.Abs(Mathf.Sin(m * 150 + 2 * n)) + 0.12f * Noise(m * 210, 9.1f, seed);
                default: return -1;
            }
        }

        static Color BladePixel(WeaponDef d, WeaponStyle s, float t, float v, float line, int seed)
        {
            float ridge = d.doubleEdged ? 0.5f : WeaponShape.RidgeOf(s.profile);
            float e = d.doubleEdged ? Mathf.Min(v, 1 - v) : v; // distance from the nearest edge
            float m = t * d.bladeLength;
            Color body = s.steelColor, hard = Color.Lerp(body, Color.white, 0.72f);
            float grain = Noise(m * 90, v * 26, seed) - 0.5f;
            Color c = body * (1 + 0.1f * grain);

            if (s.steel == WeaponSteel.Folded)
            {
                float f = Noise(m * 45, v * 5, seed) * 7 + v * 5;
                c = body * (Mathf.Abs(Frac(f) - 0.5f) < 0.16f ? 0.72f : 1.02f);
            }
            else if (s.steel == WeaponSteel.Cracked)
            {
                float f = Mathf.Abs(Noise(m * 38, v * 4.5f, seed) - 0.5f);
                if (f < 0.022f) c = Color.Lerp(d.accent, Color.white, 0.25f);
                else if (f < 0.045f) c = body * 0.55f;
            }
            else if (s.steel == WeaponSteel.Mirror)
            {
                float f = Frac(m * 9 + v * 0.8f);
                c = Color.Lerp(body, Color.white, f < 0.22f ? 0.75f : f < 0.3f ? 0.35f : 0);
            }

            if (!d.doubleEdged && v > ridge) c *= 0.8f;
            if (Mathf.Abs(v - ridge) < 0.02f && s.profile != WeaponProfile.Kitchen) c = Color.Lerp(c, Color.white, 0.55f);

            if (line > 0)
            {
                if (s.steel == WeaponSteel.Black) hard = Color.Lerp(body, d.accent, 0.75f);
                float k = e - line;
                if (Mathf.Abs(k) < 0.025f) c = Color.Lerp(hard, Color.white, 0.6f);
                else if (k < 0) c = Color.Lerp(hard, body, 0.12f * (e / line));
                else if (k < 0.09f) c = Color.Lerp(c, hard, 0.35f * (1 - k / 0.09f));
            }
            else if (e < 0.1f) c = Color.Lerp(body, Color.white, 0.65f); // plain ground bevel
            c.a = 1;
            return c;
        }

        static Color GripPixel(WeaponStyle s, float t, float v, int seed)
        {
            float m = t * s.gripLen;
            Color c = s.wrap;
            switch (s.grip)
            {
                case WeaponGrip.Diamond:
                {
                    float n = Mathf.Max(3, Mathf.Round(s.gripLen / 0.024f));
                    float x = Mathf.Abs(Frac(t * n) * 2 - 1), y = Mathf.Abs(v * 2 - 1);
                    float k = x / 0.62f + y / 0.5f;
                    if (k < 0.8f) c = s.under * (Noise(m * 1500, v * 24, seed) > 0.55f ? 1.05f : 0.86f);
                    else if (k < 1.06f) c = s.wrap * 0.35f;
                    else c = s.wrap * (Frac(k * 3.2f) < 0.28f ? 0.72f : 1.12f);
                    break;
                }
                case WeaponGrip.Wood:
                case WeaponGrip.Scales:
                {
                    float f = Noise(m * 28, v * 7, seed) * 5 + v * 2;
                    c = Color.Lerp(s.wrap, s.under, Mathf.Abs(Frac(f) - 0.5f) * 1.1f);
                    if (s.grip == WeaponGrip.Scales)
                    {
                        float rx = (Frac(t * 3) - 0.5f) * s.gripLen / 3, ry = (v - 0.5f) * 0.045f, r = Mathf.Sqrt(rx * rx + ry * ry);
                        if (r < 0.0035f) c = s.trim; else if (r < 0.0048f) c = s.wrap * 0.4f;
                    }
                    break;
                }
                case WeaponGrip.Leather:
                {
                    float f = Frac(m / 0.014f + v * 0.9f);
                    c = f < 0.12f ? s.wrap * 0.4f : f < 0.24f ? s.under : s.wrap * (0.9f + 0.25f * Noise(m * 400, v * 12, seed));
                    break;
                }
                case WeaponGrip.Cord:
                {
                    float f = Frac(m / 0.0055f);
                    c = f < 0.25f ? s.wrap * 0.45f : Color.Lerp(s.wrap, s.under, Frac(f * 2 + v * 5) < 0.3f ? 0.5f : 0);
                    break;
                }
                case WeaponGrip.Ribbed:
                    c = Frac(t * 4) < 0.14f ? s.wrap * 0.55f : Color.Lerp(s.wrap, s.under, Noise(m * 60, v * 9, seed));
                    break;
            }
            c.a = 1;
            return c;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), fx),
                Mathf.Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), fx), fy);
        }
    }
}

using UnityEngine;

namespace Bushido
{
    internal enum Tile
    {
        Ink, InkCloth, Wrap, Straw, StrawRim, Indigo, IndigoPattern, Vermilion,
        LacingRed, LacingBlue, Lacquer, LacquerRed, Gold, Bone, White, WhitePattern,
        Purple, Grey, HairBlack, HairWhite, HairRed, Horn, Steel, Blade,
        BladeBlack, Hilt, HiltRed, Sandal, Eye, Paper, Cord, Moss,
        MaskRonin, MaskNinja, MaskFox, MaskOni, MaskBoss
    }

    /// One painted texture for every opponent, so a whole group shares a single material.
    internal static class EnemyAtlas
    {
        const int Size = 512, Small = 64, Big = 128, SmallCount = 32;
        static Texture2D tex, cap;
        static Material body, inside;

        public static Material Body => body != null ? body : body = Look.Toon(Color.white, Texture, 0.15f, 0.7f);
        public static Material Inside => inside != null ? inside : inside = Look.Toon(Color.white, CapTexture, 0, 0.2f);
        public static readonly Color InkTint = new Color(0.07f, 0.06f, 0.13f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { tex = cap = null; body = inside = null; }

        public static Vector2 UV(Tile t, float u, float v)
        {
            int i = (int)t;
            float x, y, s;
            if (i < SmallCount) { x = i % 8 * Small; y = i / 8 * Small; s = Small; }
            else { i -= SmallCount; x = i % 4 * Big; y = 256 + i / 4 * Big; s = Big; }
            // Inset keeps neighbouring tiles out of the mip levels
            float m = s * 0.06f;
            return new Vector2(x + m + Mathf.Clamp01(u) * (s - 2 * m), y + m + Mathf.Clamp01(v) * (s - 2 * m)) / Size;
        }

        static Texture2D Texture
        {
            get
            {
                if (tex != null) return tex;
                var px = new Color32[Size * Size];
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        Color c;
                        if (y < 256) c = PaintSmall((Tile)(y / Small * 8 + x / Small), (x % Small + 0.5f) / Small, (y % Small + 0.5f) / Small);
                        else c = PaintMask(Mathf.Min(SmallCount + (y - 256) / Big * 4 + x / Big, (int)Tile.MaskBoss), (x % Big + 0.5f) / Big * 2 - 1, ((y - 256) % Big + 0.5f) / Big * 2 - 1);
                        c.a = 1;
                        px[y * Size + x] = c;
                    }
                tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "EnemyAtlas", wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
                tex.SetPixels32(px);
                tex.Apply(true, true);
                return tex;
            }
        }

        /// Straw stalks seen end-on, soaked in ink toward the rim.
        static Texture2D CapTexture
        {
            get
            {
                if (cap != null) return cap;
                const int n = 128;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                        const float k = 13;
                        float gy = v * k, row = Mathf.Floor(gy), gx = u * k + (row % 2) * 0.5f;
                        float dx = gx - Mathf.Floor(gx) - 0.5f, dy = gy - row - 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                        float tone = Hash((int)gx, (int)row);
                        Color c = d < 0.13f ? Hex(0x6B4A22) : d < 0.42f ? Color.Lerp(Hex(0xC79A4B), Hex(0xEBCB86), tone) : Hex(0x15121F);
                        float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2 + (Noise(u * 9, v * 9) - 0.5f) * 0.35f;
                        c = Color.Lerp(c, Hex(0x15121F), Mathf.SmoothStep(0, 1, (r - 0.72f) / 0.2f));
                        px[y * n + x] = c;
                    }
                cap = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "EnemyCap" };
                cap.SetPixels32(px);
                cap.Apply(true, true);
                return cap;
            }
        }

        static Color Hex(int h) => new Color((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f);

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        static Color PaintSmall(Tile t, float u, float v)
        {
            switch (t)
            {
                case Tile.Ink: return Cloth(0x1B1928, 0x0C0B14, u, v);
                case Tile.InkCloth: return Cloth(0x2A2740, 0x12101E, u, v);
                case Tile.Indigo: return Cloth(0x2C3F7E, 0x182250, u, v);
                case Tile.Vermilion: return Cloth(0xC8372A, 0x7E1A1E, u, v);
                case Tile.White: return Cloth(0xE9E2D0, 0xAFA6A8, u, v);
                case Tile.Purple: return Cloth(0x4F2F6B, 0x2A1740, u, v);
                case Tile.Grey: return Cloth(0x6E7080, 0x42434F, u, v);
                case Tile.Moss: return Cloth(0x4C5B3D, 0x283322, u, v);
                case Tile.Paper: return Color.Lerp(Hex(0xF0E8D2), Hex(0xD9CBA8), Noise(u * 14, v * 14));
                case Tile.Eye: return Hex(0xFFD36A);
                case Tile.IndigoPattern: return Dots(Cloth(0x2C3F7E, 0x182250, u, v), Hex(0xE9E2D0), u, v);
                case Tile.WhitePattern: return Dots(Cloth(0xE9E2D0, 0xAFA6A8, u, v), Hex(0xB02A24), u, v);
                case Tile.Wrap:
                {
                    float s = Frac(v * 7 + u * 1.4f);
                    return s < 0.12f ? Hex(0x6F6353) : Color.Lerp(Hex(0xCFC2A2), Hex(0xEDE4CB), s);
                }
                case Tile.Straw:
                case Tile.StrawRim:
                {
                    float strand = Hash((int)(u * 30), (int)(v * 3 + Hash((int)(u * 30), 7) * 2));
                    Color c = Color.Lerp(Hex(0xA87A35), Hex(0xE6C277), strand);
                    if (Frac(v * 5) < 0.09f) c = Hex(0x6B4A22);
                    return t == Tile.StrawRim ? Color.Lerp(c, Hex(0x4A3018), 0.55f) : c;
                }
                case Tile.LacingRed: return Lacing(0xC8372A, 0x7E1A1E, u, v);
                case Tile.LacingBlue: return Lacing(0x3B55A8, 0x1B2454, u, v);
                case Tile.Lacquer: return Plate(0x22202E, 0x4A4866, v);
                case Tile.LacquerRed: return Plate(0x9A2220, 0xE0604A, v);
                case Tile.Gold: return Color.Lerp(Hex(0xA8741E), Hex(0xF6D27A), Mathf.SmoothStep(0, 1, Frac(v * 2 + u)));
                case Tile.Bone:
                case Tile.Horn: return Color.Lerp(Hex(0xEFE4C6), Hex(0x8A6A48), Frac(v * 6) < 0.15f ? 0.5f : v * 0.25f);
                case Tile.HairBlack: return Strands(0x14121C, 0x3C3858, u, v);
                case Tile.HairWhite: return Strands(0xB9B4C4, 0xF6F2EA, u, v);
                case Tile.HairRed: return Strands(0x7A1618, 0xDE4A30, u, v);
                case Tile.Steel: return Color.Lerp(Hex(0x8E93A8), Hex(0xE4E8F0), Noise(u * 3, v * 9));
                case Tile.Blade:
                case Tile.BladeBlack:
                {
                    // u runs from the edge to the spine: bright edge, wavy temper line, darker body
                    float hamon = 0.34f + 0.07f * Mathf.Sin(v * 40) + 0.05f * Noise(v * 22, 3);
                    bool dark = t == Tile.BladeBlack;
                    if (u < hamon) return dark ? Hex(0xE8502E) : Hex(0xFBFBFF);
                    if (u < hamon + 0.06f) return dark ? Hex(0x7E1A1E) : Hex(0xB9C2D8);
                    return dark ? Hex(0x1A1824) : u > 0.85f ? Hex(0x59607A) : Hex(0x8D96B2);
                }
                case Tile.Hilt:
                case Tile.HiltRed:
                {
                    float d = Mathf.Abs(Frac(v * 7) - 0.5f) + Mathf.Abs(u - 0.5f);
                    return d < 0.3f ? Hex(0xE9E2D0) : t == Tile.Hilt ? Hex(0x1E2650) : Hex(0x8E1F1E);
                }
                case Tile.Sandal: return Color.Lerp(Hex(0x8C6630), Hex(0xC79A4B), Frac(v * 8));
                default: return Frac(v * 9 + u * 2) < 0.5f ? Hex(0xC8372A) : Hex(0x8E1F1E); // Cord
            }
        }

        static Color Cloth(int light, int dark, float u, float v)
        {
            // Brushed folds that widen toward the hem
            float f = Noise(u * 9 + Noise(u * 4, v * 3) * 1.5f, v * 1.8f + 5);
            return Color.Lerp(Hex(light), Hex(dark), f > 0.66f ? 1 : f > 0.58f ? 0.5f : 0.08f * Noise(u * 30, v * 30));
        }

        static Color Dots(Color c, Color ink, float u, float v)
        {
            float gy = v * 5, gx = u * 5 + ((int)gy % 2) * 0.5f;
            float dx = Frac(gx) - 0.5f, dy = Frac(gy) - 0.5f, d = dx * dx + dy * dy;
            return d < 0.075f && d > 0.02f ? ink : c;
        }

        static Color Lacing(int light, int dark, float u, float v)
        {
            float r = Frac(v * 5);
            if (r < 0.2f) return Hex(0x15131E);
            if (r < 0.28f) return Hex(0xD9A441);
            return Frac(u * 11) < 0.25f ? Hex(dark) : Hex(light);
        }

        static Color Plate(int body, int shine, float v)
        {
            float r = Frac(v * 4);
            if (v < 0.05f || v > 0.95f) return Hex(0xD9A441);
            if (r < 0.1f) return Hex(0x0C0B14);
            return r > 0.72f && r < 0.86f ? Hex(shine) : Hex(body);
        }

        static Color Strands(int dark, int light, float u, float v)
        {
            float s = Noise(u * 16, v * 1.5f);
            return Color.Lerp(Hex(dark), Hex(light), s > 0.6f ? 1 : s * 0.4f);
        }

        // ---------- Masks. x and y in -1..1 ----------
        static Color PaintMask(int i, float x, float y)
        {
            float a = Mathf.Abs(x);
            Color ink = Hex(0x0D0B12), red = Hex(0xB8281F), gold = Hex(0xE2B04A);
            switch ((Tile)i)
            {
                case Tile.MaskRonin: // paper mask with one brushed stroke
                {
                    if (Slit(a, y, 0.40f, 0.18f, 0.26f, 0.065f, -0.12f)) return Slit(a, y, 0.40f, 0.18f, 0.06f, 0.05f, 0) ? Hex(0xFFD36A) : ink;
                    float stroke = Mathf.Abs(x - 0.10f - y * 0.28f) - 0.10f - 0.05f * Noise(y * 12, 4);
                    if (stroke < 0 && y > -0.85f && Noise(x * 40, y * 5) > 0.16f) return red;
                    if (a < 0.24f && Mathf.Abs(y + 0.55f) < 0.03f) return ink;
                    return Color.Lerp(Hex(0xEFE6CF), Hex(0xCDBE9C), Noise(x * 6 + 9, y * 6 + 9));
                }
                case Tile.MaskNinja: // wrapped cloth, only a band of darkness and two eyes
                {
                    if (Mathf.Abs(y - 0.20f + a * 0.08f) < 0.20f)
                        return Slit(a, y, 0.38f, 0.20f, 0.24f, 0.09f, 0.30f) ? Hex(0xFFE08A) : ink;
                    float s = Frac(y * 4 + x * 0.8f);
                    return s < 0.1f ? Hex(0x0C0B14) : Color.Lerp(Hex(0x2A2740), Hex(0x3C3960), s);
                }
                case Tile.MaskFox:
                {
                    if (Slit(a, y, 0.42f, 0.22f, 0.30f, 0.075f, 0.42f)) return a < 0.46f && a > 0.38f ? gold : ink;
                    if (Slit(a, y, 0.42f, 0.24f, 0.40f, 0.14f, 0.42f)) return red;
                    if (Slit(a, y, 0.62f, -0.26f, 0.26f, 0.028f, -0.35f) || Slit(a, y, 0.60f, -0.40f, 0.22f, 0.025f, -0.2f)) return red; // whiskers
                    if (a * 0.8f + Mathf.Abs(y - 0.68f) < 0.17f) return red;
                    if (a < 0.12f && y < -0.52f && y > -0.66f) return ink;
                    return Color.Lerp(Hex(0xF7F2E6), Hex(0xCFC5C4), Mathf.SmoothStep(0, 1, a * 1.3f - 0.55f));
                }
                default:
                {
                    bool boss = i == (int)Tile.MaskBoss;
                    Color face = boss ? Hex(0x1C1826) : Hex(0xA82620), dark = boss ? Hex(0x0B0910) : Hex(0x5E1114);
                    if (Slit(a, y, 0.40f, 0.20f, 0.25f, 0.085f, 0.38f)) return Slit(a, y, 0.38f, 0.19f, 0.09f, 0.06f, 0) ? (boss ? Hex(0xFF6A38) : Hex(0xFFD36A)) : ink;
                    if (Slit(a, y, 0.42f, 0.44f, 0.38f, 0.085f, 0.45f)) return boss ? Hex(0xE9E2D0) : ink; // brows
                    float my = y + 0.52f + a * a * 0.25f;
                    if (a < 0.58f && Mathf.Abs(my) < 0.20f)
                    {
                        bool fang = a > 0.34f && a < 0.50f;
                        return Mathf.Abs(my) > (fang ? 0.0f : 0.09f) && Frac(a * 6) > 0.12f ? Hex(0xF2E6C4) : ink;
                    }
                    if (a < 0.62f && Mathf.Abs(my) < 0.25f) return gold;
                    float w = Frac((y + a * 0.7f) * 3.2f);
                    if (w < 0.13f && (a > 0.5f || y > 0.58f)) return boss ? red : dark; // wrinkles
                    return Color.Lerp(face, dark, Mathf.SmoothStep(0, 1, a * 1.4f - 0.5f));
                }
            }
        }

        static bool Slit(float a, float y, float cx, float cy, float rx, float ry, float slope)
        {
            float dx = (a - cx) / rx, dy = (y - cy - (a - cx) * slope) / ry;
            return dx * dx + Mathf.Abs(dy) < 1;
        }
    }
}

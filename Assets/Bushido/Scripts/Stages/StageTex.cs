using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Painted textures and the materials that use them. They live as long as the app: Look caches materials by
    /// texture, so throwing textures away on every stage change would leave dead entries there.
    static class StageTex
    {
        static readonly Dictionary<string, Texture2D> tex = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static Material Mat(string key, Func<Material> make)
        {
            if (!mats.TryGetValue(key, out var m) || !m) mats[key] = m = make();
            return m;
        }

        /// Unlit for meshes built here, whose vertex colours are sRGB. Look's own Unlit takes them as they come.
        public static Material Unlit(string key, Color c, Texture2D map = null, bool transparent = false, bool additive = false, float fog = 1) => Mat(key, () =>
        {
            var m = Look.Own(Look.Unlit(c, map, transparent, additive));
            m.name = "Stage " + key;
            m.SetFloat("_VertexGamma", 1);
            m.SetFloat("_FogMix", fog);
            return m;
        });

        static Texture2D Make(string key, int w, int h, bool repeat, Func<float, float, Color> f)
        {
            if (tex.TryGetValue(key, out var t) && t) return t;
            t = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = "Stage " + key,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = repeat ? 4 : 1
            };
            var p = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    p[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels32(p);
            t.Apply(true, true);
            tex[key] = t;
            return t;
        }

        static Color G(float k, float a = 1) { k = Mathf.Clamp01(k); return new Color(k, k, k, a); }

        /// Wood: fine across u, long along v.
        public static Texture2D Grain => Make("grain", 256, 256, true, (u, v) =>
        {
            float bend = StageNoise.V(u * 3, v * 2, 3, 2) * 0.5f;
            float rings = StageNoise.V((u + bend * 0.12f) * 22, v * 2, 22, 2);
            float fine = StageNoise.V(u * 90, v * 5, 90, 5);
            float line = StageNoise.Step(0.62f, 0.8f, rings);
            return new Color(1 - line * 0.2f - fine * 0.1f, 1 - line * 0.27f - fine * 0.12f, 1 - line * 0.32f - fine * 0.13f);
        });

        public static Texture2D Weave => Make("weave", 64, 64, true, (u, v) =>
        {
            float a = Mathf.Abs(Mathf.Sin(v * 3.14159f * 16)), b = Mathf.Sin((u + (Mathf.Floor(v * 16) % 2) * 0.125f) * 6.28318f * 4);
            return G(0.84f + a * 0.14f + b * 0.02f - StageNoise.V(u * 16, v * 16, 16, 16) * 0.08f);
        });

        /// Shoji paper lit from behind, with the garden's bamboo thrown on it as soft shadow.
        public static Texture2D Paper
        {
            get
            {
                if (tex.TryGetValue("paper", out var t) && t) return t;
                var leaf = new Vector4[28]; // x, y, cos, sin
                var x0 = new float[4];
                for (int i = 0; i < 4; i++)
                {
                    x0[i] = 0.13f + i * 0.25f + Mathf.Sin(i * 9.1f) * 0.06f;
                    for (int k = 0; k < 7; k++)
                    {
                        float a = k % 2 == 0 ? -0.3f - 0.9f * StageNoise.V(i * 7.3f + k * 3.1f, 2.7f) : -2.0f - 0.9f * StageNoise.V(i * 5.3f + k * 2.1f, 8.7f);
                        float y = 0.3f + 0.65f * StageNoise.V(k * 5.7f, i * 3.9f);
                        leaf[i * 7 + k] = new Vector4(x0[i] + 0.06f * Mathf.Cos(a), y + 0.06f * Mathf.Sin(a), Mathf.Cos(a), Mathf.Sin(a));
                    }
                }
                return Make("paper", 256, 256, true, (u, v) =>
                {
                    float d = 0;
                    for (int i = 0; i < 4; i++)
                        d = Mathf.Max(d, 0.75f * StageNoise.Step(0.016f, 0.008f, Mathf.Abs(u - x0[i])));
                    for (int i = 0; i < 28; i++)
                    {
                        float dx = u - leaf[i].x, dy = v - leaf[i].y;
                        if (dx * dx + dy * dy > 0.0075f) continue;
                        float along = dx * leaf[i].z + dy * leaf[i].w, off = dy * leaf[i].z - dx * leaf[i].w;
                        d = Mathf.Max(d, 0.7f * StageNoise.Step(1.3f, 0.5f, along * along / 0.0052f + off * off / 0.00013f));
                    }
                    float glow = 0.86f + 0.14f * v - StageNoise.V(u * 60, v * 14, 60, 14) * 0.05f;
                    return new Color(glow * (1 - d * 0.30f), glow * (1 - d * 0.40f), glow * (1 - d * 0.46f));
                });
            }
        }

        public static Texture2D Tiles => Make("tiles", 64, 64, true, (u, v) =>
        {
            // One course per repeat: a lit lip, then the shadow it throws on the next tile down
            float lip = StageNoise.Step(0.10f, 0.02f, v), shadow = StageNoise.Step(0.7f, 1f, v);
            return G(0.80f + lip * 0.2f - shadow * 0.45f - StageNoise.V(u * 12, v * 12, 12, 12) * 0.12f);
        });

        public static Texture2D Culm => Make("culm", 16, 64, true, (u, v) =>
        {
            float node = StageNoise.Step(0.035f, 0.015f, Mathf.Abs(v - 0.06f)), pale = StageNoise.Step(0.05f, 0.02f, Mathf.Abs(v - 0.14f));
            return G(0.88f - node * 0.5f + pale * 0.12f);
        });

        public static Texture2D Mottle => Make("mottle", 256, 256, true, (u, v) =>
        {
            float a = StageNoise.V(u * 6, v * 6, 6, 6), b = StageNoise.V(u * 24, v * 24, 24, 24), d = StageNoise.V(u * 90, v * 90, 90, 90);
            // Two flat brush tones with a ragged edge, not a smooth blur
            float k = StageNoise.Step(0.46f, 0.54f, a * 0.55f + b * 0.3f + d * 0.15f);
            return G(0.80f + k * 0.14f + d * 0.06f);
        });

        public static Texture2D Mist => Make("mist", 128, 64, false, (u, v) =>
        {
            float x = u * 2 - 1, y = v * 2 - 1;
            float e = Mathf.Clamp01(1 - x * x) * Mathf.Clamp01(1 - y * y);
            return new Color(1, 1, 1, Mathf.Clamp01(e * e * (0.35f + StageNoise.Fbm(u * 5, v * 9 + 3, 3))));
        });

        /// Works for additive and for alpha blending.
        public static Texture2D Glow => Make("glow", 128, 128, false, (u, v) =>
        {
            float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2, k = Mathf.Clamp01(1 - r);
            k *= k;
            return G(k, k);
        });

        public static Texture2D Water => Make("water", 128, 128, true, (u, v) =>
        {
            float a = StageNoise.V(u * 4, v * 26, 4, 26), b = StageNoise.V(u * 9, v * 50, 9, 50);
            return G(0.84f + 0.16f * StageNoise.Step(0.55f, 0.62f, a * 0.6f + b * 0.4f));
        });

        // ---------- Brush painting ----------

        static void Stroke(float[] ink, int w, int h, Vector2 a, Vector2 b, Vector2 d, float r0, float r1, float dry, int seed)
        {
            const int steps = 90;
            for (int s = 0; s <= steps; s++)
            {
                float f = (float)s / steps;
                Vector2 l0 = Vector2.Lerp(a, b, f), l1 = Vector2.Lerp(b, d, f), p = Vector2.Lerp(l0, l1, f), q = (l1 - l0).normalized;
                float r = Mathf.Lerp(r0, r1, f) * w;
                int x0 = Mathf.Max(0, (int)(p.x * w - r)), x1 = Mathf.Min(w - 1, (int)(p.x * w + r) + 1);
                int y0 = Mathf.Max(0, (int)(p.y * h - r)), y1 = Mathf.Min(h - 1, (int)(p.y * h + r) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x - p.x * w, dy = y - p.y * h, l = Mathf.Sqrt(dx * dx + dy * dy);
                        if (l > r) continue;
                        // Bristles run along the stroke and starve toward its end
                        float side = (dy * q.x - dx * q.y) / r;
                        float bristle = StageNoise.V(side * 9 + seed * 13, f * 3);
                        float k = Mathf.Clamp01((r - l) * 0.7f) * StageNoise.Step(dry * f * 0.95f, dry * f * 0.95f + 0.2f, bristle + 0.15f);
                        ink[y * w + x] = Mathf.Max(ink[y * w + x], k);
                    }
            }
        }

        /// An open brush circle, in arcs that get drier.
        static void Ring(float[] ink, int w, int h, Vector2 mid, float r, float width, int seed)
        {
            float asp = (float)w / h;
            Vector2 P(float t, float k) => mid + new Vector2(Mathf.Cos(t) * r * k, Mathf.Sin(t) * r * k * asp);
            for (int i = 0; i < 7; i++)
            {
                float a = 1.9f - i * 0.85f;
                Stroke(ink, w, h, P(a, 1), P(a - 0.43f, 1.1f), P(a - 0.87f, 1), width * (1 - i * 0.09f), width * (0.91f - i * 0.09f), i * 0.13f, seed);
            }
        }

        static float Read(float[] ink, int w, int h, float u, float v) => ink[Mathf.Min((int)(v * h), h - 1) * w + Mathf.Min((int)(u * w), w - 1)];

        public static Texture2D Scroll
        {
            get
            {
                if (tex.TryGetValue("scroll", out var t) && t) return t;
                const int w = 192, h = 384;
                var ink = new float[w * h];
                Ring(ink, w, h, new Vector2(0.52f, 0.64f), 0.27f, 0.055f, 3);
                Stroke(ink, w, h, new Vector2(0.14f, 0.20f), new Vector2(0.40f, 0.40f), new Vector2(0.50f, 0.20f), 0.05f, 0.03f, 0.5f, 7);
                Stroke(ink, w, h, new Vector2(0.42f, 0.24f), new Vector2(0.66f, 0.34f), new Vector2(0.90f, 0.15f), 0.03f, 0.05f, 0.9f, 9);
                Stroke(ink, w, h, new Vector2(0.10f, 0.12f), new Vector2(0.5f, 0.09f), new Vector2(0.86f, 0.11f), 0.018f, 0.01f, 1f, 11);
                return Make("scroll", w, h, false, (u, v) =>
                {
                    var paper = StageGeo.Mul(new Color(0.93f, 0.88f, 0.76f), 0.94f + 0.06f * StageNoise.V(u * 30, v * 12));
                    if (Mathf.Abs(u - 0.84f) < 0.035f && Mathf.Abs(v - 0.27f) < 0.0175f) paper = new Color(0.75f, 0.17f, 0.12f);
                    return Color.Lerp(paper, new Color(0.08f, 0.07f, 0.10f), Read(ink, w, h, u, v));
                });
            }
        }

        public static Texture2D Banner
        {
            get
            {
                if (tex.TryGetValue("banner", out var t) && t) return t;
                const int w = 64, h = 256;
                var ink = new float[w * h];
                Ring(ink, w, h, new Vector2(0.5f, 0.76f), 0.3f, 0.075f, 5);
                Stroke(ink, w, h, new Vector2(0.5f, 0.58f), new Vector2(0.42f, 0.4f), new Vector2(0.52f, 0.14f), 0.12f, 0.04f, 0.8f, 6);
                return Make("banner", w, h, false, (u, v) =>
                {
                    float k = v > 0.96f || v < 0.03f ? 1 : Read(ink, w, h, u, v);
                    return Color.Lerp(new Color(0.72f, 0.13f, 0.10f), new Color(0.95f, 0.89f, 0.76f), k);
                });
            }
        }
    }
}

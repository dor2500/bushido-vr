using System.Collections.Generic;
using UnityEngine;
using static Bushido.StageKit;

namespace Bushido
{
    /// Terrace on top of a castle at night. The moon itself is painted by Look's sky, ahead and to the left;
    /// the pagoda, the river's glitter and the gap between the banners are placed around it.
    static class MoonStage
    {
        const float HX = 3.4f, ZF = 8.2f, ZB = -3.6f, City = -11f, MoonDeg = -18f;
        static readonly Color Tile = new Color(0.40f, 0.45f, 0.58f), Warm = new Color(1f, 0.72f, 0.34f), White = new Color(0.80f, 0.80f, 0.84f);

        static Material TileMat => StageTex.Mat("rooftile", () => Look.Toon(Color.white, StageTex.Tiles, 0, 0.7f));
        static Material TerraceMat => StageTex.Mat("terrace", () => Look.Toon(Color.white, StageTex.Mottle, 0, 0));
        static Material BannerMat => StageTex.Mat("banner", () => Look.Toon(Color.white, StageTex.Banner, 0, 0.3f));

        public static IEnumerator<bool> Build(StageRoot root)
        {
            Terrace(root);
            yield return true;

            Slopes(root);
            yield return false;
            Keep(root);
            yield return false;
            foreach (var _ in Town(root)) yield return false;
            Heights(root);
            yield return false;
            _ = StageTex.Banner; yield return false;
            Banners(root);
            yield return false;
            foreach (var _ in Trees(root)) yield return false;
            Haze(root);
            root.AddAir(StageRoot.Air.Petals);
        }

        static void Terrace(StageRoot root)
        {
            var g = new StageGeo();
            var rng = new StageRng(4);
            Color joint = new Color(0.12f, 0.13f, 0.20f);
            g.Quad(new Vector3(-HX, -0.012f, ZB - 1), new Vector3(-HX, -0.012f, ZF), new Vector3(HX, -0.012f, ZF), new Vector3(HX, -0.012f, ZB - 1), joint);
            const int NX = 12, NZ = 22;
            float sx = HX * 2 / NX, sz = (ZF - ZB + 0.6f) / NZ;
            for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                {
                    float x0 = -HX + i * sx + 0.006f, x1 = x0 + sx - 0.012f, z0 = ZB - 0.6f + j * sz + 0.006f, z1 = z0 + sz - 0.012f;
                    Color c = Mul(Mix(new Color(0.50f, 0.54f, 0.66f), new Color(0.42f, 0.46f, 0.60f), rng.F()), rng.R(0.9f, 1.04f));
                    Vector2 o = new Vector2(rng.F(), rng.F());
                    g.Quad(new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0),
                        Mul(c, Ao(x0, z0)), Mul(c, Ao(x0, z1)), Mul(c, Ao(x1, z1)), Mul(c, Ao(x1, z0)),
                        o, o + new Vector2(0, 0.4f), o + new Vector2(0.4f, 0.4f), o + new Vector2(0.4f, 0));
                }
            root.Emit("Terrace", g, TerraceMat);

            static float Ao(float x, float z) =>
                Mathf.Lerp(0.6f, 1, StageNoise.Step(0, 0.7f, Mathf.Min(HX - Mathf.Abs(x), ZF - z))) * Mathf.Lerp(0.5f, 1, StageNoise.Step(-4.2f, -2.2f, z));
        }

        /// Height lost at fraction f of a slope: steep at the ridge, flattening toward the eave.
        static float Sag(float f) => f * 1.4f - 0.4f * f * f;

        /// Tiled slope falling away from the edge a-b (left to right as seen from outside, looking back at the edge).
        /// spread widens it toward the eave so neighbouring slopes meet in a hip.
        static void Slope(StageGeo g, Vector3 a, Vector3 b, Vector3 outward, float len, float drop, float spreadA, float spreadB, Color col, float ribGap = 0.32f)
        {
            Vector3 along = (b - a).normalized;
            float w = (b - a).magnitude;
            const int S = 7;
            Vector3 P(float u, float f, float lift) => a + along * u + outward * (len * f) + Vector3.down * (drop * Sag(f)) + Vector3.up * lift;
            float L(float f) => -spreadA * f;
            float R(float f) => w + spreadB * f;
            float courses = len / 0.34f;
            for (int k = 0; k < S; k++)
            {
                float f0 = k / (float)S, f1 = (k + 1f) / S;
                Color c0 = Mul(col, 0.62f * Shade(f0)), c1 = Mul(col, 0.62f * Shade(f1));
                g.Quad(P(L(f1), f1, 0), P(L(f0), f0, 0), P(R(f0), f0, 0), P(R(f1), f1, 0), c1, c0, c0, c1,
                    new Vector2(0, -f1 * courses), new Vector2(0, -f0 * courses), new Vector2(w * 2, -f0 * courses), new Vector2(w * 2, -f1 * courses));
            }
            int n0 = Mathf.CeilToInt(-spreadA / ribGap), n1 = Mathf.FloorToInt((w + spreadB) / ribGap);
            float r = ribGap * 0.27f;
            for (int i = n0; i <= n1; i++)
            {
                float u = i * ribGap, from = u < 0 ? -u / spreadA : u > w ? (u - w) / spreadB : 0;
                if (from > 0.95f) continue;
                int i0 = g.v.Count;
                Color tone = Mul(col, 0.88f + 0.16f * StageNoise.V(i * 3.7f, a.z + a.x));
                for (int k = 0; k <= S; k++)
                {
                    float f = Mathf.Lerp(from, 1, k / (float)S);
                    Vector3 slope = (P(u, f + 0.02f, 0) - P(u, f - 0.02f, 0)).normalized, up = Vector3.Cross(slope, along);
                    if (up.y < 0) up = -up;
                    for (int e = 0; e < 4; e++)
                    {
                        float q = (e / 3f - 0.5f) * 3.0f;
                        Vector3 nn = along * Mathf.Sin(q) + up * Mathf.Cos(q);
                        g.Vert(P(u, f, 0) + nn * r, nn, Mul(tone, Shade(f)), new Vector2(e / 3f, -f * courses));
                    }
                }
                for (int k = 0; k < S; k++)
                    for (int e = 0; e < 3; e++)
                    {
                        int p = i0 + k * 4 + e; // p nearer the ridge, p + 4 below it
                        g.Tri(p + 4, p, p + 1); g.Tri(p + 4, p + 1, p + 5);
                    }
                // Round end tile
                Vector3 end = P(u, 1, 0);
                g.Disc(end + outward * 0.012f, outward, r * 1.15f, 8, Mul(tone, 0.9f));
            }
            // Fascia under the eave
            Vector3 d = Vector3.down * 0.22f;
            g.Quad(P(L(1), 1, 0) + d, P(L(1), 1, 0.02f), P(R(1), 1, 0.02f), P(R(1), 1, 0) + d, Mul(White, 0.5f));

            static float Shade(float f) => Mathf.Lerp(0.72f, 1, StageNoise.Step(0, 0.25f, f));
        }

        static void RidgeCap(StageGeo g, Vector3 a, Vector3 b, float r)
        {
            // Stacked flat courses under a round cap
            Vector3 up = Vector3.up;
            g.Bar(a + up * 0.05f, b + up * 0.05f, r * 2.6f, 0.10f, Mul(Tile, 0.62f));
            g.Bar(a + up * 0.13f, b + up * 0.13f, r * 2.1f, 0.06f, Mul(White, 0.75f));
            g.Bar(a + up * 0.19f, b + up * 0.19f, r * 2.3f, 0.06f, Mul(Tile, 0.8f));
            g.Cyl(a + up * 0.24f, b + up * 0.24f, r, r, 10, Tile, Tile, true, true, 0, (b - a).magnitude * 3);
        }

        static void Slopes(StageRoot root)
        {
            var g = new StageGeo { uvScale = new Vector2(1, 0.5f) };
            const float len = 6.4f, drop = 3.9f;
            Vector3 fl = new Vector3(-HX, 0, ZF), fr = new Vector3(HX, 0, ZF), bl = new Vector3(-HX, 0, -9), br = new Vector3(HX, 0, -9);
            // "Left to right seen from outside" for each side
            Slope(g, fr, fl, Vector3.forward, len, drop, len, len, Tile);
            Slope(g, br, fr, Vector3.right, len, drop, 0, len, Tile);
            Slope(g, fl, bl, Vector3.left, len, drop, len, 0, Tile);
            // Hips
            for (int s = -1; s <= 1; s += 2)
            {
                var p = new Vector3[8];
                for (int i = 0; i < 8; i++) { float f = i / 7f; p[i] = new Vector3(s * (HX + len * f), 0.07f - drop * Sag(f) + (f > 0.9f ? 0.12f : 0), ZF + len * f); }
                g.Tube(p, f => 0.13f, 8, f => Mul(Tile, 0.95f), 3);
            }
            RidgeCap(g, new Vector3(-HX, 0, -4.6f), new Vector3(-HX, 0, ZF), 0.11f);
            RidgeCap(g, new Vector3(HX, 0, -4.6f), new Vector3(HX, 0, ZF), 0.11f);
            RidgeCap(g, new Vector3(-HX - 0.1f, 0, ZF), new Vector3(HX + 0.1f, 0, ZF), 0.11f);

            // Keep roof over the balcony door, and its back half as a dark mass
            Slope(g, new Vector3(4.2f, 5.7f, -7.0f), new Vector3(-4.2f, 5.7f, -7.0f), Vector3.forward, 4.0f, 2.35f, 0.5f, 0.5f, Tile);
            RidgeCap(g, new Vector3(-4.3f, 5.7f, -7.0f), new Vector3(4.3f, 5.7f, -7.0f), 0.15f);
            root.Emit("Roof tiles", g, TileMat);

            var o = new StageGeo();
            for (int s = -1; s <= 1; s += 2)
            {
                Finial(o, new Vector3(s * HX, 0.26f, ZF), -s, 1);
                Finial(o, new Vector3(s * 4.1f, 5.98f, -7.0f), -s, 1.1f);
            }
            root.Emit("Finials", o, Paint, true, outline: true);
        }

        /// Roof-ridge sea beast: head down on the ridge, tail thrown up.
        static void Finial(StageGeo g, Vector3 p, int face, float k)
        {
            Color gold = new Color(0.86f, 0.64f, 0.26f), dark = Mul(gold, 0.55f);
            Vector3 x = Vector3.right * face;
            Vector3[] c = { p + (x * 0.16f + Vector3.up * 0.05f) * k, p + (x * 0.06f + Vector3.up * 0.16f) * k, p + (x * -0.10f + Vector3.up * 0.30f) * k, p + (x * -0.17f + Vector3.up * 0.52f) * k, p + (x * -0.08f + Vector3.up * 0.74f) * k, p + (x * 0.03f + Vector3.up * 0.88f) * k };
            float[] r = { 0.05f, 0.13f, 0.145f, 0.11f, 0.065f, 0.03f };
            g.Tube(c, f => { float t = f * 5; int i = Mathf.Min((int)t, 4); return Mathf.Lerp(r[i], r[i + 1], t - i) * k; }, 9, f => Mix(gold, dark, 0.35f * Mathf.Abs(Mathf.Sin(f * 24))));
            Fin(c[5], (x * 0.75f + Vector3.up).normalized, 0.34f); Fin(c[5], (x * -0.45f + Vector3.up).normalized, 0.36f); Fin(c[5], (x * 0.15f + Vector3.up).normalized, 0.28f);
            Fin(c[2], (x * -1 + Vector3.up * 0.4f).normalized, 0.26f); Fin(c[3], (x * -1 + Vector3.up * 0.8f).normalized, 0.22f);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Leaf(c[1] + Vector3.forward * (0.10f * s * k), (Vector3.forward * s + x * -0.6f + Vector3.up * 0.3f).normalized, Vector3.up, 0.26f * k, 0.07f * k, Vector3.up, dark, gold, true, Mid);
                g.Blob(c[1] + (x * 0.05f + Vector3.up * 0.06f + Vector3.forward * (0.10f * s)) * k, Vector3.one * (0.028f * k), 1, 0, 6, 4, false, n => Ink);
            }

            void Fin(Vector3 q, Vector3 d, float len) => g.Leaf(q, d, Vector3.Cross(d, Vector3.forward).normalized, len * k, 0.09f * k, Vector3.forward * -1, dark, gold, true, Mid);
        }

        static void Keep(StageRoot root)
        {
            var g = new StageGeo();
            var lit = new StageGeo();
            const float Z = -4.6f, W = 3.9f, H = 3.95f;
            Color board = new Color(0.15f, 0.14f, 0.20f), wood = new Color(0.30f, 0.20f, 0.20f);
            // Balcony wall: boards below, plaster above
            g.Box(new Vector3(0, H / 2, Z - 2.2f), new Vector3(W * 2, H, 4.4f), White, 0.7f, 0.42f);
            for (int i = 0; i < 26; i++)
            {
                float x = -W + 0.15f + i * 0.3f;
                if (Mathf.Abs(x) < 1.12f) continue;
                g.Box(new Vector3(x, 0.55f, Z + 0.02f), new Vector3(0.27f, 1.1f, 0.05f), Mul(board, 0.9f + 0.25f * (i % 2)), 0.6f);
            }
            for (int i = 0; i < 4; i++) g.Box(new Vector3(new[] { -W, -1.15f, 1.15f, W }[i], H / 2, Z + 0.05f), new Vector3(0.18f, H, 0.18f), wood, 0.6f, 0.6f);
            g.Box(new Vector3(0, 1.14f, Z + 0.06f), new Vector3(W * 2, 0.09f, 0.12f), wood); g.Box(new Vector3(0, 2.36f, Z + 0.06f), new Vector3(W * 2, 0.13f, 0.14f), wood);
            g.Box(new Vector3(0, 0.05f, Z + 0.1f), new Vector3(2.3f, 0.1f, 0.24f), wood, 0.7f);
            // Glowing door screens and barred windows
            Pane(-1.06f, 0.12f, 1.06f, 2.29f, 8, 7); Pane(-3.3f, 1.3f, -1.75f, 2.18f, 7, 1); Pane(1.75f, 1.3f, 3.3f, 2.18f, 7, 1);
            // Eave: underside and rafters
            g.Quad(new Vector3(-4.7f, 3.34f, -3.0f), new Vector3(-4.7f, 4.0f, -4.7f), new Vector3(4.7f, 4.0f, -4.7f), new Vector3(4.7f, 3.34f, -3.0f), Mul(wood, 0.75f), Mul(wood, 0.35f));
            for (int i = 0; i < 22; i++) { float x = -4.5f + i * 0.4286f; g.Bar(new Vector3(x, 3.93f, -4.75f), new Vector3(x, 3.29f, -3.05f), 0.07f, 0.09f, Mul(White, 0.62f)); }
            // Back slope and gable ends of the keep
            g.Quad(new Vector3(4.6f, 3.3f, -11), new Vector3(4.2f, 5.7f, -7), new Vector3(-4.2f, 5.7f, -7), new Vector3(-4.6f, 3.3f, -11), Mul(Tile, 0.4f));
            g.Tri(new Vector3(-4.1f, 3.95f, -9.8f), new Vector3(-4.1f, 5.6f, -7), new Vector3(-4.1f, 3.95f, -4.6f), White, White, White);
            g.Tri(new Vector3(4.1f, 3.95f, -4.6f), new Vector3(4.1f, 5.6f, -7), new Vector3(4.1f, 3.95f, -9.8f), White, White, White);
            // Two paper lanterns under the eave
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = new Vector3(s * 1.5f, 2.45f, Z + 0.75f);
                lit.At(p, Quaternion.identity);
                lit.Lathe(new[] { new Vector2(0.10f, -0.26f), new Vector2(0.17f, -0.17f), new Vector2(0.19f, 0), new Vector2(0.17f, 0.17f), new Vector2(0.10f, 0.26f) }, 12, new Color(1, 0.55f, 0.26f), 0, 0.85f);
                lit.Home();
                g.Cyl(p + Vector3.up * 0.25f, p + Vector3.up * 0.31f, 0.11f, 0.10f, 10, Ink, Ink, true); g.Cyl(p - Vector3.up * 0.31f, p - Vector3.up * 0.25f, 0.10f, 0.11f, 10, Ink, Ink, false, true);
                g.Bar(p + Vector3.up * 0.3f, p + Vector3.up * 1.2f, 0.012f, 0.012f, Ink);
            }
            root.Emit("Keep", g, Paint);
            root.Emit("Keep lights", lit, Flat);

            void Pane(float xa, float ya, float xb, float yb, int bars, int rails)
            {
                lit.Quad(new Vector3(xb, ya, Z + 0.03f), new Vector3(xb, yb, Z + 0.03f), new Vector3(xa, yb, Z + 0.03f), new Vector3(xa, ya, Z + 0.03f), new Color(0.98f, 0.58f, 0.26f), new Color(1, 0.80f, 0.46f));
                for (int i = 0; i <= bars; i++) g.Box(new Vector3(Mathf.Lerp(xa, xb, i / (float)bars), (ya + yb) / 2, Z + 0.05f), new Vector3(i == 0 || i == bars || i * 2 == bars ? 0.06f : 0.025f, yb - ya, 0.03f), wood);
                for (int i = 0; i <= rails; i++) g.Box(new Vector3((xa + xb) / 2, Mathf.Lerp(ya, yb, i / (float)rails), Z + 0.048f), new Vector3(xb - xa, i == 0 || i == rails ? 0.06f : 0.02f, 0.03f), wood);
            }
        }

        // ---------- The town, painted in vertex colours ----------

        static readonly Vector3 MoonDir = new Vector3(0.65f, 0.65f, 0.25f).normalized;

        static Color Night(StageRoot root, Color c, Vector3 n, float dist)
        {
            float l = Mathf.Max(0, Vector3.Dot(n, MoonDir));
            Color k = Mix(Mul(c, 0.42f), Mix(c, new Color(0.62f, 0.72f, 1f), 0.25f), StageNoise.Step(0.25f, 0.45f, l));
            return Mix(k, root.Haze, 0.82f * StageNoise.Step(25, 150, dist));
        }

        static bool River(float x, float z) => Mathf.Abs(z * 0.92f + x * 0.38f - 78 - 5 * Mathf.Sin(x * 0.05f)) < 10;

        static IEnumerable<bool> Town(StageRoot root)
        {
            var g = new StageGeo();
            var rng = new StageRng(77);
            // Ground with lamplit streets; the river takes the sky
            Color earth = new Color(0.10f, 0.10f, 0.20f), lamp = new Color(0.52f, 0.25f, 0.22f), water = new Color(0.26f, 0.27f, 0.50f);
            g.Grid(-170, 170, 68, -170, 170, 68, (x, z) => City, (p, n) =>
            {
                float d = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                Color c = River(p.x, p.z) ? water : Mix(earth, lamp, 0.75f * StageNoise.Step(0.5f, 0.72f, StageNoise.V(p.x * 0.11f, p.z * 0.11f)) * StageNoise.Step(26, 40, d));
                return Mix(c, root.Haze, 0.85f * StageNoise.Step(40, 165, d));
            });
            yield return false;

            Quaternion grid = Quaternion.Euler(0, 13, 0);
            int count = 0;
            for (int j = -13; j <= 13; j++)
                for (int i = -13; i <= 13; i++)
                {
                    float jx = rng.R(-1.2f, 1.2f), jz = rng.R(-1.2f, 1.2f), pick = rng.F(), hh = rng.F(), turn = rng.F(), hue = rng.F();
                    Vector3 p = grid * new Vector3(i * 9.6f + jx, 0, j * 9.6f + jz);
                    float d = p.magnitude;
                    if (d < 31 || d > 128 || River(p.x, p.z) || pick < 0.1f) continue;
                    float bearing = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, PagodaDeg));
                    if (bearing < 8 && d > 50 && d < 74) continue;
                    // Behind the keep nobody looks at every house
                    if (p.z < -20 && pick < 0.4f) continue;
                    p.y = City;
                    float w = Mathf.Lerp(3.4f, 5.4f, hh), dp = Mathf.Lerp(2.6f, 3.6f, turn), h = hh > 0.75f ? 5.6f : Mathf.Lerp(2.4f, 3.4f, pick);
                    House(root, g, p, grid * Quaternion.Euler(0, turn > 0.5f ? 90 : 0, 0), w, dp, h, hue, d, rng);
                    if (++count % 25 == 0) yield return false;
                }

            // Moon glitter on the river
            for (int i = 0; i < 70; i++)
            {
                float r = rng.R(66, 104), deg = MoonDeg + rng.R(-1, 1) * rng.R(0.5f, 5f);
                Vector3 p = Polar(deg, r, City + 0.15f);
                if (!River(p.x, p.z)) continue;
                Vector3 sd = Polar(deg + 90, rng.R(0.5f, 2.2f)), f = Polar(deg, rng.R(0.12f, 0.3f));
                Color c = Mix(new Color(0.98f, 0.93f, 0.80f), root.Haze, rng.R(0.1f, 0.45f));
                g.Quad(p - sd - f, p - sd * 0.7f + f, p + sd * 0.7f + f, p + sd - f, c);
            }
            // Street lamps
            for (int i = 0; i < 240; i++)
            {
                Vector3 p = grid * new Vector3((rng.I(27) - 13.5f) * 9.6f, 0, rng.R(-125, 125));
                if (i % 2 == 0) p = grid * new Vector3(rng.R(-125, 125), 0, (rng.I(27) - 13.5f) * 9.6f);
                float d = p.magnitude;
                if (d < 30 || d > 125 || River(p.x, p.z)) continue;
                p.y = City + 1.6f;
                Vector3 f = p.normalized, sd = Vector3.Cross(Vector3.up, f).normalized * (0.12f + d * 0.0016f), up = Vector3.up * (0.17f + d * 0.002f);
                g.Quad(p - sd - up, p - sd + up, p + sd + up, p + sd - up, Mix(i % 5 == 0 ? new Color(1, 0.42f, 0.28f) : Warm, root.Haze, 0.25f * d / 125));
            }
            yield return false;
            Pagoda(root, g);
            root.Emit("Town", g, Flat);
            yield return false;

            // Castle mound under the terrace, with pines in its dark
            var m = new StageGeo();
            const int N = 24;
            for (int i = 0; i < N; i++)
                for (int k = 0; k < 4; k++)
                {
                    float a = -i * 15f, b = -(i + 1) * 15f, f0 = k / 4f, f1 = (k + 1) / 4f;
                    Color lo = Mix(new Color(0.24f, 0.24f, 0.36f), new Color(0.10f, 0.10f, 0.18f), f0 * f0), hi = Mix(new Color(0.24f, 0.24f, 0.36f), new Color(0.10f, 0.10f, 0.18f), f1 * f1);
                    float R(float f) => Mathf.Lerp(21, 10.5f, Mathf.Sqrt(f));
                    float Y0 = Mathf.Lerp(City, -5, f0), Y1 = Mathf.Lerp(City, -5, f1);
                    m.Quad(Polar(a, R(f0), Y0), Polar(a, R(f1), Y1), Polar(b, R(f1), Y1), Polar(b, R(f0), Y0), lo, hi);
                }
            for (int i = 0; i < 44; i++)
            {
                float s = rng.R(1.6f, 3.2f);
                Vector3 p = Polar(i * 8.2f + rng.R(-3, 3), rng.R(20, 30), City + rng.R(1.5f, 4));
                m.Blob(p, new Vector3(s, s * 0.7f, s), 300 + i, 0.4f, 8, 5, true, n => Night(root, new Color(0.17f, 0.27f, 0.32f), n, 26));
            }
            root.Emit("Mound", m, Flat);
        }

        static void House(StageRoot root, StageGeo g, Vector3 p, Quaternion q, float w, float d, float h, float hue, float dist, StageRng rng)
        {
            Color roof = Mix(new Color(0.24f, 0.28f, 0.46f), new Color(0.34f, 0.28f, 0.42f), hue), wall = Mix(new Color(0.42f, 0.36f, 0.46f), new Color(0.26f, 0.20f, 0.28f), hue);
            float e = 0.8f, rh = d * 0.42f + 0.5f;
            Vector3 V(float x, float y, float z) => p + q * new Vector3(x, y, z);
            Color N(Color c, Vector3 n) => Night(root, c, q * n, dist);
            Vector3 toward = Quaternion.Inverse(q) * -p;
            // Only the walls the terrace can see
            if (toward.z < 0) Wall(V(-w, 0, -d), V(-w, h, -d), V(w, h, -d), V(w, 0, -d), Vector3.back);
            else Wall(V(w, 0, d), V(w, h, d), V(-w, h, d), V(-w, 0, d), Vector3.forward);
            if (toward.x < 0) Side(-1); else Side(1);
            // Two slopes with a crease that suggests the sweep of the roof
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 n0 = new Vector3(0, 0.95f, 0.45f * s), n1 = new Vector3(0, 0.75f, 0.75f * s);
                Vector3 a = V(-w - e, h - 0.15f, s * (d + e)), b = V(-w - e * 0.8f, h + rh * 0.4f, s * d * 0.5f), c = V(w + e * 0.8f, h + rh * 0.4f, s * d * 0.5f), f = V(w + e, h - 0.15f, s * (d + e));
                Vector3 t0 = V(-w - e * 0.8f, h + rh, 0), t1 = V(w + e * 0.8f, h + rh, 0);
                Color lo = N(roof, n0), hi = N(Mul(roof, 0.92f), n1);
                if (s < 0) { g.Quad(a, b, c, f, Mul(lo, 1.12f), lo); g.Quad(b, t0, t1, c, hi, Mul(hi, 0.85f)); }
                else { g.Quad(f, c, b, a, Mul(lo, 1.12f), lo); g.Quad(c, t1, t0, b, hi, Mul(hi, 0.85f)); }
            }
            // Ridge line catches the moon
            Vector3 r0 = V(-w - e * 0.8f, h + rh, 0), r1 = V(w + e * 0.8f, h + rh, 0), up = Vector3.up * 0.3f;
            Color rc = Mix(new Color(0.50f, 0.58f, 0.86f), root.Haze, 0.7f * StageNoise.Step(25, 150, dist));
            if (toward.z < 0) g.Quad(r0, r0 + up, r1 + up, r1, rc); else g.Quad(r1, r1 + up, r0 + up, r0, rc);

            void Side(int s)
            {
                Vector3 a = V(s * w, 0, -s * d), b = V(s * w, h, -s * d), c = V(s * w, h, s * d), f = V(s * w, 0, s * d), top = V(s * w, h + rh, 0);
                Color k = N(wall, Vector3.right * s);
                g.Quad(a, b, c, f, Glowing(k), k);
                g.Tri(b, top, c, k, Mul(k, 0.8f), k);
                if (rng.F() < 0.45f) Window(a, b, c, f, 0.3f, 0.7f);
            }
            void Wall(Vector3 a, Vector3 b, Vector3 c, Vector3 f, Vector3 n)
            {
                Color k = N(wall, n);
                g.Quad(a, b, c, f, Glowing(k), k);
                int panes = w > 4.4f ? 3 : 2;
                for (int i = 0; i < panes; i++)
                    if (rng.F() < 0.62f) Window(a, b, c, f, (i + 0.22f) / panes, (i + 0.78f) / panes);
            }
            Color Glowing(Color k) => Mix(k, new Color(0.62f, 0.32f, 0.26f), 0.45f);
            void Window(Vector3 a, Vector3 b, Vector3 c, Vector3 f, float u0, float u1)
            {
                Vector3 o = Vector3.Cross(b - a, f - a).normalized * 0.06f;
                Vector3 l0 = Vector3.Lerp(a, f, u0) + o, l1 = Vector3.Lerp(a, f, u1) + o, up2 = b - a;
                float lv = h > 5 ? 0.58f : 0.32f, hv = lv + (h > 5 ? 0.24f : 0.42f);
                Color k = Mix(Mix(Warm, new Color(1, 0.52f, 0.26f), rng.F()), root.Haze, 0.35f * dist / 128);
                g.Quad(l0 + up2 * lv, l0 + up2 * hv, l1 + up2 * hv, l1 + up2 * lv, Mul(k, 0.86f), k);
            }
        }

        const float PagodaDeg = -11.5f;

        static void Pagoda(StageRoot root, StageGeo g)
        {
            const float D = 62;
            Vector3 p = Polar(PagodaDeg, D, City);
            Color roof = new Color(0.17f, 0.19f, 0.36f), body = new Color(0.34f, 0.15f, 0.22f);
            Quaternion turn = Quaternion.Euler(0, PagodaDeg + 24, 0);
            g.At(p, turn);
            g.Lathe(new[] { new Vector2(8.6f, 0), new Vector2(8.2f, 2) }, 4, Mix(new Color(0.24f, 0.22f, 0.36f), root.Haze, 0.3f), 0.5f);
            float y = 2;
            for (int t = 0; t < 5; t++)
            {
                float w = 5.0f - t * 0.55f, h = t == 0 ? 4.2f : 3.0f, ew = w * 1.95f;
                g.Lathe(new[] { new Vector2(w * 1.2f, y), new Vector2(w * 1.2f, y + h) }, 4, Mix(body, root.Haze, 0.28f), 0.5f, 0.8f);
                for (int s = 0; s < 4; s++)
                {
                    // Lit openings
                    Quaternion q = Quaternion.Euler(0, s * 90, 0);
                    float z = -w * 1.2f * 0.7072f - 0.05f, hw = w * 0.42f;
                    Color c = Mix(Warm, root.Haze, 0.12f);
                    for (int k = -1; k <= 1; k++)
                    {
                        float x0 = k * hw * 0.62f - hw * 0.22f, x1 = x0 + hw * 0.44f, yy = y + h * 0.2f, yh = y + h * 0.66f;
                        g.Quad(q * new Vector3(x0, yy, z), q * new Vector3(x0, yh, z), q * new Vector3(x1, yh, z), q * new Vector3(x1, yy, z), Mul(c, 0.85f), c);
                    }
                    // Swept eaves with lifted corners
                    const int N = 6;
                    float ry = y + h, e = ew * 0.7072f, i0 = w * 1.05f * 0.7072f;
                    for (int k = 0; k < N; k++)
                    {
                        float a = k / (float)N * 2 - 1, b = (k + 1f) / N * 2 - 1;
                        Vector3 A = new Vector3(a * e, ry - 0.5f + 0.9f * a * a * a * a, -e), B = new Vector3(b * e, ry - 0.5f + 0.9f * b * b * b * b, -e);
                        Vector3 A1 = new Vector3(a * i0, ry + 1.35f, -i0), B1 = new Vector3(b * i0, ry + 1.35f, -i0);
                        Vector3 n = turn * (q * new Vector3(0, 0.8f, -0.6f));
                        Color rc = Night(root, roof, n, 58), edge = Mix(new Color(0.48f, 0.54f, 0.84f), root.Haze, 0.25f);
                        g.Quad(q * A, q * A1, q * B1, q * B, Mul(rc, 1.15f), rc);
                        g.Quad(q * (A + Vector3.down * 0.22f), q * A, q * B, q * (B + Vector3.down * 0.22f), edge);
                        // Underside glows from the lamps
                        g.Quad(q * new Vector3(b * w * 0.85f, ry - 0.1f, -w * 0.85f), q * (B + Vector3.down * 0.22f), q * (A + Vector3.down * 0.22f), q * new Vector3(a * w * 0.85f, ry - 0.1f, -w * 0.85f), new Color(0.50f, 0.22f, 0.20f), new Color(0.28f, 0.13f, 0.22f));
                    }
                }
                y += h + 1.1f;
            }
            Color sp = Mix(new Color(0.60f, 0.48f, 0.40f), root.Haze, 0.3f);
            g.Cyl(new Vector3(0, y - 0.2f, 0), new Vector3(0, y + 7.5f, 0), 0.22f, 0.06f, 6, sp, sp);
            for (int i = 0; i < 7; i++) g.Cyl(new Vector3(0, y + 1.2f + i * 0.62f, 0), new Vector3(0, y + 1.42f + i * 0.62f, 0), 0.95f - i * 0.08f, 0.95f - i * 0.08f, 10, sp, sp, true, true);
            g.Home();
        }

        static void Heights(StageRoot root)
        {
            var g = new StageGeo();
            Layer(330, 8, 44, 6, new Color(0.24f, 0.21f, 0.44f), 0.35f);
            Layer(250, -4, 26, 12, new Color(0.17f, 0.16f, 0.36f), 0.22f);
            Layer(185, -11, 8, 20, new Color(0.11f, 0.11f, 0.27f), 0.18f);
            root.Emit("Mountains", g, Flat);

            void Layer(float r, float lo, float hi, int seed, Color c, float haze) =>
                g.Ridge(r, 0, 360, 150, City - 1, d => lo + (hi - lo) * Peaks(Mathf.PingPong(d, 180), seed, 0.1f),
                    (d, f) => Mix(Mix(c, root.Haze, 0.85f), Mix(c, root.Haze, haze), StageNoise.Step(0.25f, 0.95f, f)), 5);
        }

        static void Banners(StageRoot root)
        {
            var cloth = new StageCloth();
            var g = new StageGeo();
            Color pole = new Color(0.17f, 0.13f, 0.17f);
            float[] zs = { -1.6f, 1.6f, 4.8f, 8.0f };
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = new Vector3(s * (HX + 0.35f), -0.35f, zs[i]);
                    float h = 3.75f + 0.12f * (i % 2);
                    g.Cyl(p, p + Vector3.up * h, 0.026f, 0.02f, 7, pole, pole);
                    // The wind blows from the right, so every cloth flies to the left
                    Vector3 r = new Vector3(-0.94f, 0, 0.342f);
                    g.Bar(p + Vector3.up * (h - 0.08f) - r * 0.05f, p + Vector3.up * (h - 0.08f) + r * 0.6f, 0.02f, 0.02f, pole);
                    g.Blob(p + Vector3.up * (h + 0.04f), Vector3.one * 0.05f, 1, 0, 8, 6, false, n => Gold);
                    cloth.Add(p + Vector3.up * (h - 0.1f) + r * 0.02f, r, 0.56f, 2.3f, i * 1.7f + s);
                }
            root.Emit("Banner poles", g, Paint, true);
            root.AddCloth(cloth, BannerMat);
        }

        static IEnumerable<bool> Trees(StageRoot root)
        {
            // Old cherries growing up past the eaves on both sides
            Color lo = new Color(0.74f, 0.48f, 0.64f), hi = new Color(1f, 0.80f, 0.86f);
            var wood = new StageGeo();
            Vector3[] at = { new Vector3(-7.6f, -5.2f, 3.2f), new Vector3(8.2f, -5.4f, 6.6f), new Vector3(-8.6f, -5.4f, -5.5f) };
            for (int i = 0; i < 3; i++)
            {
                var crown = new StageGeo();
                Tree(wood, crown, at[i], i == 0 ? 8.6f : 7.8f, new Vector3(i == 1 ? -1.6f : 1.6f, 0, 0.3f), 12 + i, lo, hi, 10, i == 2 ? 150 : 300, 2.1f, 0.19f);
                yield return false;
                root.AddSway(root.Emit("Cherry " + i, crown, Leaves, pivot: at[i]), 0.6f, 0.75f + i * 0.08f, i * 2);
                yield return false;
            }
            root.Emit("Cherry wood", wood, Paint);
        }

        static void Haze(StageRoot root)
        {
            Color h = Mix(root.Haze, new Color(0.52f, 0.46f, 0.72f), 0.35f);
            for (int k = 0; k < 2; k++)
            {
                var g = new StageGeo();
                for (int i = 0; i < 6; i++)
                    Card(g, Polar(-150 + i * 60 + k * 28, 42 + k * 34, City + 5 + k * 2.5f), 58, 7, new Color(h.r, h.g, h.b, 0.55f));
                root.AddDrift(root.Emit("Low mist " + k, g, Mist), new Vector3(3, 0, 1), 0.07f + 0.02f * k, k * 2);
            }
        }
    }
}

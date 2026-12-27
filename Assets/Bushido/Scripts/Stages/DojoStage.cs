using System.Collections.Generic;
using UnityEngine;
using static Bushido.StageKit;

namespace Bushido
{
    /// Training hall. The roofed half ends at z 4.2, an open deck runs to z 7.8, and the garden lies beyond.
    static class DojoStage
    {
        const float HX = 6.4f, ZB = -6.2f, ZF = 4.2f, ZD = 7.8f, Eave = 3.25f, Ground = -0.55f;
        static readonly Color Wood = new Color(0.40f, 0.26f, 0.18f), Plank = new Color(0.80f, 0.56f, 0.34f), Plaster = new Color(0.80f, 0.74f, 0.62f);

        static Material WoodMat => StageTex.Mat("wood", () => Look.Toon(Color.white, StageTex.Grain, 0, 0.35f));
        // No gloss on large flats: Look's hard highlight would cover half a floor in one white blot
        static Material FloorMat => StageTex.Mat("floor", () => Look.Toon(Color.white, StageTex.Grain, 0, 0));
        static Material TatamiMat => StageTex.Mat("tatami", () => Look.Toon(Color.white, StageTex.Weave, 0, 0));
        static Material PaperMat => StageTex.Unlit("shoji", new Color(1f, 0.90f, 0.70f), StageTex.Paper);
        static Material ScrollMat => StageTex.Mat("scroll", () => Look.Toon(Color.white, StageTex.Scroll, 0, 0));
        static Material WaterMat => StageTex.Unlit("pond", Color.white, StageTex.Water);

        public static IEnumerator<bool> Build(StageRoot root)
        {
            var ao = new StageAo();
            for (int i = 0; i < 4; i++) { ao.Add(-HX, ZB + i * 3.467f, 0.7f); ao.Add(HX, ZB + i * 3.467f, 0.7f); }
            ao.Add(-3.2f, ZF, 0.6f); ao.Add(3.2f, ZF, 0.6f);
            ao.Add(-4.9f, -5.2f, 0.9f, 0.6f);

            Floor(root, ao);
            Garden(root);
            yield return true;

            Hall(root, new StageRng(5));
            yield return false;
            Screens(root);
            yield return false;
            _ = StageTex.Paper; yield return false;
            _ = StageTex.Scroll; yield return false;
            Furnish(root);
            yield return false;

            foreach (var _ in Planting(root)) yield return false;
            Backdrop(root);
            yield return false;
            root.AddAir(StageRoot.Air.Motes);
        }

        static float FloorAo(float x, float z)
        {
            // The hall gets darker away from the garden; walls gather shade at their foot
            float f = Mathf.Lerp(0.60f, 1f, StageNoise.Step(ZB, 5f, z));
            float wall = Mathf.Min(HX - Mathf.Abs(x), z < ZF ? z - ZB : 9);
            if (z < ZF + 0.3f) f *= Mathf.Lerp(0.6f, 1, StageNoise.Step(0, 1.1f, wall));
            return f;
        }

        static void Floor(StageRoot root, StageAo ao)
        {
            var g = new StageGeo();
            var rng = new StageRng(11);
            const float w = 0.2f;
            int rows = Mathf.RoundToInt(HX * 2 / w);
            // Sheet under the boards, so joints read as dark lines
            Color gap = new Color(0.16f, 0.10f, 0.08f);
            g.Quad(new Vector3(-HX, -0.012f, ZB), new Vector3(-HX, -0.012f, ZD), new Vector3(HX, -0.012f, ZD), new Vector3(HX, -0.012f, ZB), gap);
            for (int r = 0; r < rows; r++)
            {
                float x0 = -HX + r * w + 0.0025f, x1 = x0 + w - 0.005f, z = ZB, next = z + rng.R(1, 3.4f);
                while (z < ZD - 0.01f)
                {
                    float end = Mathf.Min(next, ZD), tone = rng.R(0.86f, 1f), u0 = rng.F() * 7, v0 = rng.F() * 5;
                    if (ZD - end < 0.5f) end = ZD;
                    Color c = Mul(Plank, tone);
                    int n = Mathf.CeilToInt((end - z) / 0.75f);
                    for (int i = 0; i <= n; i++)
                    {
                        float zz = Mathf.Lerp(z + 0.0025f, end - 0.0025f, (float)i / n);
                        // Weathered silver outside, honey inside
                        Color k = Mix(c, Mul(new Color(0.74f, 0.65f, 0.54f), tone), StageNoise.Step(ZF - 0.4f, ZF + 0.9f, zz));
                        int a = g.Vert(new Vector3(x0, 0, zz), Vector3.up, Mul(k, FloorAo(x0, zz) * ao.At(x0, zz)), new Vector2(u0, v0 + zz * 0.42f));
                        g.Vert(new Vector3(x1, 0, zz), Vector3.up, Mul(k, FloorAo(x1, zz) * ao.At(x1, zz)), new Vector2(u0 + 0.9f, v0 + zz * 0.42f));
                        if (i > 0) { int b = a - 2; g.Tri(b, a, a + 1); g.Tri(b, a + 1, b + 1); }
                    }
                    z = end; next = z + rng.R(2.2f, 3.8f);
                }
            }
            // Deck edge, its supports and the step down to the garden
            Color dw = new Color(0.62f, 0.52f, 0.42f);
            g.Box(new Vector3(0, -0.1f, ZD + 0.03f), new Vector3(HX * 2 + 0.1f, 0.2f, 0.1f), dw, 0.6f);
            g.Box(new Vector3(-HX - 0.02f, -0.1f, (ZF + ZD) / 2), new Vector3(0.1f, 0.2f, ZD - ZF), dw, 0.6f);
            g.Box(new Vector3(HX + 0.02f, -0.1f, (ZF + ZD) / 2), new Vector3(0.1f, 0.2f, ZD - ZF), dw, 0.6f);
            for (int i = 0; i < 7; i++) g.Box(new Vector3(-HX + 0.1f + i * 2.1f, -0.4f, ZD - 0.15f), new Vector3(0.14f, 0.45f, 0.14f), dw, 0.4f, 0.6f);
            root.Emit("Floor", g, FloorMat);

            var t = new StageGeo { uvScale = Vector2.one };
            Color straw = new Color(0.74f, 0.70f, 0.42f), edge = new Color(0.13f, 0.17f, 0.27f);
            for (int r = 0; r < 4; r++)
            {
                float z0 = -5.5f + r * 0.9f, x = -4.5f;
                for (int i = 0; x < 4.49f; i++)
                {
                    float len = r % 2 == 1 && i == 0 ? 0.9f : Mathf.Min(1.8f, 4.5f - x), y = 0.03f;
                    Color c = Mul(Mix(straw, new Color(0.62f, 0.66f, 0.42f), rng.F() * 0.5f), rng.R(0.88f, 1));
                    Mat(x + 0.004f, z0 + 0.03f, x + len - 0.004f, z0 + 0.87f, y, c);
                    Mat(x + 0.004f, z0 + 0.004f, x + len - 0.004f, z0 + 0.03f, y, edge);
                    Mat(x + 0.004f, z0 + 0.87f, x + len - 0.004f, z0 + 0.896f, y, edge);
                    x += len;
                }
            }
            // Rim of the mat area, and the seams between mats
            t.Box(new Vector3(0, 0.012f, -3.7f), new Vector3(9.04f, 0.024f, 3.64f), new Color(0.25f, 0.19f, 0.13f));
            root.Emit("Tatami", t, TatamiMat);

            void Mat(float xa, float za, float xb, float zb, float y, Color c)
            {
                Color C(float x, float z) => Mul(c, FloorAo(x, z) * ao.At(x, z));
                t.Quad(new Vector3(xa, y, za), new Vector3(xa, y, zb), new Vector3(xb, y, zb), new Vector3(xb, y, za),
                    C(xa, za), C(xa, zb), C(xb, zb), C(xb, za), new Vector2(xa, za) * 1.1f, new Vector2(xa, zb) * 1.1f, new Vector2(xb, zb) * 1.1f, new Vector2(xb, za) * 1.1f);
            }
        }

        static float RoofY(float z) => z > -1 ? Mathf.Lerp(5.5f, Eave, StageNoise.Step(-1.6f, 6.6f, z) * 0.35f + 0.65f * (z + 1) / 6.4f) : Mathf.Lerp(5.5f, Eave, (-1 - z) / 6.4f);

        static void Hall(StageRoot root, StageRng rng)
        {
            var g = new StageGeo();
            Color dark = Mul(Wood, 0.78f);
            // Posts and frames
            for (int i = 0; i < 4; i++)
                for (int s = -1; s <= 1; s += 2)
                    Post(s * HX, ZB + i * 3.467f, 0.2f);
            Post(-3.2f, ZF, 0.22f); Post(3.2f, ZF, 0.22f); Post(-3.2f, ZB, 0.2f); Post(3.2f, ZB, 0.2f);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Box(new Vector3(s * HX, Eave + 0.12f, (ZB + ZF) / 2), new Vector3(0.2f, 0.26f, ZF - ZB + 0.6f), Wood);
                g.Box(new Vector3(s * (HX - 0.02f), 2.24f, (ZB + ZF) / 2), new Vector3(0.14f, 0.12f, ZF - ZB), Wood);
                g.Box(new Vector3(s * HX, 0.03f, (ZB + ZF) / 2), new Vector3(0.18f, 0.06f, ZF - ZB), Wood);
            }
            g.Box(new Vector3(0, Eave + 0.14f, ZF), new Vector3(HX * 2 + 0.9f, 0.3f, 0.22f), Wood);
            g.Box(new Vector3(0, Eave + 0.12f, ZB), new Vector3(HX * 2, 0.26f, 0.2f), Wood);
            g.Box(new Vector3(0, 2.24f, ZB + 0.02f), new Vector3(HX * 2, 0.12f, 0.16f), Wood);

            // Great beams, slightly bowed like the logs they are
            for (int i = 0; i < 3; i++)
            {
                float z = ZB + i * 3.467f + (i == 0 ? 0.3f : 0);
                var p = new Vector3[9];
                for (int k = 0; k < 9; k++) { float f = k / 8f; p[k] = new Vector3(Mathf.Lerp(-HX, HX, f), Eave + 0.36f + 0.24f * Mathf.Sin(f * 3.14f), z); }
                g.Tube(p, f => 0.17f + 0.02f * Mathf.Sin(f * 17 + i), 8, f => Mul(dark, 0.95f), 0.42f);
                g.Box(new Vector3(0, (Eave + 0.7f + RoofY(z)) / 2, z), new Vector3(0.18f, RoofY(z) - Eave - 0.6f, 0.18f), dark, 0.9f, 0.6f);
            }
            g.Box(new Vector3(0, 5.36f, -1), new Vector3(HX * 2 + 1.4f, 0.24f, 0.2f), Mul(dark, 0.8f));

            // Underside of the roof: boards in deep shade, rafters catching a little garden light toward the eaves
            const int S = 12;
            for (int i = 0; i < S; i++)
            {
                float z0 = Mathf.Lerp(-7.4f, 5.4f, (float)i / S), z1 = Mathf.Lerp(-7.4f, 5.4f, (i + 1f) / S);
                Color a = Mul(Wood, Light(z0) * 0.55f), b = Mul(Wood, Light(z1) * 0.55f);
                Vector3 L0 = new Vector3(-HX - 0.7f, RoofY(z0) + 0.1f, z0), L1 = new Vector3(-HX - 0.7f, RoofY(z1) + 0.1f, z1), R = new Vector3(HX * 2 + 1.4f, 0, 0);
                g.Quad(L1, L0, L0 + R, L1 + R, b, a, a, b, new Vector2(z1 * 5, 0), new Vector2(z0 * 5, 0), new Vector2(z0 * 5, 5), new Vector2(z1 * 5, 5));
                // Seen from the garden and from above
                g.Quad(L0 + Vector3.up * 0.14f, L1 + Vector3.up * 0.14f, L1 + R + Vector3.up * 0.14f, L0 + R + Vector3.up * 0.14f, Mul(Stone, 0.5f));
            }
            for (int i = 0; i <= 17; i++)
            {
                float x = Mathf.Lerp(-HX - 0.6f, HX + 0.6f, i / 17f);
                for (int k = 0; k < 6; k++)
                {
                    float z0 = Mathf.Lerp(-7.4f, 5.4f, k / 6f), z1 = Mathf.Lerp(-7.4f, 5.4f, (k + 1) / 6f);
                    int f = g.v.Count;
                    g.Bar(new Vector3(x, RoofY(z0) + 0.04f, z0), new Vector3(x, RoofY(z1) + 0.04f, z1), 0.08f, 0.12f, Wood);
                    g.Shade(f, p => Light(p.z) * 0.9f);
                }
            }
            g.Box(new Vector3(0, RoofY(5.4f) + 0.1f, 5.42f), new Vector3(HX * 2 + 1.5f, 0.2f, 0.08f), Wood);

            // Back bays and gables in boards, and the wainscot under the plaster
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 16; i++)
                    g.Box(new Vector3(s * (3.4f + i * 0.187f), 1.12f, ZB - 0.03f), new Vector3(0.182f, 2.14f, 0.05f), Mul(Wood, rng.R(1.0f, 1.25f)), 0.55f, 0.9f);
                for (int i = 0; i < S; i++)
                {
                    float z0 = Mathf.Lerp(ZB, ZF, (float)i / S), z1 = Mathf.Lerp(ZB, ZF, (i + 1f) / S), x = s * (HX + 0.02f);
                    Vector3 a = new Vector3(x, Eave + 0.2f, z0), b = new Vector3(x, RoofY(z0) + 0.1f, z0), c = new Vector3(x, RoofY(z1) + 0.1f, z1), d = new Vector3(x, Eave + 0.2f, z1);
                    Color lo = Mul(Wood, 0.9f), hi = Mul(Wood, 0.45f);
                    if (s < 0) g.Quad(a, b, c, d, lo, hi); else g.Quad(d, c, b, a, lo, hi);
                }
            }
            // Alcove
            g.Box(new Vector3(0, 0.09f, ZB - 0.42f), new Vector3(6.2f, 0.18f, 0.9f), new Color(0.30f, 0.16f, 0.12f), 0.6f);
            g.Box(new Vector3(-3.05f, 1.2f, ZB - 0.45f), new Vector3(0.08f, 2.1f, 0.8f), Wood, 0.6f, 0.7f);
            g.Box(new Vector3(3.05f, 1.2f, ZB - 0.45f), new Vector3(0.08f, 2.1f, 0.8f), Wood, 0.6f, 0.7f);
            root.Emit("Hall", g, WoodMat);

            // Only the front frame throws shadows: a solid roof would swallow the shadows of whatever is being cut
            var sh = new StageGeo();
            sh.Box(new Vector3(-3.2f, 1.5f, ZF), new Vector3(0.18f, 3, 0.18f), Color.white);
            sh.Box(new Vector3(3.2f, 1.5f, ZF), new Vector3(0.18f, 3, 0.18f), Color.white);
            sh.Box(new Vector3(-HX, 1.5f, ZF), new Vector3(0.18f, 3, 0.18f), Color.white);
            sh.Box(new Vector3(HX, 1.5f, ZF), new Vector3(0.18f, 3, 0.18f), Color.white);
            root.EmitShadowOnly("Frame shadow", sh, WoodMat);

            void Post(float x, float z, float w) => g.Box(new Vector3(x, Eave / 2 + 0.05f, z), new Vector3(w, Eave + 0.1f, w), Wood, 0.62f, 0.75f);
        }

        static float Light(float z) => Mathf.Lerp(0.42f, 1.15f, StageNoise.Step(-3f, 5.2f, z));

        static void Screens(StageRoot root)
        {
            var frame = new StageGeo();
            var paper = new StageGeo();
            var wall = new StageGeo();
            Color lac = new Color(0.24f, 0.15f, 0.12f);
            for (int s = -1; s <= 1; s += 2)
                for (int bay = 0; bay < 3; bay++)
                {
                    float z0 = ZB + bay * 3.467f + 0.1f;
                    // The front bay on the right stands open, its four screens stacked at the back of the bay
                    bool open = s > 0 && bay == 2;
                    for (int i = 0; i < 4; i++)
                    {
                        float z = open ? z0 + (i % 2) * 0.05f : z0 + i * 0.8167f, x = s * (HX - (open ? i * 0.035f : (i % 2) * 0.045f));
                        Screen(x, z, 0.8167f, -s, bay * 4 + i + (s > 0 ? 40 : 0));
                    }
                    // Plaster above the tie beam
                    float xw = s * (HX - 0.02f), y0 = 2.3f, y1 = Eave;
                    Vector3 a = new Vector3(xw, y0, z0), b = new Vector3(xw, y1, z0), c = new Vector3(xw, y1, z0 + 3.27f), d = new Vector3(xw, y0, z0 + 3.27f);
                    if (s < 0) wall.Quad(a, b, c, d, Mul(Plaster, 0.8f), Mul(Plaster, 0.55f)); else wall.Quad(d, c, b, a, Mul(Plaster, 0.8f), Mul(Plaster, 0.55f));
                }
            // Alcove back and the plaster over the board bays
            Color al = new Color(0.44f, 0.42f, 0.34f);
            wall.Quad(new Vector3(3.05f, 0.18f, ZB - 0.86f), new Vector3(3.05f, 2.4f, ZB - 0.86f), new Vector3(-3.05f, 2.4f, ZB - 0.86f), new Vector3(-3.05f, 0.18f, ZB - 0.86f), Mul(al, 1.05f), Mul(al, 0.6f));
            wall.Quad(new Vector3(HX, 2.3f, ZB - 0.01f), new Vector3(HX, Eave, ZB - 0.01f), new Vector3(-HX, Eave, ZB - 0.01f), new Vector3(-HX, 2.3f, ZB - 0.01f), Mul(Plaster, 0.72f), Mul(Plaster, 0.5f));
            wall.Quad(new Vector3(HX, Eave, ZB - 0.02f), new Vector3(HX, RoofY(ZB) + 0.1f, ZB - 0.02f), new Vector3(-HX, RoofY(ZB) + 0.1f, ZB - 0.02f), new Vector3(-HX, Eave, ZB - 0.02f), Mul(Plaster, 0.4f));
            root.Emit("Walls", wall, StageKit.Ground);
            root.Emit("Screen frames", frame, WoodMat);
            root.Emit("Screen paper", paper, PaperMat);

            // Light falling in through the closed screens on the left, along Look's sun direction
            var ray = new StageGeo();
            Color hot = new Color(0.56f, 0.40f, 0.20f), none = Mul(hot, 0.12f);
            for (int i = 0; i < 4; i++)
            {
                float z = -4.9f + i * 2.35f, w = 1.25f;
                Vector3 a = new Vector3(-HX + 0.12f, 0.75f, z), b = new Vector3(-HX + 0.12f, 2.1f, z), o = new Vector3(0.93f, -0.74f, -0.25f), o2 = new Vector3(2.6f, -2.08f, -0.7f);
                ray.Quad(a, b, b + o2, a + o, Mul(hot, 0.7f), hot, none, none, Mid, Mid, Mid, Mid);
                ray.Quad(a + Vector3.forward * w, b + Vector3.forward * w, b + o2 + Vector3.forward * w, a + o + Vector3.forward * w, Mul(hot, 0.7f), hot, none, none, Mid, Mid, Mid, Mid);
                Vector3 f0 = new Vector3(-HX + 1.05f, 0.036f, z - 0.25f), dx = new Vector3(1.68f, 0, -0.45f);
                ray.Quad(f0, f0 + Vector3.forward * w, f0 + Vector3.forward * w + dx, f0 + dx, Mul(hot, 0.9f), Mul(hot, 0.9f), none, none, Mid, Mid, Mid, Mid);
            }
            root.Emit("Light shafts", ray, Glow);

            void Screen(float x, float z, float w, int face, int seed)
            {
                const float h = 2.12f, y = 0.06f;
                Quaternion q = Quaternion.Euler(0, face > 0 ? -90 : 90, 0); // local -Z looks into the hall
                Vector3 p = new Vector3(x, y, z + w / 2);
                frame.At(p, q); paper.At(p, q);
                float hw = w / 2;
                frame.Box(new Vector3(-hw + 0.02f, h / 2, 0), new Vector3(0.04f, h, 0.03f), lac, 0.7f);
                frame.Box(new Vector3(hw - 0.02f, h / 2, 0), new Vector3(0.04f, h, 0.03f), lac, 0.7f);
                frame.Box(new Vector3(0, h - 0.025f, 0), new Vector3(w, 0.05f, 0.03f), lac);
                frame.Box(new Vector3(0, 0.19f, 0), new Vector3(w, 0.38f, 0.026f), Mul(lac, 1.5f), 0.6f);
                for (int i = 1; i < 4; i++) frame.Box(new Vector3(-hw + w * i / 4f, 1.24f, -0.004f), new Vector3(0.011f, 1.7f, 0.014f), lac);
                for (int i = 1; i < 7; i++) frame.Box(new Vector3(0, 0.38f + 1.69f * i / 7f, -0.004f), new Vector3(w, 0.011f, 0.014f), lac);
                float u = seed * 0.37f, lum = 0.9f + 0.1f * StageNoise.V(seed * 3.1f, 1);
                Color lo = new Color(lum * 0.80f, lum * 0.72f, lum * 0.66f), hi = new Color(lum, lum, lum);
                paper.Quad(new Vector3(-hw, 0.36f, 0.004f), new Vector3(-hw, h, 0.004f), new Vector3(hw, h, 0.004f), new Vector3(hw, 0.36f, 0.004f),
                    lo, hi, hi, lo, new Vector2(u, 0), new Vector2(u, 1), new Vector2(u + 0.5f, 1), new Vector2(u + 0.5f, 0));
                frame.Home(); paper.Home();
            }
        }

        static void Furnish(StageRoot root)
        {
            var g = new StageGeo();
            Color lac = new Color(0.17f, 0.11f, 0.11f), red = new Color(0.58f, 0.14f, 0.10f);

            // Wall racks either side of the alcove
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 4.75f, z = ZB + 0.1f;
                g.Box(new Vector3(x - 0.55f, 1.35f, z), new Vector3(0.07f, 1.25f, 0.06f), lac);
                g.Box(new Vector3(x + 0.55f, 1.35f, z), new Vector3(0.07f, 1.25f, 0.06f), lac);
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.9f + i * 0.3f;
                    g.Box(new Vector3(x - 0.55f, y - 0.03f, z + 0.08f), new Vector3(0.05f, 0.035f, 0.14f), lac);
                    g.Box(new Vector3(x + 0.55f, y - 0.03f, z + 0.08f), new Vector3(0.05f, 0.035f, 0.14f), lac);
                    Sword(g, new Vector3(x + 0.06f, y, z + 0.1f), Quaternion.Euler(0, s > 0 ? 180 : 0, 0), i % 2 == 0 ? Ink : red, i % 2 == 0 ? Bone : new Color(0.20f, 0.26f, 0.42f));
                }
            }

            // Pole arms along the right wall
            for (int i = 0; i < 5; i++)
            {
                Vector3 foot = new Vector3(HX - 0.32f, 0.05f, -5.2f + i * 0.28f), top = new Vector3(HX - 0.16f, 2.15f, -5.2f + i * 0.28f);
                Color shaft = i % 2 == 0 ? red : new Color(0.36f, 0.24f, 0.16f);
                g.Cyl(foot, top, 0.016f, 0.015f, 6, shaft, shaft);
                Vector3 d = (top - foot).normalized;
                g.Cyl(top - d * 0.05f, top + d * 0.02f, 0.022f, 0.022f, 6, Gold, Gold, true);
                g.At(top, Quaternion.identity);
                g.Tri(new Vector3(-0.003f, 0.02f, -0.025f), new Vector3(0.0f, 0.42f, 0.03f), new Vector3(-0.003f, 0.02f, 0.02f), Bone, Color.white, Bone);
                g.Tri(new Vector3(0.003f, 0.02f, 0.02f), new Vector3(0.0f, 0.42f, 0.03f), new Vector3(0.003f, 0.02f, -0.025f), Bone, Color.white, Bone);
                g.Home();
            }
            g.Box(new Vector3(HX - 0.22f, 0.9f, -4.64f), new Vector3(0.12f, 0.07f, 1.5f), lac);
            g.Box(new Vector3(HX - 0.18f, 1.7f, -4.64f), new Vector3(0.12f, 0.07f, 1.5f), lac);

            // Drum on its stand, back left
            Vector3 dm = new Vector3(-4.9f, 1.05f, -5.2f), ax = new Vector3(0.6f, 0, 0.8f);
            Color barrel = new Color(0.48f, 0.17f, 0.10f);
            g.Cyl(dm - ax * 0.42f, dm, 0.36f, 0.46f, 18, Mul(barrel, 0.8f), barrel);
            g.Cyl(dm, dm + ax * 0.42f, 0.46f, 0.36f, 18, barrel, Mul(barrel, 0.8f));
            g.Disc(dm + ax * 0.425f, ax, 0.36f, 18, Bone); g.Disc(dm - ax * 0.425f, -ax, 0.36f, 18, Bone);
            g.Disc(dm + ax * 0.428f, ax, 0.10f, 14, Ink);
            g.Cyl(dm + ax * 0.36f, dm + ax * 0.43f, 0.385f, 0.37f, 18, Ink, Ink); g.Cyl(dm - ax * 0.43f, dm - ax * 0.36f, 0.37f, 0.385f, 18, Ink, Ink);
            Vector3 sx = new Vector3(0.8f, 0, -0.6f) * 0.4f;
            for (int s = -1; s <= 1; s += 2)
            {
                g.Bar(new Vector3(dm.x, 0.05f, dm.z) - ax * 0.4f + sx * s, new Vector3(dm.x, 0.05f, dm.z) + ax * 0.4f + sx * s, 0.08f, 0.1f, lac);
                g.Bar(new Vector3(dm.x, 0.08f, dm.z) - ax * 0.3f + sx * s, dm + ax * 0.24f + sx * (s * 0.9f) + Vector3.down * 0.18f, 0.06f, 0.07f, lac);
                g.Bar(new Vector3(dm.x, 0.08f, dm.z) + ax * 0.3f + sx * s, dm - ax * 0.24f + sx * (s * 0.9f) + Vector3.down * 0.18f, 0.06f, 0.07f, lac);
            }

            // Sword stand on the alcove step, a vase and its branch
            Vector3 st = new Vector3(-1.75f, 0.18f, ZB - 0.35f);
            g.Box(st + new Vector3(0, 0.03f, 0), new Vector3(0.7f, 0.06f, 0.24f), lac);
            for (int s = -1; s <= 1; s += 2) g.Box(st + new Vector3(s * 0.27f, 0.24f, 0), new Vector3(0.05f, 0.4f, 0.08f), lac);
            Sword(g, st + new Vector3(0.04f, 0.22f, 0.05f), Quaternion.identity, red, Ink);
            Sword(g, st + new Vector3(0.04f, 0.40f, 0.05f), Quaternion.identity, Ink, Bone);
            g.At(new Vector3(1.75f, 0.18f, ZB - 0.4f), Quaternion.identity);
            g.Lathe(new[] { new Vector2(0.07f, 0), new Vector2(0.13f, 0.12f), new Vector2(0.12f, 0.22f), new Vector2(0.05f, 0.30f), new Vector2(0.07f, 0.36f) }, 14, new Color(0.24f, 0.34f, 0.38f), 0, 0.7f);
            g.Home();
            var rng = new StageRng(21);
            Vector3 v0 = new Vector3(1.75f, 0.5f, ZB - 0.4f);
            for (int b = 0; b < 3; b++)
            {
                Vector3 e = v0 + new Vector3(-0.42f + b * 0.38f, 0.75f - b * 0.16f, 0.1f), m = Vector3.Lerp(v0, e, 0.5f) + new Vector3(-0.08f, 0.09f, 0);
                g.Tube(new[] { v0, m, e }, f => 0.012f * (1 - f * 0.7f), 5, f => Bark);
                for (int i = 0; i < 11; i++)
                {
                    Vector3 d = rng.Dir(); d.y = Mathf.Abs(d.y) * 0.5f;
                    g.Leaf(Vector3.Lerp(m, e, rng.F() * 1.05f), d.normalized, Vector3.Cross(d, Vector3.forward).normalized, 0.09f, 0.03f, Vector3.forward, Vermilion, Gold, true, Mid);
                }
            }

            // Scroll rollers and cord
            float sz = ZB - 0.82f;
            Color rod = new Color(0.22f, 0.13f, 0.10f);
            g.Cyl(new Vector3(-0.52f, 0.52f, sz), new Vector3(0.52f, 0.52f, sz), 0.026f, 0.026f, 8, rod, rod, true, true);
            g.Cyl(new Vector3(-0.49f, 2.17f, sz), new Vector3(0.49f, 2.17f, sz), 0.016f, 0.016f, 6, rod, rod, true, true);
            g.Bar(new Vector3(-0.4f, 2.18f, sz), new Vector3(0, 2.32f, sz), 0.008f, 0.008f, Bone);
            g.Bar(new Vector3(0.4f, 2.18f, sz), new Vector3(0, 2.32f, sz), 0.008f, 0.008f, Bone);
            // Silk mount: indigo with gold bands
            Color silk = new Color(0.18f, 0.22f, 0.36f);
            Panel(-0.46f, 0.52f, 0.46f, 2.17f, sz + 0.002f, silk); Panel(-0.40f, 0.70f, 0.40f, 0.73f, sz + 0.004f, Gold); Panel(-0.40f, 2.0f, 0.40f, 2.03f, sz + 0.004f, Gold);

            // Two floor lanterns
            var lit = new StageGeo();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = new Vector3(s * 4.1f, 0.03f, -5.25f + (s < 0 ? 3.1f : 0));
                g.At(p, Quaternion.Euler(0, 12 * s, 0)); lit.At(p, Quaternion.Euler(0, 12 * s, 0));
                g.Box(new Vector3(0, 0.03f, 0), new Vector3(0.3f, 0.06f, 0.3f), lac); g.Box(new Vector3(0, 0.73f, 0), new Vector3(0.29f, 0.03f, 0.29f), lac);
                for (int k = 0; k < 4; k++) g.Box(new Vector3(k % 2 == 0 ? -0.13f : 0.13f, 0.4f, k < 2 ? -0.13f : 0.13f), new Vector3(0.022f, 0.66f, 0.022f), lac);
                lit.Box(new Vector3(0, 0.4f, 0), new Vector3(0.25f, 0.6f, 0.25f), new Color(1, 0.82f, 0.50f), 1, 0.86f);
                g.Home(); lit.Home();
            }
            root.Emit("Furniture", g, Paint, outline: true);
            root.Emit("Floor lanterns", lit, Flat);

            var sc = new StageGeo();
            sc.Quad(new Vector3(-0.40f, 0.74f, sz + 0.006f), new Vector3(-0.40f, 1.99f, sz + 0.006f), new Vector3(0.40f, 1.99f, sz + 0.006f), new Vector3(0.40f, 0.74f, sz + 0.006f), Color.white);
            // The alcove faces +Z, so the picture is turned around
            Flip(sc);
            root.Emit("Scroll", sc, ScrollMat);

            void Panel(float xa, float ya, float xb, float yb, float z, Color c) =>
                g.Quad(new Vector3(xb, ya, z), new Vector3(xb, yb, z), new Vector3(xa, yb, z), new Vector3(xa, ya, z), c);
        }

        static void Flip(StageGeo g)
        {
            for (int i = 0; i < g.v.Count; i++) { var p = g.v[i]; g.v[i] = new Vector3(-p.x, p.y, p.z); g.n[i] = Vector3.forward; }
        }

        /// Sheathed sword lying along local X, edge up, about a metre long.
        static void Sword(StageGeo g, Vector3 p, Quaternion q, Color saya, Color wrap)
        {
            var c = new Vector3[8];
            for (int i = 0; i < 8; i++) { float f = i / 7f; c[i] = p + q * new Vector3(-0.22f + f * 0.74f, 0.035f * Mathf.Sin(f * 2.6f), 0); }
            g.Tube(c, f => f > 0.97f ? 0.010f : 0.019f, 7, f => saya);
            Vector3 h0 = p + q * new Vector3(-0.245f, -0.002f, 0), h1 = p + q * new Vector3(-0.50f, -0.022f, 0), d = (h1 - h0).normalized;
            g.Cyl(h0 - d * 0.004f, h0 + d * 0.004f, 0.038f, 0.038f, 12, Gold, Gold, true, true);
            for (int i = 0; i < 6; i++)
                g.Cyl(Vector3.Lerp(h0, h1, i / 6f), Vector3.Lerp(h0, h1, (i + 1) / 6f), 0.017f, 0.017f, 7, i % 2 == 0 ? wrap : Mul(wrap, 0.7f), i % 2 == 0 ? wrap : Mul(wrap, 0.7f));
            g.Cyl(h1, h1 + d * 0.012f, 0.019f, 0.017f, 7, Gold, Gold, true);
        }

        // ---------- Garden ----------

        static readonly Vector3 Pond = new Vector3(-2.6f, 0, 15.2f);

        static float PondDist(float x, float z)
        {
            float dx = (x - Pond.x) / 6.4f, dz = (z - Pond.z) / 3.5f, a = Mathf.Atan2(dz, dx);
            return Mathf.Sqrt(dx * dx + dz * dz) * (1 + 0.16f * Mathf.Sin(a * 3 + 0.7f) + 0.08f * Mathf.Sin(a * 5));
        }

        static float Land(float x, float z)
        {
            float d = PondDist(x, z), far = StageNoise.Step(12, 34, Mathf.Sqrt(x * x + z * z));
            float y = Ground + far * 1.5f * StageNoise.Fbm(x * 0.13f + 9, z * 0.13f, 2) + 0.9f * Mathf.Exp(-((x - 8.5f) * (x - 8.5f) + (z - 18) * (z - 18)) / 22f);
            return y - 0.55f * StageNoise.Step(1.08f, 0.86f, d);
        }

        static void Garden(StageRoot root)
        {
            var g = new StageGeo();
            Color sand = new Color(0.80f, 0.75f, 0.63f), moss = new Color(0.46f, 0.53f, 0.27f), deep = new Color(0.30f, 0.39f, 0.21f);
            g.Grid(-36, 36, 60, -30, 38, 58, Land, (p, n) =>
            {
                float d = PondDist(p.x, p.z), k = StageNoise.Fbm(p.x * 0.3f, p.z * 0.3f + 4, 3);
                Color c = Mix(moss, deep, StageNoise.Step(0.4f, 0.62f, k));
                float raked = StageNoise.Step(0.50f, 0.56f, StageNoise.Step(12.6f, 9.6f, p.z) * StageNoise.Step(5, 8, p.z) - 0.25f * Mathf.Abs(k - 0.5f));
                c = Mix(c, sand, raked);
                c = Mix(c, Mul(sand, 0.62f), StageNoise.Step(1.25f, 1.0f, d) * 0.8f);
                // The hall stands on open ground: dark under it
                float under = Mathf.Max(Mathf.Abs(p.x) - HX, Mathf.Max(ZB - p.z, p.z - ZD));
                return Mul(c, Mathf.Lerp(0.35f, 1, StageNoise.Step(-0.8f, 1.2f, under)));
            }, 0.35f);
            root.Emit("Garden ground", g, StageKit.Ground);

            var w = new StageGeo();
            const int N = 40;
            Color haze = root.Haze, near = Mix(new Color(0.16f, 0.30f, 0.34f), haze, 0.12f), farC = Mix(new Color(0.62f, 0.72f, 0.70f), haze, 0.5f);
            for (int i = 0; i < N; i++)
                for (int j = 0; j < 5; j++)
                {
                    Vector3 a = P(i, j), b = P(i, j + 1), c = P(i + 1, j + 1), d = P(i + 1, j);
                    w.Quad(d, c, b, a, C(d), C(c), C(b), C(a), U(d), U(c), U(b), U(a));
                }
            root.Emit("Pond", w, WaterMat);

            Vector3 P(int i, int j)
            {
                float a = (i % N) * 6.28318f / N, r = j / 5f * 1.08f / (1 + 0.16f * Mathf.Sin(a * 3 + 0.7f) + 0.08f * Mathf.Sin(a * 5));
                return Pond + new Vector3(Mathf.Cos(a) * 6.4f * r, Ground - 0.16f, Mathf.Sin(a) * 3.5f * r);
            }
            Color C(Vector3 p)
            {
                // Painted reflections: sky at the far side, a streak of maple red under the tree, dark edges
                Color c = Mix(near, farC, StageNoise.Step(12.6f, 18.2f, p.z));
                c = Mix(c, new Color(0.66f, 0.24f, 0.16f), 0.62f * StageNoise.Step(3.4f, 0.4f, Mathf.Abs(p.x - 2.1f)) * StageNoise.Step(12f, 14.5f, p.z));
                return Mul(c, Mathf.Lerp(0.62f, 1, StageNoise.Step(1.05f, 0.8f, PondDist(p.x, p.z))));
            }
            Vector2 U(Vector3 p) => new Vector2(p.x * 0.12f, p.z * 0.16f);
        }

        static IEnumerable<bool> Planting(StageRoot root)
        {
            var g = new StageGeo();     // rocks, wood, walls
            var green = new StageGeo(); // clipped shrubs and pines
            var lit = new StageGeo();
            var rng = new StageRng(31);
            Color stone = new Color(0.58f, 0.57f, 0.58f);

            for (int i = 0; i < 30; i++)
            {
                float a = i * 6.28318f / 30 + rng.R(-0.07f, 0.07f), s = rng.R(0.22f, 0.5f) * (i % 7 == 0 ? 1.7f : 1);
                float r = 1.04f / (1 + 0.16f * Mathf.Sin(a * 3 + 0.7f) + 0.08f * Mathf.Sin(a * 5));
                Vector3 p = Pond + new Vector3(Mathf.Cos(a) * 6.4f * r, 0, Mathf.Sin(a) * 3.5f * r); p.y = Ground - 0.12f;
                if ((p - new Vector3(2.7f, p.y, 13)).sqrMagnitude < 1.2f || (p - new Vector3(-2.9f, p.y, 18)).sqrMagnitude < 1.2f) continue; // the bridge lands here
                Rock(g, p, new Vector3(s * 1.2f, s * rng.R(0.6f, 1.1f), s), i, Mul(stone, rng.R(0.8f, 1.05f)), 0.8f);
            }
            // Three standing stones in raked gravel, off to the left
            Rock(g, new Vector3(-6.6f, Ground, 10.2f), new Vector3(0.6f, 1.0f, 0.5f), 71, stone, 0.5f);
            Rock(g, new Vector3(-5.6f, Ground, 10.6f), new Vector3(0.7f, 0.42f, 0.5f), 72, Mul(stone, 0.9f), 0.7f);
            Rock(g, new Vector3(-7.5f, Ground, 10.9f), new Vector3(0.45f, 0.5f, 0.4f), 73, Mul(stone, 0.95f), 0.6f);
            // Stepping stones from the deck toward the bridge
            for (int i = 0; i < 6; i++)
                g.Blob(new Vector3(2.6f + i * 0.12f + (i % 2) * 0.3f, Ground, 8.7f + i * 0.68f), new Vector3(0.36f, 0.10f, 0.30f), 80 + i, 0.2f, 9, 4, true, n => Mul(stone, n.y > 0.3f ? 1.05f : 0.55f));
            g.Box(new Vector3(2.7f, -0.38f, 8.25f), new Vector3(1.2f, 0.3f, 0.5f), Mul(stone, 0.9f), 0.5f);
            Lantern(g, lit, new Vector3(4.6f, Ground, 11.4f), 14, 0.95f, stone, new Color(1, 0.80f, 0.45f));
            Lantern(g, lit, new Vector3(-8.6f, Land(-8.6f, 18.6f), 18.6f), 0, 1, Mul(stone, 0.9f), new Color(1, 0.80f, 0.45f));
            yield return false;

            Bridge(g);
            yield return false;

            // Garden wall: white plaster, tiled coping, all the way round
            for (int i = 0; i < 48; i++)
            {
                Vector3 a = WallAt(i), b = WallAt(i + 1), up = Vector3.up * 1.9f;
                Color lo = Mul(Plaster, 0.72f), hi = new Color(0.90f, 0.86f, 0.77f);
                Vector3 o = Vector3.down * 0.8f, inward = -new Vector3((a.x + b.x), 0, (a.z + b.z) - 10).normalized;
                g.Quad(a + o, a + up, b + up, b + o, lo, hi);
                Vector3 c = Vector3.up * 2.45f;
                g.Quad(a + up + inward * 0.45f, a + c, b + c, b + up + inward * 0.45f, new Color(0.30f, 0.31f, 0.36f), new Color(0.42f, 0.43f, 0.48f));
                g.Quad(b + up + inward * 0.45f, b + up, a + up, a + up + inward * 0.45f, new Color(0.2f, 0.18f, 0.2f));
            }
            yield return false;

            Color[] greens = { new Color(0.36f, 0.48f, 0.24f), new Color(0.28f, 0.42f, 0.26f), new Color(0.44f, 0.52f, 0.25f) };
            for (int i = 0; i < 26; i++)
            {
                // A drift of clipped shrubs behind the pond, then loosely around the sides and back
                float x, z, s = rng.R(0.55f, 1.15f);
                if (i < 13) { x = -10.5f + i * 1.7f + rng.R(-0.4f, 0.4f); z = 20.2f + rng.R(-0.9f, 1.2f); }
                else { float a = rng.R(55, 305); var q = Polar(a, rng.R(11.5f, 16)); x = q.x; z = q.z; }
                Shrub(green, new Vector3(x, Land(x, z), z), new Vector3(s * 1.25f, s * 0.8f, s * 1.1f), 100 + i, greens[i % 3], 55);
                if (i % 6 == 5) yield return false;
            }
            // Pines, layered in flat clouds
            Color pl = new Color(0.17f, 0.31f, 0.21f), ph = new Color(0.38f, 0.52f, 0.28f);
            Tree(g, green, new Vector3(-7.6f, Land(-7.6f, 13.6f), 13.6f), 4.6f, new Vector3(1.9f, 0, 0.2f), 4, pl, ph, 7, 100, 1.5f, 0.2f);
            yield return false;
            Tree(g, green, new Vector3(12.5f, Land(12.5f, 9), 9), 6.4f, new Vector3(-1.4f, 0, 0.4f), 9, pl, ph, 8, 90, 2.1f, 0.24f);
            yield return false;
            Tree(g, green, new Vector3(-12, Land(-12, 4), 4), 6.8f, new Vector3(1, 0, 1), 7, pl, ph, 7, 80, 2.2f, 0.26f);
            yield return false;
            Tree(g, green, new Vector3(11, Land(11, -9), -9), 7f, new Vector3(-1, 0, 1), 6, pl, ph, 7, 70, 2.3f, 0.28f);
            yield return false;

            // The maple is the picture: it leans over the water right of centre
            Color ml = new Color(0.60f, 0.13f, 0.09f), mh = new Color(0.95f, 0.45f, 0.17f);
            var crown = new StageGeo();
            Vector3 mp = new Vector3(5.4f, Land(5.4f, 14.4f), 14.4f);
            Tree(g, crown, mp, 5.4f, new Vector3(-2.3f, 0, -0.3f), 2, ml, mh, 10, 210, 1.9f, 0.17f);
            yield return false;
            root.AddSway(root.Emit("Maple", crown, Leaves, pivot: mp), 0.9f, 0.8f, 0);
            yield return false;
            var crown2 = new StageGeo();
            Vector3 mq = new Vector3(-12.4f, Land(-12.4f, 21), 21);
            Tree(g, crown2, mq, 6.2f, new Vector3(1.2f, 0, 0), 3, new Color(0.68f, 0.26f, 0.10f), new Color(0.97f, 0.66f, 0.24f), 8, 110, 2.2f, 0.24f);
            root.AddSway(root.Emit("Maple gold", crown2, Leaves, pivot: mq), 0.8f, 0.7f, 2);
            yield return false;

            // Fallen leaves on the moss, the gravel and the water
            for (int i = 0; i < 170; i++)
            {
                float a = rng.R(0, 6.28f), r = 3.4f * Mathf.Sqrt(rng.F()), x = 3.9f + Mathf.Cos(a) * r * 1.2f, z = 13.4f + Mathf.Sin(a) * r;
                bool wet = PondDist(x, z) < 1;
                Vector3 p = new Vector3(x, wet ? Ground - 0.15f : Land(x, z) + 0.02f, z), d = Polar(rng.R(0, 360), 1);
                g.Leaf(p, d, Vector3.Cross(Vector3.up, d), rng.R(0.10f, 0.17f), 0.045f, Vector3.up, ml, mh, true, Mid);
            }
            root.Emit("Garden", g, Paint);
            yield return false;
            root.Emit("Greenery", green, Leaves);
            root.Emit("Garden lights", lit, Flat);
        }

        static Vector3 WallAt(int i)
        {
            // Rounded rectangle, clockwise from above so its inner face shows
            float a = i * 6.28318f / 48, x = Mathf.Sin(a), z = Mathf.Cos(a), k = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 5) + Mathf.Pow(Mathf.Abs(z), 5), -0.2f);
            return new Vector3(x * k * 21, 0.1f, 5 + z * k * 20.5f);
        }

        static void Bridge(StageGeo g)
        {
            // Vermilion arch, set at an angle so the curve shows from the deck
            Vector3 a = new Vector3(3.3f, Ground + 0.12f, 12.6f), b = new Vector3(-3.4f, Ground + 0.12f, 18.2f);
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * 0.62f;
            const int N = 14;
            Vector3 At(float f) => Vector3.Lerp(a, b, f) + Vector3.up * (1.05f * Mathf.Sin(f * 3.14159f));
            for (int i = 0; i < N; i++)
            {
                Vector3 p = At(i / (float)N), q = At((i + 1f) / N);
                g.Bar(p, q, 1.24f, 0.07f, new Color(0.60f, 0.30f, 0.20f));
                for (int s = -1; s <= 1; s += 2)
                {
                    g.Bar(p + side * s + Vector3.down * 0.05f, q + side * s + Vector3.down * 0.05f, 0.1f, 0.2f, Vermilion);
                    g.Bar(p + side * s + Vector3.up * 0.72f, q + side * s + Vector3.up * 0.72f, 0.07f, 0.07f, Vermilion);
                    g.Bar(p + side * s + Vector3.up * 0.40f, q + side * s + Vector3.up * 0.40f, 0.045f, 0.045f, Mul(Vermilion, 0.9f));
                }
            }
            for (int i = 0; i <= N; i += 2)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 p = At(i / (float)N) + side * s;
                    float h = i == 0 || i == N ? 1.0f : 0.76f;
                    g.Box(p + Vector3.up * (h / 2), new Vector3(0.09f, h, 0.09f), Vermilion, 0.7f);
                    g.Cyl(p + Vector3.up * h, p + Vector3.up * (h + 0.1f), 0.06f, 0.02f, 8, Ink, Ink, true);
                }
        }

        static void Backdrop(StageRoot root)
        {
            var g = new StageGeo();
            Color haze = root.Haze;
            // Treetops over the wall, two depths
            Color t1 = Mix(new Color(0.24f, 0.33f, 0.24f), haze, 0.18f), t2 = Mix(new Color(0.34f, 0.42f, 0.36f), haze, 0.40f);
            Canopy(46, 3.2f, 5.2f, 5, t2); Canopy(34, 1.8f, 4.4f, 3, t1);

            // Mountains: three veils and one great cone right of the maple's gap
            Mountains(230, 15, 26, 3, Mix(new Color(0.42f, 0.46f, 0.62f), haze, 0.62f));
            Cone();
            Mountains(170, 8, 24, 8, Mix(new Color(0.34f, 0.42f, 0.56f), haze, 0.45f));
            Mountains(110, 4, 15, 14, Mix(new Color(0.26f, 0.38f, 0.42f), haze, 0.28f));
            root.Emit("Backdrop", g, Flat);

            void Mountains(float r, float lo, float hi, int seed, Color c) =>
                g.Ridge(r, 0, 360, 150, -6, d => lo + (hi - lo) * Peaks(Mathf.PingPong(d, 180), seed, 0.12f),
                    (d, f) => Mix(Mix(c, haze, 0.75f), Mul(c, 0.92f + 0.16f * StageNoise.Step(0.45f, 0.55f, StageNoise.V(d * 0.7f, seed + f * 2))), StageNoise.Step(0.1f, 0.95f, f)), 5);

            void Canopy(float r, float lo, float hi, int seed, Color c) =>
                g.Ridge(r, 0, 360, 240, -2, d =>
                {
                    float x = Mathf.PingPong(d, 180), bump = Mathf.Abs(Mathf.Sin(x * 0.42f + seed)) * 0.5f + Mathf.Abs(Mathf.Sin(x * 1.13f + seed * 2)) * 0.3f;
                    return lo + (hi - lo) * (0.55f * StageNoise.V(x * 0.09f, seed) + 0.45f * bump);
                }, (d, f) => Mul(c, Mathf.Lerp(0.72f, 1.12f, f * f) * (0.94f + 0.12f * StageNoise.V(d * 0.8f, f * 3))), 3);

            void Cone()
            {
                Color rock = Mix(new Color(0.40f, 0.44f, 0.62f), haze, 0.42f), snow = Mix(new Color(0.97f, 0.94f, 0.92f), haze, 0.15f), foot = Mix(rock, haze, 0.75f);
                const float R = 205, mid = -13;
                const int N = 64, M = 16;
                int i0 = g.v.Count;
                for (int i = 0; i <= N; i++)
                {
                    float x = i / (float)N * 2 - 1, h = 62 * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Max(Mathf.Abs(x) - 0.045f, 0) * 1.047f), 1.75f);
                    h += 0.7f * StageNoise.V(i * 0.9f, 3) * StageNoise.Step(1, 0.7f, Mathf.Abs(x));
                    float line = 0.62f + 0.13f * (StageNoise.V(i * 0.75f, 7) * 2 - 1);
                    for (int j = 0; j <= M; j++)
                    {
                        float f = j / (float)M, y = Mathf.Lerp(-4, h, f);
                        Color c = Mix(foot, rock, StageNoise.Step(0, 0.35f, y / 62));
                        c = Mix(c, snow, StageNoise.Step(line - 0.02f, line + 0.05f, y / 62));
                        if (x > 0.02f) c = Mul(c, 0.90f); // shaded flank
                        g.Vert(Polar(mid + x * 27, R, y), -Polar(mid + x * 27, 1), c, Mid);
                    }
                }
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < M; j++)
                    {
                        int a = i0 + i * (M + 1) + j, b = a + M + 1;
                        g.Tri(a, a + 1, b + 1); g.Tri(a, b + 1, b);
                    }
            }
        }
    }
}

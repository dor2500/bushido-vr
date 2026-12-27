using System.Collections.Generic;
using UnityEngine;
using static Bushido.StageKit;

namespace Bushido
{
    /// Clearing on a stone path. The path runs ahead through a gate and up steps to a small lit shrine.
    static class BambooStage
    {
        const float GateZ = 10.2f, StepsZ = 14f, ShrineZ = 22f;
        const int Sectors = 13;
        static readonly Color Slab = new Color(0.62f, 0.62f, 0.58f);

        static Material CulmMat => StageTex.Mat("culm", () => Look.Toon(Color.white, StageTex.Culm, 0, 0.45f));

        public static IEnumerator<bool> Build(StageRoot root)
        {
            var ao = new StageAo();
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++) ao.Add(s * LanternX, 2.6f + i * 3.4f, 0.8f, 0.6f);
            ao.Add(-2.1f, GateZ, 0.9f, 0.6f); ao.Add(2.1f, GateZ, 0.9f, 0.6f);
            var culms = Scatter();
            foreach (var c in culms) if (c.w < 9) ao.Add(c.x, c.z, 0.5f, 0.35f);

            GroundMesh(root, ao);
            Paving(root, ao);
            yield return true;

            FarGrove(root);
            yield return false;
            var props = new StageGeo();
            var lit = new StageGeo();
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++)
                    Lantern(props, lit, new Vector3(s * LanternX, Land(s * LanternX, 2.6f + i * 3.4f), 2.6f + i * 3.4f), 30 + i * 9 * s, 0.86f, Mul(Stone, 1.05f), new Color(1, 0.76f, 0.38f));
            Gate(props);
            yield return false;
            Wayside(props);
            Fence(props);
            root.Emit("Props", props, Paint, true, outline: true);
            yield return false;
            Shrine(root, lit);
            root.Emit("Lights", lit, Flat);
            yield return false;

            foreach (var _ in Grove(root, culms)) yield return false;
            Undergrowth(root);
            yield return false;
            Atmosphere(root);
            yield return false;
            root.AddAir(StageRoot.Air.Leaves);
        }

        const float LanternX = 3.35f;

        /// Half-width of the open strip: wide where the fighting happens, closing in past the gate.
        static float Open(float z) => z < 0 ? 0 : Mathf.Lerp(4.0f, 2.7f, StageNoise.Step(8, 14, z));

        static float Land(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), side = z > 0 ? Mathf.Max(Mathf.Abs(x) - Open(z), r < 3.4f ? 0 : -9) : r - 3.4f;
            float k = StageNoise.Step(0, 6, Mathf.Max(0, Mathf.Min(side, r - 3.2f)));
            float y = -0.03f + k * (0.35f + 0.9f * StageNoise.Fbm(x * 0.2f + 3, z * 0.2f + 8, 2));
            // The hill the shrine stands on
            return y + 2.6f * StageNoise.Step(StepsZ - 0.2f, ShrineZ - 2.6f, z) * StageNoise.Step(26, 6, Mathf.Abs(x));
        }

        static void GroundMesh(StageRoot root, StageAo ao)
        {
            var g = new StageGeo();
            Color moss = new Color(0.40f, 0.50f, 0.22f), dark = new Color(0.25f, 0.33f, 0.17f), litter = new Color(0.60f, 0.52f, 0.30f);
            Color Tint(Vector3 p, Vector3 n)
            {
                float k = StageNoise.Fbm(p.x * 0.55f, p.z * 0.55f, 3), l = StageNoise.Fbm(p.x * 0.8f + 40, p.z * 0.8f, 3), r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                Color c = Mix(Mix(moss, dark, StageNoise.Step(0.42f, 0.6f, k)), litter, StageNoise.Step(0.55f, 0.66f, l) * 0.8f);
                c = Mul(c, ao.At(p.x, p.z) * Mathf.Lerp(1, 0.62f, StageNoise.Step(5, 11, r)));
                // Sun flecks through the canopy
                float fleck = StageNoise.Step(0.62f, 0.68f, StageNoise.V(p.x * 1.7f + 7, p.z * 1.7f));
                return Mix(c, new Color(0.86f, 0.84f, 0.45f), fleck * 0.35f * StageNoise.Step(12, 3, r));
            }
            // Fine near the player, coarse beyond; the coarse sheet dips under the fine one
            g.Grid(-9, 9, 48, -9, 13, 58, Land, Tint, 0.3f);
            g.Grid(-34, 34, 34, -34, 40, 37, (x, z) => Land(x, z) - (Mathf.Abs(x) < 8.2f && z > -8.2f && z < 12.2f ? 0.5f : 0), Tint, 0.3f);
            root.Emit("Moss ground", g, Ground);
        }

        static void Paving(StageRoot root, StageAo ao)
        {
            var g = new StageGeo();
            var rng = new StageRng(3);
            // Round forecourt: rings of cut stone around one big slab, tops exactly at y = 0
            Stone(Ring(0, 0.52f, 0, 360, 10));
            float[] rad = { 0.55f, 1.02f, 1.5f, 1.98f, 2.45f };
            for (int r = 0; r < 4; r++)
            {
                int n = 6 + r * 4;
                float a0 = rng.R(0, 50);
                for (int i = 0; i < n; i++)
                {
                    float w = 360f / n, gap = 1.5f / (r + 1);
                    float b0 = a0 + i * w + gap, b1 = a0 + (i + 1) * w - gap;
                    var p = new List<Vector3>();
                    for (int k = 0; k <= 3; k++) p.Add(Polar(Mathf.Lerp(b0, b1, k / 3f), rad[r + 1] - 0.03f + rng.R(-0.02f, r == 3 ? 0.12f : 0.01f)));
                    for (int k = 2; k >= 0; k--) p.Add(Polar(Mathf.Lerp(b0, b1, k / 2f), rad[r]));
                    Stone(p);
                }
            }
            // The path: two or three slabs abreast with broken joints
            for (float z = 2.62f; z < StepsZ - 0.3f;)
            {
                float d = rng.R(0.42f, 0.7f), split = rng.R(-0.35f, 0.35f), half = 0.95f, sk = rng.R(-0.05f, 0.05f);
                Slab4(-half + rng.R(-0.1f, 0.06f), split - 0.02f, z, z + d - 0.04f, sk);
                Slab4(split + 0.02f, half + rng.R(-0.06f, 0.1f), z, z + d - 0.04f, sk);
                z += d;
            }
            // Edging stones and the steps up the hill
            for (int i = 0; i < 17; i++)
            {
                Vector3 s = new Vector3(0, 0.08f + i * 0.155f, StepsZ + 0.18f + i * 0.33f);
                g.Box(s, new Vector3(2.5f, 0.17f, 0.36f), Mul(Slab, 0.86f + 0.1f * (i % 2)), 0.45f);
            }
            root.Emit("Paving", g, Ground);

            void Slab4(float xa, float xb, float za, float zb, float sk) =>
                Stone(new List<Vector3> { new Vector3(xa, 0, za + sk), new Vector3(xa + 0.02f, 0, zb + sk), new Vector3(xb - 0.02f, 0, zb - sk), new Vector3(xb, 0, za - sk) });

            void Stone(List<Vector3> p)
            {
                Color c = Mul(Mix(Slab, Moss, rng.F() * 0.28f), rng.R(0.82f, 1.05f));
                Vector3 mid = Vector3.zero;
                foreach (var q in p) mid += q / p.Count;
                int m = g.Vert(mid, Vector3.up, Mul(c, ao.At(mid.x, mid.z)), new Vector2(mid.x, mid.z) * 0.6f);
                for (int i = 0; i <= p.Count; i++)
                {
                    Vector3 q = p[i % p.Count];
                    g.Vert(q, Vector3.up, Mul(c, 0.88f * ao.At(q.x, q.z)), new Vector2(q.x, q.z) * 0.6f);
                    if (i > 0) g.Tri(m, m + i, m + i + 1);
                }
                for (int i = 0; i < p.Count; i++)
                {
                    Vector3 a = p[i], b = p[(i + 1) % p.Count], h = Vector3.down * 0.05f;
                    g.Quad(b + h, b, a, a + h, Mul(c, 0.3f), Mul(c, 0.7f));
                }
            }
            List<Vector3> Ring(float r0, float r1, float a, float b, int n)
            {
                var p = new List<Vector3>();
                for (int i = 0; i < n; i++) p.Add(Polar(Mathf.Lerp(a, b, i / (float)n), r1));
                return p;
            }
        }

        /// x, height, z, distance from the player.
        static List<Vector4> Scatter()
        {
            var rng = new StageRng(17);
            var p = new List<Vector4>();
            for (int tries = 0; tries < 4000 && p.Count < 190; tries++)
            {
                float a = rng.R(0, 360), r = Mathf.Sqrt(rng.R(4.1f * 4.1f, 15.5f * 15.5f));
                Vector3 q = Polar(a, r);
                if (q.z > 0 && Mathf.Abs(q.x) < Open(q.z) + 0.35f) continue;
                if (q.z > ShrineZ - 3 && Mathf.Abs(q.x) < 4) continue;
                float min = Mathf.Lerp(0.55f, 0.95f, StageNoise.Step(5, 13, r)) * (StageNoise.V(q.x * 0.5f, q.z * 0.5f) < 0.4f ? 0.7f : 1.2f);
                bool ok = true;
                foreach (var o in p) if ((o.x - q.x) * (o.x - q.x) + (o.z - q.z) * (o.z - q.z) < min * min) { ok = false; break; }
                if (ok) p.Add(new Vector4(q.x, rng.R(7.5f, 11.5f), q.z, r));
            }
            return p;
        }

        static IEnumerable<bool> Grove(StageRoot root, List<Vector4> culms)
        {
            var rng = new StageRng(23);
            var shadow = new StageGeo();
            for (int ring = 0; ring < 2; ring++)
                for (int s = 0; s < Sectors; s++)
                {
                    var g = new StageGeo();
                    Vector3 mid = Vector3.zero; int n = 0;
                    foreach (var c in culms)
                    {
                        if (c.w < 8.5f != (ring == 0)) continue;
                        float deg = Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg + 180;
                        if (Mathf.Min((int)(deg / 360 * Sectors), Sectors - 1) != s) continue;
                        Vector3 p = new Vector3(c.x, Land(c.x, c.z) - 0.2f, c.z);
                        Culm(g, shadow, p, c.y, c.w, rng);
                        mid += p; n++;
                        if (n % 5 == 0) yield return false;
                    }
                    if (n == 0) continue;
                    var t = root.Emit("Bamboo " + ring + "." + s, g, CulmMat, pivot: mid / n);
                    root.AddSway(t, ring == 0 ? 0.75f : 0.95f, rng.R(0.6f, 0.9f), rng.R(0, 6.28f));
                    yield return false;
                }
            // Thin stand-ins: the leaves would cost another full pass for a shadow nobody can read
            root.EmitShadowOnly("Culm shadows", shadow, CulmMat);
        }

        static void Culm(StageGeo g, StageGeo shadow, Vector3 p, float h, float dist, StageRng rng)
        {
            bool near = dist < 8.5f;
            float r = rng.R(0.032f, 0.058f), lean = rng.R(0, 360);
            Vector3 bend = Polar(lean, rng.R(0.3f, 1.5f));
            Color young = new Color(0.52f, 0.68f, 0.26f), old = new Color(0.72f, 0.70f, 0.32f), blue = new Color(0.34f, 0.52f, 0.34f);
            float pick = rng.F();
            Color c = Mul(pick < 0.6f ? Mix(young, blue, rng.F()) : Mix(young, old, rng.F()), rng.R(0.85f, 1.05f) * Mathf.Lerp(1, 0.72f, StageNoise.Step(6, 15, dist)));
            int seg = near ? 7 : 4;
            var path = new Vector3[seg + 1];
            for (int i = 0; i <= seg; i++) path[i] = At(i / (float)seg);
            g.Tube(path, f => r * (1 - f * 0.72f), near ? 7 : 4, f => Mul(c, Mathf.Lerp(0.45f, 1, StageNoise.Step(0, 0.16f, f))), 2.6f);
            if (near && dist < 7.5f) shadow.Tube(new[] { At(0), At(0.35f), At(0.7f) }, f => r * 0.8f, 3, f => Color.white);

            // Sprays hang from the nodes of the upper half; lower ones stay out of the player's sight lines
            int sprays = near ? 21 : 13, per = near ? 5 : 4;
            for (int i = 0; i < sprays; i++)
            {
                float f = Mathf.Lerp(near ? 0.34f : 0.26f, 1, (i + rng.F()) / sprays), a = i * 137.5f + rng.R(-25, 25);
                Vector3 q = At(f), o = Polar(a, 1);
                float reach = rng.R(0.35f, 0.95f) * Mathf.Lerp(1.1f, 0.5f, f);
                Vector3 tip = q + o * reach + Vector3.up * (reach * rng.R(0.1f, 0.5f));
                Vector3 w = Vector3.up * 0.006f;
                if (near) { int k = g.Vert(q - w, o, Mul(c, 0.8f), new Vector2(0.5f, 0.5f)); g.Vert(q + w, o, Mul(c, 0.8f), new Vector2(0.5f, 0.5f)); g.Vert(tip, o, c, new Vector2(0.5f, 0.5f)); g.Tri(k, k + 1, k + 2); g.Tri(k, k + 2, k + 1); }
                float hi = StageNoise.Step(0.25f, 1, f);
                Color lc = Mix(new Color(0.24f, 0.40f, 0.17f), new Color(0.66f, 0.76f, 0.30f), hi * 0.8f + rng.R(-0.15f, 0.2f));
                lc = Mul(lc, Mathf.Lerp(1, 0.78f, StageNoise.Step(6, 15, dist)));
                for (int k = 0; k < per; k++)
                {
                    Vector3 root = Vector3.Lerp(q, tip, 0.45f + 0.55f * (k + 1) / per);
                    Vector3 d = (Polar(a + rng.R(-75, 75), 1) + Vector3.down * rng.R(0.25f, 1.1f)).normalized;
                    Vector3 side = Vector3.Cross(d, Vector3.up + Polar(rng.R(0, 360), 0.5f)).normalized;
                    float len = rng.R(0.2f, 0.36f) * (near ? 1 : 1.55f);
                    g.Leaf(root, d, side, len, len * 0.115f, (o * 0.6f + Vector3.up).normalized, Mul(lc, 0.8f), lc, near, new Vector2(0.5f, 0.5f));
                    // Far sprays are single-sided, so turn them to the clearing
                    if (!near) Face(g, p);
                }
            }

            Vector3 At(float f) => p + Vector3.up * (h * f * (1 - 0.06f * f)) + bend * (f * f);
        }

        /// Flips the last leaf if its front looks away from the player.
        static void Face(StageGeo g, Vector3 p)
        {
            int n = g.v.Count, t = g.t.Count;
            Vector3 a = g.v[n - 4], nn = Vector3.Cross(g.v[n - 3] - a, g.v[n - 2] - a);
            if (Vector3.Dot(nn, new Vector3(0, 1.6f, 0) - a) >= 0) return;
            (g.t[t - 1], g.t[t - 2]) = (g.t[t - 2], g.t[t - 1]);
            (g.t[t - 4], g.t[t - 5]) = (g.t[t - 5], g.t[t - 4]);
        }

        static void FarGrove(StageRoot root)
        {
            // Three painted veils, each paler. Beyond 17 m stereo no longer separates flat strips from trunks.
            var g = new StageGeo();
            var rng = new StageRng(41);
            Color haze = root.Haze;
            Color[] tone = { new Color(0.24f, 0.36f, 0.20f), new Color(0.34f, 0.47f, 0.27f), new Color(0.45f, 0.57f, 0.36f) };
            float[] rad = { 18, 23, 29 }, mix = { 0.38f, 0.58f, 0.76f };
            g.Ridge(40, 0, 360, 72, -2, d => 26, (d, f) => Mix(Mix(new Color(0.42f, 0.54f, 0.32f), haze, 0.75f), Mix(new Color(0.80f, 0.86f, 0.62f), haze, 0.6f), StageNoise.Step(0.15f, 0.8f, f)), 5);
            // The veil dissolves into the sky instead of ending in a rim
            var veil = new StageGeo();
            Color pale = Mix(new Color(0.80f, 0.86f, 0.62f), haze, 0.6f);
            veil.Ridge(40, 0, 360, 48, 25.9f, d => 62, (d, f) => new Color(pale.r, pale.g, pale.b, 1 - StageNoise.Step(0, 1, f)), 6);
            root.Emit("Veil", veil, StageTex.Unlit("veil", Color.white, null, true, false, 0));
            for (int L = 2; L >= 0; L--)
            {
                Color c = Mix(tone[L], haze, mix[L]);
                int n = 95 + L * 25;
                for (int i = 0; i < n; i++)
                {
                    float deg = (i + rng.F()) * 360f / n, r = rad[L] + rng.R(-1.5f, 1.5f);
                    if (r < 26 && Mathf.Abs(Mathf.DeltaAngle(deg, 0)) < 9) continue; // the shrine shows through here
                    float w = rng.R(0.05f, 0.1f) * (1 + L * 0.25f), h = rng.R(10, 15) + L * 1.5f, lean = rng.R(-1.2f, 1.2f);
                    Vector3 p = Polar(deg, r, -0.5f), side = Polar(deg + 90, 1), top = p + Vector3.up * h + side * lean;
                    Color k = Mul(c, rng.R(0.86f, 1.12f)), low = Mix(k, haze, 0.35f);
                    Vector3 mid = Vector3.Lerp(p, top, 0.5f) - side * lean * 0.18f;
                    g.Quad(p - side * w, mid - side * w, mid + side * w, p + side * w, low, k);
                    g.Quad(mid - side * w, top - side * w * 0.4f, top + side * w * 0.4f, mid + side * w, k, k);
                    for (int j = 0; j < 15; j++)
                    {
                        float f = rng.R(0.36f, 1.03f), s = rng.R(0.7f, 1.4f);
                        Vector3 q = Vector3.Lerp(p, top, f) + side * rng.R(-1.3f, 1.3f) - Polar(deg, 0.3f), d = (side * rng.R(-1, 1) + Vector3.down * rng.R(0.2f, 0.9f)).normalized;
                        Color lc = Mul(k, Mathf.Lerp(0.88f, 1.22f, f) * rng.R(0.92f, 1.1f));
                        Vector3 v = Vector3.Cross(d, Polar(deg, 1)).normalized;
                        if (Vector3.Dot(Vector3.Cross(d, v), Polar(deg, 1)) > 0) v = -v;
                        g.Leaf(q, d, v, s, s * 0.13f, -Polar(deg, 1), lc, lc, false, Mid);
                    }
                }
            }
            root.Emit("Far grove", g, Flat);
        }

        static void Gate(StageGeo g)
        {
            const float X = 2.1f, H = 4.1f;
            for (int s = -1; s <= 1; s += 2)
            {
                g.Cyl(new Vector3(s * (X + 0.12f), -0.1f, GateZ), new Vector3(s * X, H, GateZ), 0.2f, 0.17f, 14, Mul(Vermilion, 0.72f), Vermilion);
                g.Cyl(new Vector3(s * (X + 0.12f), -0.1f, GateZ), new Vector3(s * (X + 0.11f), 0.38f, GateZ), 0.235f, 0.225f, 14, Ink, Mul(Ink, 1.6f), true);
                g.Cyl(new Vector3(s * (X + 0.13f), -0.1f, GateZ), new Vector3(s * (X + 0.13f), 0.07f, GateZ), 0.36f, 0.33f, 14, Mul(Slab, 0.6f), Slab, true);
            }
            g.Box(new Vector3(0, 3.28f, GateZ), new Vector3(X * 2 + 1.3f, 0.26f, 0.16f), Vermilion, 0.75f);
            g.Box(new Vector3(0, 3.62f, GateZ), new Vector3(0.36f, 0.46f, 0.12f), Ink);
            g.Box(new Vector3(0, 3.62f, GateZ - 0.065f), new Vector3(0.24f, 0.34f, 0.02f), Gold);
            // The lintel lifts toward its ends
            const int N = 12;
            for (int i = 0; i < N; i++)
            {
                Vector3 a = L(i / (float)N), b = L((i + 1f) / N);
                g.Bar(a, b, 0.24f, 0.26f, Vermilion);
                g.Bar(a + Vector3.up * 0.2f, b + Vector3.up * 0.2f, 0.36f, 0.15f, Mul(Ink, 1.5f));
            }
            // Straw rope with folded paper
            var rope = new Vector3[13];
            for (int i = 0; i < 13; i++) { float f = i / 12f; rope[i] = new Vector3(Mathf.Lerp(-X, X, f), 3.05f - 0.42f * Mathf.Sin(f * 3.14159f), GateZ - 0.12f); }
            Color straw = new Color(0.80f, 0.70f, 0.42f);
            g.Tube(rope, f => 0.045f + 0.045f * Mathf.Sin(f * 3.14159f), 8, f => Mul(straw, 0.85f + 0.15f * Mathf.Sin(f * 60)));
            for (int i = 1; i < 6; i++)
            {
                Vector3 p = rope[i * 2] + new Vector3(0, -0.06f, -0.03f);
                for (int k = 0; k < 4; k++)
                {
                    float x = (k % 2 == 0 ? -1 : 1) * 0.045f;
                    Vector3 a = p + new Vector3(x, -0.12f - k * 0.12f, -0.002f * k), r = new Vector3(0.065f, 0, 0), u = new Vector3(0, 0.13f, 0);
                    Color w = k % 2 == 0 ? Color.white : new Color(0.84f, 0.84f, 0.88f);
                    g.Quad(a - r, a - r + u, a + r + u, a + r, w); g.Quad(a + r, a + r + u, a - r + u, a - r, w);
                }
            }

            Vector3 L(float f) { float x = f * 2 - 1; return new Vector3(x * (X + 1.05f), H + 0.02f + 0.3f * x * x * Mathf.Abs(x), GateZ); }
        }

        static void Wayside(StageGeo g)
        {
            Color st = Mul(Stone, 1.02f);
            // Mossy boulders holding the edge of the clearing
            Vector3[] at = { new Vector3(-4.6f, 0, 1.2f), new Vector3(-3.9f, 0, -1.6f), new Vector3(4.5f, 0, -0.6f), new Vector3(1.6f, 0, -4.3f), new Vector3(4.9f, 0, 4.4f), new Vector3(-5.0f, 0, 7.6f), new Vector3(4.2f, 0, 9.4f), new Vector3(-2.2f, 0, -4.6f) };
            for (int i = 0; i < at.Length; i++)
            {
                float s = 0.42f + 0.3f * StageNoise.V(i * 3.3f, 1);
                Vector3 p = at[i]; p.y = Land(p.x, p.z) - 0.05f;
                Rock(g, p, new Vector3(s * 1.35f, s, s * 1.1f), 200 + i, st, 0.95f);
                Rock(g, p + new Vector3(s * 1.5f, -0.02f, s * 0.6f), new Vector3(s * 0.55f, s * 0.4f, s * 0.5f), 230 + i, Mul(st, 0.92f), 0.8f);
            }
            // Basin with a bamboo spout
            Vector3 b = new Vector3(-3.7f, Land(-3.7f, -0.3f), -0.3f);
            g.At(b, Quaternion.identity);
            g.Lathe(new[] { new Vector2(0.30f, -0.1f), new Vector2(0.36f, 0.25f), new Vector2(0.33f, 0.48f), new Vector2(0.24f, 0.50f), new Vector2(0.21f, 0.40f), new Vector2(0, 0.40f) }, 11, st, 0, 0.55f);
            g.Disc(new Vector3(0, 0.45f, 0), Vector3.up, 0.225f, 12, new Color(0.22f, 0.40f, 0.42f));
            Color cane = new Color(0.62f, 0.66f, 0.30f);
            g.Cyl(new Vector3(-0.55f, -0.1f, 0), new Vector3(-0.55f, 0.86f, 0), 0.04f, 0.04f, 8, Mul(cane, 0.6f), cane, true);
            g.Cyl(new Vector3(-0.62f, 0.80f, 0), new Vector3(-0.08f, 0.68f, 0), 0.028f, 0.028f, 8, cane, cane, true, true);
            g.Home();
            // Small weathered way-stones behind the player, each with a red cloth
            for (int i = 0; i < 3; i++)
            {
                float x = -0.7f + i * 0.62f, z = -3.75f - (i % 2) * 0.12f, s = 1 - 0.14f * (i % 2);
                g.At(new Vector3(x, Land(x, z), z), Quaternion.Euler(0, (i - 1) * -9, 0), s);
                g.Lathe(new[] { new Vector2(0.17f, -0.05f), new Vector2(0.17f, 0.08f), new Vector2(0.13f, 0.09f), new Vector2(0.15f, 0.30f), new Vector2(0.11f, 0.46f), new Vector2(0.07f, 0.50f) }, 12, st, 0, 0.6f);
                g.Lathe(new[] { new Vector2(0.155f, 0.33f), new Vector2(0.125f, 0.47f), new Vector2(0.06f, 0.505f) }, 12, new Color(0.72f, 0.16f, 0.12f));
                g.Blob(new Vector3(0, 0.60f, 0), new Vector3(0.115f, 0.13f, 0.115f), i, 0.04f, 12, 8, false, n => Mul(st, 1.05f));
                g.Home();
            }
        }

        static void Fence(StageGeo g)
        {
            Color a = new Color(0.60f, 0.60f, 0.30f), b = new Color(0.68f, 0.62f, 0.34f), cord = new Color(0.16f, 0.13f, 0.12f);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 7; i++)
                {
                    float z = 4.4f + i * 0.85f, x = s * (Open(z) - 0.05f), z1 = z + 0.85f, x1 = s * (Open(z1) - 0.05f);
                    float y = Land(x, z), y1 = Land(x1, z1);
                    g.Cyl(new Vector3(x, y - 0.1f, z), new Vector3(x, y + 0.72f, z), 0.028f, 0.028f, 7, Mul(a, 0.55f), a, true);
                    if (i == 6) continue;
                    for (int k = 0; k < 2; k++)
                        g.Cyl(new Vector3(x, y + 0.3f + k * 0.3f, z), new Vector3(x1, y1 + 0.3f + k * 0.3f, z1), 0.02f, 0.02f, 6, b, b);
                    g.Cyl(new Vector3(x, y + 0.57f, z), new Vector3(x, y + 0.63f, z), 0.036f, 0.036f, 7, cord, cord);
                }
        }

        static void Shrine(StageRoot root, StageGeo lit)
        {
            var g = new StageGeo();
            float y = 2.62f;
            Color wood = new Color(0.36f, 0.24f, 0.18f), roof = new Color(0.27f, 0.33f, 0.30f);
            g.At(new Vector3(0, y, ShrineZ), Quaternion.identity);
            lit.At(new Vector3(0, y, ShrineZ), Quaternion.identity);
            g.Box(new Vector3(0, 0.1f, 0), new Vector3(4.4f, 0.5f, 3.4f), Mul(Slab, 0.8f), 0.6f);
            g.Box(new Vector3(0, 0.55f, 0.2f), new Vector3(3.4f, 0.4f, 2.4f), wood, 0.6f);
            g.Box(new Vector3(0, 1.75f, 0.5f), new Vector3(2.7f, 2.2f, 1.6f), Mul(wood, 0.8f), 0.8f, 0.5f);
            for (int i = 0; i < 4; i++) g.Box(new Vector3(-1.5f + i, 1.8f, -0.85f), new Vector3(0.14f, 2.3f, 0.14f), Vermilion, 0.9f, 0.6f);
            g.Box(new Vector3(0, 2.9f, -0.85f), new Vector3(3.6f, 0.2f, 0.16f), Vermilion);
            // Lit lattice
            lit.Quad(new Vector3(-1.0f, 0.95f, -0.31f), new Vector3(-1.0f, 2.45f, -0.31f), new Vector3(1.0f, 2.45f, -0.31f), new Vector3(1.0f, 0.95f, -0.31f), new Color(1, 0.62f, 0.26f), new Color(1, 0.84f, 0.50f));
            for (int i = 0; i < 9; i++) g.Box(new Vector3(-1 + i * 0.25f, 1.7f, -0.33f), new Vector3(0.05f, 1.5f, 0.03f), wood);
            for (int i = 0; i < 4; i++) g.Box(new Vector3(0, 1.0f + i * 0.48f, -0.34f), new Vector3(2, 0.05f, 0.03f), wood);
            // Swept roof
            const int N = 7;
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < N; i++)
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 a = R(k, i, s), b = R(k, i + 1, s), c = R(k + 1, i + 1, s), d = R(k + 1, i, s);
                        Color lo = Mul(roof, 0.8f + 0.25f * (i % 2)), hi = Mul(lo, 0.8f);
                        if (s < 0) { g.Quad(a, b, c, d, lo, hi); g.Quad(d, c, b, a, Mul(wood, 0.5f)); }
                        else { g.Quad(d, c, b, a, lo, hi); g.Quad(a, b, c, d, Mul(wood, 0.5f)); }
                    }
            g.Box(new Vector3(0, 4.62f, 0), new Vector3(4.2f, 0.26f, 0.3f), Mul(Ink, 1.6f));
            for (int s = -1; s <= 1; s += 2)
            {
                g.Bar(new Vector3(s * 1.8f, 4.5f, 0.35f), new Vector3(s * 1.8f, 5.35f, -0.4f), 0.1f, 0.1f, Mul(Vermilion, 0.9f));
                g.Bar(new Vector3(s * 1.8f, 4.5f, -0.35f), new Vector3(s * 1.8f, 5.35f, 0.4f), 0.1f, 0.1f, Mul(Vermilion, 0.9f));
            }
            g.Home(); lit.Home();
            root.Emit("Shrine", g, Paint);

            Vector3 R(int k, int i, int s)
            {
                float x = k / 6f * 2 - 1, f = i / (float)N;
                return new Vector3(x * Mathf.Lerp(2.9f, 2.0f, f), 2.95f + 1.6f * Mathf.Pow(f, 1.45f) + 0.32f * x * x * (1 - f), s * Mathf.Lerp(2.3f, 0.02f, f));
            }
        }

        static void Undergrowth(StageRoot root)
        {
            var g = new StageGeo();
            var rng = new StageRng(51);
            // Ferns and grass along the edge of the clearing
            for (int i = 0; i < 150; i++)
            {
                float deg = rng.R(0, 360), r = rng.R(3.9f, 9.5f);
                Vector3 p = Polar(deg, r);
                if (p.z > 0 && Mathf.Abs(p.x) < Open(p.z) + 0.1f) p.x = Mathf.Sign(p.x) * (Open(p.z) + rng.R(0.1f, 0.9f));
                p.y = Land(p.x, p.z) - 0.02f;
                bool fern = i % 3 == 0;
                int n = fern ? 9 : 7;
                Color c = Mul(Mix(new Color(0.30f, 0.46f, 0.18f), new Color(0.58f, 0.66f, 0.28f), rng.F()), rng.R(0.8f, 1));
                for (int k = 0; k < n; k++)
                {
                    Vector3 o = Polar(k * 360f / n + rng.R(-15, 15), 1), d = (o * (fern ? 1 : 0.45f) + Vector3.up * (fern ? 0.6f : 1.1f)).normalized;
                    float len = fern ? rng.R(0.3f, 0.5f) : rng.R(0.15f, 0.34f), w = fern ? 0.05f : 0.013f;
                    Vector3 side = Vector3.Cross(Vector3.up, o), e = p + d * len;
                    g.Leaf(p, d, side, len, w, (Vector3.up + o * 0.3f).normalized, Mul(c, 0.55f), c, true, Mid);
                    if (fern) g.Leaf(e - d * (len * 0.12f), (o + Vector3.down * 0.35f).normalized, side, len * 0.6f, w * 0.8f, Vector3.up, c, Mix(c, Color.white, 0.12f), true, Mid);
                }
            }
            // Dry leaves lying on moss and stone
            for (int i = 0; i < 260; i++)
            {
                Vector3 p = Polar(rng.R(0, 360), rng.R(0.9f, 8.5f)), d = Polar(rng.R(0, 360), 1);
                float r2 = p.x * p.x + p.z * p.z;
                p.y = r2 < 2.5f * 2.5f || (p.z > 0 && Mathf.Abs(p.x) < 1) ? 0.006f : Land(p.x, p.z) + 0.012f;
                Color c = Mix(new Color(0.74f, 0.64f, 0.32f), new Color(0.52f, 0.42f, 0.22f), rng.F());
                g.Leaf(p, d, Vector3.Cross(Vector3.up, d), rng.R(0.09f, 0.16f), 0.012f, Vector3.up, c, c, false, Mid);
            }
            root.Emit("Undergrowth", g, Leaves);
        }

        static void Atmosphere(StageRoot root)
        {
            Color m = Mix(new Color(0.88f, 0.92f, 0.78f), root.Haze, 0.5f);
            var rng = new StageRng(61);
            for (int layer = 0; layer < 3; layer++)
            {
                var g = new StageGeo();
                if (layer == 0)
                {
                    // Low bands across the path, thin enough to walk through
                    Card(g, new Vector3(-2.5f, 0.9f, 12.4f), 13, 1.9f, A(m, 0.42f));
                    Card(g, new Vector3(3, 1.9f, 15.5f), 16, 2.4f, A(m, 0.5f));
                    Card(g, new Vector3(-1, 3.0f, 19.4f), 18, 2.6f, A(m, 0.5f));
                }
                else
                    for (int i = 0; i < 5; i++)
                    {
                        float deg = (layer == 1 ? 45 : 205) + i * 31 + rng.R(-8, 8);
                        Card(g, Polar(deg, rng.R(8.5f, 13), rng.R(1.2f, 2.2f)), rng.R(8, 12), rng.R(1.6f, 2.6f), A(m, rng.R(0.28f, 0.42f)));
                    }
                root.AddDrift(root.Emit("Mist " + layer, g, Mist), new Vector3(0.9f, 0.08f, 0.2f), 0.13f + layer * 0.03f, layer * 2);
            }
            // Sun coming down through gaps in the canopy
            var ray = new StageGeo();
            Color hot = new Color(0.50f, 0.46f, 0.26f);
            Vector3[] foot = { new Vector3(-4.4f, 0, 7.5f), new Vector3(-2.6f, 0, 9.3f), new Vector3(3.4f, 0, 8.2f), new Vector3(5.2f, 0, 5.4f), new Vector3(1.2f, 0, 13), new Vector3(-6.4f, 0, 3.2f) };
            for (int i = 0; i < foot.Length; i++)
            {
                Vector3 b = foot[i], t = b + new Vector3(6f, 7.5f, 2f), s = Vector3.Cross(Vector3.up, new Vector3(b.x, 0, b.z).normalized) * (0.28f + 0.1f * (i % 3));
                ray.Quad(b - s * 1.4f, t - s, t + s, b + s * 1.4f, Color.black, hot, hot, Color.black, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f));
            }
            root.AddDrift(root.Emit("Sun shafts", ray, Glow), new Vector3(0.12f, 0, 0), 0.21f, 0);

            static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        }
    }
}

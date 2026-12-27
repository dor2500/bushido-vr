using System;
using UnityEngine;

namespace Bushido
{
    /// Props and plants that more than one stage uses.
    static class StageKit
    {
        public static readonly Color Vermilion = new Color(0.78f, 0.20f, 0.12f), Ink = new Color(0.10f, 0.09f, 0.12f),
            Bone = new Color(0.93f, 0.88f, 0.76f), Gold = new Color(0.83f, 0.62f, 0.24f), Stone = new Color(0.55f, 0.55f, 0.57f),
            Moss = new Color(0.38f, 0.46f, 0.22f), Bark = new Color(0.32f, 0.23f, 0.19f);

        public static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);

        // Shared surfaces. White base: the tint is in the vertices, so one draw call covers a whole set of props.
        public static Material Paint => StageTex.Mat("paint", () => Look.Toon(Color.white, null, 0, 0.35f));
        public static Material Ground => StageTex.Mat("ground", () => Look.Toon(Color.white, StageTex.Mottle, 0, 0));
        public static Material Leaves => StageTex.Mat("leaves", () => Look.Toon(Color.white, null, 0, 0.25f));
        // Backdrops carry their own aerial perspective in the vertices, so the shader adds no fog
        public static Material Flat => StageTex.Unlit("flat", Color.white, fog: 0);
        public static Material Mist => StageTex.Unlit("mistcard", Color.white, StageTex.Mist, true);
        public static Material Glow => StageTex.Unlit("glowcard", Color.white, StageTex.Glow, true, true);

        public static Color Mix(Color a, Color b, float k) => Color.Lerp(a, b, k);
        public static Color Mul(Color a, float k) => StageGeo.Mul(a, k);

        /// Point on a circle around the player: 0 degrees is ahead, positive is right.
        public static Vector3 Polar(float deg, float r, float y = 0)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
        }

        public static void Rock(StageGeo g, Vector3 p, Vector3 r, int seed, Color stone, float moss)
        {
            g.Blob(p + Vector3.up * (r.y * 0.32f), r, seed, 0.38f, 9, 6, true, n =>
                Mul(Mix(stone, Moss, moss * StageNoise.Step(0.45f, 0.75f, n.y)), Mathf.Lerp(0.5f, 1, StageNoise.Step(-0.7f, 0.4f, n.y))));
        }

        /// Clipped shrub: a smooth mass with a fringe of leaves to break the outline.
        public static void Shrub(StageGeo g, Vector3 p, Vector3 r, int seed, Color col, int leaves)
        {
            g.Blob(p + Vector3.up * (r.y * 0.6f), r, seed, 0.16f, 10, 6, false, n => Mul(col, Mathf.Lerp(0.42f, 0.86f, StageNoise.Step(-0.6f, 0.7f, n.y))));
            Tufts(g, p + Vector3.up * (r.y * 0.6f), r, new StageRng(seed + 90), col, Mix(col, Color.white, 0.18f), leaves, 0.09f);
        }

        /// Leaves lying on an ellipsoid, facing out. Backs are never seen because a solid core sits behind them.
        static void Tufts(StageGeo g, Vector3 mid, Vector3 r, StageRng rng, Color low, Color high, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 e = rng.Dir();
                if (e.y < -0.35f) e.y = -e.y;
                Vector3 nn = new Vector3(e.x / r.x, e.y / r.y, e.z / r.z).normalized;
                Vector3 side = Vector3.Cross(Mathf.Abs(nn.y) > 0.9f ? Vector3.forward : Vector3.up, -nn).normalized;
                Vector3 up = Vector3.Cross(-nn, side);
                float a = rng.R(-1.2f, 1.2f);
                Vector3 dir = (side * Mathf.Sin(a) + up * Mathf.Cos(a) + nn * 0.35f).normalized;
                side = Vector3.Cross(dir, -nn).normalized * -1;
                if (Vector3.Dot(Vector3.Cross(dir, side), nn) < 0) side = -side;
                Color c = Mul(Mix(low, high, StageNoise.Step(-0.2f, 0.9f, e.y + rng.R(-0.25f, 0.25f))), Mathf.Lerp(0.62f, 1, StageNoise.Step(-0.4f, 0.5f, e.y)));
                float s = size * rng.R(0.7f, 1.4f);
                g.Leaf(mid + Vector3.Scale(e, r) * rng.R(0.93f, 1.1f), dir, side, s, s * 0.34f, nn, Mul(c, 0.88f), c, false, Mid);
            }
        }

        /// A tree of flat leaf clouds, the way background painters block one in. Trunk and leaves go to separate
        /// meshes so the crown can sway.
        public static void Tree(StageGeo wood, StageGeo crown, Vector3 p, float height, Vector3 lean, int seed, Color low, Color high, int pads, int leavesPerPad, float spread, float leafSize)
        {
            var rng = new StageRng(seed);
            var spine = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float f = i / 5f;
                spine[i] = p + Vector3.up * (height * 0.72f * f) + lean * (f * f * 0.6f + 0.4f * Mathf.Sin(f * 3.1f) * (seed % 2 == 0 ? 1 : 0.6f))
                         + new Vector3(Mathf.Sin(f * 5 + seed), 0, Mathf.Cos(f * 4 + seed)) * (0.10f * height * f * (1 - f));
            }
            float r0 = height * 0.045f;
            wood.Tube(spine, f => r0 * (1 - f * 0.65f) * (f < 0.01f ? 1.5f : 1), 7, f => Mul(Bark, Mathf.Lerp(0.55f, 1, StageNoise.Step(0, 0.2f, f)) * Mathf.Lerp(1, 0.6f, StageNoise.Step(0.6f, 1, f))));
            for (int i = 0; i < pads; i++)
            {
                float f = 0.42f + 0.58f * i / Mathf.Max(1, pads - 1), a = i * 2.4f + seed;
                float out_ = spread * Mathf.Lerp(1, 0.25f, f * f) * rng.R(0.7f, 1.1f);
                Vector3 root = spine[Mathf.Clamp((int)(f * 5), 1, 5)];
                Vector3 m = p + lean * f + new Vector3(Mathf.Sin(a) * out_, height * (0.45f + 0.5f * f) + rng.R(-0.1f, 0.1f) * height * 0.4f, Mathf.Cos(a) * out_);
                float s = spread * rng.R(0.52f, 0.72f) * Mathf.Lerp(1, 0.75f, f);
                Vector3 r = new Vector3(s, s * rng.R(0.44f, 0.58f), s * 0.9f);
                Vector3 k = Vector3.Lerp(root, m, 0.55f) + Vector3.down * (height * 0.04f);
                wood.Tube(new[] { root, k, m }, q => r0 * Mathf.Lerp(0.5f, 0.12f, q), 5, q => Mul(Bark, 0.7f));
                Color core = Mul(low, 0.85f);
                crown.Blob(m, r * 0.86f, seed + i, 0.5f, 10, 6, false, n => Mul(core, Mathf.Lerp(0.5f, 1, StageNoise.Step(-0.5f, 0.8f, n.y))));
                Tufts(crown, m, r, rng, low, high, leavesPerPad, leafSize);
            }
        }

        static readonly Vector2[] lanternFoot = { new Vector2(0.34f, 0), new Vector2(0.34f, 0.10f), new Vector2(0.24f, 0.17f), new Vector2(0.12f, 0.24f), new Vector2(0.10f, 0.62f), new Vector2(0.12f, 0.95f), new Vector2(0.26f, 1.06f), new Vector2(0.28f, 1.14f), new Vector2(0.18f, 1.15f), new Vector2(0.18f, 1.44f) };
        static readonly Vector2[] lanternRoof = { new Vector2(0.18f, 1.42f), new Vector2(0.44f, 1.40f), new Vector2(0.45f, 1.47f), new Vector2(0.24f, 1.60f), new Vector2(0.10f, 1.70f), new Vector2(0.06f, 1.72f), new Vector2(0.10f, 1.80f), new Vector2(0.07f, 1.88f), new Vector2(0, 1.96f) };

        /// Six-sided stone lantern, 1.96 m at scale 1, with lit panes.
        public static void Lantern(StageGeo stone, StageGeo lit, Vector3 p, float turn, float scale, Color col, Color light)
        {
            stone.At(p, Quaternion.Euler(0, turn, 0), scale);
            stone.Lathe(lanternFoot, 6, col, 0, 0.6f);
            int i = stone.v.Count;
            stone.Lathe(lanternRoof, 6, col);
            for (; i < stone.v.Count; i++)
                if (stone.n[i].y > 0.5f) stone.c[i] = Mix(stone.c[i], Moss, 0.45f);
            stone.Home();
            if (lit == null) return;
            lit.At(p, Quaternion.Euler(0, turn, 0), scale);
            for (int k = 0; k < 6; k++)
            {
                float a = (k + 0.5f) * 60;
                Vector3 f = Polar(a, 1), r = -Polar(a + 90, 1), m = f * 0.165f + Vector3.up * 1.295f;
                lit.Quad(m - r * 0.06f - Vector3.up * 0.09f, m - r * 0.06f + Vector3.up * 0.09f, m + r * 0.06f + Vector3.up * 0.09f, m + r * 0.06f - Vector3.up * 0.09f, light, Mix(light, Color.white, 0.4f));
            }
            lit.Home();
        }

        /// Soft card facing the player. uv covers the whole texture.
        public static void Card(StageGeo g, Vector3 mid, float w, float h, Color c)
        {
            Vector3 f = new Vector3(mid.x, 0, mid.z).normalized, r = Vector3.Cross(Vector3.up, f) * (w * 0.5f), u = Vector3.up * (h * 0.5f);
            g.Quad(mid - r - u, mid - r + u, mid + r + u, mid + r - u, c);
        }

        /// Jagged skyline height around the player: large masses first, then smaller teeth.
        public static float Peaks(float deg, int seed, float rough)
        {
            float x = deg * 0.06f + seed * 11.3f, a = 1 - Mathf.Abs(StageNoise.V(x, seed) * 2 - 1), b = 1 - Mathf.Abs(StageNoise.V(x * 2.7f, seed + 5) * 2 - 1);
            return a * a * 0.62f + b * 0.24f + StageNoise.Fbm(x * 9, seed + 9, 3) * rough;
        }

        public static readonly Func<float, float, float> Zero = (x, z) => 0;
    }
}

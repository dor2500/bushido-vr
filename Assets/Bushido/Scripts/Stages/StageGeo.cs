using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Small deterministic generator, so a stage looks the same every time and UnityEngine.Random stays untouched.
    sealed class StageRng
    {
        uint s;
        public StageRng(int seed) { s = unchecked((uint)seed * 2654435761u + 1u); if (s == 0) s = 1; }
        public float F() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s >> 8) / 16777216f; }
        public float R(float a, float b) => a + (b - a) * F();
        public int I(int n) => Mathf.Min((int)(F() * n), n - 1);
        public Vector3 Dir()
        {
            float z = R(-1, 1), a = R(0, 6.2832f), r = Mathf.Sqrt(1 - z * z);
            return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
        }
    }

    static class StageNoise
    {
        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static int Wrap(int i, int p) { if (p <= 0) return i; i %= p; return i < 0 ? i + p : i; }

        /// Value noise 0..1. A period above zero makes it tile.
        public static float V(float x, float y, int px = 0, int py = 0)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = Wrap(ix, px), x1 = Wrap(ix + 1, px), y0 = Wrap(iy, py), y1 = Wrap(iy + 1, py);
            float a = Hash(x0, y0), b = Hash(x1, y0), c = Hash(x0, y1), d = Hash(x1, y1);
            return a + (b - a) * fx + (c - a + (a - b - c + d) * fx) * fy;
        }

        public static float Fbm(float x, float y, int oct = 4)
        {
            float s = 0, a = 0.5f, t = 0;
            for (int i = 0; i < oct; i++) { s += V(x, y) * a; t += a; a *= 0.5f; x = x * 2 + 17.3f; y = y * 2 + 5.1f; }
            return s / t;
        }

        public static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
    }

    /// Contact darkening for floors: soft discs under whatever stands on them.
    sealed class StageAo
    {
        readonly List<Vector4> spots = new List<Vector4>();
        public void Add(float x, float z, float r, float k = 0.5f) => spots.Add(new Vector4(x, z, r, k));
        public float At(float x, float z)
        {
            float f = 1;
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                float dx = x - s.x, dz = z - s.y, d2 = dx * dx + dz * dz;
                if (d2 >= s.z * s.z) continue;
                float k = 1 - Mathf.Sqrt(d2) / s.z;
                f *= 1 - s.w * k * k * (3 - 2 * k);
            }
            return f;
        }
    }

    /// Collects geometry for one material. Colours are sRGB tints.
    /// Front faces wind clockwise: a quad is bottom-left, top-left, top-right, bottom-right as the viewer sees it.
    sealed class StageGeo
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Color> c = new List<Color>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();
        public Vector2 uvScale = new Vector2(5f, 0.42f); // per metre: across the grain, along the grain

        Vector3 o; Quaternion q = Quaternion.identity; float s = 1; bool placed;

        public void At(Vector3 pos, Quaternion rot, float scale = 1) { o = pos; q = rot; s = scale; placed = true; }
        public void Home() { o = Vector3.zero; q = Quaternion.identity; s = 1; placed = false; }

        public int Vert(Vector3 p, Vector3 nn, Color col, Vector2 u)
        {
            if (placed) { p = o + q * (p * s); nn = q * nn; }
            v.Add(p); n.Add(nn); c.Add(col); uv.Add(u);
            return v.Count - 1;
        }

        public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }

        public static Vector3 Normal(Vector3 a, Vector3 b, Vector3 d) => Vector3.Cross(b - a, d - a).normalized;

        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color ca, Color cb, Color cd, Color ce,
                         Vector2 ua, Vector2 ub, Vector2 ud, Vector2 ue)
        {
            var nn = Vector3.Cross(d - a, e - b).normalized;
            int i = Vert(a, nn, ca, ua); Vert(b, nn, cb, ub); Vert(d, nn, cd, ud); Vert(e, nn, ce, ue);
            Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color low, Color high) =>
            Quad(a, b, d, e, low, high, high, low, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));

        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col) => Quad(a, b, d, e, col, col);

        public void Tri(Vector3 a, Vector3 b, Vector3 d, Color ca, Color cb, Color cd)
        {
            var nn = Normal(a, b, d);
            int i = Vert(a, nn, ca, new Vector2(a.x + a.z, a.y));
            Vert(b, nn, cb, new Vector2(b.x + b.z, b.y));
            Vert(d, nn, cd, new Vector2(d.x + d.z, d.y));
            Tri(i, i + 1, i + 2);
        }

        /// low and high darken the bottom and top corners, which reads as baked occlusion.
        public void Box(Vector3 mid, Vector3 size, Color col, float low = 1, float high = 1)
        {
            Vector3 h = size * 0.5f;
            Color lo = Mul(col, low), hi = Mul(col, high), under = Mul(col, low * 0.8f);
            Face(mid + new Vector3(0, h.y, 0), Vector3.right * h.x, Vector3.forward * h.z, hi, hi);
            Face(mid - new Vector3(0, h.y, 0), Vector3.right * h.x, Vector3.back * h.z, under, under);
            Face(mid - new Vector3(0, 0, h.z), Vector3.right * h.x, Vector3.up * h.y, lo, hi);
            Face(mid + new Vector3(0, 0, h.z), Vector3.left * h.x, Vector3.up * h.y, lo, hi);
            Face(mid + new Vector3(h.x, 0, 0), Vector3.forward * h.z, Vector3.up * h.y, lo, hi);
            Face(mid - new Vector3(h.x, 0, 0), Vector3.back * h.z, Vector3.up * h.y, lo, hi);
        }

        void Face(Vector3 m, Vector3 r, Vector3 u, Color lo, Color hi)
        {
            // Grain runs along the longer side; the offset keeps neighbours from matching
            float w = r.magnitude * 2, h = u.magnitude * 2;
            float ou = StageNoise.V(m.x * 7.1f + m.y * 3.3f, m.z * 5.7f) * 4, ov = ou * 1.7f;
            Vector2 a = new Vector2(ou, ov), b, d, e;
            if (h >= w)
            {
                float U = w * uvScale.x, V = h * uvScale.y;
                b = new Vector2(ou, ov + V); d = new Vector2(ou + U, ov + V); e = new Vector2(ou + U, ov);
            }
            else
            {
                float U = h * uvScale.x, V = w * uvScale.y;
                b = new Vector2(ou + U, ov); d = new Vector2(ou + U, ov + V); e = new Vector2(ou, ov + V);
            }
            Quad(m - r - u, m - r + u, m + r + u, m + r - u, lo, hi, hi, lo, a, b, d, e);
        }

        /// A square bar between two points.
        public void Bar(Vector3 a, Vector3 b, float w, float h, Color col)
        {
            Vector3 so = o; var sq = q; float ss = s; bool sp = placed;
            Vector3 d = b - a, mid = (a + b) * 0.5f;
            var rot = Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up);
            if (sp) { mid = so + sq * (mid * ss); rot = sq * rot; }
            At(mid, rot, ss);
            Box(Vector3.zero, new Vector3(w, h, d.magnitude), col);
            o = so; q = sq; s = ss; placed = sp;
        }

        static void Basis(Vector3 d, out Vector3 u, out Vector3 w)
        {
            u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            w = Vector3.Cross(u, d);
        }

        public void Cyl(Vector3 a, Vector3 b, float ra, float rb, int sides, Color ca, Color cb,
                        bool capTop = false, bool capLow = false, float va = 0, float vb = 1)
        {
            Vector3 d = (b - a).normalized;
            Basis(d, out var u, out var w);
            int i0 = v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float k = i * 6.28318f / sides;
                Vector3 r = u * Mathf.Sin(k) + w * Mathf.Cos(k);
                Vert(a + r * ra, r, ca, new Vector2((float)i / sides, va));
                Vert(b + r * rb, r, cb, new Vector2((float)i / sides, vb));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = i0 + i * 2;
                Tri(k + 2, k + 3, k + 1); Tri(k + 2, k + 1, k);
            }
            if (capTop) Disc(b, d, rb, sides, cb);
            if (capLow) Disc(a, -d, ra, sides, ca);
        }

        public void Disc(Vector3 p, Vector3 d, float r, int sides, Color col)
        {
            Basis(d, out var u, out var w);
            int m = Vert(p, d, col, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float k = i * 6.28318f / sides;
                Vert(p + (u * Mathf.Sin(k) + w * Mathf.Cos(k)) * r, d, col, new Vector2(0.5f + 0.5f * Mathf.Sin(k), 0.5f + 0.5f * Mathf.Cos(k)));
                if (i > 0) Tri(m, m + i, m + i + 1);
            }
        }

        /// Smooth tube through points; radius and colour are sampled along 0..1.
        public void Tube(Vector3[] p, Func<float, float> radius, int sides, Func<float, Color> col, float vPerMetre = 1)
        {
            int i0 = v.Count, m = p.Length;
            Basis((p[1] - p[0]).normalized, out var u, out _);
            float len = 0;
            for (int j = 0; j < m; j++)
            {
                Vector3 d = (p[Mathf.Min(j + 1, m - 1)] - p[Mathf.Max(j - 1, 0)]).normalized;
                u = (u - d * Vector3.Dot(u, d)).normalized;
                Vector3 w = Vector3.Cross(u, d);
                if (j > 0) len += (p[j] - p[j - 1]).magnitude;
                float f = (float)j / (m - 1), r = radius(f);
                Color cc = col(f);
                for (int i = 0; i <= sides; i++)
                {
                    float k = i * 6.28318f / sides;
                    Vector3 e = u * Mathf.Sin(k) + w * Mathf.Cos(k);
                    Vert(p[j] + e * r, e, cc, new Vector2((float)i / sides, len * vPerMetre));
                }
            }
            for (int j = 0; j < m - 1; j++)
                for (int i = 0; i < sides; i++)
                {
                    int a = i0 + j * (sides + 1) + i, b = a + sides + 1;
                    Tri(a + 1, b + 1, b); Tri(a + 1, b, a);
                }
        }

        /// Faceted solid of revolution from (radius, height) pairs, bottom to top.
        public void Lathe(Vector2[] prof, int sides, Color col, float turn = 0, float lowShade = 1)
        {
            float top = prof[prof.Length - 1].y, bot = prof[0].y;
            for (int j = 0; j < prof.Length - 1; j++)
                for (int i = 0; i < sides; i++)
                {
                    float a0 = (i + turn) * 6.28318f / sides, a1 = (i + 1 + turn) * 6.28318f / sides;
                    Vector3 e0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)), e1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));
                    Vector3 l = Vector3.up * prof[j].y, h = Vector3.up * prof[j + 1].y;
                    // Undersides are where occlusion gathers
                    float under = prof[j + 1].x > prof[j].x + 0.02f ? 0.6f : 1;
                    Color cl = Mul(col, under * Mathf.Lerp(lowShade, 1, Mathf.InverseLerp(bot, top, prof[j].y)));
                    Color ch = Mul(col, Mathf.Lerp(lowShade, 1, Mathf.InverseLerp(bot, top, prof[j + 1].y)));
                    Vector3 A = e1 * prof[j].x + l, B = e1 * prof[j + 1].x + h, C = e0 * prof[j + 1].x + h, D = e0 * prof[j].x + l;
                    if (prof[j + 1].x < 1e-4f) Tri(A, B, D, cl, ch, cl);
                    else if (prof[j].x < 1e-4f) Tri(A, B, C, cl, ch, ch);
                    else Quad(A, B, C, D, cl, ch);
                }
        }

        /// Lumpy ellipsoid for rocks, bushes and leaf masses.
        public void Blob(Vector3 mid, Vector3 r, int seed, float rough, int seg, int rings, bool facet, Func<Vector3, Color> col)
        {
            var p = new Vector3[(seg + 1) * (rings + 1)];
            var m = new Vector3[p.Length];
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (i % seg) * 6.28318f / seg, b = j * 3.14159f / rings;
                    Vector3 e = new Vector3(Mathf.Sin(b) * Mathf.Sin(a), -Mathf.Cos(b), Mathf.Sin(b) * Mathf.Cos(a));
                    float k = 1 + rough * (StageNoise.V(e.x * 1.9f + e.y * 1.3f + seed * 3.7f, e.z * 1.9f - e.y * 1.7f + seed) * 2 - 1);
                    p[j * (seg + 1) + i] = mid + Vector3.Scale(e, r) * k;
                    m[j * (seg + 1) + i] = new Vector3(e.x / r.x, e.y / r.y, e.z / r.z).normalized;
                }
            int i0 = v.Count;
            if (!facet)
                for (int i = 0; i < p.Length; i++) Vert(p[i], m[i], col(m[i]), new Vector2(p[i].x + p[i].y * 0.3f, p[i].z + p[i].y) * 0.5f);
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * (seg + 1) + i + 1, b = a + seg + 1, d = b - 1, e = a - 1;
                    if (j < rings - 1) One(a, b, d);
                    if (j > 0) One(a, d, e);
                }

            void One(int a, int b, int d)
            {
                if (!facet) { Tri(i0 + a, i0 + b, i0 + d); return; }
                Vector3 nn = Normal(p[a], p[b], p[d]);
                Color cc = col(nn);
                int k = Vert(p[a], nn, cc, new Vector2(p[a].x, p[a].z));
                Vert(p[b], nn, cc, new Vector2(p[b].x, p[b].z));
                Vert(p[d], nn, cc, new Vector2(p[d].x, p[d].z));
                Tri(k, k + 1, k + 2);
            }
        }

        /// Diamond leaf. The shading normal is given so foliage lights as a mass, not as confetti.
        public void Leaf(Vector3 p, Vector3 dir, Vector3 side, float len, float w, Vector3 shade, Color root, Color tip, bool both, Vector2 u)
        {
            Vector3 m = p + dir * (len * 0.4f);
            int a = Vert(p, shade, root, u);
            Vert(m - side * w, shade, root, u); Vert(p + dir * len, shade, tip, u); Vert(m + side * w, shade, root, u);
            Tri(a, a + 1, a + 2); Tri(a, a + 2, a + 3);
            if (both) { Tri(a, a + 2, a + 1); Tri(a, a + 3, a + 2); }
        }

        public void Grid(float x0, float x1, int nx, float z0, float z1, int nz, Func<float, float, float> h, Func<Vector3, Vector3, Color> col, float uvPerMetre = 0.25f)
        {
            int i0 = v.Count;
            float dx = (x1 - x0) / nx, dz = (z1 - z0) / nz;
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = x0 + dx * i, z = z0 + dz * j;
                    Vector3 p = new Vector3(x, h(x, z), z);
                    Vector3 nn = new Vector3(h(x - 0.1f, z) - h(x + 0.1f, z), 0.2f, h(x, z - 0.1f) - h(x, z + 0.1f)).normalized;
                    Vert(p, nn, col(p, nn), new Vector2(x, z) * uvPerMetre);
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = i0 + j * (nx + 1) + i, b = a + nx + 1;
                    Tri(a, b, b + 1); Tri(a, b + 1, a + 1);
                }
        }

        /// Backdrop strip around the viewer, seen from inside. Angles in degrees, 0 is +Z, growing to the right.
        public void Ridge(float radius, float from, float to, int seg, float low, Func<float, float> top, Func<float, float, Color> col, int rows = 3)
        {
            int i0 = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float deg = Mathf.Lerp(from, to, (float)i / seg), a = deg * Mathf.Deg2Rad, h = top(deg);
                Vector3 e = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                for (int j = 0; j <= rows; j++)
                {
                    float f = (float)j / rows;
                    Vert(e * radius + Vector3.up * Mathf.Lerp(low, h, f), -e, col(deg, f), new Vector2(deg * 0.05f, f));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < rows; j++)
                {
                    int a = i0 + i * (rows + 1) + j, b = a + rows + 1;
                    Tri(a, a + 1, b + 1); Tri(a, b + 1, b);
                }
        }

        public void Shade(int from, Func<Vector3, float> f)
        {
            for (int i = from; i < v.Count; i++) c[i] = Mul(c[i], f(v[i]));
        }

        public static Color Mul(Color a, float k) => new Color(a.r * k, a.g * k, a.b * k, a.a);

        /// Tints stay sRGB: Look's shaders convert vertex colours themselves.
        public Mesh ToMesh(string name, Vector3 pivot, bool readable)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            if (pivot != Vector3.zero) for (int i = 0; i < v.Count; i++) v[i] -= pivot;
            var k = new Color32[c.Count];
            for (int i = 0; i < k.Length; i++) k[i] = c[i];
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(k);
            m.SetTriangles(t, 0, true);
            if (!readable) m.UploadMeshData(true);
            return m;
        }
    }
}

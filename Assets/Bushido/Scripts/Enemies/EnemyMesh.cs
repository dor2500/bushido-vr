using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Builds meshes out of closed shells. Every shell is turned outward by its own signed volume.
    internal class EnemyMesh
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        // ---------- Shells ----------

        /// Rings stacked along y, each flat in XZ. The profile may fold back under itself.
        public EnemyMesh Loft(Tile tile, int sides, float square, params (float y, float rx, float rz, float z)[] rings)
            => Rings(tile, Stack(sides, square, rings), false);

        /// Like Loft, but the last ring joins the first: a hoop instead of a capped solid.
        public EnemyMesh Hoop(Tile tile, int sides, params (float y, float rx, float rz, float z)[] rings)
            => Rings(tile, Stack(sides, 0, rings), true);

        static Vector3[][] Stack(int sides, float square, (float y, float rx, float rz, float z)[] rings)
        {
            var g = new Vector3[rings.Length][];
            for (int i = 0; i < rings.Length; i++)
            {
                var r = rings[i];
                g[i] = new Vector3[sides];
                for (int k = 0; k < sides; k++) { var c = Around(k, sides, square); g[i][k] = new Vector3(c.x * r.rx, r.y, c.y * r.rz + r.z); }
            }
            return g;
        }

        /// A tube that follows a path. x radius lies along `side`, the other radius across it.
        public EnemyMesh Tube(Tile tile, int sides, Vector3 side, float rx, float rz, float taper, params Vector3[] path)
        {
            var g = new Vector3[path.Length][];
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 tan = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 x = (side - tan * Vector3.Dot(side, tan)).normalized, z = Vector3.Cross(x, tan);
                float w = Mathf.Lerp(1, taper, i / (path.Length - 1f));
                g[i] = new Vector3[sides];
                for (int k = 0; k < sides; k++) { var c = Around(k, sides, 0); g[i][k] = path[i] + x * (c.x * rx * w) + z * (c.y * rz * w); }
            }
            return Rings(tile, g, false);
        }

        /// A curved plate: `f` gives the outer surface for u, v in 0..1; the inside is pushed along `inward`.
        public EnemyMesh Plate(Tile tile, int nu, int nv, Vector3 inward, Func<float, float, Vector3> f)
        {
            int start = t.Count, w = nu + 1, h = nv + 1;
            int a = Sheet(tile, w, h, f, inward, false), b = Sheet(tile, w, h, f, inward, true);
            // The rim repeats its vertices to keep a crisp edge
            var loop = new List<int>();
            for (int i = 0; i < nu; i++) loop.Add(i);
            for (int j = 0; j < nv; j++) loop.Add(j * w + nu);
            for (int i = nu; i > 0; i--) loop.Add(nv * w + i);
            for (int j = nv; j > 0; j--) loop.Add(j * w);
            Vector3 mid = Vector3.zero;
            foreach (int i in loop) mid += v[a + i] / loop.Count;
            int r = v.Count;
            foreach (int i in loop)
            {
                Vector3 o = (v[a + i] - mid).normalized;
                v.Add(v[a + i]); v.Add(v[b + i]); n.Add(o); n.Add(o);
                uv.Add(uv[a + i]); uv.Add(uv[a + i]);
            }
            for (int i = 0; i < loop.Count; i++)
            {
                int p = r + i * 2, q = r + (i + 1) % loop.Count * 2;
                Quad(p, p + 1, q + 1, q);
            }
            Orient(start);
            for (int i = a; i < r; i++) n[i] = Vector3.zero;
            for (int i = start; i < start + nu * nv * 12; i += 3)
            {
                Vector3 o = FaceNormal(i);
                for (int k = 0; k < 3; k++) n[t[i + k]] += o;
            }
            for (int i = a; i < r; i++) n[i] = Unit(n[i]);
            return this;
        }

        public EnemyMesh Box(Tile tile, Vector3 c, Vector3 size, Quaternion q)
        {
            int start = t.Count;
            for (int f = 0; f < 6; f++)
            {
                int ax = f / 2; float s = f % 2 == 0 ? 1 : -1;
                Vector3 o = Vector3.zero, a = Vector3.zero, b = Vector3.zero;
                o[ax] = s; a[(ax + 1) % 3] = s; b[(ax + 2) % 3] = 1;
                int k = v.Count;
                for (int i = 0; i < 4; i++)
                {
                    float x = i == 0 || i == 3 ? -1 : 1, y = i < 2 ? -1 : 1;
                    v.Add(c + q * Vector3.Scale(o + a * x + b * y, size * 0.5f));
                    n.Add(q * o); uv.Add(EnemyAtlas.UV(tile, x * 0.5f + 0.5f, y * 0.5f + 0.5f));
                }
                Quad(k, k + 1, k + 2, k + 3);
            }
            Orient(start);
            return this;
        }

        /// Edge toward -Y, spine toward +Y, running along +Z and bowing up at the tip.
        public EnemyMesh Sword(Tile tile, float z0, float len, float width, float thick, float curve)
        {
            const int k = 9;
            var g = new Vector3[k][];
            for (int i = 0; i < k; i++)
            {
                float s = i / (k - 1f), z = z0 + len * s, y = curve * s * s;
                float w = width * Mathf.Lerp(1, 0.72f, s), th = thick * Mathf.Lerp(1, 0.6f, s);
                float edge = -w * 0.5f, spine = w * 0.5f;
                if (i == k - 1) { edge = spine - 0.0015f; th *= 0.2f; } // the point sits on the spine side
                g[i] = new[] { new Vector3(0, y + edge, z), new Vector3(th * 0.5f, y + Mathf.Lerp(edge, spine, 0.55f), z), new Vector3(th * 0.3f, y + spine, z), new Vector3(-th * 0.3f, y + spine, z), new Vector3(-th * 0.5f, y + Mathf.Lerp(edge, spine, 0.55f), z) };
            }
            return Rings(tile, g, false);
        }

        // ---------- Internals ----------

        static Vector2 Around(int k, int sides, float square)
        {
            float a = k * Mathf.PI * 2 / sides, c = Mathf.Cos(a), s = Mathf.Sin(a), e = 1 - square * 0.6f;
            return new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e));
        }

        EnemyMesh Rings(Tile tile, Vector3[][] g, bool hoop)
        {
            int start = t.Count, b = v.Count, rows = g.Length, sides = g[0].Length;
            for (int i = 0; i < rows; i++)
                for (int k = 0; k < sides; k++)
                {
                    float u = 1 - Mathf.Abs(2f * k / sides - 1); // mirrored, so there is no seam
                    v.Add(g[i][k]); n.Add(Vector3.zero);
                    uv.Add(EnemyAtlas.UV(tile, u, i / (rows - 1f)));
                }
            for (int i = 0; i < (hoop ? rows : rows - 1); i++)
                for (int k = 0; k < sides; k++)
                {
                    int p = b + i * sides, q = b + (i + 1) % rows * sides, k1 = (k + 1) % sides;
                    Quad(p + k, q + k, q + k1, p + k1);
                }
            int side = t.Count;
            if (!hoop) { Cap(g[0], tile, 0, true); Cap(g[rows - 1], tile, 1, false); }
            Orient(start);
            for (int i = start; i < side; i += 3)
            {
                Vector3 f = FaceNormal(i);
                for (int k = 0; k < 3; k++) n[t[i + k]] += f;
            }
            for (int i = b; i < b + rows * sides; i++) n[i] = Unit(n[i]);
            for (int i = side; i < t.Count; i += 3)
            {
                Vector3 f = Unit(FaceNormal(i));
                for (int k = 0; k < 3; k++) n[t[i + k]] = f;
            }
            return this;
        }

        Vector3 FaceNormal(int i) => Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);

        // Vector3.normalized gives zero for the tiny faces at horn and blade tips
        static Vector3 Unit(Vector3 a)
        {
            float m = a.magnitude;
            return m > 1e-14f ? a / m : Vector3.up;
        }

        void Cap(Vector3[] ring, Tile tile, float at, bool first)
        {
            int b = v.Count;
            foreach (var p in ring) { v.Add(p); n.Add(Vector3.up); uv.Add(EnemyAtlas.UV(tile, 0.5f, at)); }
            for (int k = 1; k < ring.Length - 1; k++)
            {
                t.Add(b); t.Add(first ? b + k : b + k + 1); t.Add(first ? b + k + 1 : b + k);
            }
        }

        int Sheet(Tile tile, int w, int h, Func<float, float, Vector3> f, Vector3 inward, bool back)
        {
            int b = v.Count;
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = i / (w - 1f), y = j / (h - 1f);
                    v.Add(back ? f(x, y) + inward : f(x, y)); n.Add(Vector3.zero); uv.Add(EnemyAtlas.UV(tile, x, y));
                }
            for (int j = 0; j < h - 1; j++)
                for (int i = 0; i < w - 1; i++)
                {
                    int p = b + j * w + i;
                    if (back) Quad(p, p + w, p + w + 1, p + 1); else Quad(p, p + 1, p + w + 1, p + w);
                }
            return b;
        }

        void Quad(int a, int b, int c, int d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }

        void Orient(int start)
        {
            float vol = 0;
            Vector3 o = v[t[start]];
            for (int i = start; i < t.Count; i += 3) vol += Vector3.Dot(v[t[i]] - o, Vector3.Cross(v[t[i + 1]] - o, v[t[i + 2]] - o));
            if (vol >= 0) return;
            for (int i = start; i < t.Count; i += 3) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Collects geometry as plain arrays. Every part goes through Grid or Fan so winding is decided once.
    class WeaponMesh
    {
        public const int SteelMat = 0, FitMat = 1, GlowMat = 2;

        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>() };

        Vector3 o = Vector3.zero, ax = Vector3.right, ay = Vector3.up, az = Vector3.forward;

        /// x, y, z must be a cyclic permutation (or rotation) of the axes, otherwise parts turn inside out.
        public void Frame(Vector3 origin, Vector3 x, Vector3 y, Vector3 z) { o = origin; ax = x; ay = y; az = z; }
        public void Frame() => Frame(Vector3.zero, Vector3.right, Vector3.up, Vector3.forward);
        Vector3 T(Vector3 p) => o + ax * p.x + ay * p.y + az * p.z;

        public void Grid(Vector3[,] p, Vector2[,] uv, int mat, bool closeCols = false, bool closeRows = false)
        {
            int rows = p.GetLength(0), cols = p.GetLength(1), start = verts.Count;
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++) { verts.Add(T(p[i, j])); uvs.Add(uv[i, j]); normals.Add(Vector3.zero); }
            for (int i = 0; i < (closeRows ? rows : rows - 1); i++)
                for (int j = 0; j < (closeCols ? cols : cols - 1); j++)
                {
                    int i1 = (i + 1) % rows, j1 = (j + 1) % cols;
                    int a = start + i * cols + j, b = start + i1 * cols + j, c = start + i1 * cols + j1, d = start + i * cols + j1;
                    Tri(a, b, c, mat); Tri(a, c, d, mat);
                }
            Finish(start);
        }

        /// Loops run -Y, -X, +Y, +X. Faces -Z, or +Z when front is set.
        public void Fan(IList<Vector3> loop, Vector2 uv, int mat, bool front)
        {
            int start = verts.Count, n = loop.Count;
            Vector3 c = Vector3.zero;
            foreach (var q in loop) c += q;
            verts.Add(T(c / n)); uvs.Add(uv); normals.Add(Vector3.zero);
            foreach (var q in loop) { verts.Add(T(q)); uvs.Add(uv); normals.Add(Vector3.zero); }
            for (int j = 0; j < n; j++)
            {
                int a = start + 1 + j, b = start + 1 + (j + 1) % n;
                if (front) Tri(start, b, a, mat); else Tri(start, a, b, mat);
            }
            Finish(start);
        }

        void Tri(int a, int b, int c, int mat)
        {
            Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (n.sqrMagnitude < 1e-20f) return; // collapsed at a tip
            tris[mat].Add(a); tris[mat].Add(b); tris[mat].Add(c);
            normals[a] += n; normals[b] += n; normals[c] += n;
        }

        void Finish(int start)
        {
            // Vector3.normalized gives zero for vectors this small
            for (int i = start; i < normals.Count; i++)
            {
                float m = Mathf.Sqrt(normals[i].sqrMagnitude);
                normals[i] = m > 0 ? normals[i] / m : Vector3.forward;
            }
        }

        // ---------- shapes ----------

        public struct Ring
        {
            public float z, rx, ry, y;
            public Ring(float z, float rx, float ry, float y = 0) { this.z = z; this.rx = rx; this.ry = ry; this.y = y; }
        }

        /// Elliptical (or squarish, square > 2) tube through the rings, which run from -Z to +Z.
        /// swatch < 0 maps the grip region of the texture, front to back.
        public void Loft(IList<Ring> r, int sides, int mat, int swatch, float square = 2)
        {
            int n = r.Count;
            var p = new Vector3[n, sides]; var uv = new Vector2[n, sides];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < sides; j++)
                {
                    float f = (float)j / sides;
                    Vector2 d = Dir(f, square);
                    p[i, j] = new Vector3(d.x * r[i].rx, d.y * r[i].ry + r[i].y, r[i].z);
                    uv[i, j] = swatch < 0
                        ? WeaponPaint.GripUV(Mathf.InverseLerp(r[n - 1].z, r[0].z, r[i].z), f < 0.5f ? 2 * f : 2 - 2 * f)
                        : WeaponPaint.Swatch(swatch);
                }
            Grid(p, uv, mat, true);
            Vector2 cap = WeaponPaint.Swatch(swatch < 0 ? WeaponPaint.Wrap : swatch);
            if (r[0].rx > 1e-5f) Fan(Row(p, 0), cap, mat, false);
            if (r[n - 1].rx > 1e-5f) Fan(Row(p, n - 1), cap, mat, true);
        }

        /// Direction for fraction f of a turn, starting at -Y and going through -X.
        public static Vector2 Dir(float f, float square = 2)
        {
            float a = f * Mathf.PI * 2, x = -Mathf.Sin(a), y = -Mathf.Cos(a);
            if (square <= 2) return new Vector2(x, y);
            float k = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), square) + Mathf.Pow(Mathf.Abs(y), square), -1 / square);
            return new Vector2(x * k, y * k);
        }

        static Vector3[] Row(Vector3[,] p, int i)
        {
            var r = new Vector3[p.GetLength(1)];
            for (int j = 0; j < r.Length; j++) r[j] = p[i, j];
            return r;
        }

        /// Flat plate between z0 and z1, with an optional hole that has as many points as the outline.
        public void Plate(Vector2[] outer, Vector2[] inner, float z0, float z1, int mat, int swatch, bool smooth = true)
        {
            Vector2 t = WeaponPaint.Swatch(swatch);
            Wall(outer, z0, z1, mat, t, smooth, false);
            int n = outer.Length;
            if (inner == null)
            {
                Fan(Lift(outer, z0), t, mat, false);
                Fan(Lift(outer, z1), t, mat, true);
                return;
            }
            Wall(inner, z0, z1, mat, t, smooth, true);
            var a = new Vector3[2, n]; var b = new Vector3[2, n]; var uv = Fill(2, n, t);
            for (int j = 0; j < n; j++)
            {
                a[0, j] = new Vector3(inner[j].x, inner[j].y, z0); a[1, j] = new Vector3(outer[j].x, outer[j].y, z0);
                b[0, j] = new Vector3(outer[j].x, outer[j].y, z1); b[1, j] = new Vector3(inner[j].x, inner[j].y, z1);
            }
            Grid(a, uv, mat, true);
            Grid(b, uv, mat, true);
        }

        void Wall(Vector2[] w, float z0, float z1, int mat, Vector2 t, bool smooth, bool inward)
        {
            int n = w.Length;
            float a = inward ? z1 : z0, b = inward ? z0 : z1;
            if (smooth)
            {
                var p = new Vector3[2, n];
                for (int j = 0; j < n; j++) { p[0, j] = new Vector3(w[j].x, w[j].y, a); p[1, j] = new Vector3(w[j].x, w[j].y, b); }
                Grid(p, Fill(2, n, t), mat, true);
                return;
            }
            for (int j = 0; j < n; j++)
            {
                Vector2 q = w[j], r = w[(j + 1) % n];
                Grid(new[,] { { new Vector3(q.x, q.y, a), new Vector3(r.x, r.y, a) }, { new Vector3(q.x, q.y, b), new Vector3(r.x, r.y, b) } },
                    Fill(2, 2, t), mat);
            }
        }

        static Vector3[] Lift(Vector2[] w, float z)
        {
            var r = new Vector3[w.Length];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector3(w[i].x, w[i].y, z);
            return r;
        }

        static Vector2[,] Fill(int rows, int cols, Vector2 t)
        {
            var uv = new Vector2[rows, cols];
            for (int i = 0; i < rows; i++) for (int j = 0; j < cols; j++) uv[i, j] = t;
            return uv;
        }

        public void Tube(IList<Vector3> path, float r0, float r1, int sides, int mat, int swatch, bool closed = false)
        {
            int n = path.Count;
            var p = new Vector3[n, sides];
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = path[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)], next = path[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)];
                Vector3 t = (next - prev).normalized;
                if (i == 0) normal = Mathf.Abs(t.x) < 0.8f ? Vector3.right : Vector3.up;
                normal = (normal - t * Vector3.Dot(normal, t)).normalized;
                Vector3 bin = Vector3.Cross(t, normal);
                float r = Mathf.Lerp(r0, r1, i / (n - 1f));
                for (int j = 0; j < sides; j++)
                {
                    Vector2 d = Dir((float)j / sides);
                    p[i, j] = path[i] + (normal * d.x + bin * d.y) * r;
                }
            }
            Vector2 s = WeaponPaint.Swatch(swatch);
            Grid(p, Fill(n, sides, s), mat, true, closed);
            if (closed) return;
            Fan(Row(p, 0), s, mat, false);
            Fan(Row(p, n - 1), s, mat, true);
        }

        public void Ball(Vector3 c, float rx, float ry, float rz, int sides, int rows, int mat, int swatch)
        {
            var r = new Ring[rows + 1];
            for (int i = 0; i <= rows; i++)
            {
                float a = Mathf.PI * i / rows, s = i == 0 || i == rows ? 0 : Mathf.Sin(a);
                r[i] = new Ring(-Mathf.Cos(a) * rz, s * rx, s * ry);
            }
            Vector3 keep = o;
            o = T(c);
            Loft(r, sides, mat, swatch);
            o = keep;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Builds closed meshes. Positions shared between strips and UV seams are bitwise identical,
    /// so a slicer can weld by position and always find closed contours.
    class TargetMesh
    {
        public struct Pt
        {
            public float r, y, v;
            public int sub, grp;      // of the strip that starts at this point; a new grp makes a hard edge
            public float planar;      // > 0: planar UVs with this radius (flat ends)
        }

        /// A profile for Lathe. Listed from the bottom axis, outwards and up to the top axis it faces out;
        /// listed from the top axis down it is a cavity facing in.
        public class Profile
        {
            public readonly List<Pt> pts = new List<Pt>();
            int sub, grp;
            float planar;
            public Profile Mat(int s) { sub = s; grp++; planar = 0; return this; }
            public Profile Hard() { grp++; planar = 0; return this; }
            public Profile Flat(float radius) { grp++; planar = radius; return this; }
            public Profile To(float r, float y, float v = 0)
            {
                pts.Add(new Pt { r = r, y = y, v = v, sub = sub, grp = grp, planar = planar });
                return this;
            }
        }

        readonly List<Vector3> pos = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> groups = new List<int>();
        readonly List<List<int>> tris = new List<List<int>>();
        int nextGroup;

        int Vert(Vector3 p, Vector2 uv, int g)
        {
            pos.Add(p); uvs.Add(uv); groups.Add(g);
            return pos.Count - 1;
        }

        void Tri(int sub, int a, int b, int c)
        {
            while (tris.Count <= sub) tris.Add(new List<int>());
            tris[sub].Add(a); tris[sub].Add(b); tris[sub].Add(c);
        }

        public TargetMesh Lathe(Profile profile, int seg, Func<float, float, float, float> radial = null, Func<Vector3, Vector3> warp = null)
        {
            var pts = profile.pts;
            int baseGroup = nextGroup;
            int[] row = null;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Pt a = pts[i], b = pts[i + 1];
                bool same = i > 0 && pts[i - 1].grp == a.grp;
                if (!same || row == null) row = Row(a, a, seg, baseGroup, radial, warp);
                int[] next = Row(b, a, seg, baseGroup, radial, warp);
                for (int s = 0; s < seg; s++)
                {
                    if (a.r > 0) Tri(a.sub, row[s], next[s], row[s + 1]);
                    if (b.r > 0) Tri(a.sub, row[s + 1], next[s], next[s + 1]);
                }
                row = next;
                nextGroup = Mathf.Max(nextGroup, baseGroup + a.grp + 1);
            }
            return this;
        }

        int[] Row(Pt p, Pt strip, int seg, int baseGroup, Func<float, float, float, float> radial, Func<Vector3, Vector3> warp)
        {
            var idx = new int[seg + 1];
            for (int s = 0; s <= seg; s++)
            {
                // The seam column reuses angle 0 so its position matches exactly
                float th = (s % seg) * Mathf.PI * 2 / seg;
                float r = p.r <= 0 ? 0 : radial == null ? p.r : radial(p.r, p.y, th);
                var q = new Vector3(Mathf.Cos(th) * r, p.y, Mathf.Sin(th) * r);
                float u = (p.r <= 0 ? s + 0.5f : s) / seg;
                Vector2 uv = strip.planar > 0
                    ? new Vector2(0.5f + 0.5f * q.x / strip.planar, 0.5f + 0.5f * q.z / strip.planar)
                    : new Vector2(u, p.v);
                idx[s] = Vert(warp == null ? q : warp(q), uv, baseGroup + strip.grp);
            }
            return idx;
        }

        /// A thin closed sheet facing -Z (the player). Front is submesh 0, back and rim submesh 1.
        public TargetMesh Sheet(float w, float h, float thick, int nx, int ny, Func<float, float, float> bend = null)
        {
            int gf = nextGroup++, gb = nextGroup++;
            Vector3 P(int x, int y, float z)
            {
                float u = x / (float)nx, v = y / (float)ny;
                return new Vector3((u - 0.5f) * w, (v - 0.5f) * h, z + (bend == null ? 0 : bend(u, v)));
            }
            float t = thick * 0.5f;
            for (int side = 0; side < 2; side++)
            {
                int start = pos.Count;
                for (int y = 0; y <= ny; y++)
                    for (int x = 0; x <= nx; x++)
                        Vert(P(x, y, side == 0 ? -t : t), new Vector2(x / (float)nx, y / (float)ny), side == 0 ? gf : gb);
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                    {
                        int a = start + y * (nx + 1) + x, b = a + nx + 1;
                        if (side == 0) { Tri(0, a, b, a + 1); Tri(0, a + 1, b, b + 1); }
                        else { Tri(1, a, a + 1, b); Tri(1, a + 1, b + 1, b); }
                    }
            }
            void Rim(int x0, int y0, int x1, int y1, int g)
            {
                int a = Vert(P(x0, y0, -t), Vector2.zero, g), b = Vert(P(x1, y1, -t), Vector2.right, g);
                int c = Vert(P(x0, y0, t), Vector2.up, g), d = Vert(P(x1, y1, t), Vector2.one, g);
                Tri(1, a, b, c); Tri(1, b, d, c);
            }
            int g0 = nextGroup; nextGroup += 4;
            for (int x = 0; x < nx; x++) { Rim(x, 0, x + 1, 0, g0); Rim(x + 1, ny, x, ny, g0 + 1); }
            for (int y = 0; y < ny; y++) { Rim(nx, y, nx, y + 1, g0 + 2); Rim(0, y + 1, 0, y, g0 + 3); }
            return this;
        }

        /// A throwing star with a centre hole, sharp outer edge and flat facets, in the XY plane.
        public TargetMesh Star(IList<Vector2> outline, float hole, float thick, float bevel)
        {
            int n = outline.Count;
            float t = thick * 0.5f;
            var rings = new Vector3[6, n];
            for (int i = 0; i < n; i++)
            {
                Vector2 o = outline[i], h = o.normalized * hole, m = Vector2.Lerp(o, h, bevel);
                rings[0, i] = o;                              // the edge, zero thickness
                rings[1, i] = new Vector3(m.x, m.y, -t);
                rings[2, i] = new Vector3(h.x, h.y, -t);
                rings[3, i] = new Vector3(h.x, h.y, t);
                rings[4, i] = new Vector3(m.x, m.y, t);
                rings[5, i] = o;
            }
            float size = 0;
            foreach (var o in outline) size = Mathf.Max(size, o.magnitude);
            for (int k = 0; k < 5; k++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    // The polished bevel is submesh 1, the dark body submesh 0
                    Quad(k == 0 || k == 4 ? 1 : 0, rings[k, i], rings[k + 1, i], rings[k, j], rings[k + 1, j],
                        p => new Vector2(0.5f + p.x / size * 0.5f, 0.5f + p.y / size * 0.5f));
                }
            return this;
        }

        void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Func<Vector3, Vector2> uv)
        {
            int g = nextGroup++;
            int ia = Vert(a, uv(a), g), ib = Vert(b, uv(b), g), ic = Vert(c, uv(c), g), id = Vert(d, uv(d), g);
            Tri(sub, ia, ib, ic); Tri(sub, ic, ib, id);
        }

        // ---------- Attachment parts, never sliced ----------
        public TargetMesh Box(Vector3 c, Vector3 size, float yaw = 0, int sub = 0)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            Vector3 X = rot * Vector3.right * size.x * 0.5f, Y = Vector3.up * size.y * 0.5f, Z = rot * Vector3.forward * size.z * 0.5f;
            void Face(Vector3 n, Vector3 up, Vector3 right)
            {
                int g = nextGroup++;
                // The grain runs along the longer side of each face
                bool turn = right.sqrMagnitude > up.sqrMagnitude;
                int a = Vert(c + n - right - up, Vector2.zero, g), b = Vert(c + n - right + up, turn ? Vector2.right : Vector2.up, g);
                int e = Vert(c + n + right - up, turn ? Vector2.up : Vector2.right, g), d = Vert(c + n + right + up, Vector2.one, g);
                Tri(sub, a, b, e); Tri(sub, e, b, d);
            }
            Face(-Z, Y, X); Face(Z, Y, -X); Face(X, Y, Z); Face(-X, Y, -Z); Face(Y, Z, X); Face(-Y, -Z, X);
            return this;
        }

        public TargetMesh Rod(Vector3 a, Vector3 b, float ra, float rb, int seg, float v0 = 0, float v1 = 1, int sub = 0)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            float len = (b - a).magnitude;
            var p = new Profile().Mat(sub);
            p.To(0, 0, v0).Hard().To(ra, 0, v0).Hard().To(rb, len, v1).Hard().To(0, len, v1);
            return Lathe(p, seg, null, q => a + rot * q);
        }

        public TargetMesh Blob(Vector3 c, Vector3 radii, int seg, int rings, float rough, int seed, float v0 = 0, float v1 = 1)
        {
            var p = new Profile().Mat(0);
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings, f = (t - 0.5f) * Mathf.PI;
                p.To(i == 0 || i == rings ? 0 : Mathf.Cos(f), Mathf.Sin(f), Mathf.Lerp(v0, v1, t));
            }
            return Lathe(p, seg, null, q =>
                c + Vector3.Scale(q, radii) * (1 + rough * (TargetPaint.Noise(q.x * 2.3f + seed * 7.1f, q.y * 2.3f, q.z * 2.3f) - 0.5f) * 2));
        }

        /// A two-sided pointed leaf made of real geometry, so no alpha test is needed.
        public TargetMesh Leaf(Vector3 root, Vector3 dir, Vector3 up, float len, float width, float v0 = 0, float v1 = 1)
        {
            dir = dir.normalized;
            Vector3 side = Vector3.Cross(dir, up).normalized * width * 0.5f;
            Vector3 mid = root + dir * len * 0.45f, tip = root + dir * len - up.normalized * len * 0.15f;
            for (int k = 0; k < 2; k++)
            {
                int g = nextGroup++;
                int a = Vert(root, new Vector2(0.5f, v0), g), l = Vert(mid - side, new Vector2(0, (v0 + v1) / 2), g);
                int r = Vert(mid + side, new Vector2(1, (v0 + v1) / 2), g), t = Vert(tip, new Vector2(0.5f, v1), g);
                if (k == 0) { Tri(0, a, l, r); Tri(0, r, l, t); } else { Tri(0, a, r, l); Tri(0, r, t, l); }
            }
            return this;
        }

        public Mesh Build(string name, out Vector3 center, out float radius)
        {
            // Smooth normals across everything that shares a position and a group
            var sum = new Dictionary<(Vector3, int), Vector3>(pos.Count);
            foreach (var list in tris)
                for (int i = 0; i < list.Count; i += 3)
                {
                    int a = list[i], b = list[i + 1], c = list[i + 2];
                    Vector3 n = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
                    for (int k = 0; k < 3; k++)
                    {
                        var key = (pos[list[i + k]], groups[list[i + k]]);
                        sum.TryGetValue(key, out var old);
                        sum[key] = old + n;
                    }
                }
            var normals = new List<Vector3>(pos.Count);
            Vector3 lo = pos[0], hi = pos[0];
            for (int i = 0; i < pos.Count; i++)
            {
                sum.TryGetValue((pos[i], groups[i]), out var n);
                float m = n.magnitude; // Vector3.normalized zeroes tiny vectors, and small facets are tiny
                normals.Add(m > 1e-20f ? n / m : Vector3.up);
                lo = Vector3.Min(lo, pos[i]); hi = Vector3.Max(hi, pos[i]);
            }
            center = (lo + hi) * 0.5f;
            radius = 0;
            foreach (var p in pos) radius = Mathf.Max(radius, (p - center).magnitude);

            var mesh = new Mesh { name = name };
            mesh.SetVertices(pos);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Count;
            for (int s = 0; s < tris.Count; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateBounds();
            return mesh; // stays readable: the slicer needs the data
        }
    }
}

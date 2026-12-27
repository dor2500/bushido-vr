using System.Collections.Generic;
using UnityEngine;

namespace Bushido.Tests
{
    /// Closed test solids and the checks every half has to pass.
    static class TestShapes
    {
        public static SliceBuffers New(int subs = 1) { var b = new SliceBuffers(); b.Clear(subs); return b; }

        // Every face gets its own corners, like a hard-edged game mesh
        public static void Tri(SliceBuffers b, Vector3 p, Vector3 q, Vector3 r, int sub = 0)
        {
            Vector3 n = Vector3.Cross(q - p, r - p);
            n = n.magnitude > 0 ? n / n.magnitude : Vector3.up;
            foreach (var v in new[] { p, q, r })
            {
                b.Sub(sub).Add(b.verts.Count);
                b.verts.Add(v); b.normals.Add(n); b.uvs.Add(new Vector2(v.x, v.y)); b.colors.Add(new Color32(200, 100, 50, 255));
            }
        }

        public static void Quad(SliceBuffers b, Vector3 p, Vector3 q, Vector3 r, Vector3 s, int sub = 0) { Tri(b, p, q, r, sub); Tri(b, p, r, s, sub); }

        /// Unit cells marked '#' extruded along z. Rows go up. Gives concave outlines, holes, islands and corner contacts.
        public static SliceBuffers Cells(params string[] rows)
        {
            var b = New();
            bool Full(int x, int y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length && rows[y][x] == '#';
            Vector3 P(int x, int y, int z) => new Vector3(x, y, z);
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                {
                    if (!Full(x, y)) continue;
                    Quad(b, P(x, y, 1), P(x + 1, y, 1), P(x + 1, y + 1, 1), P(x, y + 1, 1));
                    Quad(b, P(x, y + 1, 0), P(x + 1, y + 1, 0), P(x + 1, y, 0), P(x, y, 0));
                    if (!Full(x, y - 1)) Quad(b, P(x, y, 0), P(x + 1, y, 0), P(x + 1, y, 1), P(x, y, 1));
                    if (!Full(x + 1, y)) Quad(b, P(x + 1, y, 0), P(x + 1, y + 1, 0), P(x + 1, y + 1, 1), P(x + 1, y, 1));
                    if (!Full(x, y + 1)) Quad(b, P(x + 1, y + 1, 0), P(x, y + 1, 0), P(x, y + 1, 1), P(x + 1, y + 1, 1));
                    if (!Full(x - 1, y)) Quad(b, P(x, y + 1, 0), P(x, y, 0), P(x, y, 1), P(x, y + 1, 1));
                }
            return b;
        }

        public static SliceBuffers Box() => Cells("#");
        public static SliceBuffers U() => Cells("###", "#.#", "#.#");

        /// Rings of (radius, height) around Y. The profile starts and ends on the axis, or loops back on itself.
        public static SliceBuffers Lathe(IList<Vector2> prof, int seg, bool loop = false, Vector3 at = default, SliceBuffers into = null, bool faceIn = false)
        {
            var b = into ?? New();
            int n = loop ? prof.Count : prof.Count - 1;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = prof[i], q = prof[(i + 1) % prof.Count];
                for (int s = 0; s < seg; s++)
                {
                    // Deliberately not wrapped: cos(2 pi) differs a little from cos(0), as in most real meshes
                    Vector3 A(Vector2 r, int k) => at + new Vector3(r.x * Mathf.Cos(k * Mathf.PI * 2 / seg), r.y, r.x * Mathf.Sin(k * Mathf.PI * 2 / seg));
                    Vector3 p0 = A(p, s), p1 = A(p, s + 1), q0 = A(q, s), q1 = A(q, s + 1);
                    if (p.x > 0) { if (faceIn) Tri(b, p0, p1, q0); else Tri(b, p0, q0, p1); }
                    if (q.x > 0) { if (faceIn) Tri(b, p1, q1, q0); else Tri(b, p1, q0, q1); }
                }
            }
            return b;
        }

        public static SliceBuffers Cylinder(float r, float h, int seg, Vector3 at = default, SliceBuffers into = null)
            => Lathe(new[] { new Vector2(0, 0), new Vector2(r, 0), new Vector2(r, h), new Vector2(0, h) }, seg, false, at, into);

        public static SliceBuffers Sphere(float r, int seg, int rings)
        {
            var p = new List<Vector2>();
            for (int i = 0; i <= rings; i++)
                p.Add(new Vector2(i == 0 || i == rings ? 0 : r * Mathf.Sin(Mathf.PI * i / rings), -r * Mathf.Cos(Mathf.PI * i / rings)));
            return Lathe(p, seg);
        }

        public static SliceBuffers Torus(float R, float r, int seg, int tube)
        {
            var p = new List<Vector2>();
            for (int i = 0; i < tube; i++) p.Add(new Vector2(R + r * Mathf.Cos(Mathf.PI * 2 * i / tube), r * Mathf.Sin(Mathf.PI * 2 * i / tube)));
            return Lathe(p, seg, true);
        }

        /// Outer shell plus a separate inner wall facing inwards.
        public static SliceBuffers Bottle()
        {
            var b = Lathe(new[] { new Vector2(0, 0), new Vector2(0.04f, 0), new Vector2(0.045f, 0.15f), new Vector2(0.015f, 0.2f), new Vector2(0.015f, 0.24f), new Vector2(0, 0.24f) }, 24);
            return Lathe(new[] { new Vector2(0, 0.004f), new Vector2(0.036f, 0.004f), new Vector2(0.041f, 0.148f), new Vector2(0.011f, 0.196f), new Vector2(0.011f, 0.236f), new Vector2(0, 0.236f) }, 24, false, default, b, true);
        }

        /// Rolled straw: many thin rods, each a shell of its own.
        public static SliceBuffers Straw()
        {
            var b = New();
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                    if (x * x + z * z <= 17) Cylinder(0.0055f, 0.9f, 8, new Vector3(x * 0.0125f, 0, z * 0.0125f), b);
            return b;
        }

        public static float Volume(SliceBuffers b) => b.Volume(out _);

        /// Number of edges without an opposite partner after joining corners closer than tol.
        public static int OpenEdges(SliceBuffers b, float tol)
        {
            var ids = new Dictionary<(int, int, int), List<int>>();
            var rep = new int[b.verts.Count];
            for (int i = 0; i < rep.Length; i++)
            {
                Vector3 p = b.verts[i];
                int cx = Mathf.FloorToInt(p.x / (tol * 4)), cy = Mathf.FloorToInt(p.y / (tol * 4)), cz = Mathf.FloorToInt(p.z / (tol * 4));
                rep[i] = -1;
                for (int c = 0; c < 27 && rep[i] < 0; c++)
                    if (ids.TryGetValue((cx + c % 3 - 1, cy + c / 3 % 3 - 1, cz + c / 9 - 1), out var l))
                        foreach (int k in l) if ((b.verts[k] - p).magnitude <= tol) { rep[i] = k; break; }
                if (rep[i] >= 0) continue;
                rep[i] = i;
                if (!ids.TryGetValue((cx, cy, cz), out var own)) ids[(cx, cy, cz)] = own = new List<int>();
                own.Add(i);
            }
            var edges = new Dictionary<(int, int), int>();
            for (int s = 0; s < b.SubCount; s++)
            {
                var t = b.Sub(s);
                for (int i = 0; i < t.Count; i++)
                {
                    int p = rep[t[i]], q = rep[t[i % 3 == 2 ? i - 2 : i + 1]];
                    if (p == q) continue;
                    var key = p < q ? (p, q) : (q, p);
                    edges.TryGetValue(key, out int n);
                    edges[key] = n + (p < q ? 1 : -1);
                }
            }
            int open = 0;
            foreach (int e in edges.Values) if (e != 0) open++;
            return open;
        }

        /// Signed and absolute area of the cap along n; they differ when triangles overlap or are flipped.
        public static void CapArea(SliceBuffers b, Vector3 n, out float signed, out float absolute)
        {
            signed = absolute = 0;
            var t = b.Sub(b.SubCount - 1);
            for (int i = 0; i < t.Count; i += 3)
            {
                float a = Vector3.Dot(Vector3.Cross(b.verts[t[i + 1]] - b.verts[t[i]], b.verts[t[i + 2]] - b.verts[t[i]]), n) * 0.5f;
                signed += a; absolute += Mathf.Abs(a);
            }
        }
    }
}

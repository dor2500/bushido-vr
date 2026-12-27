using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Tests the area an edge swept against the real shape of a mesh. Everything is in the target's local space,
    /// so the target's own motion and spin are already part of the sweep.
    static class BladeSweep
    {
        public struct Hit
        {
            public float when;          // 0..1 through this sweep, at first contact
            public float along;         // 0..1 from the base of the edge to the tip
            public Vector3 center;      // middle of the whole cross-section
            public Vector3 motion;      // of the edge, square to it
            public Vector3 bladeDir;
            public float reach, width;  // how much of the cross-section's width the edge covers, and that width
        }

        static float[] side = new float[4096];

        public static bool SegmentNear(Vector3 a, Vector3 b, Vector3 p, float r)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(Vector3.Dot(ab, ab), 1e-12f));
            return (a + ab * t - p).sqrMagnitude <= r * r;
        }

        public static bool SegmentHitsBox(Vector3 a, Vector3 b, Bounds box, float grow)
        {
            Vector3 lo = box.min, hi = box.max, d = b - a;
            float t0 = 0, t1 = 1;
            for (int i = 0; i < 3; i++)
            {
                float l = lo[i] - grow - a[i], h = hi[i] + grow - a[i];
                if (Mathf.Abs(d[i]) < 1e-9f) { if (l > 0 || h < 0) return false; continue; }
                l /= d[i]; h /= d[i];
                if (l > h) { float s = l; l = h; h = s; }
                t0 = Mathf.Max(t0, l); t1 = Mathf.Min(t1, h);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// The edge moves from b0-t0 to b1-t1; small steps only, a step is taken as flat.
        public static bool Test(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 b0, Vector3 t0, Vector3 b1, Vector3 t1, out Hit hit)
        {
            hit = default;
            Vector3 u = (t0 - b0) + (t1 - b1);
            float len = u.magnitude * 0.5f;
            if (len < 1e-6f) return false;
            u /= len * 2;

            // Direction of travel where the edge passes closest to the target
            Vector3 mid = (b0 + b1) * 0.5f;
            float k = Mathf.Clamp01(Vector3.Dot(center - mid, u) / len);
            Vector3 m = Vector3.LerpUnclamped(b1 - b0, t1 - t0, k);
            m -= u * Vector3.Dot(m, u);
            float step = m.magnitude;
            if (step < 1e-7f) return false;
            Vector3 v = m / step, n = Vector3.Cross(u, v), o = Vector3.LerpUnclamped(mid, (t0 + t1) * 0.5f, k);

            int count = verts.Count;
            if (side.Length < count) side = new float[CapTriangulator.PowerOfTwo(count)];
            bool above = false, below = false;
            float od = o.x * n.x + o.y * n.y + o.z * n.z;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = verts[i];
                float d = p.x * n.x + p.y * n.y + p.z * n.z - od;
                side[i] = d;
                if (d >= 0) above = true; else below = true;
            }
            if (!above || !below) return false;

            // The step seen in the plane: x along the edge, y forward
            Vector2 B0 = Flat(b0 - o, u, v), T0 = Flat(t0 - o, u, v), B1 = Flat(b1 - o, u, v), T1 = Flat(t1 - o, u, v);
            float x0 = Mathf.Min(B0.x, B1.x), x1 = Mathf.Max(T0.x, T1.x);
            float slope0 = (T0.y - B0.y) / Mathf.Max(T0.x - B0.x, 1e-6f), slope1 = (T1.y - B1.y) / Mathf.Max(T1.x - B1.x, 1e-6f);
            float slack = step * 0.02f + len * 1e-4f; // neighbouring steps overlap a little, so nothing slips between them

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, best = float.MaxValue, bestX = 0;
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                bool sa = side[a] >= 0, sb = side[b] >= 0, sc = side[c] >= 0;
                if (sa == sb && sb == sc) continue;
                if (sa == sc) { int s = a; a = b; b = c; c = s; }           // rotate until a is alone on its side
                else if (sa == sb) { int s = a; a = c; c = b; b = s; }
                Vector2 p = Flat(Cross(verts, a, b) - o, u, v), q = Flat(Cross(verts, a, c) - o, u, v);
                minX = Mathf.Min(minX, Mathf.Min(p.x, q.x)); maxX = Mathf.Max(maxX, Mathf.Max(p.x, q.x));
                minY = Mathf.Min(minY, Mathf.Min(p.y, q.y)); maxY = Mathf.Max(maxY, Mathf.Max(p.y, q.y));

                // Clip the contour piece to the swept area
                float e0 = 0, e1 = 1;
                if (!Clip(p.x - x0, q.x - x0, ref e0, ref e1) || !Clip(x1 - p.x, x1 - q.x, ref e0, ref e1)) continue;
                float p0 = p.y - (B0.y + (p.x - B0.x) * slope0), q0 = q.y - (B0.y + (q.x - B0.x) * slope0);
                float p1 = B1.y + (p.x - B1.x) * slope1 - p.y, q1 = B1.y + (q.x - B1.x) * slope1 - q.y;
                if (!Clip(p0 + slack, q0 + slack, ref e0, ref e1) || !Clip(p1 + slack, q1 + slack, ref e0, ref e1)) continue;
                for (int e = 0; e < 2; e++)
                {
                    float f = e == 0 ? e0 : e1, done = Mathf.Lerp(p0, q0, f), left = Mathf.Lerp(p1, q1, f);
                    float w = Mathf.Clamp01(done / Mathf.Max(done + left, 1e-9f));
                    if (w < best) { best = w; bestX = Mathf.Lerp(p.x, q.x, f); }
                }
            }
            if (best > 1) return false;

            hit.when = best;
            hit.along = Mathf.Clamp01((bestX - (B0.x + B1.x) * 0.5f) / len);
            hit.center = o + u * ((minX + maxX) * 0.5f) + v * ((minY + maxY) * 0.5f);
            hit.motion = v * step;
            hit.bladeDir = u;
            hit.width = maxX - minX;
            hit.reach = Mathf.Min(maxX, x1) - Mathf.Max(minX, x0);
            return true;
        }

        static Vector3 Cross(List<Vector3> v, int a, int b) => Vector3.LerpUnclamped(v[a], v[b], side[a] / (side[a] - side[b]));
        static Vector2 Flat(Vector3 p, Vector3 u, Vector3 v) => new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v));

        /// Keeps the part of a segment where a value that runs from a to b is not negative.
        static bool Clip(float a, float b, ref float e0, ref float e1)
        {
            if (a < 0 && b < 0) return false;
            if (a < 0) e0 = Mathf.Max(e0, a / (a - b));
            else if (b < 0) e1 = Mathf.Min(e1, a / (a - b));
            return e0 <= e1;
        }
    }
}

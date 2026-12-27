using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// Geometry buffers of one mesh, reused between cuts.
    public class SliceBuffers
    {
        public const int ExtraChannels = 3; // UV1..UV3
        public readonly List<Vector3> verts = new List<Vector3>(4096), normals = new List<Vector3>(4096);
        public readonly List<Vector2> uvs = new List<Vector2>(4096);
        public readonly List<Color32> colors = new List<Color32>();
        public readonly List<Vector4> tangents = new List<Vector4>();
        public readonly List<Vector4>[] extra = { new List<Vector4>(), new List<Vector4>(), new List<Vector4>() };
        readonly List<List<int>> subs = new List<List<int>>();
        public int SubCount { get; private set; }

        public void Clear(int subCount)
        {
            verts.Clear(); normals.Clear(); uvs.Clear(); colors.Clear(); tangents.Clear();
            for (int i = 0; i < ExtraChannels; i++) extra[i].Clear();
            while (subs.Count < subCount) subs.Add(new List<int>(1024));
            for (int i = 0; i < subs.Count; i++) subs[i].Clear();
            SubCount = subCount;
        }

        public List<int> Sub(int i) => subs[i];

        /// Signed volume and centre of mass, both exact for closed meshes.
        public float Volume(out Vector3 centroid)
        {
            centroid = Vector3.zero;
            if (verts.Count == 0) return 0;
            Vector3 o = verts[0], lo = o, hi = o;
            double vol = 0, cx = 0, cy = 0, cz = 0;
            for (int s = 0; s < SubCount; s++)
            {
                var t = subs[s];
                for (int i = 0; i + 2 < t.Count; i += 3)
                {
                    Vector3 a = verts[t[i]] - o, b = verts[t[i + 1]] - o, c = verts[t[i + 2]] - o;
                    double v = a.x * ((double)b.y * c.z - (double)b.z * c.y) + a.y * ((double)b.z * c.x - (double)b.x * c.z)
                        + a.z * ((double)b.x * c.y - (double)b.y * c.x);
                    vol += v;
                    cx += v * (a.x + b.x + c.x); cy += v * (a.y + b.y + c.y); cz += v * (a.z + b.z + c.z);
                }
            }
            for (int i = 1; i < verts.Count; i++) { lo = Vector3.Min(lo, verts[i]); hi = Vector3.Max(hi, verts[i]); }
            centroid = (lo + hi) * 0.5f;
            if (Math.Abs(vol) > 1e-15)
            {
                Vector3 c = o + new Vector3((float)(cx / vol / 4), (float)(cy / vol / 4), (float)(cz / vol / 4));
                // An open mesh can give nonsense; the middle of the bounds is always usable
                if (c.x >= lo.x && c.y >= lo.y && c.z >= lo.z && c.x <= hi.x && c.y <= hi.y && c.z <= hi.z) centroid = c;
            }
            return (float)(vol / 6);
        }
    }

    /// Splits closed meshes by a plane. Contours are followed by vertex identity, not by comparing cut points,
    /// so they always close, however thin or close together the parts are. Main thread only.
    public static class MeshSlicer
    {
        /// Valid until the next cut.
        public static readonly SliceBuffers Source = new SliceBuffers(), Positive = new SliceBuffers(), Negative = new SliceBuffers();

        /// The cap is the last submesh of both halves. False when the plane misses; both meshes are null then.
        public static bool Slice(Mesh src, Vector3 nLocal, Vector3 pLocal, out Mesh positive, out Mesh negative)
        {
            positive = negative = null;
            if (!Prepare(src, nLocal, pLocal, false)) return false;
            positive = new Mesh { name = src.name + "+" };
            negative = new Mesh { name = src.name + "-" };
            Write(Positive, positive); Write(Negative, negative);
            return true;
        }

        /// Splits into Positive and Negative without creating meshes. mergeCap adds the new cap to the existing
        /// last submesh, for pieces that already have a cap from an earlier cut.
        public static bool Prepare(Mesh src, Vector3 nLocal, Vector3 pLocal, bool mergeCap)
        {
            if (src == null || !src.isReadable) return false;
            Read(src, Source);
            return Split(Source, nLocal, pLocal, mergeCap, Positive, Negative);
        }

        static void Read(Mesh m, SliceBuffers b)
        {
            b.Clear(m.subMeshCount);
            m.GetVertices(b.verts);
            if (m.HasVertexAttribute(VertexAttribute.Normal)) m.GetNormals(b.normals);
            if (m.HasVertexAttribute(VertexAttribute.TexCoord0)) m.GetUVs(0, b.uvs);
            if (m.HasVertexAttribute(VertexAttribute.Color)) m.GetColors(b.colors);
            if (m.HasVertexAttribute(VertexAttribute.Tangent)) m.GetTangents(b.tangents);
            for (int i = 0; i < SliceBuffers.ExtraChannels; i++)
                if (m.HasVertexAttribute(VertexAttribute.TexCoord1 + i)) m.GetUVs(i + 1, b.extra[i]);
            for (int s = 0; s < b.SubCount; s++)
                if (m.GetTopology(s) == MeshTopology.Triangles) m.GetTriangles(b.Sub(s), s);
        }

        public static void Write(SliceBuffers b, Mesh m)
        {
            m.Clear();
            m.indexFormat = b.verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(b.verts);
            m.SetNormals(b.normals);
            m.SetUVs(0, b.uvs);
            if (b.colors.Count > 0) m.SetColors(b.colors);
            if (b.tangents.Count > 0) m.SetTangents(b.tangents);
            for (int i = 0; i < SliceBuffers.ExtraChannels; i++)
                if (b.extra[i].Count > 0) m.SetUVs(i + 1, b.extra[i]);
            m.subMeshCount = b.SubCount;
            for (int s = 0; s < b.SubCount; s++) m.SetTriangles(b.Sub(s), s, false);
            m.RecalculateBounds();
        }

        // ---------- The cut itself, free of engine calls so it can be tested anywhere ----------
        class Half
        {
            SliceBuffers buf;
            int[] remap = new int[4096];
            readonly Dictionary<long, int> cuts = new Dictionary<long, int>(512); // source edge -> new vertex

            public void Begin(SliceBuffers b, int vertexCount, int subs)
            {
                buf = b; b.Clear(subs); cuts.Clear();
                if (remap.Length < vertexCount) remap = new int[CapTriangulator.PowerOfTwo(vertexCount)];
                Array.Clear(remap, 0, vertexCount);
            }

            public int Copy(int i)
            {
                if (remap[i] != 0) return remap[i] - 1;
                buf.verts.Add(src.verts[i]);
                buf.normals.Add(src.normals.Count > 0 ? src.normals[i] : Vector3.up);
                buf.uvs.Add(src.uvs.Count > 0 ? src.uvs[i] : Vector2.zero);
                if (src.colors.Count > 0) buf.colors.Add(src.colors[i]);
                if (src.tangents.Count > 0) buf.tangents.Add(src.tangents[i]);
                for (int e = 0; e < SliceBuffers.ExtraChannels; e++)
                    if (src.extra[e].Count > 0) buf.extra[e].Add(src.extra[e][i]);
                remap[i] = buf.verts.Count;
                return remap[i] - 1;
            }

            /// A new vertex at p, the fraction t of the way from a to b.
            public int Between(int a, int b, float t, Vector3 p)
            {
                if (a > b) { int s = a; a = b; b = s; t = 1 - t; }
                long key = Key(a, b);
                if (cuts.TryGetValue(key, out int i)) return i;
                buf.verts.Add(p);
                buf.normals.Add(src.normals.Count > 0 ? Unit(Vector3.LerpUnclamped(src.normals[a], src.normals[b], t), src.normals[a]) : Vector3.up);
                buf.uvs.Add(src.uvs.Count > 0 ? Vector2.LerpUnclamped(src.uvs[a], src.uvs[b], t) : Vector2.zero);
                if (src.colors.Count > 0) buf.colors.Add(Color32.LerpUnclamped(src.colors[a], src.colors[b], t));
                if (src.tangents.Count > 0)
                {
                    Vector4 ta = src.tangents[a], tb = src.tangents[b];
                    Vector3 d = Unit(Vector3.LerpUnclamped(ta, tb, t), ta);
                    buf.tangents.Add(new Vector4(d.x, d.y, d.z, ta.w));
                }
                for (int e = 0; e < SliceBuffers.ExtraChannels; e++)
                    if (src.extra[e].Count > 0) buf.extra[e].Add(Vector4.LerpUnclamped(src.extra[e][a], src.extra[e][b], t));
                i = buf.verts.Count - 1;
                cuts.Add(key, i);
                return i;
            }

            public void Tri(int sub, int a, int b, int c)
            {
                var l = buf.Sub(sub);
                l.Add(a); l.Add(b); l.Add(c);
            }

            public void Poly(int sub, int[] p, int n)
            {
                if (n == 3) { Tri(sub, p[0], p[1], p[2]); return; }
                var v = buf.verts;
                if ((v[p[0]] - v[p[2]]).sqrMagnitude <= (v[p[1]] - v[p[3]]).sqrMagnitude) { Tri(sub, p[0], p[1], p[2]); Tri(sub, p[0], p[2], p[3]); }
                else { Tri(sub, p[1], p[2], p[3]); Tri(sub, p[1], p[3], p[0]); }
            }

            public void Cap(int sub, Vector3 normal, Vector3 tangent, bool flip)
            {
                int first = buf.verts.Count;
                bool hullNormals = src.tangents.Count > 0 && src.tangents[0].w > 1.5f; // Look keeps outline normals in the tangents
                for (int i = 0; i < nodes.Count; i++)
                {
                    buf.verts.Add(nodes[i]); buf.normals.Add(normal); buf.uvs.Add(capUvs[i]);
                    if (src.colors.Count > 0) buf.colors.Add(new Color32(255, 255, 255, 255));
                    if (src.tangents.Count > 0)
                        buf.tangents.Add(hullNormals ? new Vector4(normal.x, normal.y, normal.z, 2) : new Vector4(tangent.x, tangent.y, tangent.z, flip ? 1 : -1));
                    for (int e = 0; e < SliceBuffers.ExtraChannels; e++)
                        if (src.extra[e].Count > 0) buf.extra[e].Add(normal);
                }
                for (int i = 0; i < capTris.Count; i += 3)
                    Tri(sub, first + capTris[i], first + capTris[i + (flip ? 2 : 1)], first + capTris[i + (flip ? 1 : 2)]);
            }
        }

        static SliceBuffers src;
        static readonly Half pos = new Half(), neg = new Half();
        static float[] dist = new float[4096];
        static sbyte[] side = new sbyte[4096];

        // Welding, done only for corners near the cut
        static int[] weldOf = new int[4096], weldNext = new int[4096], buckets = new int[1024];
        static float weldTol, cellSize;

        static readonly List<Vector3> nodes = new List<Vector3>(512);               // contour points
        static readonly List<Vector2> capUvs = new List<Vector2>(512);
        static readonly List<float> nodeT = new List<float>(512);                   // from the lower weld id to the higher
        static readonly Dictionary<long, int> nodeOf = new Dictionary<long, int>(512);
        static readonly List<int> segFrom = new List<int>(512), segTo = new List<int>(512);
        static readonly Dictionary<long, int> segOf = new Dictionary<long, int>(512);
        static readonly List<int> capTris = new List<int>(1024);
        static readonly int[] polyP = new int[4], polyN = new int[4], nodeP = new int[4];

        static long Key(int a, int b) => ((long)a << 32) | (uint)b;

        public static bool Split(SliceBuffers source, Vector3 n, Vector3 p, bool mergeCap, SliceBuffers positive, SliceBuffers negative)
        {
            src = source;
            int count = source.verts.Count;
            float len = n.magnitude;
            if (count < 3 || !(len > 1e-12f) || float.IsInfinity(len)) return false;
            n /= len;

            Vector3 lo = source.verts[0], hi = lo;
            for (int i = 1; i < count; i++) { lo = Vector3.Min(lo, source.verts[i]); hi = Vector3.Max(hi, source.verts[i]); }
            float size = Mathf.Max(hi.x - lo.x, Mathf.Max(hi.y - lo.y, hi.z - lo.z));
            if (!(size > 0)) return false;
            float eps = size * 1e-5f;

            if (dist.Length < count)
            {
                int c = CapTriangulator.PowerOfTwo(count);
                dist = new float[c]; side = new sbyte[c]; weldOf = new int[c]; weldNext = new int[c]; buckets = new int[c / 4];
            }
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                Vector3 q = source.verts[i];
                float d = (q.x - p.x) * n.x + (q.y - p.y) * n.y + (q.z - p.z) * n.z;
                dist[i] = d; weldOf[i] = -1;
                if (d < min) min = d;
                if (d > max) max = d;
            }
            if (!(max > eps && min < -eps)) return false;

            Array.Clear(buckets, 0, buckets.Length);
            weldTol = eps * 0.5f; cellSize = weldTol * 8;
            for (int i = 0; i < count; i++)
            {
                // Copies of one corner must fall on the same side even when rounding put them apart
                if (Mathf.Abs(dist[i]) < eps * 4) dist[i] = dist[Weld(i)];
                side[i] = dist[i] > eps ? (sbyte)1 : dist[i] < -eps ? (sbyte)-1 : (sbyte)0;
            }

            int subs = source.SubCount, cap = mergeCap && subs > 0 ? subs - 1 : subs;
            pos.Begin(positive, count, cap + 1);
            neg.Begin(negative, count, cap + 1);
            nodes.Clear(); nodeT.Clear(); nodeOf.Clear(); segFrom.Clear(); segTo.Clear(); segOf.Clear();

            for (int s = 0; s < subs; s++)
            {
                var t = source.Sub(s);
                for (int i = 0; i + 2 < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    int sa = side[a], sb = side[b], sc = side[c];
                    bool above = sa > 0 || sb > 0 || sc > 0, below = sa < 0 || sb < 0 || sc < 0;
                    if (above && below) { CutTriangle(s, a, b, c); continue; }
                    if (!above && !below)
                    {
                        // A face lying in the plane belongs to the solid behind it
                        Vector3 f = Vector3.Cross(source.verts[b] - source.verts[a], source.verts[c] - source.verts[a]);
                        above = f.x * n.x + f.y * n.y + f.z * n.z <= 0;
                    }
                    var half = above ? pos : neg;
                    half.Tri(s, half.Copy(a), half.Copy(b), half.Copy(c));
                    if (!above) continue;
                    if (sa == 0 && sb == 0) Segment(OnPlane(a), OnPlane(b));
                    if (sb == 0 && sc == 0) Segment(OnPlane(b), OnPlane(c));
                    if (sc == 0 && sa == 0) Segment(OnPlane(c), OnPlane(a));
                }
            }
            if (positive.verts.Count == 0 || negative.verts.Count == 0) return false;

            int kept = 0;
            for (int i = 0; i < segFrom.Count; i++)
                if (segFrom[i] >= 0) { segFrom[kept] = segFrom[i]; segTo[kept++] = segTo[i]; }
            segFrom.RemoveRange(kept, segFrom.Count - kept);
            segTo.RemoveRange(kept, segTo.Count - kept);

            capTris.Clear();
            Axes(n, out Vector3 u, out Vector3 v);
            CapTriangulator.Run(nodes, segFrom, segTo, u, v, size, capTris);
            CapUvs(u, v);
            pos.Cap(cap, -n, u, true);
            neg.Cap(cap, n, u, false);
            return true;
        }

        static void CutTriangle(int sub, int a, int b, int c)
        {
            int np = 0, nn = 0;
            for (int k = 0; k < 3; k++)
            {
                int i = k == 0 ? a : k == 1 ? b : c, j = k == 0 ? b : k == 1 ? c : a;
                if (side[i] >= 0) { nodeP[np] = side[i] == 0 ? OnPlane(i) : -1; polyP[np++] = pos.Copy(i); }
                if (side[i] <= 0) polyN[nn++] = neg.Copy(i);
                if (side[i] * side[j] >= 0) continue;
                int node = OnEdge(i, j, out float t);
                nodeP[np] = node; polyP[np++] = pos.Between(i, j, t, nodes[node]);
                polyN[nn++] = neg.Between(i, j, t, nodes[node]);
            }
            for (int k = 0; k < np; k++)
            {
                int m = (k + 1) % np;
                if (nodeP[k] >= 0 && nodeP[m] >= 0) Segment(nodeP[k], nodeP[m]);
            }
            pos.Poly(sub, polyP, np);
            neg.Poly(sub, polyN, nn);
        }

        static void Segment(int a, int b)
        {
            if (a == b) return;
            // Two faces of the same half meeting in the plane: not a border
            if (segOf.TryGetValue(Key(b, a), out int s)) { segFrom[s] = -1; segOf.Remove(Key(b, a)); return; }
            segOf[Key(a, b)] = segFrom.Count;
            segFrom.Add(a); segTo.Add(b);
        }

        static int OnPlane(int i)
        {
            int w = Weld(i);
            if (nodeOf.TryGetValue(Key(w, w), out int node)) return node;
            nodeOf.Add(Key(w, w), nodes.Count);
            nodes.Add(src.verts[w]); nodeT.Add(0);
            return nodes.Count - 1;
        }

        static int OnEdge(int i, int j, out float t)
        {
            int a = Weld(i), b = Weld(j);
            bool swap = a > b;
            if (swap) { int s = a; a = b; b = s; }
            if (!nodeOf.TryGetValue(Key(a, b), out int node))
            {
                node = nodes.Count;
                nodeOf.Add(Key(a, b), node);
                float f = dist[a] / (dist[a] - dist[b]);
                nodes.Add(Vector3.LerpUnclamped(src.verts[a], src.verts[b], f)); nodeT.Add(f);
            }
            t = swap ? 1 - nodeT[node] : nodeT[node];
            return node;
        }

        /// The first vertex seen at this position.
        static int Weld(int i)
        {
            if (weldOf[i] >= 0) return weldOf[i];
            Vector3 p = src.verts[i];
            int x = Cell(p.x, out int dx), y = Cell(p.y, out int dy), z = Cell(p.z, out int dz);
            // Cells are bigger than the tolerance; look next door only when close to a wall
            for (int cx = 0; cx <= (dx != 0 ? 1 : 0); cx++)
                for (int cy = 0; cy <= (dy != 0 ? 1 : 0); cy++)
                    for (int cz = 0; cz <= (dz != 0 ? 1 : 0); cz++)
                        for (int k = buckets[Bucket(x + cx * dx, y + cy * dy, z + cz * dz)]; k != 0; k = weldNext[k - 1])
                        {
                            Vector3 q = src.verts[k - 1];
                            if (Mathf.Abs(q.x - p.x) <= weldTol && Mathf.Abs(q.y - p.y) <= weldTol && Mathf.Abs(q.z - p.z) <= weldTol)
                                return weldOf[i] = k - 1;
                        }
            int h = Bucket(x, y, z);
            weldNext[i] = buckets[h]; buckets[h] = i + 1;
            return weldOf[i] = i;
        }

        static int Cell(float f, out int near)
        {
            float c = f / cellSize;
            int i = Mathf.FloorToInt(c);
            float r = c - i;
            near = r < 0.14f ? -1 : r > 0.86f ? 1 : 0;
            return i;
        }

        static int Bucket(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791);
                h ^= h >> 15; h *= 2654435761u; h ^= h >> 13;
                return (int)(h & (uint)(buckets.Length - 1));
            }
        }

        // ---------- Cap mapping ----------
        /// u along the longest direction of the cut, so a slanted cut stretches ring textures the way real ones look.
        static void Axes(Vector3 n, out Vector3 u, out Vector3 v)
        {
            u = Unit(Vector3.Cross(Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward, n), Vector3.right);
            v = Vector3.Cross(n, u);
            double w = 0, mx = 0, my = 0, xx = 0, yy = 0, xy = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < segFrom.Count; i++)
                {
                    Vector3 a = nodes[segFrom[i]], b = nodes[segTo[i]], m = (a + b) * 0.5f;
                    double l = (b - a).magnitude, x = Vector3.Dot(m, u), y = Vector3.Dot(m, v);
                    if (pass == 0) { w += l; mx += l * x; my += l * y; }
                    else { x -= mx; y -= my; xx += l * x * x; yy += l * y * y; xy += l * x * y; }
                }
                if (w <= 0) return;
                if (pass == 0) { mx /= w; my /= w; }
            }
            if (Math.Sqrt((xx - yy) * (xx - yy) + 4 * xy * xy) < 0.08 * (xx + yy)) return; // round enough
            double ang = 0.5 * Math.Atan2(2 * xy, xx - yy);
            u = Unit(u * (float)Math.Cos(ang) + v * (float)Math.Sin(ang), u);
            v = Vector3.Cross(n, u);
        }

        static void CapUvs(Vector3 u, Vector3 v)
        {
            capUvs.Clear();
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float x = Vector3.Dot(nodes[i], u), y = Vector3.Dot(nodes[i], v);
                capUvs.Add(new Vector2(x, y));
                x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x); y1 = Mathf.Max(y1, y);
            }
            float w = Mathf.Max(x1 - x0, 1e-9f), h = Mathf.Max(y1 - y0, 1e-9f);
            for (int i = 0; i < nodes.Count; i++)
                capUvs[i] = new Vector2(Mathf.Clamp01((capUvs[i].x - x0) / w), Mathf.Clamp01((capUvs[i].y - y0) / h));
        }

        // Vector3.normalized gives zero for very short vectors
        static Vector3 Unit(Vector3 v, Vector3 fallback)
        {
            float m = v.magnitude;
            return m > 1e-15f ? v / m : fallback;
        }
    }
}

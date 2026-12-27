using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Turns directed cut segments into cap triangles. The solid lies to the left of every segment, so outer
    /// contours run counter-clockwise and holes clockwise. All buffers are reused; main thread only.
    static class CapTriangulator
    {
        struct Loop { public int start, count, owner; public double area; }

        static double[] x = new double[256], y = new double[256];   // per node
        static int[] head = new int[256], balance = new int[256];   // per node
        static int[] segNext = new int[256];
        static bool[] segDone = new bool[256];
        static readonly List<int> loopNodes = new List<int>(256);
        static readonly List<Loop> loops = new List<Loop>(32), open = new List<Loop>(8);
        static readonly List<int> openNodes = new List<int>(64);
        static readonly List<int> holes = new List<int>(16);

        // The working polygon: a linked ring of corners that point at nodes
        static int[] node = new int[256], prev = new int[256], next = new int[256];
        static bool[] blunt = new bool[256];                        // reflex or flat corners, the only ones that can block an ear
        static double tol;

        /// u and v span the plane. Appends node triples to tris, counter-clockwise seen along u x v.
        public static void Run(List<Vector3> pts, List<int> from, List<int> to, Vector3 u, Vector3 v, float size, List<int> tris)
        {
            int n = pts.Count;
            if (x.Length < n)
            {
                int c = PowerOfTwo(n);
                x = new double[c]; y = new double[c]; head = new int[c]; balance = new int[c];
            }
            Vector3 o = n > 0 ? pts[0] : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pts[i] - o;
                x[i] = (double)p.x * u.x + (double)p.y * u.y + (double)p.z * u.z;
                y[i] = (double)p.x * v.x + (double)p.y * v.y + (double)p.z * v.z;
                head[i] = -1; balance[i] = 0;
            }
            tol = size * 1e-6;
            BuildLoops(from, to);
            CloseOpenChains(size);

            for (int i = 0; i < loops.Count; i++)
            {
                var l = loops[i];
                l.area = Area(l); l.owner = -1;
                loops[i] = l;
            }
            double tiny = (double)size * size * 1e-11;
            for (int i = 0; i < loops.Count; i++)
            {
                if (loops[i].area >= -tiny) continue;
                var l = loops[i];
                double best = double.MaxValue;
                for (int j = 0; j < loops.Count; j++)
                {
                    double a = loops[j].area;
                    if (a > tiny && a < best && a > -l.area * 0.999 && Contains(loops[j], l)) { best = a; l.owner = j; }
                }
                loops[i] = l;
            }
            for (int i = 0; i < loops.Count; i++)
            {
                holes.Clear();
                if (loops[i].area > tiny)
                {
                    for (int j = 0; j < loops.Count; j++) if (loops[j].area < -tiny && loops[j].owner == i) holes.Add(j);
                    Fill(i, false, tris);
                }
                // Slivers and holes without an outer contour (inside-out shells) are still closed, to stay watertight
                else if (loops[i].area >= -tiny) Fill(i, false, tris);
                else if (loops[i].owner < 0) Fill(i, true, tris);
            }
        }

        // ---------- Contours ----------
        static void BuildLoops(List<int> from, List<int> to)
        {
            loopNodes.Clear(); loops.Clear(); open.Clear(); openNodes.Clear();
            int m = from.Count;
            if (segNext.Length < m) { int c = PowerOfTwo(m); segNext = new int[c]; segDone = new bool[c]; }
            for (int s = 0; s < m; s++)
            {
                segDone[s] = false;
                segNext[s] = head[from[s]]; head[from[s]] = s;
                balance[from[s]]++; balance[to[s]]--;
            }
            // Chains of an open mesh have to be walked from their real start
            for (int s = 0; s < m; s++) if (!segDone[s] && balance[from[s]] > 0) { balance[from[s]]--; Walk(s, from, to); }
            for (int s = 0; s < m; s++) if (!segDone[s]) Walk(s, from, to);
        }

        static void Walk(int first, List<int> from, List<int> to)
        {
            int start = loopNodes.Count, seg = first;
            while (true)
            {
                segDone[seg] = true;
                loopNodes.Add(from[seg]);
                int at = to[seg];
                int pick = -1;
                double bestTurn = double.MaxValue;
                for (int s = head[at]; s >= 0; s = segNext[s])
                {
                    if (segDone[s] && s != first) continue;
                    // Where contours touch, hug the solid: take the first exit clockwise from where we came.
                    // So contours that share a point become one ring, and solids that share a point stay apart.
                    double turn = s == head[at] && segNext[s] < 0 ? 0 : ClockwiseFrom(at, from[seg], to[s]);
                    if (turn < bestTurn) { bestTurn = turn; pick = s; }
                }
                if (pick < 0)
                {
                    loopNodes.Add(at);
                    open.Add(new Loop { start = openNodes.Count, count = loopNodes.Count - start });
                    for (int i = start; i < loopNodes.Count; i++) openNodes.Add(loopNodes[i]);
                    loopNodes.RemoveRange(start, loopNodes.Count - start);
                    return;
                }
                if (pick == first) { AddLoop(start); return; }
                seg = pick;
            }
        }

        static void AddLoop(int start)
        {
            int count = loopNodes.Count - start;
            if (count < 3) { loopNodes.RemoveRange(start, count); return; }
            loops.Add(new Loop { start = start, count = count });
        }

        static double ClockwiseFrom(int at, int back, int exit)
        {
            double a = Math.Atan2(y[back] - y[at], x[back] - x[at]) - Math.Atan2(y[exit] - y[at], x[exit] - x[at]);
            if (a <= 1e-12) a += Math.PI * 2;
            return a;
        }

        /// Only for meshes that are not closed: joins chain ends that nearly meet, and closes the rest straight across.
        static void CloseOpenChains(float size)
        {
            double near = size * 1e-3; near *= near;
            for (int i = 0; i < open.Count; i++)
            {
                if (open[i].count == 0) continue;
                int start = loopNodes.Count, cur = i, origin = openNodes[open[i].start];
                while (cur >= 0)
                {
                    var c = open[cur];
                    int last = openNodes[c.start + c.count - 1];
                    for (int k = 0; k < c.count; k++) loopNodes.Add(openNodes[c.start + k]);
                    c.count = 0; open[cur] = c;
                    double best = Math.Min(near, Dist2(last, origin));
                    cur = -1;
                    for (int j = i + 1; j < open.Count; j++)
                    {
                        if (open[j].count == 0) continue;
                        double d = Dist2(last, openNodes[open[j].start]);
                        if (d < best) { best = d; cur = j; }
                    }
                }
                AddLoop(start);
            }
        }

        public static int PowerOfTwo(int n) { int c = 256; while (c < n) c <<= 1; return c; }

        static double Dist2(int a, int b) => (x[a] - x[b]) * (x[a] - x[b]) + (y[a] - y[b]) * (y[a] - y[b]);

        static double Area(Loop l)
        {
            double a = 0;
            for (int i = 0, j = l.count - 1; i < l.count; j = i++)
            {
                int p = loopNodes[l.start + j], q = loopNodes[l.start + i];
                a += x[p] * y[q] - x[q] * y[p];
            }
            return a * 0.5;
        }

        static bool Contains(Loop outer, Loop inner)
        {
            // A vote, because single corners may touch the outer contour
            int votes = 0, asked = 0, step = Math.Max(1, inner.count / 5);
            for (int k = 0; k < inner.count; k += step)
            {
                int a = loopNodes[inner.start + k], b = loopNodes[inner.start + (k + 1) % inner.count];
                double px = (x[a] + x[b]) * 0.5, py = (y[a] + y[b]) * 0.5;
                bool inside = false;
                for (int i = 0, j = outer.count - 1; i < outer.count; j = i++)
                {
                    int p = loopNodes[outer.start + i], q = loopNodes[outer.start + j];
                    if (y[p] > py != y[q] > py && px < (x[q] - x[p]) * (py - y[p]) / (y[q] - y[p]) + x[p]) inside = !inside;
                }
                asked++;
                if (inside) votes++;
            }
            return votes * 2 > asked;
        }

        // ---------- Polygon ----------
        static double Cross(int a, int b, int c) => (x[b] - x[a]) * (y[c] - y[a]) - (x[c] - x[a]) * (y[b] - y[a]);
        static bool Same(int a, int b) => x[a] == x[b] && y[a] == y[b];

        static int Append(Loop l, bool reverse, int at)
        {
            for (int k = 0; k < l.count; k++)
            {
                int i = at + k;
                node[i] = loopNodes[l.start + (reverse ? l.count - 1 - k : k)];
                prev[i] = k == 0 ? at + l.count - 1 : i - 1;
                next[i] = k == l.count - 1 ? at : i + 1;
            }
            return at + l.count;
        }

        static void Fill(int outer, bool reverse, List<int> tris)
        {
            int need = loops[outer].count;
            for (int i = 0; i < holes.Count; i++) need += loops[holes[i]].count + 2;
            if (node.Length < need)
            {
                int c = PowerOfTwo(need);
                node = new int[c]; prev = new int[c]; next = new int[c]; blunt = new bool[c];
            }
            int used = Append(loops[outer], reverse, 0), count = used;

            while (holes.Count > 0)
            {
                // Rightmost first, so a bridge rarely has to pass a hole that is not merged yet
                int bestHole = 0, bestAt = 0;
                double bestX = double.MinValue;
                for (int h = 0; h < holes.Count; h++)
                {
                    var l = loops[holes[h]];
                    for (int k = 0; k < l.count; k++)
                        if (x[loopNodes[l.start + k]] > bestX) { bestX = x[loopNodes[l.start + k]]; bestHole = h; bestAt = k; }
                }
                var hole = loops[holes[bestHole]];
                holes.RemoveAt(bestHole);
                int first = used;
                used = Append(hole, false, used);
                int m = first + bestAt, p = FindBridge(m, first);
                // p -> m -> around the hole -> copy of m -> copy of p -> on along the outer contour
                int m2 = used++, p2 = used++;
                node[m2] = node[m]; node[p2] = node[p];
                int pn = next[p], mp = prev[m];
                next[mp] = m2; prev[m2] = mp;
                next[m2] = p2; prev[p2] = m2;
                next[p2] = pn; prev[pn] = p2;
                next[p] = m; prev[m] = p;
                count += hole.count + 2;
            }
            Clip(count, reverse, tris);
        }

        static int FindBridge(int m, int ring)
        {
            int nm = node[m], fallback = 0, lastTried = -1;
            double floor = -1;
            bool haveFallback = false;
            // Nearest corner first; almost always one of the first tries is visible
            while (true)
            {
                int best = -1, i = 0;
                double bestD = double.MaxValue;
                do
                {
                    double d = Dist2(nm, node[i]);
                    if ((d > floor || (d == floor && i > lastTried)) && (d < bestD || (d == bestD && i < best))) { bestD = d; best = i; }
                    i = next[i];
                } while (i != 0);
                if (best < 0) return fallback;
                floor = bestD; lastTried = best;
                if (!haveFallback && InCone(best, nm)) { haveFallback = true; fallback = best; }
                if (Visible(m, best, ring)) return best;
            }
        }

        /// Is node q inside the interior angle at corner i? Tells apart the copies of a bridged corner.
        static bool InCone(int i, int q)
        {
            int a = node[prev[i]], b = node[i], c = node[next[i]];
            if (Same(b, q)) return true;
            return Cross(a, b, c) > 0
                ? Cross(a, b, q) > 0 && Cross(b, c, q) > 0
                : Cross(a, b, q) > 0 || Cross(b, c, q) > 0;
        }

        static bool Visible(int m, int p, int ring)
        {
            int a = node[m], b = node[p];
            if (!InCone(p, a)) return false;
            if (Same(a, b)) return true;
            if (!InCone(m, b) || Hits(a, b, 0) || Hits(a, b, ring)) return false;
            for (int h = 0; h < holes.Count; h++)
            {
                var l = loops[holes[h]];
                for (int i = 0, j = l.count - 1; i < l.count; j = i++)
                    if (Crosses(a, b, loopNodes[l.start + j], loopNodes[l.start + i])) return false;
            }
            return true;
        }

        static bool Hits(int a, int b, int start)
        {
            int i = start;
            do { if (Crosses(a, b, node[i], node[next[i]])) return true; i = next[i]; } while (i != start);
            return false;
        }

        static bool Crosses(int a, int b, int c, int d)
        {
            if (Same(a, c) || Same(a, d) || Same(b, c) || Same(b, d)) return false;
            double abc = Cross(a, b, c), abd = Cross(a, b, d), cda = Cross(c, d, a), cdb = Cross(c, d, b);
            if ((abc > 0 && abd > 0) || (abc < 0 && abd < 0) || (cda > 0 && cdb > 0) || (cda < 0 && cdb < 0)) return false;
            if (abc == 0 && abd == 0)
                return Math.Max(Math.Min(x[a], x[b]), Math.Min(x[c], x[d])) <= Math.Min(Math.Max(x[a], x[b]), Math.Max(x[c], x[d]))
                    && Math.Max(Math.Min(y[a], y[b]), Math.Min(y[c], y[d])) <= Math.Min(Math.Max(y[a], y[b]), Math.Max(y[c], y[d]));
            return true;
        }

        // ---------- Ears ----------
        static bool Blunt(int i)
        {
            int a = node[prev[i]], b = node[i], c = node[next[i]];
            return Cross(a, b, c) <= tol * Math.Sqrt(Dist2(a, c));
        }

        static void Clip(int count, bool flip, List<int> tris)
        {
            int i = 0;
            do { blunt[i] = Blunt(i); i = next[i]; } while (i != 0);
            int looked = 0, pass = 0;
            i = next[0];
            while (count > 3)
            {
                if (pass < 2 && !IsEar(i, pass))
                {
                    i = next[i];
                    if (++looked >= count) { looked = 0; if (++pass == 2) i = Sharpest(i); }
                    continue;
                }
                Emit(i, flip, tris);
                int a = prev[i], c = next[i];
                next[a] = c; prev[c] = a;
                blunt[a] = Blunt(a); blunt[c] = Blunt(c);
                count--; looked = 0; pass = 0;
                i = next[c]; // skipping a corner avoids fans of thin slivers
            }
            Emit(i, flip, tris);
        }

        static int Sharpest(int i)
        {
            int best = i, s = i;
            double bestC = double.MinValue;
            do
            {
                double c = Cross(node[prev[s]], node[s], node[next[s]]);
                if (c > bestC) { bestC = c; best = s; }
                s = next[s];
            } while (s != i);
            return best;
        }

        /// Pass 0 keeps flat corners off the new edge; pass 1 only refuses real overlaps.
        static bool IsEar(int i, int pass)
        {
            int a = node[prev[i]], b = node[i], c = node[next[i]];
            if (pass == 0 ? blunt[i] : Cross(a, b, c) < 0) return false;
            double slack = pass == 0 ? tol : -tol * 0.01;
            double sab = -slack * Math.Sqrt(Dist2(a, b)), sbc = -slack * Math.Sqrt(Dist2(b, c)), sca = -slack * Math.Sqrt(Dist2(c, a));
            for (int k = next[next[i]], end = prev[i]; k != end; k = next[k])
            {
                int q = node[k];
                if (Same(q, a)) { if (Enters(k, a, b, c)) return false; continue; }
                if (Same(q, b)) { if (Enters(k, b, c, a)) return false; continue; }
                if (Same(q, c)) { if (Enters(k, c, a, b)) return false; continue; }
                if (!blunt[k]) continue;
                if (Cross(a, b, q) < sab || Cross(b, c, q) < sbc || Cross(c, a, q) < sca) continue;
                return false;
            }
            return true;
        }

        /// Contours can touch in one point. Does the other copy of this corner lead into the angle between r and l?
        static bool Enters(int k, int at, int r, int l)
        {
            int p = node[prev[k]], n = node[next[k]];
            return Between(at, r, l, p) || Between(at, r, l, n);
        }

        static bool Between(int at, int r, int l, int q)
        {
            double d = Math.Sqrt(Dist2(at, q));
            return Cross(at, r, q) > tol * d && Cross(at, q, l) > tol * d;
        }

        static void Emit(int i, bool flip, List<int> tris)
        {
            int a = node[prev[i]], b = node[i], c = node[next[i]];
            tris.Add(a); tris.Add(flip ? c : b); tris.Add(flip ? b : c);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using Ring = Bushido.WeaponMesh.Ring;

namespace Bushido
{
    /// Turns a def and a style into geometry. The edge follows y = 0 between bladeStart and the tip,
    /// because Blade tests that straight segment.
    class WeaponShape
    {
        const int SteelM = WeaponMesh.SteelMat, Fit = WeaponMesh.FitMat, Glow = WeaponMesh.GlowMat;

        // v across the blade from edge to spine, half thickness, half thickness where the groove has ended
        static readonly Vector3[][] Profiles =
        {
            new[] { P(0, 0), P(0.62f, 1), P(1, 0.62f) },
            new[] { P(0, 0), P(0.6f, 1), P(0.69f, 0.95f), P(0.78f, 0.3f, 0.84f), P(0.9f, 0.76f), P(1, 0.62f) },
            new[] { P(0, 0), P(0.52f, 1), P(0.6f, 0.45f, 0.95f), P(0.72f, 0.45f, 0.85f), P(0.8f, 0.8f), P(1, 0.6f) },
            new[] { P(0, 0), P(0.4f, 0.8f), P(1, 1) },
            new[] { P(0, 0), P(0.08f, 0.35f), P(1, 1) },
            new[] { P(0, 0), P(0.5f, 1), P(1, 0) },
            new[] { P(0, 0), P(0.2f, 0.75f), P(0.36f, 1), P(0.5f, 0.3f, 1), P(0.64f, 1), P(0.8f, 0.75f), P(1, 0) },
            new[] { P(0, 0), P(0.36f, 1), P(0.42f, 0.4f, 1), P(0.58f, 0.4f, 1), P(0.64f, 1), P(1, 0) },
            new[] { P(0, 0), P(0.26f, 1), P(0.74f, 1), P(1, 0) },
            new[] { P(0, 0), P(0.5f, 0.85f), P(0.68f, 1), P(0.79f, 0.4f, 1), P(0.9f, 1), P(1, 0.9f) },
        };
        static Vector3 P(float v, float x, float flat = -1) => new Vector3(v, x, flat < 0 ? x : flat);
        public static float RidgeOf(WeaponProfile p) => Profiles[(int)p][1].x;

        readonly WeaponDef d;
        readonly WeaponStyle s;
        public readonly WeaponMesh m = new WeaponMesh();
        float shift, tilt;
        float gripFront, gripBack, gripFrontY;

        public WeaponShape(WeaponDef d, WeaponStyle s)
        {
            this.d = d; this.s = s;
            FitToSegment();
            BuildBlade();
            BuildHilt();
        }

        // ---------- blade ----------

        /// Tilts and shifts the curve so the edge hugs the straight test segment
        /// while the blade still leaves the hilt near the grip's axis.
        void FitToSegment()
        {
            const float reach = 0.0145f;
            float want = d.doubleEdged ? 0 : -Width(0) / 2, best = float.MaxValue, bestShift = 0, bestTilt = 0;
            for (int k = -60; k <= 60; k++)
            {
                tilt = k / 60f * 6 * Mathf.Abs(d.curvature); shift = 0;
                float lo = 1, hi = -1;
                for (int i = 0; i <= 32; i++)
                {
                    float t = i / 32f * 0.97f, y;
                    if (d.doubleEdged) y = Curve(t); else Section(t, out y, out _, out _);
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                }
                float sh, cost;
                if (hi - lo > 2 * reach) { sh = -(hi + lo) / 2; cost = 1 + hi - lo; }
                else { sh = Mathf.Clamp(want, -reach - lo, reach - hi); cost = Mathf.Abs(sh - want) + Mathf.Abs(tilt) * 0.05f; }
                if (cost < best) { best = cost; bestShift = sh; bestTilt = tilt; }
            }
            shift = bestShift; tilt = bestTilt;
        }

        float Curve(float t) => 4 * d.curvature * t * t + tilt * t + shift
            + s.waveAmp * Mathf.Sin(t * s.waveCount * Mathf.PI * 2) * Mathf.Clamp01(t * 8);

        float Width(float t)
        {
            var w = s.width;
            for (int i = 1; i < w.Length; i++)
                if (t <= w[i].x || i == w.Length - 1)
                    return Mathf.Lerp(w[i - 1].y, w[i].y, Mathf.InverseLerp(w[i - 1].x, w[i].x, t));
            return w[0].y;
        }

        /// Lower (edge) and upper outline at t, and the half thickness.
        public void Section(float t, out float lo, out float hi, out float th)
        {
            float w = Width(t), close = Mathf.Pow(Mathf.Clamp01((t - 1 + s.tipLen) / s.tipLen), s.tipPow);
            float c = Curve(t);
            lo = d.doubleEdged ? c - w / 2 : c;
            hi = lo + w;
            lo += w * close * s.tipRise;
            hi -= w * close * (1 - s.tipRise);
            th = s.thick * Mathf.Lerp(1, 0.6f, t) * (1 - close);
            if (s.teeth > 0 && t > 0.1f && t < 0.86f)
            {
                float f = (t - 0.1f) / 0.76f * s.teeth; f -= Mathf.Floor(f);
                hi += s.tooth * (f < 0.8f ? f / 0.8f : (1 - f) / 0.2f);
            }
        }

        void BuildBlade()
        {
            if (s.shards < 2) { BladePiece(0, 1, 0, 0, 0); return; }

            // A broken blade held together by light
            var core = new Vector3[9];
            for (int i = 0; i < core.Length; i++)
            {
                float t = i / 8f * 0.97f;
                Section(t, out float a, out float b, out _);
                core[i] = new Vector3(0, (a + b) / 2, Z(t));
            }
            m.Tube(core, 0.0022f, 0.0016f, 6, Glow, WeaponPaint.Accent);
            float skew0 = 0;
            for (int i = 0; i < s.shards; i++)
            {
                float skew1 = (i % 2 == 0 ? 1 : -1) * (0.016f + 0.006f * (i % 3));
                bool last = i == s.shards - 1;
                BladePiece((float)i / s.shards, last ? 1 : (i + 1f) / s.shards - 0.018f, skew0, last ? 0 : skew1, (i % 2 == 0 ? 1 : -1) * 0.0012f);
                skew0 = skew1;
            }
        }

        float Z(float t) => d.bladeStart + d.bladeLength * t;

        void BladePiece(float t0, float t1, float skew0, float skew1, float dx)
        {
            var ts = new List<float>();
            int body = s.waveCount > 0 ? 40 : Mathf.Max(3, Mathf.RoundToInt(22 * (t1 - t0)));
            float tip = 1 - s.tipLen, end = t1 >= 1 ? Mathf.Max(tip, t0) : t1;
            for (int i = 0; i <= body; i++) ts.Add(Mathf.Lerp(t0, end, (float)i / body));
            if (t1 >= 1) for (int i = 1; i <= 8; i++) ts.Add(Mathf.Lerp(end, 1, i / 8f));
            for (int i = 0; i < s.teeth; i++)
            {
                ts.Add(0.1f + 0.76f * i / s.teeth + 0.0005f);
                ts.Add(0.1f + 0.76f * (i + 0.8f) / s.teeth);
            }
            if (s.grooveEnd > t0 && s.grooveEnd < t1) { ts.Add(s.grooveEnd); ts.Add(Mathf.Min(s.grooveEnd + 0.03f, t1)); }
            ts.Sort();

            var prof = Profiles[(int)s.profile];
            int n = ts.Count, k = prof.Length;
            var pos = new Vector3[n, k]; // the +X side; the other side is its mirror
            for (int i = 0; i < n; i++)
            {
                float t = ts[i], skew = Mathf.Lerp(skew0, skew1, Mathf.InverseLerp(t0, t1, t));
                Section(t, out float lo, out float hi, out float th);
                float fade = Mathf.Clamp01((t - s.grooveEnd) / 0.03f);
                for (int j = 0; j < k; j++)
                    pos[i, j] = new Vector3(th * Mathf.Lerp(prof[j].y, prof[j].z, fade), Mathf.Lerp(lo, hi, prof[j].x),
                        Z(t) + skew * (prof[j].x - 0.5f));
            }

            m.Frame(new Vector3(dx, 0, 0), Vector3.right, Vector3.up, Vector3.forward);
            int glowStrip = s.profile == WeaponProfile.RidgeGlow || s.profile == WeaponProfile.FullerGlow ? 2 : -1;
            int split = n - 1;
            if (glowStrip >= 0) for (split = 0; split < n - 1 && ts[split] < s.grooveEnd - 1e-4f;) split++;
            for (int j = 0; j + 1 < k; j++)
            {
                if (split == n - 1 || j != glowStrip) Strip(pos, ts, prof, j, 0, n - 1, j == glowStrip ? Glow : SteelM);
                else { Strip(pos, ts, prof, j, 0, split, Glow); Strip(pos, ts, prof, j, split, n - 1, SteelM); }
            }
            if (prof[k - 1].y > 0) // flat back
            {
                var p = new Vector3[n, 2]; var uv = new Vector2[n, 2];
                for (int i = 0; i < n; i++)
                {
                    p[i, 1] = pos[i, k - 1]; p[i, 0] = Mirror(p[i, 1]);
                    uv[i, 0] = uv[i, 1] = WeaponPaint.BladeUV(ts[i], 0.97f);
                }
                m.Grid(p, uv, SteelM);
            }
            EndCap(pos, 0, k, ts[0], false);
            if (t1 < 1) EndCap(pos, n - 1, k, ts[n - 1], true);
            m.Frame();
        }

        static Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);

        void Strip(Vector3[,] pos, List<float> ts, Vector3[] prof, int j, int from, int to, int mat)
        {
            int n = to - from + 1;
            var a = new Vector3[n, 2]; var b = new Vector3[n, 2]; var ua = new Vector2[n, 2]; var ub = new Vector2[n, 2];
            for (int i = 0; i < n; i++)
            {
                int r = from + i;
                a[i, 0] = pos[r, j + 1]; a[i, 1] = pos[r, j];
                b[i, 0] = Mirror(pos[r, j]); b[i, 1] = Mirror(pos[r, j + 1]);
                ua[i, 0] = ub[i, 1] = WeaponPaint.BladeUV(ts[r], prof[j + 1].x);
                ua[i, 1] = ub[i, 0] = WeaponPaint.BladeUV(ts[r], prof[j].x);
            }
            m.Grid(a, ua, mat);
            m.Grid(b, ub, mat);
        }

        void EndCap(Vector3[,] pos, int row, int k, float t, bool front)
        {
            var loop = new List<Vector3> { pos[row, 0] };
            for (int j = 1; j < k; j++) loop.Add(Mirror(pos[row, j]));
            for (int j = pos[row, k - 1].x > 0 ? k - 1 : k - 2; j > 0; j--) loop.Add(pos[row, j]);
            m.Fan(loop, WeaponPaint.BladeUV(t, 0.5f), SteelM, front);
        }

        // ---------- hilt ----------

        /// One arc from the butt to the blade's base, passing close to the hand's origin.
        float GripY(float z)
        {
            float len = gripFront - gripBack, u = (z - gripBack) / len, u0 = gripBack / len;
            float butt = gripFrontY * (0.35f - u0 * u0) / (1 - u0 * u0);
            return butt + (gripFrontY - butt) * u * u + s.gripBend * (1 - u) * (1 - u);
        }

        void BuildHilt()
        {
            Section(0, out float lo, out float hi, out float th);
            float cy = (lo + hi) / 2, front = d.bladeStart - s.habaki;
            if (s.habaki > 0)
                m.Loft(new[] { new Ring(front - 0.002f, th + 0.0022f, (hi - lo) / 2 + 0.002f, cy), new Ring(d.bladeStart + 0.003f, th + 0.0014f, (hi - lo) / 2 + 0.0012f, cy) },
                    12, Fit, WeaponPaint.Trim, 5);

            gripFront = front; gripFrontY = cy;
            if (s.guard != WeaponGuard.None) gripFront -= BuildGuard(front, cy);
            gripBack = gripFront - s.gripLen;

            BuildGrip();
            BuildPommel();
            if (s.menuki)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = Mathf.Lerp(gripFront, gripBack, side > 0 ? 0.3f : 0.62f);
                    m.Ball(new Vector3(side * s.gripRadius.x * 0.93f, GripY(z), z), 0.0024f, 0.0042f, 0.015f, 6, 5, Fit, WeaponPaint.Trim);
                }
            if (s.tassel) BuildTassel();
        }

        void BuildGrip()
        {
            int rows = s.gripShape == WeaponGripShape.Fingers || s.grip == WeaponGrip.Ribbed ? 17 : 11;
            var r = new Ring[rows];
            for (int i = 0; i < rows; i++)
            {
                float t = (float)i / (rows - 1), z = Mathf.Lerp(gripBack, gripFront, t), k = 1, kx = 1;
                switch (s.gripShape)
                {
                    case WeaponGripShape.Waist: k = 0.88f + 0.12f * Mathf.Pow(Mathf.Abs(2 * t - 1), 1.5f); break;
                    case WeaponGripShape.Swell: k = kx = 0.8f + 0.2f * Mathf.Sin(Mathf.PI * (t * 0.9f + 0.05f)); break;
                    case WeaponGripShape.Fingers: k = 0.93f + 0.07f * Mathf.Cos(t * 4 * Mathf.PI * 2); break;
                }
                if (s.grip == WeaponGrip.Ribbed) k = kx = 0.88f + 0.12f * Mathf.Abs(Mathf.Sin(t * 4 * Mathf.PI));
                r[i] = new Ring(z, s.gripRadius.x * kx, s.gripRadius.y * k, GripY(z));
            }
            m.Loft(r, 12, Fit, -1, s.grip == WeaponGrip.Diamond || s.grip == WeaponGrip.Scales ? 2.6f : 2);

            if (s.grip == WeaponGrip.Diamond || s.grip == WeaponGrip.Leather) // collar at the mouth of the grip
                m.Loft(new[] { Around(gripFront - 0.011f, 1.05f), Around(gripFront - 0.009f, 1.1f), Around(gripFront, 1.1f) }, 12, Fit, WeaponPaint.Metal, 2.6f);
        }

        Ring Around(float z, float k) => new Ring(z, s.gripRadius.x * k, s.gripRadius.y * k, GripY(z));

        void BuildPommel()
        {
            float z = gripBack, y = GripY(gripBack), rx = s.gripRadius.x, ry = s.gripRadius.y;
            switch (s.pommel)
            {
                case WeaponPommel.Cap:
                    m.Loft(new[] { new Ring(z - 0.007f, rx * 0.6f, ry * 0.65f, y), new Ring(z - 0.005f, rx * 0.95f, ry * 0.95f, y), new Ring(z, rx * 1.1f, ry * 1.08f, y), Around(z + 0.012f, 1.07f) },
                        12, Fit, WeaponPaint.Metal, 2.6f);
                    break;
                case WeaponPommel.Wheel:
                    m.Frame(new Vector3(0, y, z - 0.02f), Vector3.up, Vector3.forward, Vector3.right);
                    m.Loft(new[] { new Ring(-0.011f, 0.014f, 0.014f), new Ring(-0.007f, 0.024f, 0.024f), new Ring(0.007f, 0.024f, 0.024f), new Ring(0.011f, 0.014f, 0.014f) }, 20, Fit, WeaponPaint.Metal);
                    m.Frame();
                    break;
                case WeaponPommel.Ring:
                {
                    float r = Mathf.Max(0.0135f, ry);
                    m.Tube(Circle(new Vector3(0, y, z - r - 0.001f), r, Vector3.up, Vector3.forward, 18), 0.0032f, 0.0032f, 7, Fit, WeaponPaint.Metal, true);
                    break;
                }
                case WeaponPommel.Ball:
                    m.Ball(new Vector3(0, y, z - 0.017f), 0.02f, 0.021f, 0.02f, 14, 8, Fit, WeaponPaint.Metal);
                    m.Ball(new Vector3(0, y, z - 0.038f), 0.005f, 0.005f, 0.005f, 8, 4, Fit, WeaponPaint.Trim);
                    break;
                case WeaponPommel.Urn:
                    m.Loft(new[] { new Ring(z - 0.046f, 0.003f, 0.003f, y), new Ring(z - 0.042f, 0.006f, 0.006f, y), new Ring(z - 0.036f, 0.006f, 0.006f, y), new Ring(z - 0.026f, 0.0145f, 0.0145f, y), new Ring(z - 0.014f, 0.0145f, 0.0145f, y), new Ring(z, 0.008f, 0.008f, y) },
                        12, Fit, WeaponPaint.Metal);
                    break;
                case WeaponPommel.Hook: // the curled end of a sabre grip
                    m.Ball(new Vector3(0, y - 0.006f, z - 0.002f), rx * 1.15f, ry * 1.35f, 0.015f, 12, 7, Fit, WeaponPaint.Metal);
                    m.Ball(new Vector3(0, y - 0.024f, z + 0.001f), rx * 0.7f, 0.009f, 0.009f, 10, 5, Fit, WeaponPaint.Trim);
                    break;
                case WeaponPommel.Spike:
                    m.Loft(new[] { new Ring(z - 0.05f, 0, 0, y), new Ring(z - 0.012f, rx * 0.8f, ry * 0.7f, y), new Ring(z + 0.004f, rx * 1.15f, ry * 1.12f, y) }, 6, Fit, WeaponPaint.Metal);
                    break;
            }
        }

        void BuildTassel()
        {
            float z = gripBack - (s.pommel == WeaponPommel.Ring ? 0.03f : s.pommel == WeaponPommel.Ball ? 0.036f : 0.005f), y = GripY(gripBack);
            m.Tube(new[] { new Vector3(0, y, z + 0.002f), new Vector3(0, y - 0.004f, z - 0.02f), new Vector3(0, y - 0.018f, z - 0.034f), new Vector3(0, y - 0.045f, z - 0.04f) }, 0.0016f, 0.0016f, 6, Fit, WeaponPaint.Accent);
            // It hangs, so its axis runs along -Y
            m.Frame(new Vector3(0, y - 0.045f, z - 0.04f), Vector3.right, Vector3.forward, Vector3.down);
            m.Ball(Vector3.zero, 0.0055f, 0.0055f, 0.0055f, 8, 5, Fit, WeaponPaint.Trim);
            m.Loft(new[] { new Ring(0.003f, 0.003f, 0.003f), new Ring(0.012f, 0.006f, 0.006f), new Ring(0.075f, 0.0085f, 0.0085f) }, 8, Fit, WeaponPaint.Accent);
            m.Frame();
        }

        static Vector3[] Circle(Vector3 c, float r, Vector3 u, Vector3 v, int n)
        {
            var p = new Vector3[n];
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; p[i] = c + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r; }
            return p;
        }

        static Vector2[] Outline(int n, float rx, float ry, System.Func<float, float> k, float square = 2)
        {
            var o = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float f = (float)i / n;
                Vector2 q = WeaponMesh.Dir(f, square) * k(f);
                o[i] = new Vector2(q.x * rx, q.y * ry);
            }
            return o;
        }
        static Vector2[] Oval(int n, float rx, float ry, float square = 2) => Outline(n, rx, ry, f => 1, square);

        static Vector2[] Scale(Vector2[] o, float k)
        {
            var r = new Vector2[o.Length];
            for (int i = 0; i < r.Length; i++) r[i] = o[i] * k;
            return r;
        }

        /// Builds the guard behind z and returns how much of the hilt's length it takes.
        float BuildGuard(float z, float cy)
        {
            const float t = 0.005f;
            const int metal = WeaponPaint.Metal, trim = WeaponPaint.Trim;
            float R = s.guardSize, back = z - t, used = t;
            m.Frame(new Vector3(0, cy, 0), Vector3.right, Vector3.up, Vector3.forward);
            switch (s.guard)
            {
                case WeaponGuard.Round: Tsuba(Oval(32, R * 0.95f, R), true); break;
                case WeaponGuard.Mokko:
                    Tsuba(Outline(40, R * 0.95f, R, f =>
                    {
                        float q = Mathf.Abs(f * 4 - Mathf.Round(f * 4)); // four lobes, pinched on the axes
                        return 1 - 0.2f * Mathf.Exp(-q * q * 60);
                    }), true);
                    break;
                case WeaponGuard.Square: Tsuba(Oval(32, R * 0.9f, R * 0.9f, 7), true); break;
                case WeaponGuard.Hex: Tsuba(Oval(6, R, R * 1.08f), false); break;
                case WeaponGuard.Openwork: // blossom cut-out
                {
                    var o = Outline(40, R, R, f => 0.9f + 0.1f * Mathf.Abs(Mathf.Sin(f * 5 * Mathf.PI)));
                    m.Plate(o, Scale(o, 0.8f), back, z, Fit, metal);
                    Spokes(5, R * 0.84f, 0.0055f, metal);
                    Hub(R * 0.52f, trim);
                    break;
                }
                case WeaponGuard.Wheel:
                {
                    var o = Oval(32, R, R);
                    m.Plate(o, Scale(o, 0.84f), back, z, Fit, trim);
                    Spokes(8, R * 0.9f, 0.003f, metal);
                    Hub(R * 0.52f, metal);
                    break;
                }
                case WeaponGuard.Sun:
                {
                    m.Plate(Outline(32, R, R, f => (Mathf.RoundToInt(f * 32) & 1) == 0 ? 1.12f : 0.8f), null, back, z, Fit, metal, false);
                    var ring = Oval(24, R * 0.7f, R * 0.7f);
                    m.Plate(ring, Scale(ring, 0.86f), back - 0.0008f, z + 0.0008f, Glow, WeaponPaint.Accent);
                    break;
                }
                case WeaponGuard.Moon:
                {
                    // The hole is pushed sideways: thick on one side, a thread on the other
                    const int n = 32;
                    var o = Oval(n, R, R); var hole = new Vector2[n];
                    float off = R * 0.2f, r = R * 0.76f;
                    for (int j = 0; j < n; j++)
                    {
                        Vector2 q = o[j] / R;
                        float b = q.x * off;
                        hole[j] = q * (b + Mathf.Sqrt(b * b + r * r - off * off));
                    }
                    m.Plate(o, hole, back, z, Fit, metal);
                    Hub(R * 0.54f, metal);
                    Spokes(2, R * 0.88f, 0.004f, metal);
                    var ring = Oval(24, R * 0.56f, R * 0.66f);
                    m.Plate(ring, Scale(ring, 0.84f), back - 0.0008f, z + 0.0008f, Glow, WeaponPaint.Accent);
                    break;
                }
                case WeaponGuard.Cross:
                    used = 0.012f;
                    Quillons(R, 0.012f, 0.0062f, 0.0045f);
                    m.Loft(new[] { new Ring(z - 0.013f, 0.0105f, 0.018f), new Ring(z + 0.001f, 0.0095f, 0.021f) }, 12, Fit, metal, 5);
                    break;
                case WeaponGuard.Rapier:
                {
                    used = 0.014f;
                    // A hollow shell open toward the hand: in along the inside, back along the outside
                    m.Loft(new[] { new Ring(z - 0.004f, 0.009f, 0.009f), new Ring(z - 0.009f, R * 0.62f, R * 0.62f), new Ring(z - 0.02f, R * 0.9f, R * 0.9f), new Ring(z - 0.031f, R * 0.96f, R * 0.96f),
                        new Ring(z - 0.031f, R, R), new Ring(z - 0.018f, R * 0.95f, R * 0.95f), new Ring(z - 0.005f, R * 0.68f, R * 0.68f), new Ring(z + 0.003f, 0.009f, 0.009f) }, 20, Fit, metal);
                    Quillons(R * 1.9f, -0.006f, 0.004f, 0.003f);
                    float end = z - used - s.gripLen;
                    m.Tube(new[] { new Vector3(0, -R * 0.95f, z - 0.026f), new Vector3(0, -R * 1.12f, z - 0.05f), new Vector3(0, -R * 1.02f, Mathf.Lerp(z, end, 0.65f)), new Vector3(0, -R * 0.6f, end + 0.004f), new Vector3(0, -0.008f, end - 0.012f) }, 0.0032f, 0.0026f, 6, Fit, trim);
                    break;
                }
                case WeaponGuard.Wings:
                {
                    used = 0.014f;
                    var o = new[] { V(-0.35f, -0.62f), V(-0.8f, -0.35f), V(-1, 0.55f), V(-0.72f, 0.62f), V(-0.4f, 0.3f), V(0, 0.42f), V(0.4f, 0.3f), V(0.72f, 0.62f), V(1, 0.55f), V(0.8f, -0.35f), V(0.35f, -0.62f) };
                    m.Frame(new Vector3(0, cy, z - 0.007f), Vector3.up, Vector3.forward, Vector3.right);
                    m.Plate(o, null, -0.0085f, 0.0085f, Fit, metal, false);
                    m.Plate(Scale(o, 0.7f), null, -0.0098f, 0.0098f, Fit, trim, false);
                    break;
                }
                case WeaponGuard.Dish:
                    used = 0.006f;
                    m.Loft(new[] { new Ring(z - 0.012f, R * 0.97f, R * 0.97f), new Ring(z - 0.010f, R, R), new Ring(z - 0.004f, R * 0.88f, R * 0.88f), new Ring(z + 0.001f, 0.014f, 0.022f) }, 24, Fit, metal);
                    break;
                case WeaponGuard.Block:
                    used = 0.022f;
                    m.Loft(new[] { new Ring(z - 0.024f, R * 0.5f, R * 0.72f), new Ring(z - 0.018f, R * 0.68f, R * 0.96f), new Ring(z - 0.006f, R * 0.7f, R), new Ring(z, R * 0.6f, R * 0.9f) }, 18, Fit, metal, 2.5f);
                    m.Loft(new[] { new Ring(z - 0.001f, R * 0.52f, R * 0.8f), new Ring(z + 0.0015f, R * 0.52f, R * 0.8f) }, 18, Fit, trim, 2.5f);
                    break;
                case WeaponGuard.Horns: // two horns sweeping forward along the blade
                    used = 0.016f;
                    for (int side = -1; side <= 1; side += 2)
                        m.Tube(new[] { new Vector3(0, side * 0.01f, z - 0.008f), new Vector3(0, side * R * 0.6f, z - 0.012f), new Vector3(0, side * R, z), new Vector3(0, side * R * 1.12f, z + 0.026f), new Vector3(0, side * R * 0.98f, z + 0.055f) }, 0.0085f, 0.0008f, 8, Fit, metal);
                    m.Loft(new[] { new Ring(z - 0.017f, 0.015f, 0.024f), new Ring(z - 0.008f, 0.017f, 0.028f), new Ring(z + 0.002f, 0.012f, 0.026f) }, 14, Fit, trim, 4);
                    break;
            }
            m.Frame();
            return used;

            Vector2 V(float a, float b) => new Vector2(a * R, b * 0.02f - 0.002f);

            void Tsuba(Vector2[] o, bool smooth)
            {
                m.Plate(Scale(o, 0.9f), null, back + 0.0006f, z - 0.0006f, Fit, metal, smooth);
                m.Plate(o, Scale(o, 0.88f), back - 0.0006f, z + 0.0006f, Fit, trim, smooth);
            }
            void Hub(float r, int sw) => m.Plate(Oval(20, r * 0.8f, r), null, back - 0.0005f, z + 0.0005f, Fit, sw);
            void Spokes(int n, float r, float w, int sw)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector2 q = WeaponMesh.Dir((float)i / n) * r;
                    m.Tube(new[] { new Vector3(0, 0, z - t / 2), new Vector3(q.x, q.y, z - t / 2) }, w / 2, w / 2, 6, Fit, sw);
                }
            }
            void Quillons(float len, float sweep, float r0, float r1)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Tube(new[] { new Vector3(0, 0, z - 0.006f), new Vector3(0, side * len * 0.5f, z - 0.006f + sweep * 0.25f), new Vector3(0, side * len, z - 0.006f + sweep) }, r0, r1, 8, Fit, metal);
                    m.Ball(new Vector3(0, side * len, z - 0.006f + sweep), r1 * 1.6f, r1 * 1.6f, r1 * 1.6f, 8, 5, Fit, trim);
                }
            }
        }
    }
}

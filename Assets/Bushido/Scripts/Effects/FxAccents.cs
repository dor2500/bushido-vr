using UnityEngine;

namespace Bushido
{
    /// Drawn accents: slash lines, speed lines, impact stars, rings and ink bursts. They run on real time, so slow motion does not stretch them.
    internal sealed class FxAccents
    {
        enum Kind { None, Slash, Lines, Impact, Ring, Burst }
        struct Fx { public Kind kind; public Vector3 pos, dir; public float radius, age, life, alpha; public int row, row2, seed; }

        const int Max = 24;
        readonly Fx[] list = new Fx[Max];
        int next;

        void Add(Kind k, Vector3 pos, Vector3 dir, float radius, float life, float alpha, int row, int row2)
        {
            ref var f = ref list[next]; next = (next + 1) % Max;
            f.kind = k; f.pos = pos; f.dir = dir; f.radius = radius; f.life = life; f.alpha = alpha; f.row = row; f.row2 = row2;
            f.age = 0; f.seed = FxRand.Seed;
        }

        public void Slash(Vector3 pos, Vector3 along, float halfLength, float life, int core, int glow) => Add(Kind.Slash, pos, along, halfLength, life, 1, core, glow);
        public void SpeedLines(Vector3 pos, float radius, float life, float alpha, int row) => Add(Kind.Lines, pos, Vector3.zero, radius, life, alpha, row, row);
        public void Impact(Vector3 pos, float radius, float life, int ink, int light) => Add(Kind.Impact, pos, Vector3.zero, radius, life, 0.8f, ink, light);
        public void Ring(Vector3 pos, float radius, float life, float alpha, int row) => Add(Kind.Ring, pos, Vector3.zero, radius, life, alpha, row, row);
        public void Burst(Vector3 pos, Vector3 along, float radius, float life, int row) => Add(Kind.Burst, pos, along, radius, life, 0.9f, row, row);

        public void Clear() { for (int i = 0; i < Max; i++) list[i].kind = Kind.None; }

        public void Update(float realDt)
        {
            for (int i = 0; i < Max; i++)
                if (list[i].kind != Kind.None && (list[i].age += realDt) >= list[i].life) list[i].kind = Kind.None;
        }

        public void Draw(FxBatch g)
        {
            // Stars go first: they are the backdrop for everything else
            for (int i = 0; i < Max; i++) if (list[i].kind == Kind.Impact) DrawImpact(g, ref list[i]);
            for (int i = 0; i < Max; i++)
                switch (list[i].kind)
                {
                    case Kind.Burst: DrawBurst(g, ref list[i]); break;
                    case Kind.Lines: DrawLines(g, ref list[i]); break;
                    case Kind.Ring: DrawRing(g, ref list[i]); break;
                }
            for (int i = 0; i < Max; i++) if (list[i].kind == Kind.Slash) DrawSlash(g, ref list[i]);
        }

        static void Basis(FxBatch g, Vector3 pos, out Vector3 right, out Vector3 up, out Vector3 toEye)
        {
            toEye = (g.Eye - pos).normalized;
            right = Vector3.Cross(Vector3.up, toEye);
            right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
            up = Vector3.Cross(toEye, right);
        }

        static float Out(float t) { t = 1 - Mathf.Clamp01(t); return 1 - t * t * t; }

        static void DrawSlash(FxBatch g, ref Fx f)
        {
            const int N = 12;
            if (!g.Room((N + 1) * 6, N * 24)) return;
            float k = f.age / f.life, reach = Out(f.age / 0.06f);
            // Runs out thin along the cut, opens, then closes while it fades
            float open = Mathf.Clamp01(f.age / 0.09f) * (1 - k) * (1 - k) + 0.12f * (1 - k);
            float width = f.radius * 0.055f * open, alpha = Mathf.Clamp01(1.6f * (1 - k));
            Vector3 side = Vector3.Cross(f.dir, g.Eye - f.pos).normalized;
            int p0 = 0;
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N, lens = Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 0.998f + 0.001f)));
                Vector3 p = f.pos + f.dir * (f.radius * (-1 + 2 * reach * u));
                Vector3 w = side * (width * lens), h = w * 3.2f;
                int v = g.V(p - h, FxPalette.UV(f.row2, 0));
                g.V(p, FxPalette.UV(f.row2, 0.55f * alpha)); g.V(p + h, FxPalette.UV(f.row2, 0));
                Vector2 core = FxPalette.UV(f.row, alpha);
                g.V(p - w, core); g.V(p, core); g.V(p + w, core);
                if (i > 0)
                {
                    g.FaceQuad(p0, v, v + 1, p0 + 1); g.FaceQuad(p0 + 1, v + 1, v + 2, p0 + 2);
                }
                p0 = v;
            }
            // The core is indexed after the glow so it blends on top
            int b = p0 - N * 6;
            for (int i = 0; i < N; i++, b += 6)
            {
                g.FaceQuad(b + 3, b + 9, b + 10, b + 4); g.FaceQuad(b + 4, b + 10, b + 11, b + 5);
            }
        }

        static void DrawLines(FxBatch g, ref Fx f)
        {
            const int N = 28;
            if (!g.Room(N * 3, N * 3)) return;
            Basis(g, f.pos, out var r, out var u, out _);
            float k = f.age / f.life, a = f.alpha * (1 - k) * Mathf.Sqrt(1 - k);
            for (int i = 0; i < N; i++)
            {
                float h = FxRand.Hash(f.seed, i), ang = (i + h) * (Mathf.PI * 2 / N);
                Vector3 d = r * Mathf.Cos(ang) + u * Mathf.Sin(ang), s = u * Mathf.Cos(ang) - r * Mathf.Sin(ang);
                float inner = f.radius * (1.35f + 0.6f * h + 0.7f * k), outer = f.radius * (2.5f + 1.3f * FxRand.Hash(f.seed, i + 50));
                float w = f.radius * (0.02f + 0.05f * FxRand.Hash(f.seed, i + 90)) * (1 - 0.6f * k);
                int v = g.V(f.pos + d * inner, FxPalette.UV(f.row, a));
                g.V(f.pos + d * outer + s * w, FxPalette.UV(f.row, a * 0.6f)); g.V(f.pos + d * outer - s * w, FxPalette.UV(f.row, a * 0.6f));
                g.Face(v, v + 1, v + 2);
            }
        }

        static void DrawImpact(FxBatch g, ref Fx f)
        {
            Basis(g, f.pos, out var r, out var u, out var eye);
            float fade = Mathf.Clamp01((f.life - f.age) / (f.life * 0.4f));
            // Behind the target, so the pieces read as a silhouette against it
            Star(g, f.pos - eye * (f.radius * 0.8f), r, u, f.radius * 1.35f, f.row, f.alpha * fade, f.seed);
            Star(g, f.pos - eye * (f.radius * 0.78f), r, u, f.radius * 0.95f, f.row2, f.alpha * 0.85f * fade, f.seed + 7);
        }

        static void Star(FxBatch g, Vector3 p, Vector3 r, Vector3 u, float radius, int row, float alpha, int seed)
        {
            const int N = 32;
            if (!g.Room(N + 1, N * 3)) return;
            Vector2 uv = FxPalette.UV(row, alpha);
            int c = g.V(p, uv);
            for (int i = 0; i < N; i++)
            {
                float ang = i * (Mathf.PI * 2 / N);
                float len = radius * ((i & 1) == 0 ? 0.75f + 0.5f * FxRand.Hash(seed, i) : 0.5f + 0.1f * FxRand.Hash(seed, i));
                g.V(p + r * (Mathf.Cos(ang) * len) + u * (Mathf.Sin(ang) * len), uv);
            }
            for (int i = 0; i < N; i++) g.Face(c, c + 1 + i, c + 1 + (i + 1) % N);
        }

        static void DrawRing(FxBatch g, ref Fx f)
        {
            const int N = 30;
            if (!g.Room((N + 1) * 2, N * 6)) return;
            Basis(g, f.pos, out var r, out var u, out _);
            float k = f.age / f.life, outer = f.radius * (0.25f + 0.75f * Out(k)), thick = f.radius * 0.16f * (1 - k);
            int p = 0;
            for (int i = 0; i <= N; i++)
            {
                float ang = i * (Mathf.PI * 2 / N), h = FxRand.Hash(f.seed, i % N);
                Vector3 d = r * Mathf.Cos(ang) + u * Mathf.Sin(ang);
                Vector2 uv = FxPalette.UV(f.row, f.alpha * (1 - k) * (0.6f + 0.4f * h));
                int v = g.V(f.pos + d * outer, uv);
                g.V(f.pos + d * (outer - thick * (0.4f + 0.9f * h)), uv);
                if (i > 0) g.FaceQuad(p, v, v + 1, p + 1);
                p = v;
            }
        }

        static void DrawBurst(FxBatch g, ref Fx f)
        {
            Basis(g, f.pos, out var r, out var u, out var eye);
            float k = f.age / f.life, s = f.radius * (0.35f + 0.65f * Out(k * 1.6f)), a = f.alpha * Mathf.Clamp01(1.7f * (1 - k));
            Vector3 x = Vector3.ProjectOnPlane(f.dir, eye);
            x = x.sqrMagnitude > 0.01f ? x.normalized : r;
            Vector3 y = Vector3.Cross(eye, x);
            FxParticles.Blot(g, f.pos, x * (s * 1.35f), y * (s * 0.8f), f.row, a, f.seed, 0.6f);
            for (int i = 0; i < 4; i++) // satellites thrown along the stroke
            {
                float h = FxRand.Hash(f.seed, i + 70), q = FxRand.Hash(f.seed, i + 80) * 2 - 1;
                FxParticles.Blot(g, f.pos + x * (s * (1.2f + 1.1f * h)) + y * (s * q), x * (s * 0.3f * h), y * (s * 0.16f), f.row, a, f.seed + i + 1, 0.5f);
            }
        }

        /// Dim red ink creeping in at the edge of vision, darker on the side the blow came from. One slow pulse, never a flash.
        public static void HurtRing(FxBatch g, Transform head, float innerDegrees, Vector3 from, int row, float strength, int seed)
        {
            const int N = 40; const float dist = 0.55f;
            if (strength <= 0.01f || !g.Room((N + 1) * 3, N * 12)) return;
            Vector3 c = head.position + head.forward * dist, r = head.right, u = head.up;
            Vector3 d = from - head.position;
            Vector2 side = new Vector2(Vector3.Dot(d, r), Vector3.Dot(d, u));
            side = side.magnitude > 0.05f ? side.normalized : Vector2.zero;
            int p = 0;
            for (int i = 0; i <= N; i++)
            {
                float ang = i * (Mathf.PI * 2 / N), h = FxRand.Hash(seed, i % N);
                Vector3 dir = r * Mathf.Cos(ang) + u * Mathf.Sin(ang);
                float inner = dist * Mathf.Tan((innerDegrees - 5 * h) * Mathf.Deg2Rad), outer = dist * Mathf.Tan((innerDegrees + 14) * Mathf.Deg2Rad);
                float bias = 0.7f + 0.3f * (side.x * Mathf.Cos(ang) + side.y * Mathf.Sin(ang));
                float a = 0.42f * strength * bias;
                int v = g.V(c + dir * inner, FxPalette.UV(row, 0));
                g.V(c + dir * outer, FxPalette.UV(row, a)); g.V(c + dir * (outer * 2.2f), FxPalette.UV(row, a));
                if (i > 0) { g.FaceQuad(p, v, v + 1, p + 1); g.FaceQuad(p + 1, v + 1, v + 2, p + 2); }
                p = v;
            }
        }
    }
}

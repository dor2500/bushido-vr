using UnityEngine;

namespace Bushido
{
    internal enum BitShape { Straw, Chip, Shard, Scrap }

    /// Solid bits, liquid drops, sparks and the puddles they leave. Fixed rings: the oldest entry is overwritten.
    internal sealed class FxParticles
    {
        struct Bit { public BitShape shape; public Vector3 pos, vel, axis, size; public Quaternion rot; public float spin, age, life; public int row; public bool rested; }
        struct Drop { public Vector3 pos, vel; public float size, age, life, alpha, stain; public int row; public bool spark; }
        struct Stain { public Vector3 pos, along; public float radius, age, life, alpha; public int row, seed; }

        const int MaxBits = 320, MaxDrops = 256, MaxStains = 40, Rim = 13;
        const float Gravity = 9.8f, Floor = 0.008f;
        readonly Bit[] bits = new Bit[MaxBits];
        readonly Drop[] drops = new Drop[MaxDrops];
        readonly Stain[] stains = new Stain[MaxStains];
        int nextBit, nextDrop, nextStain;

        // Unit shapes as flat-shaded triangles
        static readonly Vector3[][] shapePos = new Vector3[4][], shapeNrm = new Vector3[4][];

        static FxParticles()
        {
            const float h = 0.866f;
            Vector3 a = new Vector3(0, 1, 0), b = new Vector3(h, -0.5f, 0), c = new Vector3(-h, -0.5f, 0), z = new Vector3(0, 0, 1);
            Make(BitShape.Straw, a - z, a + z, b + z, a - z, b + z, b - z, b - z, b + z, c + z, b - z, c + z, c - z, c - z, c + z, a + z, c - z, a + z, a - z);
            Vector3 p = new Vector3(0, 0, 1.2f), q = new Vector3(-0.9f, -0.4f, -0.8f), r = new Vector3(0.8f, -0.5f, -0.6f), s = new Vector3(0.1f, 0.9f, -0.5f);
            Make(BitShape.Chip, p, q, r, p, r, s, p, s, q, q, s, r);
            Vector3 d = new Vector3(0, 0, 1.2f), e = new Vector3(0.7f, 0, -0.6f), f = new Vector3(-0.8f, 0, -0.4f);
            Make(BitShape.Shard, d, e, f, d, f, e);
            // Creased down the middle so paper catches the light as it tumbles
            Vector3 m = new Vector3(0, 0.35f, 1), n = new Vector3(0, 0.35f, -1), k = new Vector3(1, 0, 0.9f), l = new Vector3(1, 0, -0.8f), u = new Vector3(-0.9f, 0, 1), v = new Vector3(-1, 0, -0.9f);
            Make(BitShape.Scrap, m, k, l, m, l, n, m, n, v, m, v, u, m, l, k, m, n, l, m, v, n, m, u, v);
        }

        static void Make(BitShape s, params Vector3[] v)
        {
            var n = new Vector3[v.Length];
            bool solid = s == BitShape.Straw || s == BitShape.Chip;
            for (int i = 0; i < v.Length; i += 3)
            {
                Vector3 x = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]).normalized;
                // Closed shapes are centred on the origin: make sure every face looks outward
                if (solid && Vector3.Dot(x, v[i] + v[i + 1] + v[i + 2]) < 0) { (v[i + 1], v[i + 2]) = (v[i + 2], v[i + 1]); x = -x; }
                n[i] = n[i + 1] = n[i + 2] = x;
            }
            shapePos[(int)s] = v; shapeNrm[(int)s] = n;
        }

        public void Throw(BitShape shape, Vector3 pos, Vector3 vel, Vector3 size, int row, float life)
        {
            ref var b = ref bits[nextBit]; nextBit = (nextBit + 1) % MaxBits;
            b.shape = shape; b.pos = pos; b.vel = vel; b.size = size; b.row = row; b.life = life; b.age = 0; b.rested = false;
            b.axis = (FxRand.Ball + new Vector3(0, 0.01f, 0)).normalized;
            b.rot = Quaternion.AngleAxis(FxRand.Value * 360, b.axis);
            b.spin = FxRand.Range(200, 900) * (FxRand.Value < 0.5f ? -1 : 1);
        }

        public void Splash(Vector3 pos, Vector3 vel, float size, int row, float alpha, float stain)
        {
            ref var d = ref drops[nextDrop]; nextDrop = (nextDrop + 1) % MaxDrops;
            d.pos = pos; d.vel = vel; d.size = size; d.row = row; d.alpha = alpha; d.stain = stain; d.age = 0; d.life = 1.6f; d.spark = false;
        }

        public void Spark(Vector3 pos, Vector3 vel, float size, int row, float life)
        {
            ref var d = ref drops[nextDrop]; nextDrop = (nextDrop + 1) % MaxDrops;
            d.pos = pos; d.vel = vel; d.size = size; d.row = row; d.alpha = 1; d.stain = 0; d.age = 0; d.life = life; d.spark = true;
        }

        public void Puddle(Vector3 pos, Vector3 along, float radius, int row, float alpha, float life)
        {
            // Drops that land in a wet spot of the same colour feed it instead of stacking layers of overdraw
            for (int i = 0; i < MaxStains; i++)
            {
                ref var o = ref stains[i];
                if (o.life <= 0 || o.row != row) continue;
                float dx = o.pos.x - pos.x, dz = o.pos.z - pos.z;
                if (dx * dx + dz * dz > o.radius * o.radius) continue;
                o.radius = Mathf.Min(o.radius + radius * 0.12f, 0.2f); o.age = Mathf.Min(o.age, 0.3f);
                return;
            }
            ref var s = ref stains[nextStain];
            along.y = 0;
            // A height per slot keeps overlapping stains from fighting
            s.pos = new Vector3(pos.x, Floor + nextStain * 0.0001f, pos.z);
            s.along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.forward;
            s.radius = radius; s.row = row; s.alpha = alpha; s.life = life; s.age = 0; s.seed = FxRand.Seed;
            nextStain = (nextStain + 1) % MaxStains;
        }

        public void Clear()
        {
            for (int i = 0; i < MaxBits; i++) bits[i].life = 0;
            for (int i = 0; i < MaxDrops; i++) drops[i].life = 0;
            for (int i = 0; i < MaxStains; i++) stains[i].life = 0;
        }

        public void Update(float dt)
        {
            if (dt <= 0) return;
            for (int i = 0; i < MaxBits; i++)
            {
                ref var b = ref bits[i];
                if (b.life <= 0) continue;
                if ((b.age += dt) >= b.life) { b.life = 0; continue; }
                if (b.rested) continue;
                bool light = b.shape == BitShape.Scrap;
                float drag = light ? 3.2f : b.shape == BitShape.Straw ? 1.4f : 0.4f;
                b.vel.y -= Gravity * (light ? 0.3f : 1) * dt;
                b.vel /= 1 + drag * dt;
                if (light) b.vel += new Vector3(Mathf.Sin(b.age * 7 + i), 0, Mathf.Cos(b.age * 6 + i)) * (1.4f * dt); // flutter
                b.pos += b.vel * dt;
                b.rot = Quaternion.AngleAxis(b.spin * dt * (light ? 0.5f : 1), b.axis) * b.rot;
                if (b.pos.y < Floor && b.vel.y < 0)
                {
                    b.pos.y = Floor;
                    if (b.vel.y < -0.8f && !light) { b.vel = new Vector3(b.vel.x * 0.5f, -b.vel.y * 0.3f, b.vel.z * 0.5f); b.spin *= 0.5f; }
                    else b.rested = true;
                }
            }
            for (int i = 0; i < MaxDrops; i++)
            {
                ref var d = ref drops[i];
                if (d.life <= 0) continue;
                if ((d.age += dt) >= d.life) { d.life = 0; continue; }
                d.vel.y -= Gravity * (d.spark ? 0.6f : 1) * dt;
                if (d.spark) d.vel /= 1 + 3.5f * dt;
                d.pos += d.vel * dt;
                if (d.pos.y > Floor) continue;
                if (d.stain > 0) Puddle(d.pos, d.vel, d.stain, d.row, d.alpha, 7);
                d.life = 0;
            }
            for (int i = 0; i < MaxStains; i++)
            {
                ref var s = ref stains[i];
                if (s.life > 0 && (s.age += dt) >= s.life) s.life = 0;
            }
        }

        public void DrawSolid(FxBatch g)
        {
            for (int i = 0; i < MaxBits; i++)
            {
                ref var b = ref bits[i];
                if (b.life <= 0) continue;
                var v = shapePos[(int)b.shape]; var n = shapeNrm[(int)b.shape];
                if (!g.Room(v.Length, v.Length)) return;
                float s = Mathf.Clamp01((b.life - b.age) * 4); // shrink away, no transparency needed
                Vector3 x = b.rot * Vector3.right, y = b.rot * Vector3.up, z = b.rot * Vector3.forward;
                Vector3 sx = x * (b.size.x * s), sy = y * (b.size.y * s), sz = z * (b.size.z * s);
                Vector2 uv = FxPalette.UV(b.row, 1);
                for (int k = 0; k < v.Length; k += 3)
                {
                    Vector3 m = n[k], normal = x * m.x + y * m.y + z * m.z;
                    int first = g.V(b.pos + sx * v[k].x + sy * v[k].y + sz * v[k].z, normal, uv);
                    g.V(b.pos + sx * v[k + 1].x + sy * v[k + 1].y + sz * v[k + 1].z, normal, uv);
                    g.V(b.pos + sx * v[k + 2].x + sy * v[k + 2].y + sz * v[k + 2].z, normal, uv);
                    g.Tri(first, first + 1, first + 2);
                }
            }
        }

        public void DrawStains(FxBatch g)
        {
            for (int i = 0; i < MaxStains; i++)
            {
                ref var s = ref stains[i];
                if (s.life <= 0) continue;
                float grow = 1 - Mathf.Exp(-s.age * 14), fade = Mathf.Clamp01((s.life - s.age) / 2);
                Blot(g, s.pos, s.along * (s.radius * 1.25f * grow), Vector3.Cross(Vector3.up, s.along) * (s.radius * grow), s.row, s.alpha * fade, s.seed, 0.45f);
            }
        }

        /// A brush dab: uneven rim with a few long bristle flicks.
        public static void Blot(FxBatch g, Vector3 p, Vector3 x, Vector3 y, int row, float alpha, int seed, float rough)
        {
            if (alpha <= 0.01f || !g.Room(Rim + 1, Rim * 3)) return;
            Vector2 uv = FxPalette.UV(row, alpha);
            int c = g.V(p, uv), first = 0, last = 0;
            for (int k = 0; k < Rim; k++)
            {
                float a = (k + 0.5f * FxRand.Hash(seed, k)) * (Mathf.PI * 2 / Rim), h = FxRand.Hash(seed, k + 40);
                float r = 1 - rough * h + (h > 0.8f ? rough * 1.6f : 0);
                int v = g.V(p + x * (Mathf.Cos(a) * r) + y * (Mathf.Sin(a) * r), uv);
                if (k == 0) first = v; else g.Face(c, last, v);
                last = v;
            }
            g.Face(c, last, first);
        }

        public void DrawDrops(FxBatch g)
        {
            for (int i = 0; i < MaxDrops; i++)
            {
                ref var d = ref drops[i];
                if (d.life <= 0) continue;
                if (!g.Room(4, 6)) return;
                float speed = d.vel.magnitude;
                Vector3 dir = speed > 0.05f ? d.vel / speed : Vector3.down;
                Vector3 side = Vector3.Cross(dir, g.Eye - d.pos);
                float m = side.magnitude;
                if (m < 1e-4f) continue;
                float left = 1 - d.age / d.life;
                float w = d.spark ? d.size * left : d.size, tail = d.spark ? d.size + speed * 0.03f * left : d.size * 1.2f + speed * 0.014f;
                side *= w / m;
                Vector2 uv = FxPalette.UV(d.row, d.alpha), thin = d.spark ? FxPalette.UV(d.row, 0) : uv;
                int a = g.V(d.pos - dir * tail, thin), b = g.V(d.pos + side, uv), c = g.V(d.pos + dir * w, uv), e = g.V(d.pos - side, uv);
                g.FaceQuad(a, b, c, e);
            }
        }
    }
}

using UnityEngine;

namespace Bushido
{
    internal enum Attack { Overhead, SlashR, SlashL, SideR, SideL, Rising, Thrust }
    internal enum Guard { None, High, Low, Left, Right }

    /// Everything the solver needs, in the opponent's own space (metres at scale 1, +Z toward the player).
    internal struct EnemyPose
    {
        public Vector3 pelvis;       // x, height, z
        public Vector3 body;         // lean forward, chest yaw, side roll, degrees
        public float hipYaw, nod;
        public Vector3 grip, dir, edge; // sword: leading hand, blade direction, where the edge faces
        public Vector3 free;         // the other hand when it is off the hilt
        public Vector2 footL, footR; // x, z

        public EnemyPose(Vector3 pelvis, Vector3 body, float hipYaw, float nod, Vector3 grip, Vector3 dir, Vector3 edge, Vector3 free, Vector2 footL, Vector2 footR)
        {
            this.pelvis = pelvis; this.body = body; this.hipYaw = hipYaw; this.nod = nod;
            this.grip = grip; this.dir = dir.normalized; this.edge = edge; this.free = free; this.footL = footL; this.footR = footR;
        }
    }

    /// Critically damped, stable at any step: fast arrivals that settle into held poses.
    internal struct Spring
    {
        public Vector3 x, v;
        public Spring(Vector3 at) { x = at; v = Vector3.zero; }
        public Vector3 Step(Vector3 target, float smooth, float dt)
        {
            float w = 2 / Mathf.Max(smooth, 0.001f), e = Mathf.Exp(-w * dt);
            Vector3 d = x - target, k = (v + d * w) * dt;
            v = (v - k * w) * e;
            x = target + (d + k) * e;
            return x;
        }
    }

    /// The same spring on a rotation, so a blade always turns through an arc and never through zero length.
    internal struct Turn
    {
        public Quaternion q;
        public Vector3 v; // degrees per second

        public Turn(Vector3 dir, Vector3 edge) { q = Of(dir, edge); v = Vector3.zero; }
        public static Quaternion Of(Vector3 dir, Vector3 edge) => Quaternion.LookRotation(dir, Geo.Across(-edge, dir));

        public static Vector3 Between(Quaternion from, Quaternion to)
        {
            (to * Quaternion.Inverse(from)).ToAngleAxis(out float a, out Vector3 axis);
            if (a > 180) a -= 360;
            return Mathf.Abs(a) < 0.001f ? Vector3.zero : axis * a;
        }

        public void Step(Quaternion target, float smooth, float dt)
        {
            var off = new Spring { x = Between(target, q), v = v };
            off.Step(Vector3.zero, smooth, dt);
            v = off.v;
            q = Quaternion.AngleAxis(off.x.magnitude, off.x) * target;
        }
    }

    internal static class Poses
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 F(float x, float z) => new Vector2(x, z);

        // Heights of the pelvis are offsets from the design's stance
        public static readonly EnemyPose Ready = new EnemyPose(V(0, 0, 0), V(5, -18, 0), -28, 0, V(0.05f, 1.02f, 0.36f), V(-0.10f, 0.50f, 0.86f), V(0, -1, 0.4f), V(-0.22f, 0.98f, 0.10f), F(-0.13f, -0.24f), F(0.12f, 0.20f));

        static readonly EnemyPose[] guards =
        {
            Ready,
            new EnemyPose(V(0, -0.03f, 0.02f), V(0, -8, 0), -18, -4, V(0.27f, 1.70f, 0.24f), V(-1, 0.10f, 0.18f), V(0, 1, 0.3f), V(-0.10f, 1.45f, 0.34f), F(-0.17f, -0.20f), F(0.15f, 0.16f)),
            new EnemyPose(V(0, -0.09f, 0.02f), V(13, -10, 0), -20, -8, V(0.25f, 0.98f, 0.34f), V(-0.92f, -0.30f, 0.28f), V(0, -1, 0.4f), V(-0.20f, 0.90f, 0.22f), F(-0.19f, -0.24f), F(0.17f, 0.20f)),
            new EnemyPose(V(0.03f, -0.04f, 0), V(4, -34, 2), -30, 0, V(-0.25f, 1.06f, 0.30f), V(-0.10f, 1, 0.06f), V(-1, 0, 0.35f), V(-0.12f, 1.20f, 0.22f), F(-0.16f, -0.22f), F(0.13f, 0.20f)),
            new EnemyPose(V(-0.03f, -0.04f, 0), V(4, 24, -2), 14, 0, V(0.29f, 1.06f, 0.30f), V(0.10f, 1, 0.06f), V(1, 0, 0.35f), V(-0.16f, 1.12f, 0.24f), F(-0.14f, 0.18f), F(0.16f, -0.22f)),
        };

        static readonly EnemyPose[] windups =
        {
            // Overhead: sword drawn behind the head
            new EnemyPose(V(0, 0.02f, -0.05f), V(-9, 0, 0), -12, 4, V(0.03f, 1.76f, 0.03f), V(0.06f, 0.42f, -0.90f), V(0, 1, 0.3f), V(-0.18f, 1.40f, 0.25f), F(-0.12f, -0.26f), F(0.11f, 0.16f)),
            // From the right shoulder
            new EnemyPose(V(0.02f, -0.02f, -0.06f), V(-3, 34, -5), 22, 2, V(0.29f, 1.47f, 0.05f), V(0.42f, 0.86f, -0.32f), V(0.2f, 0.4f, 0.9f), V(-0.22f, 1.20f, 0.26f), F(-0.14f, 0.18f), F(0.15f, -0.26f)),
            // From the left shoulder
            new EnemyPose(V(-0.02f, -0.02f, -0.06f), V(-2, -50, 5), -30, 2, V(-0.20f, 1.48f, 0.12f), V(-0.60f, 0.72f, -0.36f), V(-0.2f, 0.4f, 0.9f), V(-0.26f, 1.06f, 0.10f), F(-0.15f, -0.26f), F(0.13f, 0.18f)),
            // Level, right to left
            new EnemyPose(V(0.04f, -0.08f, -0.06f), V(6, 52, -3), 30, -2, V(0.36f, 1.16f, 0.02f), V(0.78f, 0.10f, -0.62f), V(1, 0, 0.6f), V(-0.18f, 1.18f, 0.30f), F(-0.17f, 0.20f), F(0.17f, -0.28f)),
            // Level, left to right
            new EnemyPose(V(-0.04f, -0.08f, -0.06f), V(6, -62, 3), -38, -2, V(-0.24f, 1.16f, 0.12f), V(-0.84f, 0.12f, -0.52f), V(-1, 0, 0.6f), V(-0.28f, 0.98f, 0.04f), F(-0.17f, -0.28f), F(0.17f, 0.20f)),
            // Rising from low right
            new EnemyPose(V(0.03f, -0.15f, -0.04f), V(20, 40, -6), 24, -12, V(0.31f, 0.80f, 0.06f), V(0.55f, -0.42f, -0.70f), V(0.4f, -0.8f, 0.3f), V(-0.20f, 1.08f, 0.26f), F(-0.18f, 0.24f), F(0.18f, -0.30f)),
            // Thrust: drawn back along the hip, blade already on the line
            new EnemyPose(V(0.02f, -0.10f, -0.10f), V(3, 58, 0), 40, 0, V(0.27f, 1.20f, -0.10f), V(-0.20f, 0.10f, 0.97f), V(1, 0, 0), V(-0.06f, 1.26f, 0.44f), F(-0.14f, 0.28f), F(0.17f, -0.30f)),
        };

        /// Body only; the sword follows its own arc during the strike.
        static readonly EnemyPose[] follows =
        {
            Follow(V(0, -0.12f, 0.06f), V(19, -10, 0), -14, F(-0.14f, -0.32f), F(0.12f, 0.30f)),
            Follow(V(0, -0.11f, 0.06f), V(16, -42, 5), -30, F(-0.15f, -0.32f), F(0.13f, 0.30f)),
            Follow(V(0, -0.11f, 0.06f), V(16, 40, -5), 26, F(-0.13f, 0.30f), F(0.15f, -0.32f)),
            Follow(V(0, -0.12f, 0.05f), V(9, -50, 3), -34, F(-0.17f, -0.30f), F(0.15f, 0.30f)),
            Follow(V(0, -0.12f, 0.05f), V(9, 48, -3), 30, F(-0.15f, 0.30f), F(0.17f, -0.30f)),
            Follow(V(0, -0.02f, 0.05f), V(-4, -34, 5), -26, F(-0.14f, -0.30f), F(0.13f, 0.26f)),
            Follow(V(0, -0.15f, 0.10f), V(12, -46, 0), -36, F(-0.15f, -0.42f), F(0.12f, 0.36f)),
        };

        static EnemyPose Follow(Vector3 pelvis, Vector3 body, float hip, Vector2 l, Vector2 r)
            => new EnemyPose(pelvis, body, hip, 0, V(0.05f, 1.0f, 0.36f), Vector3.forward, Vector3.down, V(-0.32f, 1.02f, -0.12f), l, r);

        public static readonly EnemyPose Stagger = new EnemyPose(V(0, -0.10f, -0.12f), V(-17, 36, -9), 18, 10, V(0.42f, 1.52f, -0.06f), V(0.72f, 0.48f, -0.50f), V(0, 1, 0), V(-0.44f, 1.20f, 0.12f), F(-0.17f, 0.18f), F(0.17f, -0.36f));
        public static readonly EnemyPose Hurt = new EnemyPose(V(-0.02f, -0.16f, -0.10f), V(24, -14, 9), -10, -14, V(0.32f, 0.86f, 0.20f), V(0.38f, -0.62f, 0.68f), V(0, -1, 0), V(0.10f, 1.02f, 0.18f), F(-0.18f, 0.16f), F(0.16f, -0.32f));
        public static readonly EnemyPose Kneel = new EnemyPose(V(0, -0.40f, -0.04f), V(20, -8, 4), -8, -10, V(0.24f, 0.78f, 0.34f), V(0.10f, -0.62f, 0.76f), V(0, -1, 0), V(-0.18f, 0.62f, 0.26f), F(-0.14f, 0.24f), F(0.15f, -0.34f));
        /// Held just before the body comes apart.
        public static readonly EnemyPose Death = new EnemyPose(V(0, -0.14f, -0.03f), V(-10, 16, -6), 8, 14, V(0.36f, 0.92f, 0.16f), V(0.52f, -0.50f, 0.66f), V(0, -1, 0), V(-0.38f, 0.94f, 0.12f), F(-0.17f, 0.12f), F(0.17f, -0.22f));
        /// Boss between phases: sword planted low, chest open.
        public static readonly EnemyPose Rise = new EnemyPose(V(0, 0.02f, 0), V(-6, 22, 0), 14, 6, V(0.46f, 1.24f, 0.14f), V(0.80f, 0.42f, 0.40f), V(0, -1, 0), V(-0.44f, 1.10f, 0.20f), F(-0.22f, 0.08f), F(0.22f, -0.12f));

        public static EnemyPose Of(Guard g) => guards[(int)g];
        public static EnemyPose Windup(Attack a) => windups[(int)a];
        public static EnemyPose Through(Attack a) => follows[(int)a];
    }

    internal static class Geo
    {
        /// Two-bone IK. Returns the middle joint; `end` is moved inside the reach.
        public static Vector3 Joint(Vector3 a, ref Vector3 end, float l1, float l2, Vector3 pole)
        {
            Vector3 d = end - a;
            float len = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 0.02f, (l1 + l2) * 0.998f);
            d = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            end = a + d * len;
            float along = (l1 * l1 - l2 * l2 + len * len) / (2 * len), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - along * along));
            return a + d * along + Across(pole, d) * h;
        }

        /// The part of v at right angles to the unit vector d, normalised.
        public static Vector3 Across(Vector3 v, Vector3 d)
        {
            Vector3 p = v - d * Vector3.Dot(v, d);
            if (p.sqrMagnitude < 1e-6f) p = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right);
            return p.normalized;
        }

        public static Quaternion Limb(Vector3 from, Vector3 to, Vector3 front)
        {
            Vector3 d = (to - from).normalized;
            return Quaternion.LookRotation(Across(front, d), -d);
        }

        /// Shortest distance between two segments; `at` is the point on the first one.
        public static float SegSeg(Vector3 p, Vector3 p2, Vector3 q, Vector3 q2, out Vector3 at)
        {
            Vector3 d1 = p2 - p, d2 = q2 - q, r = p - q;
            float a = Mathf.Max(d1.sqrMagnitude, 1e-9f), e = Mathf.Max(d2.sqrMagnitude, 1e-9f), f = Vector3.Dot(d2, r);
            float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), den = a * e - b * b;
            float s = den > 1e-9f ? Mathf.Clamp01((b * f - c * e) / den) : 0;
            float t = (b * s + f) / e;
            if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); }
            else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); }
            at = p + d1 * s;
            return (at - (q + d2 * t)).magnitude;
        }
    }
}

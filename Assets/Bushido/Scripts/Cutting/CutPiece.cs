using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// One half of a cut target. A small rigid body of its own: convex hull colliders would cost milliseconds to
    /// cook at the moment of the cut, and all a piece ever meets is the floor.
    class CutPiece
    {
        const float Gravity = 9.8f, Bounce = 0.25f, Friction = 0.55f, FadeTime = 0.35f;

        public GameObject go;
        public Mesh mesh;
        public Cuttable cut;            // null when it cannot be cut again
        public bool fixedBase;          // the half that stays on its stand
        public bool unscaled;           // menu fruit fall while the game is paused
        public float age, restTime = 3, maxTime = 9;
        public Vector3 velocity, spin;  // m/s at the centre of mass, rad/s world
        public bool Fading => fade > 0;

        Transform tr;
        Vector3 com, comLocal, scale;   // comLocal is unscaled mesh space
        Quaternion rot;
        Vector3 invInertia;             // per unit of mass, local axes
        readonly Vector3[] feet = new Vector3[Directions.Length]; // outermost corners, scaled, from the centre of mass
        float fade, stillFor, restedFor;
        bool asleep;

        // Something under the target, such as a post: a disc that holds pieces until they slide off
        Vector3 support; float supportRadius;

        // A falling trunk hinges on its stump first
        bool hinged; Vector3 pivot, axis, arm; float angle, turn; Quaternion rot0;

        static readonly Vector3[] Directions = MakeDirections();
        static Vector3[] MakeDirections()
        {
            var l = new List<Vector3>();
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                if (x != 0 || y != 0 || z != 0) l.Add(new Vector3(x, y, z).normalized);
            return l.ToArray();
        }

        public Vector3 Com => com;
        public Quaternion Rotation => rot;
        public bool Falling => !fixedBase && !asleep;

        public void Init(GameObject go, SliceBuffers shape, Vector3 centroid)
        {
            this.go = go; tr = go.transform;
            comLocal = centroid; scale = tr.localScale; rot = tr.rotation;
            com = tr.TransformPoint(centroid);
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < shape.verts.Count; i++)
            {
                Vector3 p = Vector3.Scale(shape.verts[i] - centroid, scale);
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                for (int d = 0; d < Directions.Length; d++)
                    if (Vector3.Dot(p, Directions[d]) > Vector3.Dot(feet[d], Directions[d])) feet[d] = p;
            }
            Vector3 s = Vector3.Max(hi - lo, Vector3.one * 0.01f);
            invInertia = new Vector3(12 / (s.y * s.y + s.z * s.z), 12 / (s.x * s.x + s.z * s.z), 12 / (s.x * s.x + s.y * s.y));
        }

        public void RestOn(Vector3 top, float radius) { support = top; supportRadius = radius; }

        /// Tips over around a point on the stump. dir is horizontal.
        public void Topple(Vector3 at, Vector3 dir, float push)
        {
            hinged = true; pivot = at; arm = com - at; rot0 = rot;
            axis = Vector3.Cross(Vector3.up, dir).normalized;
            angle = 0; turn = push;
        }

        public void Retire() { if (fade <= 0) fade = 1e-4f; if (cut != null) cut.enabled = false; }

        /// False once the piece is gone.
        public bool Step(float dt)
        {
            if (dt <= 0) return true;
            age += dt;
            if (fade > 0)
            {
                fade += dt / FadeTime;
                if (fade >= 1) return false;
            }
            else if (asleep && (restedFor += dt) > restTime || age > maxTime) Retire();

            if (!Falling) { if (fade > 0) Place(); return true; }

            // Another system may have pushed a piece that is still a target
            if (cut != null && cut.enabled) velocity = cut.velocity;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.012f), 1, 6);
            float h = Mathf.Min(dt, 0.1f) / n;
            for (int i = 0; i < n && !asleep; i++) if (hinged) Hinge(h); else Move(h);
            if (cut != null)
            {
                cut.velocity = velocity;
                if (asleep) cut.enabled = false;
            }
            Place();
            return true;
        }

        void Place()
        {
            float k = fade > 0 ? Mathf.Clamp01(1 - fade) : 1;
            tr.localScale = scale * k;
            tr.SetPositionAndRotation(com - rot * Vector3.Scale(comLocal, scale * k), rot);
        }

        void Hinge(float h)
        {
            Vector3 r = com - pivot;
            float pull = Vector3.Dot(Vector3.Cross(r, Vector3.down * Gravity), axis) / Mathf.Max(r.sqrMagnitude * 1.33f, 1e-3f);
            turn += Mathf.Max(pull, 0.5f) * h;
            angle += turn * h;
            var q = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, axis);
            rot = q * rot0;
            com = pivot + q * arm;
            spin = axis * turn;
            velocity = Vector3.Cross(spin, com - pivot);
            bool down = false;
            for (int i = 0; i < feet.Length && !down; i++) down = com.y + (rot * feet[i]).y < 0.01f;
            if (angle > 1.25f || down) hinged = false;
        }

        void Move(float h)
        {
            velocity.y -= Gravity * h;
            velocity *= 1 - 0.15f * h;
            spin = Vector3.ClampMagnitude(spin, 25) * (1 - 0.4f * h);
            com += velocity * h;
            float w = spin.magnitude;
            if (w > 1e-4f) rot = Quaternion.AngleAxis(w * h * Mathf.Rad2Deg, spin / w) * rot;

            float deepest = 0;
            bool touching = false;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < feet.Length; i++)
                {
                    Vector3 r = rot * feet[i];
                    float depth = Floor(com + r) - (com.y + r.y);
                    if (depth < 0) continue;
                    touching = true;
                    deepest = Mathf.Max(deepest, depth);
                    Vector3 v = velocity + Vector3.Cross(spin, r);
                    if (v.y >= 0) continue;
                    float hit = -(1 + (v.y < -0.6f ? Bounce : 0)) * v.y / Response(r, Vector3.up);
                    Push(r, Vector3.up * hit);
                    v = velocity + Vector3.Cross(spin, r); v.y = 0;
                    float slide = v.magnitude;
                    if (slide < 1e-4f) continue;
                    Vector3 back = v / -slide;
                    Push(r, back * Mathf.Min(slide / Response(r, back), hit * Friction));
                }
            if (!touching) { stillFor = 0; return; }
            com.y += deepest * 0.5f;
            spin *= 1 - 2.5f * h;
            stillFor = velocity.sqrMagnitude < 0.02f && spin.sqrMagnitude < 0.25f ? stillFor + h : 0;
            if (stillFor > 0.25f) { asleep = true; velocity = spin = Vector3.zero; }
        }

        float Floor(Vector3 p)
        {
            if (supportRadius <= 0 || p.y < support.y - 0.04f) return 0;
            float dx = p.x - support.x, dz = p.z - support.z;
            return dx * dx + dz * dz < supportRadius * supportRadius ? support.y : 0;
        }

        Vector3 Turn(Vector3 torque) => rot * Vector3.Scale(Quaternion.Inverse(rot) * torque, invInertia);
        float Response(Vector3 r, Vector3 n) => 1 + Vector3.Dot(Vector3.Cross(Turn(Vector3.Cross(r, n)), r), n);
        void Push(Vector3 r, Vector3 impulse) { velocity += impulse; spin += Turn(Vector3.Cross(r, impulse)); }
    }
}

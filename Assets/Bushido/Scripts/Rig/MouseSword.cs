using UnityEngine;
using UnityEngine.InputSystem;

namespace Bushido
{
    /// The mouse player's arm. Works in the eye's space: +Z into the screen, metres.
    /// Points on screen are measured in screen heights from the centre.
    class MouseSword
    {
        enum Phase { Ready, Poised, Stroke }

        const float HalfFovTan = 0.57735f; // tan(30), for the 60 degree view
        const float Reach = 0.9f;          // the cutting point travels on a sphere of this radius around the eye
        const float DragStart = 0.012f;

        public Pose Pose { get; private set; }
        /// True while the blade should touch things.
        public bool Live { get; private set; }

        Phase phase;
        Vector2 cursor, lastCursor, idle, idleVel;
        Vector2 aim, start, cut, cutVel;
        bool released, launching;
        float theta;               // direction of the stroke on screen, radians
        float reach, guard, rest, strokeTime;
        float wheel, wheelSmooth;

        public void Reset()
        {
            phase = Phase.Ready;
            cutVel = idleVel = Vector2.zero;
            reach = guard = wheel = wheelSmooth = 0;
            Live = false;
        }

        public void Tick(float dt, WeaponDef def, int side, bool focused)
        {
            bool down = false, block = false;
            var mouse = Mouse.current;
            lastCursor = cursor;
            if (mouse != null && focused && Screen.height > 0)
            {
                float h = Screen.height, halfW = 0.5f * Screen.width / h;
                Vector2 m = mouse.position.ReadValue();
                cursor = new Vector2(Mathf.Clamp(m.x / h - halfW, -halfW, halfW), Mathf.Clamp(m.y / h - 0.5f, -0.5f, 0.5f));
                down = mouse.leftButton.isPressed;
                block = mouse.rightButton.isPressed;
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 10f) s /= 120f; // Windows notches, if the project keeps platform ranges
                wheel = Mathf.Clamp(wheel + Mathf.Clamp(s, -3f, 3f) * 10f, -70f, 70f);
            }

            float mass = def != null ? def.mass : 1f;
            float quick = Mathf.Lerp(1.2f, 0.75f, Mathf.InverseLerp(0.2f, 2.5f, mass));
            Spring(ref idle, ref idleVel, cursor, 20f * quick, 0.75f, dt);
            wheelSmooth = Mathf.Lerp(wheelSmooth, wheel, 1f - Mathf.Exp(-dt * 14f));

            launching = false;
            if (block) phase = Phase.Ready;
            else Swing(dt, down, quick);

            bool cutting = phase != Phase.Ready;
            // Out in two or three frames so a flick loses nothing, back unhurried
            reach = Mathf.MoveTowards(reach, cutting ? 1 : 0, dt / (cutting ? 0.035f : 0.24f));
            guard = Mathf.MoveTowards(guard, block ? 1 : 0, dt / (block ? 0.07f : cutting ? 0.035f : 0.16f));
            Live = guard >= 1f || (phase == Phase.Stroke && !launching);

            Pose p = ReadyPose(side);
            if (reach > 0) p = Mix(p, CutPose(def, side), Mathf.SmoothStep(0, 1, reach));
            if (guard > 0) p = Mix(p, GuardPose(def, side), Mathf.SmoothStep(0, 1, guard));
            Pose = p;
        }

        // Poised: the blade waits, extended, where the drag began. Stroke: it chases the cursor.
        // The chase starts late but covers the whole drag, so even a flick shorter than the wind-up cuts its full length.
        void Swing(float dt, bool down, float quick)
        {
            if (phase == Phase.Ready || (released && down))
            {
                if (!down) return;
                start = lastCursor; // the button lands a little after the hand has started moving
                if (reach <= 0) cut = start;
                cutVel = Vector2.zero;
                released = false;
                phase = Phase.Poised;
            }

            if (down) aim = cursor;
            else if (!released)
            {
                released = true;
                Vector2 through = phase == Phase.Poised ? (aim - start) * 0.25f : cutVel * 0.06f;
                if (phase == Phase.Poised || cutVel.sqrMagnitude > 0.25f) aim += Vector2.ClampMagnitude(through, 0.12f);
            }

            if (phase == Phase.Poised)
            {
                Vector2 drag = aim - start;
                if (drag.sqrMagnitude > 1e-5f) TurnEdge(drag, dt);
                cut = Vector2.Lerp(cut, start, 1f - Mathf.Exp(-dt * 60f));
                if (drag.sqrMagnitude < DragStart * DragStart) { if (released) phase = Phase.Ready; return; }
                if (reach < 1f || guard > 0f || (cut - start).sqrMagnitude > 0.02f * 0.02f) return;
                theta = Mathf.Atan2(drag.y, drag.x);
                rest = strokeTime = 0;
                phase = Phase.Stroke;
                launching = true; // the wrist snaps into line on this frame, which must not count as a swing
                return;
            }

            Spring(ref cut, ref cutVel, aim, 42f * quick, 0.85f, dt);
            Vector2 lead = cutVel + (aim - cut) * 12f; // looks ahead, so the wrist turns before a zigzag reverses
            if (lead.sqrMagnitude > 0.04f) TurnEdge(lead, dt);

            bool there = (aim - cut).sqrMagnitude < 0.008f * 0.008f && cutVel.sqrMagnitude < 0.04f;
            rest = there ? rest + dt : 0;
            strokeTime = released ? strokeTime + dt : 0;
            if (released) { if (rest > 0 || strokeTime > 0.35f) phase = Phase.Ready; }
            else if (rest > 0.1f) { phase = Phase.Poised; start = aim; }
        }

        void TurnEdge(Vector2 dir, float dt)
        {
            float to = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            theta = Mathf.LerpAngle(theta * Mathf.Rad2Deg, to, 1f - Mathf.Exp(-dt * 45f)) * Mathf.Deg2Rad;
        }

        // Substeps keep a stiff spring stable at low frame rates
        static void Spring(ref Vector2 x, ref Vector2 v, Vector2 target, float omega, float damping, float dt)
        {
            int n = Mathf.CeilToInt(dt * 240f);
            if (n == 0) return;
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                v += (omega * omega * (target - x) - 2f * damping * omega * v) * h;
                x += v * h;
            }
        }

        static Vector3 Ray(Vector2 p) => new Vector3(p.x * 2f * HalfFovTan, p.y * 2f * HalfFovTan, 1f).normalized;

        static Pose Mix(Pose a, Pose b, float t) =>
            new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));

        static Quaternion Aim(Vector3 blade, Vector3 edge) =>
            Quaternion.LookRotation(blade, -Vector3.ProjectOnPlane(edge, blade));

        Pose CutPose(WeaponDef def, int side)
        {
            float sweet = def != null ? def.bladeStart + def.bladeLength * 0.7f : 0.5f;
            Vector3 point = Ray(cut) * Reach;
            Vector3 dir = (Ray(cut + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * 0.01f) * Reach - point).normalized;

            // The arm turns about a point below the eye. Pulling that point toward the plane through the eye and
            // the drag makes the cut in the world match the line the player drew.
            var pivot = new Vector3(side * 0.14f, -0.42f, 0.02f);
            Vector3 n = Vector3.Cross(point, dir).normalized;
            pivot -= n * (Vector3.Dot(n, pivot) * 0.75f);

            Vector3 arm = point - pivot;
            float length = arm.magnitude;
            Vector3 blade = arm / length;
            return new Pose(pivot + blade * Mathf.Clamp(length - sweet, 0.16f, 0.72f), Aim(blade, dir));
        }

        Pose ReadyPose(int side)
        {
            Vector3 r = Ray(idle);
            var hand = new Vector3(side * 0.16f + r.x * 0.32f, -0.3f + r.y * 0.22f + Mathf.Sin(Time.unscaledTime * 1.6f) * 0.004f, 0.48f);
            // The tip trails behind the hand: this is where the weight shows
            var blade = new Vector3(r.x * 0.5f - side * 0.25f - Mathf.Clamp(idleVel.x * 0.12f, -0.6f, 0.6f), 1f,
                                    0.45f - Mathf.Clamp(idleVel.y * 0.08f, -0.35f, 0.35f));
            blade = Quaternion.Euler(0, 0, wheelSmooth * side) * blade.normalized;
            return new Pose(hand, Aim(blade, Vector3.forward));
        }

        Pose GuardPose(WeaponDef def, int side)
        {
            float middle = def != null ? def.bladeStart + def.bladeLength * 0.5f : 0.4f;
            float a = (25f + wheelSmooth) * Mathf.Deg2Rad;
            Vector3 blade = new Vector3(-side * Mathf.Cos(a), Mathf.Sin(a), 0.15f).normalized;
            return new Pose(Ray(idle) * 0.52f - blade * middle, Aim(blade, Vector3.forward));
        }

        /// A small ink ring with a vermilion dot. The hotspot is the centre, (16, 16).
        public static Texture2D BuildCursor()
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "RigCursor", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float r = new Vector2(x - 15.5f, y - 15.5f).magnitude;
                    Color c = r < 3f ? new Color(0.85f, 0.2f, 0.13f)
                        : Mathf.Abs(r - 10f) < 1.2f ? new Color(0.95f, 0.9f, 0.8f) : new Color(0.05f, 0.05f, 0.08f);
                    c.a = Mathf.Max(Mathf.Clamp01(4.5f - r), Mathf.Clamp01(3f - Mathf.Abs(r - 10f)));
                    px[y * 32 + x] = c;
                }
            t.SetPixels32(px);
            t.Apply(false, false);
            return t;
        }
    }
}

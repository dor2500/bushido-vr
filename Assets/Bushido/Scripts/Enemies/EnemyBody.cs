using UnityEngine;

namespace Bushido
{
    internal class Part
    {
        public Seg seg;
        public GameObject go;
        public Transform tr;
        public Cuttable cut;       // null for feet, sword and tail
        public bool loose;         // no longer driven by the pose
        public Vector3 pos, last, vel, spin;
        public Quaternion rot;
        public float age, wait, life, low;

        public bool Held => go != null && !loose;
    }

    /// Turns a pose into world transforms: springs, planted feet, sword-led arms. Loose parts fall and dissolve.
    internal class EnemyBody
    {
        struct Foot { public Vector3 pos, from, to; public float yaw, yawFrom, yawTo, t, dur; public bool stepping; }

        public readonly Part[] parts = new Part[(int)Seg.Count];
        public readonly float scale;
        public Vector3 root;            // on the floor
        public float yaw;               // degrees
        public Vector3 velocity;        // of the root, for foot placement and trailing cloth
        public float grow = 1;
        public bool leftHanded;         // the leading arm is gone, the other one took over
        public Vector3 swordBase, swordTip, swordGrip, swordDir;
        public Vector3 head;
        public bool swordArc;           // strike in progress: use arcGrip, arcDir, arcEdge as they are
        public Vector3 arcGrip, arcDir, arcEdge;
        public float clock, sway = 1;

        readonly Foe foe;
        readonly FoeDef def;
        bool applied;
        readonly float floor;
        Spring pelvis, torso, extra, grip, free, footL, footR, tail;
        Turn blade;
        readonly Foot[] feet = new Foot[2];
        Quaternion Face => Quaternion.Euler(0, yaw, 0);

        public EnemyBody(Transform parent, Foe foe, FoeDef def, Vector3 at, float yaw)
        {
            this.foe = foe; this.def = def; scale = def.scale; floor = at.y;
            root = at; this.yaw = yaw;
            Material body = EnemyAtlas.Body, inside = EnemyAtlas.Inside;
            for (int i = 0; i < parts.Length; i++)
            {
                var s = (Seg)i;
                Mesh mesh = EnemyModel.Get(foe, s);
                if (mesh == null) continue;
                var go = new GameObject(s.ToString());
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = body;
                r.shadowCastingMode = s == Seg.Torso || s == Seg.Pelvis || s == Seg.Hat || s == Seg.Head || s == Seg.ShinL || s == Seg.ShinR || s == Seg.Sword
                    ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                var p = parts[i] = new Part { seg = s, go = go, tr = go.transform, rot = Quaternion.identity, low = mesh.bounds.extents.magnitude * 0.35f * scale };
                // Outlines cost a draw each, so only parts that shape the silhouette get one
                if (s != Seg.FootL && s != Seg.FootR && s != Seg.UpperArmL && s != Seg.UpperArmR && s != Seg.ThighL && s != Seg.ThighR)
                    Look.AddOutline(go, 0.004f);
                if (s == Seg.FootL || s == Seg.FootR || s == Seg.Sword || s == Seg.Tail) continue;
                var c = p.cut = go.AddComponent<Cuttable>();
                c.kind = TargetKind.Enemy; c.matter = CutMatter.Ink;
                c.insideMaterial = inside; c.juice = EnemyAtlas.InkTint;
                EnemyModel.Bounds(mesh, out c.centerLocal, out c.radius);
                c.radius *= scale;
            }

            var q = Poses.Ready;
            pelvis = new Spring(q.pelvis + Vector3.up * def.stance); torso = new Spring(q.body); extra = new Spring(new Vector3(q.hipYaw, q.nod, 0));
            grip = new Spring(q.grip); blade = new Turn(q.dir, q.edge); free = new Spring(q.free);
            footL = new Spring(q.footL); footR = new Spring(q.footR);
            tail = new Spring(Vector3.down);
            swordDir = Face * q.dir;
            for (int i = 0; i < 2; i++)
            {
                Vector2 f = i == 0 ? q.footL : q.footR;
                feet[i].pos = feet[i].to = root + Face * new Vector3(f.x, 0, f.y) * scale;
                feet[i].yaw = yaw;
            }
        }

        public Part this[Seg s] => parts[(int)s];
        public bool Has(Seg s) => parts[(int)s] != null && parts[(int)s].Held;
        public bool HasArm(int side) => side < 0 ? Has(Seg.UpperArmL) && Has(Seg.ForearmL) : Has(Seg.UpperArmR) && Has(Seg.ForearmR);

        public Vector3 ToLocal(Vector3 world) => Quaternion.Inverse(Face) * (world - root) / scale;
        public Vector3 DirToLocal(Vector3 world) => Quaternion.Inverse(Face) * world;
        public Vector3 GripLocal => grip.x;
        public Vector3 DirLocal => blade.q * Vector3.forward;

        /// Sudden push on the body and sword, for blocks and parries.
        public void Kick(Vector3 torsoDeg, Vector3 swordLocal)
        {
            torso.v += torsoDeg; grip.v += swordLocal; blade.v += Vector3.Cross(blade.q * Vector3.forward, swordLocal) * 220;
        }

        public void Solve(in EnemyPose p, float bodySmooth, float swordSmooth, float dt, Vector3 keepFrom, float keepDist)
        {
            clock += dt;
            float breath = Mathf.Sin(clock * 1.9f) * sway, drift = Mathf.Sin(clock * 0.8f + 1) * sway;
            Quaternion face = Face;

            Vector3 pel = pelvis.Step(p.pelvis + new Vector3(drift * 0.008f, def.stance + breath * 0.004f, 0), bodySmooth, dt);
            Vector3 b = torso.Step(p.body + new Vector3(breath * 1.3f, drift * 1.5f, 0), bodySmooth, dt);
            Vector3 x = extra.Step(new Vector3(p.hipYaw, p.nod, 0), bodySmooth, dt);
            Vector3 fl = footL.Step(p.footL, 0.08f, dt), fr = footR.Step(p.footR, 0.08f, dt);

            Quaternion torsoRot = face * Quaternion.Euler(b.x, b.y, b.z), pelvisRot = face * Quaternion.Euler(b.x * 0.3f, x.x, b.z * 0.4f);
            Quaternion headRot = face * Quaternion.Euler(b.x * 0.25f - x.y, b.y * 0.12f, b.z * 0.3f);
            Vector3 pelvisPos = root + face * pel * scale;
            Vector3 torsoPos = pelvisPos + pelvisRot * Vector3.up * (EnemyModel.Waist * scale);

            // Keep the body itself outside the player's personal space, whatever the pose does
            head = torsoPos + torsoRot * new Vector3(0, EnemyModel.Neck, 0.005f) * scale;
            Vector3 push = Away(head + headRot * Vector3.forward * (0.06f * scale), keepFrom, keepDist, face);
            push = Longer(push, Away(torsoPos + torsoRot * Vector3.up * (0.3f * scale), keepFrom, keepDist, face));
            push = Longer(push, Away(pelvisPos, keepFrom, keepDist, face));
            root += push; pelvisPos += push; torsoPos += push; head += push;

            StepFeet(fl, fr, face, dt);

            // The pelvis sinks when a planted foot would be out of reach
            float legMax = (EnemyModel.Thigh + EnemyModel.Shin) * scale * 0.995f;
            float sink = 0;
            for (int i = 0; i < 2; i++)
            {
                if (!Has(i == 0 ? Seg.ThighL : Seg.ThighR)) continue;
                Vector3 hip = Hip(pelvisPos, pelvisRot, i), ankle = Ankle(i);
                float dx = hip.x - ankle.x, dz = hip.z - ankle.z;
                float top = ankle.y + Mathf.Sqrt(Mathf.Max(0.01f, legMax * legMax - dx * dx - dz * dz));
                sink = Mathf.Max(sink, hip.y - top);
            }
            Vector3 down = Vector3.down * sink;
            pelvisPos += down; torsoPos += down; head += down;

            Set(Seg.Pelvis, pelvisPos, pelvisRot);
            Set(Seg.Torso, torsoPos, torsoRot);
            Set(Seg.Cuirass, torsoPos, torsoRot);
            Set(Seg.Head, head, headRot);
            Set(Seg.Hat, head, headRot);
            SolveTail(torsoPos, torsoRot, headRot, dt);

            for (int i = 0; i < 2; i++)
            {
                Seg th = i == 0 ? Seg.ThighL : Seg.ThighR;
                Vector3 hip = Hip(pelvisPos, pelvisRot, i), ankle = Ankle(i);
                Vector3 pole = Quaternion.Euler(0, Mathf.LerpAngle(feet[i].yaw, yaw, 0.35f), 0) * new Vector3(i == 0 ? -0.18f : 0.18f, 0.15f, 1);
                Vector3 knee = Geo.Joint(hip, ref ankle, EnemyModel.Thigh * scale, EnemyModel.Shin * scale, pole);
                Set(th, hip, Geo.Limb(hip, knee, pole));
                Set(th + 2, knee, Geo.Limb(knee, ankle, pole));
                float lift = feet[i].stepping ? Mathf.Sin(feet[i].t * Mathf.PI) : 0;
                Set(i == 0 ? Seg.FootL : Seg.FootR, ankle, Quaternion.Euler(lift * 22 * (1 - feet[i].t * 1.6f), feet[i].yaw, 0));
            }

            SolveArms(p, swordSmooth, face, torsoPos, torsoRot, breath, dt);
        }

        void SolveArms(in EnemyPose p, float smooth, Quaternion face, Vector3 torsoPos, Quaternion torsoRot, float breath, float dt)
        {
            Vector3 g, d, e;
            if (swordArc)
            {
                g = arcGrip; d = arcDir; e = arcEdge;
                Vector3 pg = grip.x;
                Quaternion pq = blade.q;
                // Carry the arc's speed into the springs so the follow-through does not stop dead
                grip.x = g; blade.q = Turn.Of(d, e);
                grip.v = Vector3.ClampMagnitude((g - pg) / dt, 2.5f); blade.v = Vector3.ClampMagnitude(Turn.Between(pq, blade.q) / dt, 300);
            }
            else
            {
                g = grip.Step(p.grip + new Vector3(0, breath * 0.006f, 0), smooth, dt);
                blade.Step(Turn.Of(p.dir, p.edge), smooth, dt);
                d = blade.q * Vector3.forward; e = blade.q * Vector3.down;
            }

            Vector3 shL = torsoPos + torsoRot * new Vector3(-EnemyModel.ShoulderX, EnemyModel.ShoulderY, 0) * scale;
            Vector3 shR = torsoPos + torsoRot * new Vector3(EnemyModel.ShoulderX, EnemyModel.ShoulderY, 0) * scale;
            Vector3 hand = root + face * g * scale;
            Vector3 lead = leftHanded ? shL : shR;
            // The shoulder reaches a little before the arm runs out
            Vector3 reach = Vector3.ClampMagnitude((hand - lead) * 0.12f, 0.05f * scale);
            if (leftHanded) shL += reach; else shR += reach;
            lead += reach;
            float arm = (EnemyModel.UpperArm + EnemyModel.Forearm) * scale * 0.985f;
            hand = lead + Vector3.ClampMagnitude(hand - lead, arm);

            Vector3 wd = face * d, up = -(face * e);
            Quaternion sword = Quaternion.LookRotation(wd, Geo.Across(up, wd));
            swordGrip = hand; swordDir = wd;
            swordBase = hand + wd * (EnemyModel.BladeStart * scale);
            swordTip = hand + wd * ((EnemyModel.BladeStart + def.bladeLen) * scale);
            Set(Seg.Sword, hand, sword);

            Vector3 f = free.Step(p.free, smooth * 1.3f, dt);
            Vector3 other = def.twoHanded ? hand - wd * (0.135f * scale) : root + face * f * scale;
            if (leftHanded) other = shR; // unused, that arm is gone
            Arm(Seg.UpperArmL, shL, leftHanded ? hand : other, face * new Vector3(-0.75f, -1, -0.25f), Seg.SodeL, torsoRot);
            Arm(Seg.UpperArmR, shR, leftHanded ? other + Vector3.down : hand, face * new Vector3(0.75f, -1, -0.25f), Seg.SodeR, torsoRot);
        }

        void Arm(Seg upper, Vector3 shoulder, Vector3 hand, Vector3 pole, Seg sode, Quaternion torsoRot)
        {
            Vector3 elbow = Geo.Joint(shoulder, ref hand, EnemyModel.UpperArm * scale, EnemyModel.Forearm * scale, pole);
            Quaternion q = Geo.Limb(shoulder, elbow, -pole);
            Set(upper, shoulder, q);
            Set(upper + 2, elbow, Geo.Limb(elbow, hand, -pole));
            if (!Has(sode)) return;
            // The plate hangs between the arm and the body instead of copying the arm
            float side = upper == Seg.UpperArmL ? -1 : 1;
            Vector3 hang = Vector3.Slerp(-(torsoRot * Vector3.up), (elbow - shoulder).normalized, 0.45f);
            hang = (hang + torsoRot * Vector3.right * (side * 0.35f)).normalized;
            Set(sode, shoulder, Quaternion.LookRotation(Geo.Across(torsoRot * Vector3.forward, hang), -hang));
        }

        void SolveTail(Vector3 torsoPos, Quaternion torsoRot, Quaternion headRot, float dt)
        {
            if (!Has(Seg.Tail)) return;
            Vector3 at = foe == Foe.Ninja ? torsoPos + torsoRot * new Vector3(0.03f, 0.40f, -0.095f) * scale : head + headRot * new Vector3(0, 0.21f, -0.11f) * scale;
            Vector3 back = Face * Vector3.back;
            Vector3 want = Vector3.down + back * (0.55f + 0.18f * Mathf.Sin(clock * 2.3f)) + Face * Vector3.right * (0.2f * Mathf.Sin(clock * 1.7f + 2)) - velocity * 0.45f;
            Vector3 hang = tail.Step(want.normalized, 0.22f, dt);
            hang = hang.sqrMagnitude > 0.01f ? hang.normalized : Vector3.down;
            Set(Seg.Tail, at, Geo.Limb(at, at + hang, -back));
        }

        // ---------- Feet ----------
        void StepFeet(Vector3 l, Vector3 r, Quaternion face, float dt)
        {
            float speed = velocity.magnitude;
            int pick = -1; float worst = speed > 0.15f ? 0.13f : 0.07f;
            for (int i = 0; i < 2; i++)
            {
                Vector3 o = i == 0 ? l : r;
                float dur = Mathf.Lerp(0.30f, 0.15f, speed / 2.2f);
                Vector3 want = root + face * new Vector3(o.x, 0, o.y) * scale + velocity * (dur * 0.9f);
                want.y = floor;
                float wantYaw = yaw + (o.y < -0.05f ? (i == 0 ? -38 : 38) : (i == 0 ? -8 : 8));
                ref Foot f = ref feet[i];
                if (f.stepping)
                {
                    f.t = Mathf.Min(1, f.t + dt / f.dur);
                    if (f.t < 0.6f) { f.to = want; f.yawTo = wantYaw; }
                    float e = f.t * f.t * (3 - 2 * f.t);
                    f.pos = Vector3.Lerp(f.from, f.to, e);
                    f.pos.y = floor + Mathf.Sin(f.t * Mathf.PI) * Mathf.Min(0.09f, 0.03f + (f.to - f.from).magnitude * 0.12f) * scale;
                    f.yaw = Mathf.LerpAngle(f.yawFrom, f.yawTo, e);
                    if (f.t >= 1) { f.stepping = false; f.pos.y = floor; }
                    continue;
                }
                float err = (want - f.pos).magnitude + Mathf.Abs(Mathf.DeltaAngle(f.yaw, wantYaw)) * 0.0025f;
                f.to = want; f.yawTo = wantYaw; f.dur = dur;
                if (err > worst) { worst = err; pick = i; }
            }
            // One foot stays planted, unless the body got far ahead of both
            if (pick < 0 || feet[1 - pick].stepping && worst < 0.55f) return;
            ref Foot s = ref feet[pick];
            s.stepping = true; s.t = 0; s.from = s.pos; s.yawFrom = s.yaw;
        }

        Vector3 Hip(Vector3 pelvisPos, Quaternion rot, int i) => pelvisPos + rot * new Vector3(i == 0 ? -EnemyModel.HipX : EnemyModel.HipX, EnemyModel.HipY, 0) * scale;
        Vector3 Ankle(int i) => feet[i].pos + Vector3.up * (EnemyModel.Ankle * scale);

        static Vector3 Away(Vector3 p, Vector3 from, float dist, Quaternion face)
        {
            float x = p.x - from.x, z = p.z - from.z, d = Mathf.Sqrt(x * x + z * z);
            if (d >= dist) return Vector3.zero;
            return d < 0.01f ? face * Vector3.back * dist : new Vector3(x, 0, z) * ((dist - d) / d);
        }

        static Vector3 Longer(Vector3 a, Vector3 b) => a.sqrMagnitude > b.sqrMagnitude ? a : b;

        void Set(Seg s, Vector3 pos, Quaternion rot)
        {
            var p = parts[(int)s];
            if (p == null || !p.Held) return;
            p.pos = pos; p.rot = rot;
        }

        /// Writes the solved pose to the scene once per frame.
        public void Apply(float dt)
        {
            Vector3 s = Vector3.one * (scale * grow);
            foreach (var p in parts)
            {
                if (p == null || !p.Held) continue;
                p.tr.SetPositionAndRotation(p.pos, p.rot);
                p.tr.localScale = s;
                p.vel = applied ? Vector3.ClampMagnitude((p.pos - p.last) / dt, 6) : Vector3.zero;
                p.last = p.pos;
                if (p.cut != null) p.cut.velocity = p.vel;
            }
            applied = true;
        }

        // ---------- Falling apart ----------
        public void Drop(Seg s, float wait, Vector3 push)
        {
            var p = parts[(int)s];
            if (p == null || !p.Held) return;
            p.loose = true; p.age = 0; p.wait = wait; p.life = Random.Range(0.55f, 1.0f);
            p.vel = Vector3.ClampMagnitude(p.vel, 2) * 0.5f + push;
            p.spin = Random.insideUnitSphere * 200;
            if (p.cut != null) p.cut.enabled = false;
        }

        /// The cutter has taken this part.
        public void Remove(Seg s, bool keepObject)
        {
            var p = parts[(int)s];
            if (p == null) return;
            if (p.go != null && !keepObject) p.go.SetActive(false);
            if (p.go != null && keepObject) p.tr.SetParent(null, true);
            p.go = null; p.tr = null; p.cut = null;
        }

        public void TickLoose(float dt)
        {
            foreach (var p in parts)
            {
                if (p == null || !p.loose || p.go == null || !p.go.activeSelf) continue;
                if (p.wait > 0) { p.wait -= dt; continue; }
                p.age += dt;
                p.vel.y -= 9.8f * dt;
                p.pos += p.vel * dt;
                p.rot = Quaternion.AngleAxis(p.spin.magnitude * dt, p.spin) * p.rot;
                float low = floor + p.low;
                if (p.pos.y < low && p.vel.y < 0)
                {
                    p.pos.y = low; p.vel = new Vector3(p.vel.x * 0.5f, -p.vel.y * 0.22f, p.vel.z * 0.5f); p.spin *= 0.4f;
                }
                float k = Mathf.Clamp01((p.age - p.life) / 0.45f);
                if (k >= 1) { p.go.SetActive(false); InkShards.Burst(p.pos, Vector3.up * 0.4f, 5, 0.7f, scale * 0.8f); continue; }
                p.tr.SetPositionAndRotation(p.pos, p.rot);
                // Thins into a brush stroke before it is gone
                p.tr.localScale = new Vector3(1 - k * k, 1 - k * 0.35f, 1 - k * k) * (scale * grow);
            }
        }

        public void SetCuttable(bool on)
        {
            foreach (var p in parts) if (p != null && p.cut != null) p.cut.enabled = on && p.Held;
        }
    }
}

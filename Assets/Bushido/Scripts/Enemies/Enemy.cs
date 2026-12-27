using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Bushido
{
    /// One masked opponent. Runs after Blade has moved and before the cutter looks at the targets.
    [DefaultExecutionOrder(-20)]
    public class Enemy : MonoBehaviour
    {
        enum State { Guard, Telegraph, Strike, Recover, Stagger, Hurt, Kneel, PhaseBreak, Dead, Retreat }

        const float MinDistance = 0.82f; // the rule is 0.8; the rest absorbs rounding
        const int SubSteps = 6;

        /// Raised once, when a cut (or its consequences) finishes this opponent. Not raised by Retreat.
        public event Action<Enemy> Died;
        public bool Alive { get; private set; }
        internal Foe Design { get; private set; }
        internal bool Waiting => state == State.Guard && body != null && body.grow >= 1;
        internal float LastTurn;

        FoeDef def;
        EnemyBody body;
        SwordFx fx;
        State state;
        float t, stateTime, hold, freeze, clock;

        // Level tuning
        float skill;                 // 0..1
        int level, phase = 1, plates;
        readonly int[] plateHp = new int[(int)Seg.Count];
        float dentAt = -1, coreOpenAt;

        // Player
        Vector3 head, centre;
        bool centred;

        // Guard and attack
        Guard guard;
        float guardAge, guardTimer, attackTimer, circle, circleDir = 1, glint, blockAt = -1;
        Attack attack;
        int comboLeft;
        float feint, strikeDur, strikeDist, guardDist;
        bool resolved;
        Vector3 aim, arcAxis, arcFromGrip, arcFromDir, prevGrip, prevDir;
        float arcBack;

        readonly bool[] taken = new bool[(int)Seg.Count];
        readonly bool[] reused = new bool[(int)Seg.Count];
        bool anyTaken;
        Vector3 lastSwing;

        bool Armour => Design == Foe.Armoured || Design == Foe.Boss;
        float Drive => Mathf.Clamp01(skill + (phase - 1) * 0.2f);

        internal void Init(Foe foe, int level, Vector3 position)
        {
            Design = foe; this.level = level;
            def = FoeDef.Of(foe);
            skill = Mathf.Clamp01((level - 1) / 11f);
            strikeDist = Mathf.Clamp((0.51f + def.bladeLen * 0.72f) * def.scale, 0.98f, 1.3f);
            guardDist = Mathf.Max(1.2f, strikeDist + 0.04f);
            transform.position = position;

            ReadPlayer(1);
            Vector3 d = head - position;
            body = new EnemyBody(transform, foe, def, position, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            fx = new SwordFx(transform, foe, def.glint);
            for (int i = 0; i < body.parts.Length; i++)
            {
                var p = body.parts[i];
                if (p == null || p.cut == null) continue;
                var s = p.seg;
                p.cut.canCut = c => CanCut(s, c);
                p.cut.onCut = c => OnCut(s, c);
                bool core = s == Seg.Head || s == Seg.Torso || s == Seg.Pelvis, plate = s == Seg.Cuirass || s == Seg.SodeL || s == Seg.SodeR || Armour && s == Seg.Hat;
                p.cut.baseValue = core ? (foe == Foe.Boss ? 60 : 25) : plate ? 15 : 10;
                p.cut.minSpeed = plate ? Mathf.Lerp(2.4f, 4f, skill) : 2;
                plateHp[i] = plate && (s == Seg.Cuirass || s == Seg.Hat) && level >= 8 ? 2 : 1;
                p.cut.enabled = false; // opened by Gates once it has formed
            }
            body.grow = 0.05f;
            guardTimer = 0.4f; attackTimer = FirstWait();
            circleDir = Random.value < 0.5f ? -1 : 1;
            Alive = true;
            EnemyTurns.Add(this);
            Set(State.Guard, 0);
            Advance(0.001f);
            InkShards.Burst(position + Vector3.up, Vector3.up * 0.8f, 24, 1.1f, 3.5f);
        }

        /// Leaves the fight: backs off, thins out and destroys itself. Died is not raised.
        public void Retreat()
        {
            if (!Alive) return;
            Leave();
            Set(State.Retreat, 1.3f);
        }

        void Leave()
        {
            Alive = false;
            glint = 0;
            body.swordArc = false;
            body.SetCuttable(false);
            EnemyTurns.Remove(this);
        }

        void OnDestroy()
        {
            EnemyTurns.Remove(this);
            fx?.Destroy();
        }

        // ---------- Frame ----------
        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (body == null || dt < 1e-5f) return;
            if (anyTaken) TakeCuts();
            if (freeze > 0) { freeze -= dt; dt *= 0.06f; }
            Advance(dt);
        }

        void Advance(float dt)
        {
            clock += dt; t += dt;
            ReadPlayer(dt);
            if (state != State.Retreat) body.grow = Mathf.Min(1, body.grow + dt * 3.2f);
            if (Alive) Gates();

            EnemyPose pose = Poses.Ready;
            float bodySmooth = 0.16f, swordSmooth = 0.14f, speed = 0.55f, dist = guardDist;
            body.swordArc = false;
            glint = 0;

            switch (state)
            {
                case State.Guard: GuardTick(dt, ref pose, ref dist, ref speed); bodySmooth = 0.2f; swordSmooth = Mathf.Lerp(0.17f, 0.11f, Drive); break;
                case State.Telegraph:
                    TelegraphTick(dt); pose = Poses.Windup(attack);
                    // Snaps into the pose, holds it, then tightens a little further before it goes
                    float wind = Mathf.Clamp01(t / stateTime);
                    pose.body *= 1 + 0.12f * wind; pose.pelvis.y -= 0.03f * wind * wind;
                    bodySmooth = 0.1f; swordSmooth = 0.09f; speed = 0.7f; dist = strikeDist + 0.1f;
                    break;
                case State.Strike:
                    pose = Poses.Through(attack); StrikeTick(dt);
                    bodySmooth = 0.075f; speed = 2.4f; dist = strikeDist;
                    break;
                case State.Recover:
                    // The cut's end pose is held, then the guard comes back slowly: this is the opening
                    pose = Poses.Through(attack);
                    pose.grip = heldGrip; pose.dir = heldDir; pose.edge = heldEdge;
                    if (t > stateTime * 0.7f) { pose = Poses.Ready; bodySmooth = 0.2f; swordSmooth = 0.2f; }
                    speed = 0.5f; dist = strikeDist + 0.06f;
                    if (t >= stateTime) EndAttack(1);
                    break;
                case State.Stagger:
                    pose = Poses.Stagger; bodySmooth = 0.1f; swordSmooth = 0.1f; speed = 0.9f; dist = guardDist + 0.12f;
                    if (t > stateTime - 0.25f) { pose = Poses.Ready; bodySmooth = 0.18f; swordSmooth = 0.18f; }
                    if (t >= stateTime) EndAttack(0.7f);
                    break;
                case State.Hurt:
                    pose = Poses.Hurt; bodySmooth = 0.1f; swordSmooth = 0.14f; speed = 0.9f; dist = guardDist + 0.15f;
                    if (t >= stateTime) EndAttack(1);
                    break;
                case State.Kneel:
                    pose = Poses.Kneel; bodySmooth = 0.15f; swordSmooth = 0.2f; speed = 0;
                    if (t >= stateTime) Die();
                    break;
                case State.PhaseBreak:
                    pose = t < 0.45f ? Poses.Stagger : Poses.Rise; bodySmooth = 0.13f; swordSmooth = 0.13f; speed = 2.2f; dist = 1.75f;
                    if (t >= stateTime) EndAttack(0.4f);
                    break;
                case State.Dead: pose = Poses.Death; bodySmooth = 0.09f; swordSmooth = 0.12f; speed = 0; DeadTick(dt); break;
                case State.Retreat:
                    speed = 2.2f; dist = 4;
                    body.grow = Mathf.Clamp01((stateTime - t) / 0.4f);
                    if (body.grow <= 0.02f) { InkShards.Burst(body.root + Vector3.up, Vector3.up * 0.6f, 26, 1, 4); Destroy(gameObject); }
                    break;
            }

            if (Alive && !Armed) pose.grip.y = Mathf.Min(pose.grip.y, 1.0f);
            Move(dist, speed, dt);
            body.sway = state == State.Telegraph || state == State.Strike ? 0.25f : state == State.Kneel ? 2.2f : 1;
            body.Solve(pose, bodySmooth, swordSmooth, dt, head, Alive || state == State.Retreat ? MinDistance : 0);
            transform.SetPositionAndRotation(body.root, Quaternion.Euler(0, body.yaw, 0));
            if (state == State.Strike) Contact();
            body.Apply(dt);
            body.TickLoose(dt);
            prevGrip = body.swordGrip; prevDir = body.swordDir;
            fx.Tick(dt);
            fx.Glint(body.swordTip, head, glint, clock * 90);
            guardAge += dt;
        }

        void Set(State s, float time) { state = s; t = 0; stateTime = time; }

        void ReadPlayer(float dt)
        {
            var rig = Services.Rig;
            Camera cam = rig != null ? rig.Head : null;
            head = cam != null ? cam.transform.position : new Vector3(0, 1.6f, 0);
            Vector3 c = new Vector3(head.x, 0, head.z);
            centre = centred ? Vector3.Lerp(centre, c, 1 - Mathf.Exp(-6 * dt)) : c;
            centred = true;
        }

        // ---------- Moving ----------
        void Move(float dist, float speed, float dt)
        {
            bool mine = state != State.Guard || EnemyTurns.Holds(this) || EnemyTurns.Count <= 1;
            if (Alive && !mine) dist = Mathf.Max(dist, 2.05f);
            float slot = Alive ? EnemyTurns.Slot(this) : 0;
            float a = mine ? slot * 0.35f : slot;
            if (state == State.Guard)
            {
                circle += circleDir * dt * 9;
                if (Mathf.Abs(circle) > 17) circleDir = -Mathf.Sign(circle);
            }
            Vector3 from = body.root - centre; from.y = 0;
            float now = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
            // During an attack the line stays put, so the path can be read
            float want = state == State.Guard ? a + circle : now;
            want = (now + Mathf.Clamp(Mathf.DeltaAngle(now, want), -30, 30)) * Mathf.Deg2Rad;
            Vector3 goal = centre + new Vector3(Mathf.Sin(want), 0, Mathf.Cos(want)) * dist - body.root;
            goal.y = 0;
            if (state == State.Guard && goal.magnitude > 0.5f) speed = def.speed * (1 + 0.35f * Drive);
            if (state == State.Strike && from.magnitude < dist) goal = Vector3.zero; // never back away mid-cut

            Vector3 wish = Vector3.ClampMagnitude(goal * 4.5f, speed);
            if (Alive && state != State.Strike && state != State.Telegraph && state != State.Kneel) wish += EnemyTurns.Apart(this, body.root);
            body.velocity = Vector3.MoveTowards(body.velocity, wish, (state == State.Strike || state == State.PhaseBreak ? 14 : 4.5f) * dt);
            body.root += body.velocity * dt;

            if (state == State.Strike || state == State.Dead || state == State.Kneel) return;
            Vector3 look = head - body.root;
            float turn = state == State.Telegraph && t > stateTime * 0.75f ? 0 : 5;
            if (look.x * look.x + look.z * look.z > 0.01f)
                body.yaw = Mathf.LerpAngle(body.yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-turn * dt));
        }

        // ---------- Guarding ----------
        bool Armed => body.Has(Seg.Sword);

        void GuardTick(float dt, ref EnemyPose pose, ref float dist, ref float speed)
        {
            pose = Poses.Of(guard);
            guardTimer -= dt;
            if (guardTimer <= 0) NextGuard();

            if (!EnemyTurns.Request(this)) { attackTimer = Mathf.Max(attackTimer, 0.35f); return; }
            Vector3 d = body.root - centre; d.y = 0;
            if (d.magnitude > guardDist + 0.25f || body.grow < 1) return;
            attackTimer -= dt;
            if (attackTimer > 0 || EnemyTurns.Apart(this, body.root).sqrMagnitude > 0.8f) return; // no swinging through a companion
            float combo = Mathf.Lerp(0, 3.4f, Drive) + (Design == Foe.Boss ? 0.4f : 0);
            comboLeft = Mathf.FloorToInt(Random.value * (combo + 1));
            BeginAttack(true);
        }

        void NextGuard()
        {
            guardTimer = Mathf.Lerp(1.9f, 0.65f, Drive) * Random.Range(0.8f, 1.35f);
            var g = guard;
            if (Random.value < Mathf.Lerp(0.2f, 0.8f, Drive)) g = GuardAgainstBlade();
            else for (int i = 0; i < 4 && g == guard; i++) g = Random.value < Mathf.Lerp(0.35f, 0.1f, Drive) ? Guard.None : (Guard)Random.Range(1, 5);
            if (g != guard) { guard = g; guardAge = 0; }
        }

        /// Covers the side the player's nearest blade is waiting on.
        Guard GuardAgainstBlade()
        {
            float best = 9; Vector3 tip = Vector3.zero;
            var blades = Services.Blades;
            for (int i = 0; i < blades.Count; i++)
            {
                Vector3 p = body.ToLocal(blades[i].Tip);
                float d = (p - new Vector3(0, 1.2f, 0)).magnitude;
                if (d < best) { best = d; tip = p; }
            }
            if (best > 2.5f) return (Guard)Random.Range(1, 5);
            float up = (tip.y - 1.35f) * 1.1f, low = 0.95f - tip.y, side = Mathf.Abs(tip.x);
            if (up > side && up > low) return Guard.High;
            if (low > side) return Guard.Low;
            return tip.x < 0 ? Guard.Left : Guard.Right;
        }

        bool Covers(Vector3 swing)
        {
            if (state != State.Guard || guard == Guard.None || guardAge < 0.14f || !Armed) return false;
            Vector3 d = body.DirToLocal(swing);
            float c = guard == Guard.High ? -d.y : guard == Guard.Low ? d.y : guard == Guard.Left ? d.x : -d.x;
            return c > Mathf.Lerp(0.78f, 0.6f, Drive);
        }

        // ---------- Attacking ----------
        float FirstWait() => Mathf.Lerp(1.3f, 0.45f, Drive) * Random.Range(0.8f, 1.3f);
        float Shortest => Mathf.Lerp(0.55f, 0.35f, skill);

        void BeginAttack(bool opening)
        {
            attack = PickAttack(opening);
            float weight = Design == Foe.Ninja ? 0.92f : Design == Foe.Armoured ? 1.15f : Design == Foe.Boss ? 1.1f : 1;
            float tell = Mathf.Max(Shortest, Mathf.Lerp(0.8f, 0.4f, Drive) * weight * (opening ? 1 : 0.85f));
            // A feint shows a pose without the glint; the real attack always gets its full warning
            feint = level >= 4 && Random.value < Mathf.Lerp(0.12f, 0.4f, Drive) * (Design == Foe.Fox || Design == Foe.Ninja ? 1.3f : 0.8f) ? 0.34f : 0;
            Set(State.Telegraph, tell);
        }

        Attack PickAttack(bool opening)
        {
            int total = 0;
            for (int i = 0; i < 7; i++) total += Weight(i, opening);
            int roll = Random.Range(0, total);
            for (int i = 0; i < 7; i++) { roll -= Weight(i, opening); if (roll < 0) return (Attack)i; }
            return Attack.Overhead;
        }

        int Weight(int i, bool opening)
        {
            var a = (Attack)i;
            if (a == attack) return 0;
            int w = def.attacks[i] * 2;
            // Follow-ups start where the last cut ended
            if (!opening && ((attack == Attack.SlashR || attack == Attack.SideR) && (a == Attack.SlashL || a == Attack.SideL) || (attack == Attack.SlashL || attack == Attack.SideL) && (a == Attack.SlashR || a == Attack.SideR || a == Attack.Rising))) w *= 3;
            return w;
        }

        void TelegraphTick(float dt)
        {
            if (feint > 0)
            {
                feint -= dt; t = 0;
                if (feint <= 0) attack = PickAttack(false);
                return;
            }
            float k = t / stateTime;
            glint = Mathf.Clamp01(t * 14) * (0.75f + 0.25f * Mathf.Sin(t * 16));
            // The aim locks before the blow, so moving late still dodges it
            if (k < 0.72f)
            {
                float drop = attack == Attack.Overhead ? 0.02f : attack == Attack.SlashL || attack == Attack.SlashR ? 0.12f : attack == Attack.Thrust ? 0.36f : attack == Attack.Rising ? 0.30f : 0.20f;
                aim = head + Vector3.down * drop;
            }
            if (t < stateTime) return;

            Set(State.Strike, 0);
            strikeDur = Mathf.Lerp(0.36f, 0.23f, Drive) * (attack == Attack.Thrust ? 0.8f : 1);
            stateTime = strikeDur;
            resolved = false;
            arcFromGrip = body.GripLocal; arcFromDir = body.DirLocal;
            Contact(out _, out Vector3 hitDir);
            arcAxis = Vector3.Cross(arcFromDir, hitDir);
            arcAxis = arcAxis.sqrMagnitude > 0.01f ? arcAxis.normalized : Vector3.right;
            arcBack = Vector3.Angle(arcFromDir, hitDir);
            prevGrip = body.swordGrip; prevDir = body.swordDir;
            AudioDirector.Play("swing", body.swordTip, 0.8f, Mathf.Lerp(1.05f, 0.75f, (def.scale - 0.97f) * 5));
        }

        static readonly Vector3 Hub = new Vector3(0.03f, 1.22f, 0);

        /// Where hand and blade are at the moment the arc meets the aim point.
        void Contact(out Vector3 grip, out Vector3 dir)
        {
            Vector3 a = body.ToLocal(aim), to = a - Hub;
            // If the player closed in, aim past them rather than folding the arms
            to = Vector3.ClampMagnitude(to, 1.4f);
            grip = Hub + to.normalized * 0.42f;
            dir = (a - grip).sqrMagnitude > 0.01f ? (a - grip).normalized : Vector3.forward;
        }

        Vector3 heldGrip, heldDir, heldEdge;

        void StrikeTick(float dt)
        {
            float u = Mathf.Clamp01(t / strikeDur), p = Mathf.Pow(u, 1.25f), e = p * p * (3 - 2 * p);
            Contact(out Vector3 hitGrip, out Vector3 hitDir);
            Vector3 g, d, edge;
            if (attack == Attack.Thrust)
            {
                g = Vector3.Lerp(arcFromGrip, hitGrip + hitDir * 0.12f, e);
                d = Vector3.Slerp(arcFromDir, hitDir, Mathf.Clamp01(u * 2.5f));
                edge = Vector3.right;
            }
            else
            {
                float past = attack == Attack.Overhead ? 58 : attack == Attack.Rising ? 80 : 72;
                float angle = Mathf.Lerp(-arcBack, past, e), meet = arcBack / (arcBack + past);
                Vector3 axis = Geo.Across(arcAxis, hitDir);
                d = Quaternion.AngleAxis(angle, axis) * hitDir;
                Vector3 r = hitGrip - Hub;
                g = Hub + (e < meet ? Vector3.Slerp(arcFromGrip - Hub, r, e / meet) : Quaternion.AngleAxis(angle * 0.7f, axis) * r);
                edge = Vector3.Cross(axis, d);
            }
            body.swordArc = true;
            body.arcGrip = heldGrip = g; body.arcDir = heldDir = d; body.arcEdge = heldEdge = edge;
        }

        /// Sweeps the visible weapon between frames against the player's blades, then the body.
        void Contact()
        {
            float reachGuard = Mathf.Lerp(0.10f, 0.065f, skill), tipAt = (EnemyModel.BladeStart + def.bladeLen) * body.scale, baseAt = EnemyModel.BladeStart * body.scale;
            var blades = Services.Blades;
            Vector3 chestTop = head + Vector3.down * 0.24f, chestLow = head + Vector3.down * 0.52f;
            for (int i = 1; i <= SubSteps; i++)
            {
                float f = i / (float)SubSteps;
                Vector3 g = Vector3.Lerp(prevGrip, body.swordGrip, f), d = Vector3.Slerp(prevDir, body.swordDir, f).normalized;
                Vector3 b = g + d * baseAt, tip = g + d * tipAt;
                if (i % 3 == 0) fx.Sample(b, tip);
                if (resolved) continue;

                for (int k = 0; k < blades.Count; k++)
                {
                    var bl = blades[k];
                    if (bl.def == null || (bl.Base - bl.PrevBase).sqrMagnitude > 0.4f) continue;
                    if (Geo.SegSeg(b, tip, Vector3.Lerp(bl.PrevBase, bl.Base, f), Vector3.Lerp(bl.PrevTip, bl.Tip, f), out Vector3 at) > reachGuard) continue;
                    Parry(at, bl);
                    return;
                }
                if (Geo.SegSeg(b, tip, head, head + Vector3.down * 0.02f, out _) < 0.12f || Geo.SegSeg(b, tip, chestTop, chestLow, out _) < 0.13f)
                {
                    resolved = true;
                    comboLeft = 0; // one wound per exchange
                    GameEvents.RaisePlayerHit(body.head);
                }
            }
            if (t < strikeDur) return;

            float open = Mathf.Lerp(1.05f, 0.55f, Drive);
            if (comboLeft-- > 0) BeginAttack(false); else 
            {
                comboLeft = 0; Set(State.Recover, open);
                // In a group the next one starts closing in while this one is still open
                if (EnemyTurns.Count > 1) EnemyTurns.Release(this, 0.25f);
            }
        }

        void Parry(Vector3 at, Blade blade)
        {
            resolved = true; comboLeft = 0;
            Set(State.Stagger, Mathf.Lerp(1.7f, 0.95f, Drive) + (Design == Foe.Boss ? 0.15f : 0));
            freeze = 0.07f;
            Vector3 back = body.DirToLocal(at - body.head); back.y = 0;
            body.Kick(new Vector3(-160, 120, -40), new Vector3(1.6f, 1.4f, -1.8f));
            body.velocity = -(head - body.root).normalized * 0.9f; body.velocity.y = 0;
            GameEvents.RaiseParried(at, blade);
        }

        void EndAttack(float wait)
        {
            EnemyTurns.Release(this, Mathf.Lerp(0.8f, 0.2f, Drive));
            attackTimer = FirstWait() * wait;
            guardTimer = 0;
            guard = Guard.None; guardAge = 0;
            Set(State.Guard, 0);
        }

        // ---------- Being cut ----------

        /// Opens and closes what a blade can reach. Covered parts leave the target list, so they never count as blocked.
        void Gates()
        {
            bool formed = body.grow >= 0.95f, open = clock > coreOpenAt;
            bool helm = Armour && body.Has(Seg.Hat), chest = Armour && body.Has(Seg.Cuirass);
            for (int i = 0; i < body.parts.Length; i++)
            {
                var p = body.parts[i];
                if (p == null || p.cut == null || p.loose || taken[i]) continue;
                bool on = formed;
                switch (p.seg)
                {
                    case Seg.Head: on &= !helm && open; break;
                    case Seg.Torso: case Seg.Pelvis: on &= !chest && open; break;
                    case Seg.Hat: case Seg.Cuirass: case Seg.SodeL: case Seg.SodeR: break;
                    case Seg.UpperArmL: on &= !body.Has(Seg.SodeL) && Limbs(helm, chest, open); break;
                    case Seg.UpperArmR: on &= !body.Has(Seg.SodeR) && Limbs(helm, chest, open); break;
                    default: on &= Limbs(helm, chest, open); break;
                }
                if (p.cut.enabled != on) p.cut.enabled = on;
            }
        }

        // The boss cannot be ended by a limb before its armour is gone
        bool Limbs(bool helm, bool chest, bool open) => open && (Design != Foe.Boss || !helm && !chest);

        bool CanCut(Seg s, CutInfo c)
        {
            if (!Alive) return false;
            if (Covers(c.swingDir))
            {
                if (clock - blockAt > 0.25f)
                {
                    blockAt = clock;
                    Vector3 d = body.DirToLocal(c.swingDir);
                    body.Kick(new Vector3(d.y * -60, d.x * 90, d.x * -50), d * 1.1f);
                    attackTimer = Mathf.Min(attackTimer, 0.35f); // a block invites the counter
                }
                return false;
            }
            if (plateHp[(int)s] > 1 && clock - dentAt > 0.35f)
            {
                plateHp[(int)s]--; dentAt = clock;
                body.Kick(new Vector3(-90, 60, 0), new Vector3(0.4f, 0.2f, -0.8f));
                return false;
            }
            return clock - dentAt > 0.35f || dentAt < 0;
        }

        void OnCut(Seg s, CutInfo c)
        {
            if (!Alive) return;
            taken[(int)s] = anyTaken = true;
            lastSwing = c.swingDir;
            var p = body[s];
            if (c.pieces == null || p.go == null) return;
            foreach (var g in c.pieces) if (g == p.go) reused[(int)s] = true;
        }

        /// Runs a frame later, so one swing can pass through several parts before the body reacts.
        void TakeCuts()
        {
            anyTaken = false;
            bool lethal = false, sword = false, kneel = false, hurt = false, armour = false;
            Vector3 push = lastSwing * 0.9f;
            for (int i = 0; i < taken.Length; i++)
            {
                if (!taken[i]) continue;
                taken[i] = false;
                var s = (Seg)i;
                InkShards.Burst(body.parts[i].pos, lastSwing * 0.8f, 9, 0.9f, 1);
                body.Remove(s, reused[i]);
                switch (s)
                {
                    case Seg.Head: lethal = true; body.Drop(Seg.Hat, 0.05f, push); if (Design != Foe.Ninja) body.Drop(Seg.Tail, 0.05f, push); break;
                    case Seg.Torso: lethal = true; Topple(push); break;
                    case Seg.Pelvis: lethal = true; break;
                    case Seg.Hat: case Seg.Cuirass:
                        if (Armour) { armour = true; coreOpenAt = clock + 0.4f; } else hurt = true;
                        break;
                    case Seg.UpperArmL: body.Drop(Seg.ForearmL, 0, push); body.Drop(Seg.SodeL, 0, push); hurt = true; break;
                    case Seg.UpperArmR: body.Drop(Seg.ForearmR, 0, push); body.Drop(Seg.SodeR, 0, push); hurt = true; break;
                    case Seg.ForearmL: case Seg.ForearmR: case Seg.SodeL: case Seg.SodeR: hurt = true; break;
                    case Seg.ThighL: body.Drop(Seg.ShinL, 0, push); body.Drop(Seg.FootL, 0, push); kneel = true; break;
                    case Seg.ThighR: body.Drop(Seg.ShinR, 0, push); body.Drop(Seg.FootR, 0, push); kneel = true; break;
                    case Seg.ShinL: body.Drop(Seg.FootL, 0, push); kneel = true; break;
                    case Seg.ShinR: body.Drop(Seg.FootR, 0, push); kneel = true; break;
                }
            }
            if (lethal) { Die(); return; }

            if (Armed && !body.HasArm(body.leftHanded ? -1 : 1))
            {
                // A two-handed grip leaves the other hand on the hilt; one-handed fighters lose the sword
                if (!body.leftHanded && def.twoHanded && body.HasArm(-1)) body.leftHanded = true; else sword = true;
            }
            if (sword) { body.Drop(Seg.Sword, 0, push); kneel = true; }
            if (state == State.Kneel) return;

            comboLeft = 0;
            if (armour && Design == Foe.Boss)
            {
                phase = Mathf.Min(3, phase + 1);
                InkShards.Burst(body.head + Vector3.down * 0.5f, Vector3.up * 0.6f, 30, 1.6f, 3);
                if (!kneel) { Interrupt(State.PhaseBreak, 1.6f); return; }
            }
            // Down for good: finish it, or it comes apart by itself
            if (kneel) Interrupt(State.Kneel, 3.2f);
            else if (armour) Interrupt(State.Stagger, Mathf.Lerp(1.2f, 0.8f, Drive));
            else if (hurt) Interrupt(State.Hurt, Mathf.Lerp(1.2f, 0.7f, Drive));
        }

        void Interrupt(State s, float time)
        {
            EnemyTurns.Release(this, 0.4f);
            body.Kick(new Vector3(-70, 40, 0), lastSwing * 0.5f);
            freeze = 0.05f;
            Set(s, time);
        }

        void Topple(Vector3 push)
        {
            body.Drop(Seg.Head, 0.10f, push); body.Drop(Seg.Hat, 0.10f, push); body.Drop(Seg.Tail, 0.08f, push);
            body.Drop(Seg.Cuirass, 0.06f, push);
            for (var s = Seg.UpperArmL; s <= Seg.ForearmR; s++) body.Drop(s, 0.06f, push);
            body.Drop(Seg.SodeL, 0.06f, push); body.Drop(Seg.SodeR, 0.06f, push); body.Drop(Seg.Sword, 0.06f, push);
        }

        // ---------- Dying ----------
        void Die()
        {
            if (!Alive) return;
            Leave();
            Set(State.Dead, 0);
            hold = 0.34f; freeze = 0.09f;
            InkShards.Burst(body.head + Vector3.down * 0.35f, lastSwing * 0.7f + Vector3.up * 0.5f, 34, 1.3f, 2.5f);
            Died?.Invoke(this);
        }

        void DeadTick(float dt)
        {
            if (hold > 0)
            {
                hold -= dt;
                if (hold > 0) return;
                // The pose breaks from the top down
                for (int i = 0; i < body.parts.Length; i++)
                {
                    var p = body.parts[i];
                    if (p == null || !p.Held) continue;
                    float high = Mathf.Clamp01((p.pos.y - body.root.y) / (1.7f * body.scale));
                    body.Drop(p.seg, (1 - high) * 0.16f, lastSwing * (0.8f * high) + Random.insideUnitSphere * 0.35f);
                }
                InkShards.Burst(body.head + Vector3.down * 0.6f, Vector3.up * 0.4f, 22, 1, 4);
            }
            if (t > 2.6f) Destroy(gameObject);
        }
    }
}

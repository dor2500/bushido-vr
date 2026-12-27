using UnityEngine;

namespace Bushido
{
    /// Turns game events into visuals and haptics. Everything on screen is two meshes: solid bits and blended strokes.
    [DefaultExecutionOrder(200)] // after blades and cutting, so strokes meet this frame's blade
    public class EffectsDirector : MonoBehaviour
    {
        static EffectsDirector instance;

        static readonly Color InkC = new Color(0.05f, 0.05f, 0.09f), BoneC = new Color(0.96f, 0.92f, 0.82f), GoldC = new Color(1f, 0.76f, 0.3f);
        static readonly Color RedC = new Color(0.62f, 0.09f, 0.07f), StrawC = new Color(0.85f, 0.72f, 0.4f), GreyC = new Color(0.55f, 0.56f, 0.6f);
        static readonly Color GlassC = new Color(0.72f, 0.88f, 0.9f), MilkC = new Color(0.97f, 0.96f, 0.92f), WaterC = new Color(0.5f, 0.76f, 0.9f);

        FxPalette palette;
        FxBatch solid, strokes;
        readonly FxParticles bits = new FxParticles();
        readonly FxAccents accents = new FxAccents();
        readonly BladeTrails trails = new BladeTrails();
        int ink, bone, gold, red, straw, grey, glass, milk, water;
        float lastImpact = -1, hurtAge = 10; Vector3 hurtFrom; int hurtSeed;
        bool darkStage;

        public static EffectsDirector Create()
        {
            if (instance == null) instance = new GameObject("EffectsDirector").AddComponent<EffectsDirector>();
            return instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Awake()
        {
            palette = new FxPalette(InkC, BoneC, GoldC, RedC, StrawC, GreyC, GlassC, MilkC, WaterC);
            ink = palette.Row(InkC); bone = palette.Row(BoneC); gold = palette.Row(GoldC); red = palette.Row(RedC); straw = palette.Row(StrawC);
            grey = palette.Row(GreyC); glass = palette.Row(GlassC); milk = palette.Row(MilkC); water = palette.Row(WaterC);
            solid = new FxBatch("FxSolid", transform, Look.Toon(Color.white, palette.Texture), 5200, 5200, true);
            strokes = new FxBatch("FxStrokes", transform, Look.Unlit(Color.white, palette.Texture, true), 7000, 20000, false);
        }

        void OnEnable()
        {
            GameEvents.Cut += OnCut; GameEvents.CutFailed += OnFailed; GameEvents.Parried += OnParried;
            GameEvents.PlayerHit += OnHit; GameEvents.StageChanged += OnStage;
        }

        void OnDisable()
        {
            GameEvents.Cut -= OnCut; GameEvents.CutFailed -= OnFailed; GameEvents.Parried -= OnParried;
            GameEvents.PlayerHit -= OnHit; GameEvents.StageChanged -= OnStage;
        }

        void OnDestroy()
        {
            solid.Dispose(); strokes.Dispose(); palette.Dispose();
            if (instance == this) instance = null;
        }

        static Transform Head => Services.Rig != null && Services.Rig.Head != null ? Services.Rig.Head.transform : null;
        static Vector3 Eye { get { var h = Head; return h != null ? h.position : new Vector3(0, 1.6f, 0); } }

        void LateUpdate()
        {
            bool paused = Time.timeScale == 0;
            float real = Mathf.Min(Time.unscaledDeltaTime, 0.05f), realFx = paused ? 0 : real;
            bits.Update(Mathf.Min(Time.deltaTime, 0.05f));
            accents.Update(realFx);
            trails.Update(palette, real);
            hurtAge += realFx;

            Vector3 eye = Eye;
            solid.Begin(eye);
            bits.DrawSolid(solid);
            solid.End();

            strokes.Begin(eye);
            bits.DrawStains(strokes);
            accents.Draw(strokes);
            bits.DrawDrops(strokes);
            trails.Draw(strokes, bone);
            var head = Head;
            if (hurtAge < 0.9f && head != null)
            {
                float s = Mathf.SmoothStep(0, 1, hurtAge / 0.12f) * Mathf.SmoothStep(0, 1, (0.9f - hurtAge) / 0.65f);
                float inner = Services.Rig.IsVR ? 33 : Services.Rig.Head.fieldOfView * 0.5f - 1; // a flat screen shows far less periphery
                FxAccents.HurtRing(strokes, head, inner, hurtFrom, red, s, hurtSeed);
            }
            strokes.End();
        }

        // ---------- Events ----------
        void OnStage(StageId s) { darkStage = s == StageId.MoonRooftop; bits.Clear(); accents.Clear(); }

        void OnCut(CutInfo c)
        {
            var t = c.target;
            float radius = t != null ? Mathf.Clamp(t.radius, 0.04f, 0.45f) : 0.1f;
            var matter = t != null ? t.matter : CutMatter.Straw;
            float force = Mathf.Clamp01(c.speed / 9f);
            Vector3 swing = c.swingDir.sqrMagnitude > 0.01f ? c.swingDir.normalized : Vector3.right;
            Vector3 normal = c.planeNormal.sqrMagnitude > 0.01f ? c.planeNormal.normalized : Vector3.up;
            Color accent = c.blade != null && c.blade.def != null ? c.blade.def.accent : RedC;

            // Where the cut plane meets the view: the line the player actually sees
            Vector3 along = Vector3.Cross(normal, (Eye - c.point).normalized);
            along = along.sqrMagnitude > 0.06f ? along.normalized : swing;
            if (Vector3.Dot(along, swing) < 0) along = -along;
            accents.Slash(c.point, along, Mathf.Clamp(radius * 2.3f, 0.16f, 0.6f), 0.3f, bone, palette.Row(accent));

            Debris(t, matter, c.point, swing, normal, c.speed, radius);
            Haptic(c.blade, (0.3f + 0.7f * force) * Feel(matter), 0.035f + 0.07f * force * Feel(matter));

            var rank = c.score.rank;
            if (rank < Rank.A) return;
            Vector3 centre = t != null ? t.Center : c.point;
            float r = Mathf.Min(radius, 0.2f);
            accents.SpeedLines(centre, r, rank == Rank.S ? 0.34f : 0.24f, rank == Rank.S ? 0.85f : 0.6f, darkStage ? bone : ink);
            if (rank == Rank.S)
            {
                // Spaced out so a fast combo cannot strobe
                if (Time.unscaledTime - lastImpact > 0.5f) { lastImpact = Time.unscaledTime; accents.Impact(centre, r, 0.09f, ink, bone); }
                TimeFx.SlowMo(0.1f, 0.3f);
            }
            else TimeFx.SlowMo(0.4f, 0.12f);
        }

        void OnFailed(Cuttable t, Blade b, FailReason why)
        {
            if (why == FailReason.Missed) return;
            Vector3 p = t != null ? t.Center : b != null ? Vector3.Lerp(b.Base, b.Tip, 0.6f) : Vector3.forward;
            if (t != null && b != null)
            {
                Vector3 onBlade = b.Base + Vector3.Project(p - b.Base, b.Tip - b.Base);
                p = Vector3.MoveTowards(p, onBlade, t.radius);
            }
            Vector3 back = (Eye - p).normalized;
            bool steel = why == FailReason.Blocked || (t != null && t.matter == CutMatter.Metal);
            accents.Ring(p, 0.09f, 0.22f, 0.7f, steel ? gold : grey);
            int n = steel ? 14 : 6;
            for (int i = 0; i < n; i++)
            {
                Vector3 v = back * FxRand.Range(0.4f, 1.6f) + FxRand.Ball * 1.4f;
                if (steel) bits.Spark(p, v * 1.8f, 0.003f, gold, FxRand.Range(0.15f, 0.35f));
                else bits.Throw(BitShape.Chip, p, v * 0.7f, Vector3.one * FxRand.Range(0.003f, 0.006f), grey, 0.8f);
            }
            Haptic(b, why == FailReason.Blocked ? 0.85f : 0.6f, 0.07f);
        }

        void OnParried(Vector3 p, Blade b)
        {
            for (int i = 0; i < 34; i++)
                bits.Spark(p, FxRand.Ball * FxRand.Range(1.5f, 5.5f) + Vector3.up * 0.8f, FxRand.Range(0.002f, 0.0045f), i % 3 == 0 ? bone : gold, FxRand.Range(0.18f, 0.5f));
            accents.Ring(p, 0.3f, 0.32f, 0.85f, gold);
            accents.Ring(p, 0.17f, 0.24f, 0.8f, bone);
            accents.SpeedLines(p, 0.07f, 0.2f, 0.7f, darkStage ? bone : ink);
            Haptic(b, 1, 0.12f);
            if (Services.Rig != null) Services.Rig.Shake(0.3f);
            TimeFx.SlowMo(0.3f, 0.14f);
        }

        void OnHit(Vector3 from)
        {
            hurtFrom = from; hurtSeed = FxRand.Seed;
            // A second blow during the pulse holds it instead of starting a new flash
            hurtAge = hurtAge < 0.9f ? Mathf.Min(hurtAge, 0.12f) : 0;
            if (Services.Rig == null) return;
            Services.Rig.Haptic(0, 0.8f, 0.18f); Services.Rig.Haptic(1, 0.8f, 0.18f);
            Services.Rig.Shake(0.6f);
        }

        static void Haptic(Blade b, float strength, float seconds)
        {
            if (b != null && Services.Rig != null) Services.Rig.Haptic(b.hand, Mathf.Clamp01(strength), seconds);
        }

        static float Feel(CutMatter m)
        {
            switch (m)
            {
                case CutMatter.Metal: return 1.2f;
                case CutMatter.Wood: return 1;
                case CutMatter.Ink: return 0.8f;
                case CutMatter.Straw: return 0.7f;
                case CutMatter.Glass: return 0.75f;
                case CutMatter.Paper: return 0.35f;
                case CutMatter.Wax: return 0.4f;
                default: return 0.55f;
            }
        }

        // ---------- Debris ----------
        void Debris(Cuttable t, CutMatter matter, Vector3 p, Vector3 swing, Vector3 normal, float speed, float radius)
        {
            Color juice = t != null ? t.juice : Color.white;
            Vector3 carry = t != null ? t.velocity * 0.6f : Vector3.zero;
            float push = Mathf.Clamp(speed, 2, 12) * 0.16f;
            float r = Mathf.Min(radius, 0.18f);
            // White is the untouched default, so fall back to the material's own colour
            bool tinted = juice.r + juice.g + juice.b < 2.85f;
            switch (matter)
            {
                case CutMatter.Straw:
                    Bits(BitShape.Straw, 34, p, swing, normal, carry, push, r, new Vector3(0.0012f, 0.0012f, 0.014f), tinted ? palette.Row(juice) : straw, straw, 1.6f);
                    break;
                case CutMatter.Wood:
                    int wood = tinted ? palette.Row(juice) : straw;
                    Bits(BitShape.Chip, 22, p, swing, normal, carry, push, r, new Vector3(0.004f, 0.002f, 0.009f), wood, wood, 1.8f);
                    Bits(BitShape.Straw, 8, p, swing, normal, carry, push, r, new Vector3(0.0012f, 0.0012f, 0.016f), wood, wood, 1.5f);
                    break;
                case CutMatter.Glass:
                    Bits(BitShape.Shard, 26, p, swing, normal, carry, push * 1.2f, r, new Vector3(0.01f, 1, 0.013f), glass, bone, 2f);
                    Liquid(t, juice, tinted, p, swing, normal, carry, push, r);
                    break;
                case CutMatter.Plastic:
                    Bits(BitShape.Shard, 7, p, swing, normal, carry, push, r, new Vector3(0.008f, 1, 0.01f), glass, bone, 1.6f);
                    Liquid(t, juice, tinted, p, swing, normal, carry, push, r);
                    break;
                case CutMatter.Flesh:
                    int j = palette.Row(juice);
                    Drops(34, p, swing, normal, carry, push, r, 0.0065f, j, 0.92f, 0.045f);
                    Bits(BitShape.Chip, 7, p, swing, normal, carry, push * 0.8f, r, new Vector3(0.006f, 0.005f, 0.007f), j, j, 1.4f);
                    accents.Burst(p, swing, r * 0.8f, 0.2f, j);
                    break;
                case CutMatter.Metal:
                    Sparks(36, p, swing, push);
                    Bits(BitShape.Shard, 6, p, swing, normal, carry, push, r, new Vector3(0.005f, 1, 0.007f), grey, grey, 1.4f);
                    break;
                case CutMatter.Paper:
                    int paper = tinted ? palette.Row(juice) : bone;
                    Bits(BitShape.Scrap, 24, p, swing, normal, carry, push, r, new Vector3(0.012f, 0.012f, 0.012f), paper, bone, 3f);
                    break;
                case CutMatter.Ink:
                    accents.Burst(p, swing, Mathf.Clamp(radius, 0.12f, 0.3f), 0.42f, ink);
                    Drops(46, p, swing, normal, carry, push, r, 0.009f, ink, 0.96f, 0.085f);
                    Bits(BitShape.Scrap, 20, p, swing, normal, carry, push, r, new Vector3(0.014f, 0.014f, 0.014f), bone, red, 3.2f);
                    Bits(BitShape.Straw, 12, p, swing, normal, carry, push, r, new Vector3(0.0014f, 0.0014f, 0.018f), straw, straw, 1.8f);
                    break;
                default: // wax
                    int wax = tinted ? palette.Row(juice) : bone;
                    Bits(BitShape.Chip, 14, p, swing, normal, carry, push * 0.8f, r, new Vector3(0.004f, 0.003f, 0.005f), wax, wax, 1.4f);
                    break;
            }
        }

        // Thrown along the swing and off both faces of the cut, from points spread over it
        static Vector3 Launch(Vector3 swing, Vector3 normal, Vector3 carry, float push) =>
            carry + swing * (push * FxRand.Range(0.2f, 1.3f)) + normal * (FxRand.Signed * 0.9f) + FxRand.Ball * 0.55f + Vector3.up * FxRand.Range(0, 0.9f);

        static Vector3 OnCutFace(Vector3 p, Vector3 normal, float r) => p + Vector3.ProjectOnPlane(FxRand.Ball, normal) * (r * 0.7f);

        void Bits(BitShape s, int n, Vector3 p, Vector3 swing, Vector3 normal, Vector3 carry, float push, float r, Vector3 size, int rowA, int rowB, float life)
        {
            for (int i = 0; i < n; i++)
                bits.Throw(s, OnCutFace(p, normal, r), Launch(swing, normal, carry, push), size * FxRand.Range(0.6f, 1.5f), (i & 3) == 3 ? rowB : rowA, life * FxRand.Range(0.6f, 1.2f));
        }

        void Drops(int n, Vector3 p, Vector3 swing, Vector3 normal, Vector3 carry, float push, float r, float size, int row, float alpha, float stain)
        {
            for (int i = 0; i < n; i++)
            {
                float s = FxRand.Value; s = 0.35f + s * s; // many small, few large
                bits.Splash(OnCutFace(p, normal, r), Launch(swing, normal, carry, push * 1.15f), size * s, row, alpha, i % 3 == 0 ? stain * s : 0);
            }
        }

        void Sparks(int n, Vector3 p, Vector3 swing, float push)
        {
            for (int i = 0; i < n; i++)
                bits.Spark(p, swing * (push * FxRand.Range(0.5f, 3f)) + FxRand.Ball * 1.8f, FxRand.Range(0.002f, 0.004f), i % 4 == 0 ? bone : gold, FxRand.Range(0.15f, 0.5f));
        }

        void Liquid(Cuttable t, Color juice, bool tinted, Vector3 p, Vector3 swing, Vector3 normal, Vector3 carry, float push, float r)
        {
            bool isMilk = t != null && t.kind == TargetKind.MilkBottle, isWater = t != null && t.kind == TargetKind.WaterBottle;
            int row = isMilk ? milk : isWater ? water : tinted ? palette.Row(juice) : water;
            float alpha = isMilk ? 0.95f : 0.6f;
            Drops(48, p, swing, normal, carry, push, r, 0.009f, row, alpha, 0.09f);
            accents.Burst(p, swing, r * 1.1f, 0.24f, row);
        }
    }
}

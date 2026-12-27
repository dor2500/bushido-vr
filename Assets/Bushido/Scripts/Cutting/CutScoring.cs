using UnityEngine;

namespace Bushido
{
    /// Grades cuts and keeps the combo. All tuning numbers for cutting and scoring are here.
    public static class CutScoring
    {
        // ---------- What counts as a cut ----------
        public const float SpeedDull = 1.1f, SpeedSharp = 0.6f;     // share of Cuttable.minSpeed needed at sharpness 0 and 1
        public const float AngleStrict = 28, AngleForgiving = 55;   // largest edge error in degrees at control 0 and 1
        public const float TouchSpeed = 0.6f;                       // slower contact is resting the blade, not a try

        public static float SpeedNeeded(Cuttable t, WeaponDef w) =>
            (t != null ? t.minSpeed : 2) * Mathf.Lerp(SpeedDull, SpeedSharp, w != null ? w.sharpness : 0.5f);
        public static float AngleAllowed(WeaponDef w) => Mathf.Lerp(AngleStrict, AngleForgiving, w != null ? w.control : 0.5f);

        // ---------- Technique ----------
        const float EdgePerfect = 5, EdgeWorst = 45;     // degrees
        const float ControlHelp = 0.3f;                  // control 1 hides this share of the error
        const float EdgeWeight = 0.65f, EdgeWeightGuide = 0.45f; // the rest is centrality or the marked line
        const float GuideAngleFree = 4, GuideAngleWorst = 40;    // degrees
        const float GuideOffsetFree = 0.08f;             // of the target's size

        // ---------- Speed ----------
        const float SpeedAtLimit = 35;                   // points for only just cutting through

        // ---------- Style ----------
        const float ArcFrom = 25, ArcFull = 130;         // degrees of swing
        const float ArcPoints = 50, VarietyPoints = 30, MultiPoints = 15, ComboPoints = 20; // capped at 100
        const float VarietyAngle = 60;                   // this different from the last cuts is full variety
        const float FirstCutVariety = 0.8f;
        const int ComboFull = 10;
        const float SameSwingTime = 0.4f;

        // ---------- Total ----------
        const float TechniqueWeight = 0.45f, SpeedWeight = 0.3f, StyleWeight = 0.25f;
        public const float ComboTime = 3;
        const float ComboStep = 0.1f, MultiplierMax = 3;

        static int combo;
        static float lastTime = float.NegativeInfinity, lastArc;
        static Blade lastBlade;
        static int inSwing;
        static readonly Vector3[] recent = new Vector3[3];
        static int recentCount;

        public static int Combo => combo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetRun()
        {
            combo = recentCount = inSwing = 0;
            lastTime = float.NegativeInfinity; lastArc = 0; lastBlade = null;
            GameEvents.RaiseCombo(0);
        }

        /// A miss, a failed cut or a hit on the player.
        public static void Break()
        {
            if (combo == 0) return;
            combo = recentCount = 0; // variety is judged within a combo, so repeating one exercise is no fault
            GameEvents.RaiseCombo(0);
        }

        /// Lets the combo run out. Game time, so slow motion does not eat it.
        public static void Tick(float time) { if (combo > 0 && time - lastTime > ComboTime) Break(); }

        public static float EdgeAlignment(float degrees) => Mathf.Clamp01(1 - degrees / 90);

        /// distance: from the plane to the centre; half: half the target's size across the plane.
        /// A standing roll may be cut anywhere along its middle.
        public static float Centrality(float distance, float half, bool anchored) =>
            1 - Mathf.InverseLerp(anchored ? 0.6f : 0.1f, 1, distance / Mathf.Max(half, 1e-4f));

        /// degrees: between the cut and the marked line; distance: from its middle; size: the target's radius.
        public static float GuideMatch(float degrees, float distance, float size)
        {
            float angle = 1 - Mathf.InverseLerp(GuideAngleFree, GuideAngleWorst, degrees);
            float offset = 1 - Mathf.InverseLerp(GuideOffsetFree, 0.6f, distance / Mathf.Max(size, 1e-4f));
            return Mathf.Clamp01(angle * Mathf.Lerp(0.4f, 1, offset));
        }

        /// The contact speed that earns full marks. Short blades cannot reach a sword's tip speed, heavy ones swing slower.
        public static float FullSpeed(WeaponDef w)
        {
            if (w == null) return 8;
            float reach = w.bladeStart + w.bladeLength * 0.7f;
            return (4.2f + 6.5f * reach) / Mathf.Sqrt(1 + 0.35f * Mathf.Max(0, w.mass - 1));
        }

        public static Rank ToRank(float total) =>
            total >= 90 ? Rank.S : total >= 78 ? Rank.A : total >= 64 ? Rank.B : total >= 50 ? Rank.C : total >= 35 ? Rank.D : Rank.F;

        /// Fills c.score and extends the combo.
        public static void Score(ref CutInfo c)
        {
            c.score = default;
            var t = c.target;
            if (t != null && t.kind == TargetKind.Menu) return;
            var w = c.blade != null ? c.blade.def : null;
            Tick(c.time);

            float error = (1 - Mathf.Clamp01(c.edgeAlignment)) * 90 * (w != null ? 1 - ControlHelp * w.control : 1);
            float edge = 1 - Mathf.Pow(Mathf.InverseLerp(EdgePerfect, EdgeWorst, error), 0.9f);
            float technique = 100 * Mathf.Lerp(Mathf.Clamp01(c.centrality), edge, t != null && t.hasGuide ? EdgeWeightGuide : EdgeWeight);

            float need = SpeedNeeded(t, w), full = Mathf.Max(FullSpeed(w), need * 1.5f);
            float speed = Mathf.Lerp(SpeedAtLimit, 100, Mathf.Pow(Mathf.InverseLerp(need, full, c.speed), 0.8f));

            bool sameSwing = combo > 0 && c.blade != null && ReferenceEquals(c.blade, lastBlade) && c.time - lastTime < SameSwingTime && c.swingArc >= lastArc;
            inSwing = sameSwing ? inSwing + 1 : 1;
            combo++;
            float style = ArcPoints * Mathf.InverseLerp(ArcFrom, ArcFull, c.swingArc)
                + VarietyPoints * Variety(c.swingDir, sameSwing)
                + MultiPoints * Mathf.Clamp01((inSwing - 1) * 0.67f)
                + ComboPoints * Mathf.Clamp01((combo - 1f) / (ComboFull - 1));
            style = Mathf.Min(style, 100);

            float total = TechniqueWeight * technique + SpeedWeight * speed + StyleWeight * style;
            c.score.technique = Mathf.RoundToInt(technique);
            c.score.speed = Mathf.RoundToInt(speed);
            c.score.style = Mathf.RoundToInt(style);
            c.score.total = Mathf.RoundToInt(total);
            c.score.rank = ToRank(c.score.total);
            c.score.points = Mathf.RoundToInt(c.score.total * (t != null ? t.baseValue : 10) * Mathf.Min(1 + ComboStep * (combo - 1), MultiplierMax));

            lastTime = c.time; lastArc = c.swingArc; lastBlade = c.blade;
            GameEvents.RaiseCombo(combo);
        }

        static float Variety(Vector3 dir, bool sameSwing)
        {
            float best = recentCount == 0 ? FirstCutVariety : 1;
            for (int i = 0; i < recentCount; i++) best = Mathf.Min(best, Vector3.Angle(recent[i], dir) / VarietyAngle);
            // The second target of one swing goes the same way by nature
            if (sameSwing) return Mathf.Max(best, FirstCutVariety);
            for (int i = recent.Length - 1; i > 0; i--) recent[i] = recent[i - 1];
            recent[0] = dir;
            recentCount = Mathf.Min(recentCount + 1, recent.Length);
            return best;
        }
    }
}

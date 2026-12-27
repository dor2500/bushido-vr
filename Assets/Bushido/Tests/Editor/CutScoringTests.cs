using NUnit.Framework;
using UnityEngine;

namespace Bushido.Tests
{
    public class CutScoringTests
    {
        [SetUp] public void Reset() => CutScoring.ResetRun();

        static CutInfo Cut(float time = 0, float degrees = 0, float speed = 12, float central = 1, float arc = 140, Vector3? dir = null) => new CutInfo
        {
            time = time, edgeAlignment = CutScoring.EdgeAlignment(degrees), speed = speed, centrality = central, swingArc = arc,
            swingDir = dir ?? Vector3.right, planeNormal = Vector3.up,
        };

        static CutScore Score(CutInfo c) { CutScoring.Score(ref c); return c.score; }

        [Test]
        public void PerfectSingleCutIsTopRank()
        {
            var s = Score(Cut());
            Assert.AreEqual(100, s.technique);
            Assert.AreEqual(100, s.speed);
            Assert.AreEqual(Rank.S, s.rank);
            Assert.AreEqual(s.total * 10, s.points);
        }

        [Test]
        public void EveryFaultCosts()
        {
            int best = Score(Cut()).total;
            foreach (var c in new[] { Cut(degrees: 25), Cut(speed: 3), Cut(central: 0.3f), Cut(arc: 30) })
            {
                CutScoring.ResetRun();
                Assert.Less(Score(c).total, best - 5);
            }
        }

        [Test]
        public void MoreEdgeErrorNeverScoresHigher()
        {
            int last = 101;
            for (int a = 0; a <= 90; a += 5)
            {
                CutScoring.ResetRun();
                int t = Score(Cut(degrees: a)).technique;
                Assert.LessOrEqual(t, last);
                last = t;
            }
            Assert.Less(last, 40);
        }

        [Test]
        public void ComboGrowsExpiresAndBreaks()
        {
            Score(Cut(0)); Score(Cut(1)); Score(Cut(2));
            Assert.AreEqual(3, CutScoring.Combo);
            CutScoring.Tick(2 + CutScoring.ComboTime * 0.9f);
            Assert.AreEqual(3, CutScoring.Combo);
            CutScoring.Tick(2.1f + CutScoring.ComboTime);
            Assert.AreEqual(0, CutScoring.Combo);
            Score(Cut(10));
            CutScoring.Break();
            Assert.AreEqual(0, CutScoring.Combo);
        }

        [Test]
        public void ComboRaisesItsEvent()
        {
            int seen = -1;
            void On(int n) => seen = n;
            GameEvents.ComboChanged += On;
            try
            {
                Score(Cut(0)); Assert.AreEqual(1, seen);
                Score(Cut(1)); Assert.AreEqual(2, seen);
                CutScoring.Break(); Assert.AreEqual(0, seen);
            }
            finally { GameEvents.ComboChanged -= On; }
        }

        [Test]
        public void VarietyBeatsRepetition()
        {
            Score(Cut(0)); int same = Score(Cut(1)).style;
            CutScoring.ResetRun();
            Score(Cut(0)); int turned = Score(Cut(1, dir: Vector3.down)).style;
            Assert.Greater(turned, same);
        }

        [Test]
        public void ComboMultipliesPoints()
        {
            var a = Score(Cut(0));
            CutScore b = default;
            for (int i = 1; i < 6; i++) b = Score(Cut(i, dir: i % 2 == 0 ? Vector3.right : Vector3.down));
            Assert.Greater(b.points, a.points * 1.3f);
        }

        [Test]
        public void GuideAndCentre()
        {
            Assert.AreEqual(1, CutScoring.GuideMatch(0, 0, 0.1f), 1e-4f);
            Assert.Less(CutScoring.GuideMatch(20, 0, 0.1f), 0.7f);
            Assert.Less(CutScoring.GuideMatch(0, 0.05f, 0.1f), 0.6f);
            Assert.AreEqual(0, CutScoring.GuideMatch(45, 0, 0.1f), 1e-4f);
            Assert.AreEqual(1, CutScoring.Centrality(0.005f, 0.1f, false), 1e-4f);
            Assert.AreEqual(0, CutScoring.Centrality(0.1f, 0.1f, false), 1e-4f);
            Assert.Greater(CutScoring.Centrality(0.05f, 0.1f, true), CutScoring.Centrality(0.05f, 0.1f, false));
        }

        [Test]
        public void SharpAndForgivingWeaponsHelp()
        {
            var dull = new WeaponDef { sharpness = 0, control = 0 };
            var fine = new WeaponDef { sharpness = 1, control = 1 };
            Assert.Less(CutScoring.SpeedNeeded(null, fine), CutScoring.SpeedNeeded(null, dull));
            Assert.Greater(CutScoring.AngleAllowed(fine), CutScoring.AngleAllowed(dull));
            Assert.Less(CutScoring.FullSpeed(new WeaponDef { bladeLength = 0.2f, mass = 0.3f }), CutScoring.FullSpeed(new WeaponDef()));
        }

        [Test]
        public void Ranks()
        {
            Assert.AreEqual(Rank.F, CutScoring.ToRank(0));
            Assert.AreEqual(Rank.S, CutScoring.ToRank(100));
            for (int i = 1; i <= 100; i++) Assert.GreaterOrEqual((int)CutScoring.ToRank(i), (int)CutScoring.ToRank(i - 1));
        }
    }
}

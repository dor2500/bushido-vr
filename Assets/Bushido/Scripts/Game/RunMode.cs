using UnityEngine;

namespace Bushido
{
    /// One playable mode. Driven by GameDirector and holding no coroutines, so dropping it stops everything.
    /// Event handlers run inside CutSystem's sweep: they may only record what happened, never spawn or destroy.
    abstract class RunMode
    {
        protected readonly GameDirector game;
        protected readonly Bench bench = new Bench();

        public int Points, Cuts, Misses, BestCombo;
        public int Lives = -1, Wave;
        public float SecondsLeft = -1;
        public bool Done { get; protected set; }
        float technique, speed, style, total;

        protected RunMode(GameDirector g) => game = g;

        public abstract ModeId Id { get; }
        public abstract void Begin();
        public abstract void Tick(float dt);
        public virtual void End() => bench.Clear();
        public virtual void SetVisible(bool visible) { }
        /// The pause menu took the place of whatever menu the mode had open.
        public virtual void Resumed() { }

        public virtual void OnCut(in CutInfo c) { }
        public virtual void OnBounce(Cuttable t, FailReason why) { }
        public virtual void OnMissed(Cuttable t) { }
        public virtual void OnHit() { }

        /// 0..100, decides the final rank.
        public virtual float Grade => Average(total);

        float Average(float sum) => Cuts == 0 ? 0 : sum / Cuts;

        public void Count(in CutInfo c)
        {
            Cuts++;
            Points += c.score.points;
            technique += c.score.technique;
            speed += c.score.speed;
            style += c.score.style;
            total += c.score.total;
        }

        public RunResult Result() => new RunResult
        {
            mode = Id, points = Points, cuts = Cuts, misses = Misses, bestCombo = BestCombo,
            technique = Average(technique), speed = Average(speed), style = Average(style),
            rank = CutScoring.ToRank(Grade),
        };
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Waves of opponents with a boss every fifth. Between waves a target can be cut to win a life back.
    class DuelMode : RunMode
    {
        enum Phase { Wait, Fight, Breather, Fallen }

        readonly List<Enemy> alive = new List<Enemy>();
        readonly List<Enemy> all = new List<Enemy>();
        Phase phase;
        float timer = Tuning.DuelFirstWait, spawnIn, grace;
        int toSpawn, spot;
        bool hit, healed;

        public DuelMode(GameDirector g) : base(g) => Lives = Tuning.DuelLives;
        public override ModeId Id => ModeId.Duel;

        // Clean cuts alone give at most 70; the rest has to be earned by surviving
        public override float Grade => Mathf.Min(100, base.Grade * 0.7f + Mathf.Clamp(Wave - 1, 0, 10) * 3f);

        public override void Begin() => UIDirector.Prompt("הרם את הלהב. הם באים", Tuning.DuelFirstWait);

        public override void OnHit() => hit = true;

        public override void OnCut(in CutInfo c)
        {
            if (phase == Phase.Breather && bench.Owns(c.target)) healed = true;
        }

        public override void Tick(float dt)
        {
            grace -= dt;
            timer -= dt;
            for (int i = alive.Count - 1; i >= 0; i--) if (alive[i] == null || !alive[i].Alive) alive.RemoveAt(i);

            if (hit)
            {
                hit = false;
                if (phase == Phase.Fight && grace <= 0)
                {
                    grace = Tuning.DuelHitGrace;
                    if (--Lives <= 0) { Fall(); return; }
                }
            }

            switch (phase)
            {
                case Phase.Wait:
                    if (timer <= 0) StartWave();
                    break;
                case Phase.Fight:
                    spawnIn -= dt;
                    if (toSpawn > 0 && spawnIn <= 0 && alive.Count < Tuning.DuelAtOnce(Wave))
                    {
                        toSpawn--;
                        spawnIn = Tuning.DuelSpawnGap;
                        var e = EnemyFactory.Spawn(Wave, FreeLane());
                        if (e != null) { alive.Add(e); all.Add(e); }
                    }
                    if (toSpawn == 0 && alive.Count == 0) StartBreather();
                    break;
                case Phase.Breather:
                    if (healed)
                    {
                        healed = false;
                        if (Lives < Tuning.DuelLives) { Lives++; UIDirector.Prompt("הרוח שבה אליך", 1.4f); }
                        timer = Mathf.Min(timer, 1.8f);
                    }
                    if (timer <= 0) { bench.Clear(); StartWave(); }
                    break;
                case Phase.Fallen:
                    if (timer <= 0) Done = true;
                    break;
            }
        }

        // The next lane that nobody already in the fight is standing in
        Vector3 FreeLane()
        {
            Vector3 at = StageBuilder.EnemySpawn(spot++);
            for (int tries = 0; tries < 7; tries++)
            {
                bool free = true;
                foreach (var e in alive)
                {
                    // Lanes run to the player, so what counts is the gap where they come together
                    Vector3 d = e.transform.position; d.y = 0;
                    if (d.sqrMagnitude < 0.01f || Vector3.Angle(d, at) < 14 || (d - at).magnitude < Tuning.DuelLaneGap) free = false;
                }
                if (free) break;
                at = StageBuilder.EnemySpawn(spot++);
            }
            return at;
        }

        void StartWave()
        {
            Wave++;
            phase = Phase.Fight;
            toSpawn = Tuning.DuelWaveSize(Wave);
            spawnIn = 1f;
            all.RemoveAll(e => e == null);
            bool boss = Wave % Tuning.DuelBossEvery == 0;
            UIDirector.Prompt(boss ? "גל " + Wave + "\nיריב מאסטר" : "גל " + Wave, 1.6f);
            AudioDirector.Play(boss ? "gong" : "taiko", new Vector3(0, 1.5f, 4));
        }

        void StartBreather()
        {
            phase = Phase.Breather;
            timer = Tuning.DuelBreather;
            healed = false;
            Points += Wave * Tuning.DuelWaveBonus;
            bench.Place(TargetKind.Fruit, -1, 0, 1);
            UIDirector.Prompt(Lives < Tuning.DuelLives ? "נשום. חתוך את הפרי וקבל חיים" : "נשום. חתוך את הפרי", 2.5f);
        }

        void Fall()
        {
            phase = Phase.Fallen;
            timer = 2.2f;
            foreach (var e in alive) if (e != null) e.Retreat();
            UIDirector.Prompt("נפלת בגל " + Wave, 2f);
            AudioDirector.Play("gong", new Vector3(0, 1.5f, 4));
        }

        public override void End()
        {
            base.End();
            foreach (var e in all) if (e != null) Object.Destroy(e.gameObject);
            all.Clear();
            alive.Clear();
        }
    }
}

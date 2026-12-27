using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Ninety seconds of thrown targets. Everything is timed by when a target reaches the player, not by when it
    /// is launched, so patterns keep their rhythm. Each pattern starts on the side where the last swing ended.
    class FlowMode : RunMode
    {
        struct Shot
        {
            public float arrive, air;
            public TargetKind kind;
            public Vector3 at;
        }

        static readonly TargetKind[] Bag =
        {
            TargetKind.Fruit, TargetKind.WaterBottle, TargetKind.Fruit, TargetKind.Paper, TargetKind.Fruit,
            TargetKind.MilkBottle, TargetKind.Fruit, TargetKind.Lantern, TargetKind.Fruit,
        };

        readonly List<Shot> queue = new List<Shot>(32);
        float elapsed = -Tuning.FlowLeadIn, next = 0.6f;
        int side, last = -1, rests, prepared;
        bool dual, warned;

        public FlowMode(GameDirector g) : base(g) { }
        public override ModeId Id => ModeId.Flow;

        // Beautiful cuts are worth little if half the targets get through
        public override float Grade => base.Grade * Mathf.Lerp(0.35f, 1f, Cuts / Mathf.Max(1f, Cuts + Misses));

        public override void Begin()
        {
            side = SaveData.Current.rightHanded ? 1 : -1;
            dual = SaveData.Current.dualWield;
            SecondsLeft = Tuning.FlowSeconds;
            UIDirector.Prompt("זרום עם הלהב. אל תיתן לדבר לעבור", 2.2f);
        }

        static float Heat(float t) => Mathf.SmoothStep(0, 1, t / (Tuning.FlowSeconds * 0.9f));

        public override void Tick(float dt)
        {
            // One spare per frame during the lead-in, so the first throws do not hitch
            if (elapsed < 0 && prepared < Bag.Length) game.Mover.Prepare(Bag[prepared++]);

            bool leading = elapsed < 0;
            elapsed += dt;
            SecondsLeft = Mathf.Clamp(Tuning.FlowSeconds - elapsed, 0, Tuning.FlowSeconds);
            if (leading && elapsed >= 0) AudioDirector.Play("gong", new Vector3(0, 1.5f, 4));
            if (!warned && SecondsLeft < 10) { warned = true; AudioDirector.Play("taiko", new Vector3(0, 1.5f, 4)); }

            while (next < Tuning.FlowSeconds - 0.4f && next < elapsed + Tuning.FlowAirStart + 1) AddPattern();
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                var s = queue[i];
                if (elapsed < s.arrive - s.air) continue;
                queue.RemoveAt(i);
                Launch(s, s.arrive - elapsed);
            }
            if (elapsed > Tuning.FlowSeconds && queue.Count == 0 && (game.Mover.InAir == 0 || elapsed > Tuning.FlowSeconds + 6)) Done = true;
        }

        void Launch(in Shot s, float air)
        {
            var from = s.kind == TargetKind.Shuriken
                ? new Vector3(s.at.x * 2.2f, s.at.y + 0.15f, 8f)
                : new Vector3(s.at.x * 1.7f, Mathf.Max(0.35f, s.at.y - 0.75f), 4.6f);
            game.Mover.Throw(s.kind, from, s.at, Mathf.Max(0.3f, air));
        }

        // x and y in -1..1 of comfortable reach
        void Put(float when, TargetKind kind, float x, float y)
        {
            float air = Mathf.Lerp(Tuning.FlowAirStart, Tuning.FlowAirEnd, Heat(when));
            queue.Add(new Shot
            {
                arrive = when,
                air = kind == TargetKind.Shuriken ? air * 0.8f : air,
                kind = kind,
                at = new Vector3(x * Tuning.FlowReachX, Tuning.Chest + y * Tuning.FlowReachY,
                    Mathf.Lerp(Tuning.HitZMax, Tuning.HitZMin, Mathf.Abs(x))),
            });
        }

        static TargetKind Any() => Bag[Random.Range(0, Bag.Length)];

        void AddPattern()
        {
            float heat = Heat(next);
            float beat = Mathf.Lerp(Tuning.FlowBeatStart, Tuning.FlowBeatEnd, heat);
            float turn = Mathf.Max(Tuning.FlowMinTurnGap, beat);
            float swing = Mathf.Max(Tuning.FlowMinSwingGap, beat * 0.28f);
            float t = next;
            int s = side;

            // Two rests split the run into three acts
            if (rests < 2 && next > Tuning.FlowSeconds * (rests + 1) / 3f)
            {
                rests++;
                Put(t + 0.8f, TargetKind.Lantern, 0, 0.3f);
                next = t + 2.4f;
                return;
            }

            int count = heat < 0.12f ? 2 : heat < 0.35f ? 5 : heat < 0.6f ? 7 : 8;
            int p = Random.Range(0, count);
            if (p == last) p = (p + 1) % count;
            last = p;
            if (p == 4 && !dual) p = 0;

            switch (p)
            {
                case 0: // side to side
                    for (int i = 0; i < 4; i++, s = -s, t += turn)
                        Put(t, Any(), s * (i < 2 ? 0.8f : 0.5f), (i & 1) == 0 ? 0.3f : -0.2f);
                    break;
                case 1: // two side by side in one swing
                    for (int i = 0; i < 2; i++, s = -s, t += turn * 1.2f)
                    {
                        float y = Random.Range(-0.3f, 0.5f);
                        Put(t, TargetKind.Fruit, -0.36f, y);
                        Put(t, TargetKind.Fruit, 0.36f, y);
                    }
                    break;
                case 2: // one long falling diagonal
                    for (int i = 0; i < 3; i++, t += swing) Put(t, TargetKind.Fruit, s * (0.85f - i * 0.85f), 0.8f - i * 0.8f);
                    s = -s;
                    t += turn - swing;
                    break;
                case 3: // and back up
                    for (int i = 0; i < 3; i++, t += swing) Put(t, TargetKind.Fruit, s * (0.85f - i * 0.85f), -0.7f + i * 0.75f);
                    s = -s;
                    t += turn - swing;
                    break;
                case 4: // one for each hand, never crossed
                    for (int i = 0; i < 3; i++, t += turn * 1.1f)
                    {
                        float y = (i - 1) * 0.5f;
                        Put(t, TargetKind.Fruit, -0.95f, y);
                        Put(t, TargetKind.Fruit, 0.95f, -y);
                    }
                    break;
                case 5: // shuriken volley
                    for (int i = 0; i < 3; i++, s = -s, t += turn) Put(t, TargetKind.Shuriken, s * 0.45f, Random.Range(-0.1f, 0.5f));
                    break;
                case 6: // an X: two on the way down, two on the way back
                    for (int k = 0; k < 2; k++, s = -s)
                    {
                        Put(t, Any(), s * 0.6f, 0.7f);
                        Put(t + swing, Any(), -s * 0.6f, -0.6f);
                        t += swing + turn;
                    }
                    break;
                default: // a tight stream down the middle, closed by a harvest of three
                    for (int i = 0; i < 4; i++, s = -s, t += Tuning.FlowMinTurnGap) Put(t, TargetKind.Fruit, s * 0.35f, (i - 1.5f) * 0.3f);
                    t += turn * 0.5f;
                    for (int i = -1; i <= 1; i++) Put(t, TargetKind.Fruit, i * 0.7f, 0.1f);
                    s = -s;
                    t += turn;
                    break;
            }
            side = s;
            next = t + beat * Mathf.Lerp(0.7f, 0.25f, heat);
        }
    }
}

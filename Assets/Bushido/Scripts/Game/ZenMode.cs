using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Bushido
{
    /// Free practice: choose what appears, cut as long as you like, nothing can be lost.
    class ZenMode : RunMode
    {
        static readonly (string label, TargetKind kind, bool thrown)[] Choices =
        {
            ("טטאמי", TargetKind.Tatami, false), ("במבוק", TargetKind.Bamboo, false), ("פירות", TargetKind.Fruit, false),
            ("פירות באוויר", TargetKind.Fruit, true), ("בקבוקי מים", TargetKind.WaterBottle, false), ("בקבוקי חלב", TargetKind.MilkBottle, false),
            ("שוריקן", TargetKind.Shuriken, true),
            ("עץ", TargetKind.Tree, false), ("נרות", TargetKind.Candle, false), ("פנסים", TargetKind.Lantern, false),
            ("חבל", TargetKind.Rope, false), ("נייר", TargetKind.Paper, false), ("יריב", TargetKind.Enemy, false),
        };
        const int PerPage = 7;

        int choice = -1;                 // -1 while choosing, Choices.Length = a bit of everything
        float timer;
        int page, side = 1, enemies;
        Enemy enemy;

        public ZenMode(GameDirector g) : base(g) { }
        public override ModeId Id => ModeId.Zen;

        public override void Begin() => Choose();

        public void Choose()
        {
            Leave();
            choice = -1;
            var items = new List<(string, Action)>();
            for (int i = page * PerPage; i < Mathf.Min(Choices.Length, (page + 1) * PerPage); i++)
            {
                int pick = i;
                items.Add((Choices[i].label, () => Pick(pick)));
            }
            if (page == 1) items.Add(("מכל דבר", () => Pick(Choices.Length)));
            items.Add(("עוד", () => { page = 1 - page; Choose(); }));
            game.Menu.Open("מה חותכים");
            game.Menu.Row(Tuning.RowHigh, items.GetRange(0, 4).ToArray());
            game.Menu.Row(Tuning.RowLow, items.GetRange(4, items.Count - 4).ToArray());
        }

        void Pick(int i)
        {
            choice = i;
            timer = 0.4f;
            OfferChange();
            if (i >= Choices.Length || Choices[i].thrown || Choices[i].kind == TargetKind.Enemy) return;
            var kind = Choices[i].kind;
            int count = kind == TargetKind.Tree ? 1 : 3;
            for (int k = 0; k < count; k++) if (count == 1 || !Bench.UnderChoice(k)) bench.Place(kind, -1, k, count);
        }

        void OfferChange()
        {
            float side = SaveData.Current.rightHanded ? -1 : 1;
            game.Menu.Open();
            game.Menu.Add("החלף מטרה", Choose, side * Tuning.SideAngle, Tuning.MenuRadius, Tuning.SideDrop);
        }

        public override void Resumed() { if (choice < 0) Choose(); else OfferChange(); }

        public override void Tick(float dt)
        {
            if (choice < 0) return;
            bench.Tick(dt, Tuning.ZenRespawn);
            timer -= dt;
            if (timer > 0) return;

            if (choice >= Choices.Length)
            {
                // A bit of everything: standing targets that change after every cut, and something in the air
                if (bench.Empty) for (int k = 0; k < 3; k += 2) if (!Bench.UnderChoice(k)) bench.PlaceAny(k, 3);
                Throw(Random.value < 0.3f ? TargetKind.Shuriken : TargetKind.Fruit);
                timer = Tuning.ZenThrowGap * 2;
            }
            else if (Choices[choice].thrown)
            {
                Throw(Choices[choice].kind);
                timer = Tuning.ZenThrowGap;
            }
            else if (Choices[choice].kind == TargetKind.Enemy)
            {
                timer = 1.5f;
                if (enemy == null || !enemy.Alive) enemy = EnemyFactory.Spawn(1 + enemies / 2, StageBuilder.EnemySpawn(enemies++));
            }
        }

        void Throw(TargetKind kind)
        {
            side = -side;
            bool star = kind == TargetKind.Shuriken;
            game.Mover.Throw(kind, new Vector3(side * 0.4f, Tuning.Chest - (star ? 0 : 0.7f), star ? 7.5f : 4.6f),
                new Vector3(side * Random.Range(0.05f, 0.28f), Tuning.Chest + Random.Range(-0.1f, 0.15f), 0.72f), star ? 1.6f : 1.8f);
        }

        void Leave()
        {
            bench.Clear();
            game.Mover.Clear();
            if (enemy != null) UnityEngine.Object.Destroy(enemy.gameObject);
            enemy = null;
        }

        public override void End() => Leave();
    }
}

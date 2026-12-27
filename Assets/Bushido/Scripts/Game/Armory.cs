using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Weapons float on an arc, hilt down. Touching a hilt puts it in that hand; with the mouse, a fruit under
    /// each weapon does the same. The trial view swaps the weapons for things to cut.
    class Armory : MonoBehaviour
    {
        class Shown
        {
            public WeaponDef def;
            public Transform root;
            public HebrewText name;
            public float angle, phase;
        }

        static readonly string[] StatNames = { "אורך", "קלות", "חדות", "שליטה" };

        GameDirector game;
        readonly Bench bench = new Bench();
        readonly List<Shown> shown = new List<Shown>();
        readonly bool[] armed = new bool[2];      // a hand must leave the weapons before it can take one
        readonly int[] near = { -1, -1 };
        readonly Transform[] fills = new Transform[4];
        Transform panel;
        HebrewText panelName, panelText;
        WeaponDef described;
        bool open, testing;
        int page, pickHand;

        static int PerPage => Tuning.ArmoryPage;
        static bool Mouse => Tuning.Mouse;
        static int Pages => Mathf.Max(1, Mathf.CeilToInt(WeaponCatalog.All.Count / (float)PerPage));

        public void Init(GameDirector g) => game = g;

        public void Open()
        {
            Close();
            open = true;
            pickHand = SaveData.Current.MainHand;
            // Start on the page of the weapon in hand
            var held = WeaponCatalog.Get(SaveData.Current.Weapon(pickHand));
            for (int i = 0; i < WeaponCatalog.All.Count; i++) if (WeaponCatalog.All[i] == held) page = i / PerPage;
            BuildPanel();
            Describe(held ?? WeaponCatalog.All[0]);
            ShowPage();
        }

        public void Close()
        {
            open = testing = false;
            bench.Clear();
            ClearPage();
            if (panel != null) Destroy(panel.gameObject);
            panel = null;
            described = null;
        }

        /// One step back inside the armoury. False when already at its first view.
        public bool Back()
        {
            if (!testing) return false;
            StopTest();
            return true;
        }

        // ---------- Weapon page ----------
        void ClearPage()
        {
            foreach (var s in shown) if (s.root != null) Destroy(s.root.gameObject);
            shown.Clear();
            armed[0] = armed[1] = false;
            near[0] = near[1] = -1;
        }

        static float HiltHeight => Mouse ? Tuning.Eye - 0.06f : Tuning.Chest - 0.08f;

        void ShowPage()
        {
            ClearPage();
            page = (page % Pages + Pages) % Pages;
            int first = page * PerPage, count = Mathf.Min(PerPage, WeaponCatalog.All.Count - first);
            for (int i = 0; i < count; i++)
            {
                var def = WeaponCatalog.All[first + i];
                var s = new Shown { def = def, angle = (i - (count - 1) * 0.5f) * Tuning.ArmoryStep, phase = i * 1.3f };
                s.root = new GameObject("Shown " + def.id).transform;
                s.root.SetParent(transform, false);
                s.root.position = Kit.OnArc(s.angle, Tuning.ArmoryRadius, HiltHeight);
                s.root.rotation = Quaternion.Euler(0, s.angle, 0);
                var model = WeaponFactory.Build(def).transform;
                model.SetParent(s.root, false);
                // Blade up, flat side to the player so its shape can be judged
                model.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
                if (Mouse) model.localScale = Vector3.one * Tuning.ArmoryMouseScale;
                s.name = HebrewText.Create(s.root, Kit.Wrap(def.nameHe, 11), Mouse ? 0.029f : 0.034f, Kit.Bone, TextAnchor.UpperCenter);
                s.name.transform.localPosition = new Vector3(0, Mouse ? -0.29f : -0.2f, -0.03f);
                Kit.FacePlayer(s.name.transform);
                shown.Add(s);
            }
            MarkHeld();
            Controls();
        }

        void MarkHeld()
        {
            var d = SaveData.Current;
            foreach (var s in shown) s.name.Color = s.def.id == d.weaponLeft || s.def.id == d.weaponRight ? Kit.Gold : Kit.Bone;
        }

        void Controls()
        {
            var d = SaveData.Current;
            var row = new List<(string, Action)>();
            if (Pages > 1) row.Add(("עוד " + (page + 1) + "/" + Pages, () => { page++; ShowPage(); }));
            row.Add(("נסה", StartTest));
            string twin = MissingTwin(out int free);
            if (twin != null) row.Add(("קח גם את האח", () => { Equip(free, WeaponCatalog.Get(twin)); Controls(); }));
            if (!Mouse) row.Add(("החלף ידיים", Swap));
            if (d.dualWield) row.Add(("יד אחת", () => { Equip(1 - d.MainHand, null); Controls(); }));
            if (Mouse) row.Add((pickHand == 1 ? "ליד ימין" : "ליד שמאל", () => { pickHand = 1 - pickHand; Controls(); }));
            row.Add(("חזרה", GameDirector.ToMenu));

            game.Menu.Open();
            if (Mouse)
            {
                foreach (var s in shown)
                {
                    var def = s.def;
                    game.Menu.Add(null, () => { Equip(pickHand, def); Controls(); }, s.angle, Tuning.MenuRadius, 0.22f - Tuning.ChestBelowEye);
                }
                // Two columns beside the weapons, up to three choices each
                for (int i = 0; i < row.Count; i++)
                    game.Menu.Add(row[i].Item1, row[i].Item2, i % 2 == 0 ? Tuning.SideAngle : -Tuning.SideAngle, Tuning.MenuRadius, -0.46f + i / 2 * 0.24f);
            }
            else game.Menu.Row(0.3f, 0.62f, 17f, row);
        }

        // The brothers are a pair: holding one offers the other
        static string MissingTwin(out int free)
        {
            var d = SaveData.Current;
            for (int h = 0; h < 2; h++)
            {
                free = 1 - h;
                string twin = d.Weapon(h) == "brothers_a" ? "brothers_b" : d.Weapon(h) == "brothers_b" ? "brothers_a" : null;
                if (twin != null && d.Weapon(free) != twin && WeaponCatalog.Get(twin) != null) return twin;
            }
            free = 0;
            return null;
        }

        void Equip(int hand, WeaponDef def)
        {
            var d = SaveData.Current;
            d.SetWeapon(hand, def?.id);
            WeaponFactory.Equip(hand, def);
            // Never leave the player with two empty hands
            if (def == null && d.Weapon(1 - hand) == "") { Equip(1 - hand, WeaponCatalog.All[0]); return; }
            d.Save();
            if (def != null)
            {
                Describe(def);
                Services.Rig?.Haptic(hand, 0.6f, 0.08f);
                AudioDirector.Play("ui", Kit.OnArc(0, Tuning.ArmoryRadius, Tuning.Chest));
                if (MissingTwin(out _) != null) UIDirector.Prompt("לחרב הזאת יש אח. קח גם אותו ליד השנייה", 3f);
            }
            MarkHeld();
        }

        void Swap()
        {
            var d = SaveData.Current;
            string left = d.weaponLeft, right = d.weaponRight;
            d.rightHanded = !d.rightHanded;
            pickHand = d.MainHand;
            d.SetWeapon(0, right);
            d.SetWeapon(1, left);
            WeaponFactory.Equip(0, WeaponCatalog.Get(right));
            WeaponFactory.Equip(1, WeaponCatalog.Get(left));
            d.Save();
            Controls();
        }

        // ---------- Description ----------
        void BuildPanel()
        {
            panel = new GameObject("Description").transform;
            panel.SetParent(transform, false);
            panel.position = Mouse ? new Vector3(0, Tuning.Eye - 0.75f, 1.15f) : new Vector3(0, Tuning.Eye + 1.15f, 2.5f);
            if (Mouse) panel.localScale = Vector3.one * 0.5f;
            Kit.FacePlayer(panel);
            panelName = HebrewText.Create(panel, "", 0.12f, Kit.Gold);
            panelName.transform.localPosition = new Vector3(0, 0.2f, 0);
            panelText = HebrewText.Create(panel, "", 0.068f, Kit.Bone, TextAnchor.UpperRight);
            panelText.transform.localPosition = new Vector3(1.2f, 0.08f, 0);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.05f - i * 0.085f;
                HebrewText.Create(panel, StatNames[i], 0.06f, Kit.Bone, TextAnchor.MiddleRight).transform.localPosition = new Vector3(-0.35f, y, 0);
                Kit.Bar(panel, new Vector3(-0.9f, y, 0.01f), new Vector3(0.62f, 0.034f, 0.004f), Kit.Dim);
                fills[i] = Kit.Bar(panel, Vector3.zero, Vector3.one, Kit.Vermilion);
            }
        }

        void Describe(WeaponDef d)
        {
            if (d == null || d == described) return;
            described = d;
            panelName.Text = d.nameHe;
            panelText.Text = Kit.Wrap(d.descHe, 30);
            Fill(0, (d.bladeStart + d.bladeLength) / 1.2f);
            Fill(1, 1 - (d.mass - 0.2f) / 2.2f);
            Fill(2, d.sharpness);
            Fill(3, d.control);
        }

        // Hebrew reads from the right, so the bars grow from the right too
        void Fill(int i, float v)
        {
            float w = 0.61f * Mathf.Clamp(v, 0.04f, 1);
            fills[i].localPosition = new Vector3(-0.595f - w * 0.5f, 0.05f - i * 0.085f, 0);
            fills[i].localScale = new Vector3(w, 0.026f, 0.006f);
        }

        // ---------- Trying it out ----------
        void StartTest()
        {
            testing = true;
            ClearPage();
            panel.gameObject.SetActive(false);
            if (!Bench.UnderChoice(0)) bench.Place(TargetKind.WaterBottle, -1, 0, 3);
            bench.Place(TargetKind.Tatami, 0, 1, 3);
            if (!Bench.UnderChoice(2)) bench.Place(TargetKind.Fruit, -1, 2, 3);
            game.Menu.Open();
            float side = SaveData.Current.rightHanded ? -1 : 1;
            game.Menu.Add("חזרה לנשקים", StopTest, side * Tuning.SideAngle, Tuning.MenuRadius, Tuning.SideDrop);
        }

        void StopTest()
        {
            testing = false;
            bench.Clear();
            panel.gameObject.SetActive(true);
            ShowPage();
        }

        void Update()
        {
            if (!open) return;
            if (testing) { bench.Tick(Time.deltaTime, 1.2f); return; }

            foreach (var s in shown)
            {
                var p = s.root.position;
                p.y = HiltHeight + Mathf.Sin(Time.time * 1.4f + s.phase) * 0.008f;
                s.root.position = p;
            }
            if (Mouse) HoverMouse(); else for (int h = 0; h < 2; h++) Touch(h);
        }

        void HoverMouse()
        {
            if (Services.Blades.Count == 0) return;
            Vector3 tip = Services.Blades[0].Tip;
            Shown best = null;
            float min = 0.3f;
            foreach (var s in shown)
            {
                float d = Mathf.Abs(tip.x - s.root.position.x);
                if (d < min) { min = d; best = s; }
            }
            if (best != null) Describe(best.def);
        }

        void Touch(int hand)
        {
            Vector3 p = Services.Rig.Hand(hand).position;
            int found = -1;
            float min = 0.3f;
            for (int i = 0; i < shown.Count; i++)
            {
                Vector3 o = shown[i].root.position;
                o.y += Mathf.Clamp(p.y - o.y, -0.15f, 0.12f);   // anywhere along the hilt
                float d = Vector3.Distance(p, o);
                if (d < min) { min = d; found = i; }
            }
            if (found < 0) { armed[hand] = true; near[hand] = -1; return; }
            if (found != near[hand])
            {
                near[hand] = found;
                Describe(shown[found].def);
                Services.Rig.Haptic(hand, 0.2f, 0.02f);
            }
            if (min > Tuning.TouchRadius * 1.6f) armed[hand] = true;
            if (min > Tuning.TouchRadius || !armed[hand]) return;
            armed[hand] = false;
            var def = shown[found].def;
            if (SaveData.Current.Weapon(hand) == def.id) return;
            Equip(hand, def);
            Controls();
        }
    }
}

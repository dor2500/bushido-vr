using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Labelled fruits on an arc: cutting one is choosing it. Runs on unscaled time so it works while paused.
    class CutMenu : MonoBehaviour
    {
        class Item
        {
            public Action act;
            public float angle, radius, drop;   // drop: metres below chest height
            public Transform root;
            public Cuttable fruit;
            public Vector3 fruitScale;
        }

        readonly List<Item> items = new List<Item>();
        HebrewText title;
        Item chosen;
        float age, chosenAt, builtChest;
        bool live;
        int nextVariant;

        /// Starts a new menu in place of the current one. Follow with Row or Add calls.
        public void Open(string heading = null)
        {
            Clear();
            builtChest = Tuning.Chest;
            if (heading == null) return;
            title = HebrewText.Create(transform, heading, 0.12f, Kit.Bone);
            title.transform.position = new Vector3(0, Tuning.Eye + 0.28f, 2.3f);
            Kit.FacePlayer(title.transform);
        }

        public void Row(float drop, float radius, float step, IReadOnlyList<(string label, Action act)> row)
        {
            for (int i = 0; i < row.Count; i++) Add(row[i].label, row[i].act, (i - (row.Count - 1) * 0.5f) * step, radius, drop);
        }

        public void Row(float drop, params (string label, Action act)[] row) => Row(drop, Tuning.MenuRadius, Tuning.MenuStep, row);

        public void Add(string label, Action act, float angle, float radius, float drop)
        {
            var it = new Item { act = act, angle = angle, radius = radius, drop = drop };
            it.root = new GameObject("Choice").transform;
            it.root.SetParent(transform, false);
            it.fruit = TargetFactory.CreateMenuFruit(nextVariant++);
            it.fruit.transform.SetParent(it.root, false);
            // A kiwi must be as easy to choose as a melon
            it.fruitScale = it.fruit.transform.localScale * (Tuning.MenuFruit / it.fruit.radius);
            it.fruit.radius = Tuning.MenuFruit;
            it.fruit.velocity = Vector3.zero;
            it.fruit.enabled = false;   // a blade that already hangs here must not choose by accident
            Place(it);
            if (label != null)
            {
                var text = HebrewText.Create(it.root, label, 0.042f, Kit.Bone, TextAnchor.UpperCenter);
                text.transform.position = it.root.position + Vector3.down * (Tuning.MenuFruit + 0.02f);
                Kit.FacePlayer(text.transform);
            }
            it.fruit.transform.localScale = it.fruitScale * 0.01f;
            items.Add(it);
        }

        static void Place(Item it) => it.root.position = Kit.OnArc(it.angle, it.radius, Tuning.Chest - it.drop);

        void OnEnable() => GameEvents.Cut += OnCut;
        void OnDisable() => GameEvents.Cut -= OnCut;

        void OnCut(CutInfo c)
        {
            if (chosen != null) return;
            foreach (var it in items)
                if (ReferenceEquals(it.fruit, c.target)) { chosen = it; chosenAt = Time.unscaledTime; return; }
        }

        void Update()
        {
            if (items.Count == 0) return;
            // Hitches while a stage loads must not eat the grow-in
            age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (chosen != null)
            {
                float t = (Time.unscaledTime - chosenAt) / Tuning.MenuAfterCut;
                foreach (var it in items)
                {
                    if (it.fruit == null || it == chosen) continue;
                    if (it.fruit.enabled) it.fruit.enabled = false;
                    it.fruit.transform.localScale = it.fruitScale * Mathf.Max(0.01f, 1 - t * 2);
                }
                if (t < 1) return;
                var act = chosen.act;
                Clear();
                act?.Invoke();
                return;
            }

            // The rig may calibrate the eye height after the menu was built
            if (Mathf.Abs(builtChest - Tuning.Chest) > 0.06f)
            {
                float dy = Tuning.Chest - builtChest;
                builtChest = Tuning.Chest;
                foreach (var it in items) Place(it);
                if (title != null) title.transform.position += Vector3.up * dy;
            }

            float grow = Mathf.Clamp01(age / Tuning.MenuGrow);
            bool nowLive = grow >= 1;
            float turn = 25 * Time.unscaledDeltaTime;
            foreach (var it in items)
            {
                if (it.fruit == null) continue;
                if (!live) it.fruit.transform.localScale = it.fruitScale * Mathf.Max(0.01f, grow * (2 - grow));
                if (nowLive && !live) it.fruit.enabled = true;
                it.fruit.transform.Rotate(0, turn, 0, Space.World);
            }
            live = nowLive;
        }

        public void Clear()
        {
            foreach (var it in items)
            {
                if (it.fruit != null) Destroy(it.fruit.gameObject);
                if (it.root != null) Destroy(it.root.gameObject);
            }
            items.Clear();
            if (title != null) Destroy(title.gameObject);
            title = null;
            chosen = null;
            age = 0;
            nextVariant = 0;
            live = false;
        }
    }
}

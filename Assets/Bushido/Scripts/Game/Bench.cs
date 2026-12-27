using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Standing targets within reach: puts them on the floor, on a post or in the air as their kind needs, at a
    /// height that suits the player, and replaces them once they are cut up.
    class Bench
    {
        class Slot
        {
            public Cuttable target;
            public readonly List<GameObject> pieces = new List<GameObject>();
            public Transform prop;
            public TargetKind kind;
            public int variant, index, count;
            public bool mixed, cut;
            public float idle;
        }

        static readonly TargetKind[] Mix =
        {
            TargetKind.Tatami, TargetKind.Bamboo, TargetKind.WaterBottle, TargetKind.MilkBottle, TargetKind.Fruit,
            TargetKind.Rope, TargetKind.Candle, TargetKind.Lantern, TargetKind.Paper,
        };

        static readonly Color Wood = new Color(0.36f, 0.22f, 0.14f);

        readonly List<Slot> slots = new List<Slot>();

        public bool Empty => slots.Count == 0;

        public Cuttable Place(TargetKind kind, int variant, int index, int count)
        {
            if (slots.Count == 0) GameEvents.Cut += OnCut;
            var s = new Slot { kind = kind, variant = variant, index = index, count = count };
            slots.Add(s);
            Fill(s);
            return s.target;
        }

        public void PlaceAny(int index, int count)
        {
            Place(Mix[Random.Range(0, Mix.Length)], -1, index, count);
            slots[slots.Count - 1].mixed = true;
        }

        /// In the narrow mouse view the lone menu fruit hangs over one of the three spots; a target there would
        /// make players choose it by accident.
        public static bool UnderChoice(int index) => Tuning.Mouse && index == (SaveData.Current.rightHanded ? 0 : 2);

        public bool Owns(Cuttable c)
        {
            foreach (var s in slots) if (ReferenceEquals(s.target, c)) return true;
            return false;
        }

        void OnCut(CutInfo c)
        {
            foreach (var s in slots)
            {
                if (!ReferenceEquals(s.target, c.target) && (c.target == null || !s.pieces.Contains(c.target.gameObject))) continue;
                s.cut = true;
                s.idle = 0;
                if (c.pieces != null)
                    foreach (var p in c.pieces) if (p != null && !s.pieces.Contains(p)) s.pieces.Add(p);
                return;
            }
        }

        /// Replaces each target a while after its last cut, so a roll can be cut down in several strokes.
        public void Tick(float dt, float respawn)
        {
            foreach (var s in slots)
            {
                if (!s.cut) continue;
                s.idle += dt;
                if (s.idle < respawn) continue;
                Vacate(s);
                if (s.mixed) { s.kind = Mix[Random.Range(0, Mix.Length)]; s.variant = -1; }
                Fill(s);
            }
        }

        static void Fill(Slot s)
        {
            int variant = s.variant;
            // Not every variant suits standing practice: guided rolls belong to a lesson, umbrellas to the air
            if (variant < 0 && s.kind == TargetKind.Tatami) variant = Random.Range(0, TargetFactory.FirstGuidedTatami);
            if (variant < 0 && s.kind == TargetKind.Paper) variant = Random.Range(0, 2);
            var c = s.target = TargetFactory.Create(s.kind, variant);
            s.cut = false;
            s.idle = 0;

            Vector3 at = StageBuilder.PedestalSpot(s.index, s.count);
            float chest = Tuning.Chest;
            if (c.anchored)
            {
                // For a seated player the stand sinks into the floor until the middle is in reach
                c.transform.position = at;
                at.y += Mathf.Min(0, chest + 0.08f - c.Center.y);
                c.transform.position = at;
                return;
            }

            var mesh = c.GetComponent<MeshFilter>().sharedMesh.bounds;
            at.y = s.kind == TargetKind.Lantern || s.kind == TargetKind.Paper ? chest : chest - 0.1f;
            c.transform.position = at - mesh.center;
            if (s.kind == TargetKind.Shuriken) return;

            var prop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(prop.GetComponent<Collider>());
            prop.name = "Stand";
            s.prop = prop.transform;
            if (s.kind == TargetKind.Lantern || s.kind == TargetKind.Paper)
            {
                prop.GetComponent<MeshRenderer>().sharedMaterial = Look.Ink(Color.black);
                float low = at.y + mesh.extents.y;
                prop.transform.position = new Vector3(at.x, low + 0.6f, at.z);
                prop.transform.localScale = new Vector3(0.004f, 0.6f, 0.004f);
            }
            else
            {
                prop.GetComponent<MeshRenderer>().sharedMaterial = Look.Toon(Wood);
                float top = at.y - mesh.extents.y;
                prop.transform.position = new Vector3(at.x, top * 0.5f, at.z);
                prop.transform.localScale = new Vector3(0.13f, top * 0.5f, 0.13f);
                Look.AddOutline(prop);
            }
        }

        static void Vacate(Slot s)
        {
            if (s.target != null) Discard(s.target.gameObject);
            foreach (var p in s.pieces) if (p != null) Discard(p);
            s.pieces.Clear();
            if (s.prop != null) Object.Destroy(s.prop.gameObject);
            s.target = null;
            s.prop = null;
        }

        /// Takes a target or a piece of one out of play for good. Never call it from a cut event.
        public static void Discard(GameObject g)
        {
            g.SetActive(false);
            Object.Destroy(g);
        }

        public void Clear()
        {
            if (slots.Count > 0) GameEvents.Cut -= OnCut;
            foreach (var s in slots) Vacate(s);
            slots.Clear();
        }
    }
}

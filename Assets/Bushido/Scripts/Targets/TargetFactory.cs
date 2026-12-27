using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Bushido
{
    /// Builds every cuttable object except enemies.
    ///
    /// OWNERSHIP: the meshes, materials and textures here are cached and shared by all copies of a target.
    /// Slicing must produce NEW meshes and leave the source mesh alone. Never destroy or modify the mesh,
    /// materials or insideMaterial of an object made here (use sharedMesh and sharedMaterials, not mesh);
    /// destroy only the GameObject. The same goes for the meshes on its attachments.
    ///
    /// Every child of a target is an attachment. Its transform.position is the point that decides which
    /// half it belongs to: a branch pivots where it leaves the trunk, a stand pivots on the floor.
    public static partial class TargetFactory
    {
        class Part
        {
            public string name;
            public Mesh mesh;
            public Material[] mats;
            public Vector3 pos;
            public bool outline;
        }

        class Spec
        {
            public string name;
            public Mesh mesh;
            public Material[] mats;
            public Material inside;
            public CutMatter matter;
            public Color juice;
            public float value, minSpeed, radius, outline = 0.003f, spin;
            public Vector3 center, guideNormal = Vector3.up, guidePoint;
            public int maxCuts = 1;
            public bool anchored, guide;
            public readonly List<Part> parts = new List<Part>();

            public Spec Attach(string part, TargetMesh m, Vector3 pos, bool outlined, params Material[] materials)
            {
                parts.Add(new Part { name = part, mesh = m.Build("Target/" + name + "/" + part, out _, out _), mats = materials, pos = pos, outline = outlined });
                return this;
            }
        }

        static readonly Dictionary<(TargetKind, int), Spec> specs = new Dictionary<(TargetKind, int), Spec>();
        static readonly TargetKind[] kinds =
        {
            TargetKind.Fruit, TargetKind.Tatami, TargetKind.Bamboo, TargetKind.MilkBottle, TargetKind.WaterBottle, TargetKind.Shuriken,
            TargetKind.Tree, TargetKind.Lantern, TargetKind.Rope, TargetKind.Candle, TargetKind.Paper
        };

        /// Tatami variants from here on carry a painted diagonal guide line.
        public const int FirstGuidedTatami = 3;

        public static int VariantCount(TargetKind k)
        {
            switch (k)
            {
                case TargetKind.Tatami: return 7;
                case TargetKind.Fruit: case TargetKind.Menu: return 11;
                case TargetKind.Shuriken: return 4;
                case TargetKind.WaterBottle: return 2;
                case TargetKind.Rope: return 2;
                case TargetKind.Paper: return 4;
                case TargetKind.Enemy: return 0;
                default: return 3;
            }
        }

        public static Cuttable Create(TargetKind k, int variant = -1)
        {
            if (Array.IndexOf(kinds, k) < 0) throw new ArgumentException("TargetFactory cannot build " + k);
            return Spawn(k, k, variant);
        }

        /// A fruit that acts as a menu choice: easy to cut, worth nothing. The caller adds text and onCut.
        public static Cuttable CreateMenuFruit(int variant)
        {
            var c = Spawn(TargetKind.Fruit, TargetKind.Menu, variant);
            c.baseValue = 0;
            c.minSpeed = 1;
            return c;
        }

        static Cuttable Spawn(TargetKind source, TargetKind kind, int variant)
        {
            int n = VariantCount(source);
            Spec s = Get(source, variant < 0 ? UnityEngine.Random.Range(0, n) : variant % n);
            var go = new GameObject(s.name);
            go.SetActive(false); // it registers as a live target only once it is fully set up
            go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = s.mats;
            var c = go.AddComponent<Cuttable>();
            c.kind = kind;
            c.matter = s.matter;
            c.insideMaterial = s.inside;
            c.juice = s.juice;
            c.baseValue = s.value;
            c.minSpeed = s.minSpeed;
            c.radius = s.radius;
            c.centerLocal = s.center;
            c.maxCuts = s.maxCuts;
            c.anchored = s.anchored;
            c.hasGuide = s.guide;
            c.guideNormalLocal = s.guideNormal;
            c.guidePointLocal = s.guidePoint;
            // Before the children exist: AddOutline is recursive, and leaves and flames are not worth the extra pass
            Look.AddOutline(go, s.outline);
            foreach (var p in s.parts)
            {
                var child = new GameObject(p.name);
                child.transform.SetParent(go.transform, false);
                child.transform.localPosition = p.pos;
                child.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                child.AddComponent<MeshRenderer>().sharedMaterials = p.mats;
                if (p.outline) Look.AddOutline(child, 0.0025f);
            }
            if (s.spin != 0) go.AddComponent<TargetSpin>().degreesPerSecond = s.spin;
            go.SetActive(true);
            return c;
        }

        /// Prepares everything without a hitch: textures are painted on a worker thread and uploaded one per frame,
        /// then meshes are built one target per frame. Create works at any time, before or during this.
        public static IEnumerator Warmup()
        {
            var names = new List<string>(TargetPaint.Names);
            Task.Run(TargetPaint.Precompute);
            foreach (string name in names)
            {
                while (!TargetPaint.Ready(name)) yield return null;
                TargetPaint.Get(name);
                yield return null;
            }
            foreach (var k in kinds)
                for (int i = 0; i < VariantCount(k); i++)
                {
                    Get(k, i);
                    yield return null;
                }
        }

        static Spec Get(TargetKind k, int variant)
        {
            if (specs.TryGetValue((k, variant), out var s) && s.mesh != null) return s;
            switch (k)
            {
                case TargetKind.Tatami: s = Tatami(variant); break;
                case TargetKind.Bamboo: s = Bamboo(variant); break;
                case TargetKind.Tree: s = Tree(variant); break;
                case TargetKind.MilkBottle: s = Milk(variant); break;
                case TargetKind.WaterBottle: s = Water(variant); break;
                case TargetKind.Fruit: s = Fruit(variant); break;
                case TargetKind.Shuriken: s = Shuriken(variant); break;
                case TargetKind.Lantern: s = Lantern(variant); break;
                case TargetKind.Rope: s = Rope(variant); break;
                case TargetKind.Candle: s = Candle(variant); break;
                default: s = Paper(variant); break;
            }
            specs[(k, variant)] = s;
            return s;
        }

        static Spec Make(string name, TargetMesh m, CutMatter matter, float value, float minSpeed, Color juice, Material inside, params Material[] mats)
        {
            var s = new Spec { name = name, matter = matter, value = value, minSpeed = minSpeed, juice = juice, inside = inside, mats = mats };
            s.mesh = m.Build("Target/" + name, out s.center, out s.radius);
            return s;
        }

        static Material Toon(string tex, float gloss = 0, float rim = 0.5f) => Look.Toon(Color.white, TargetPaint.Get(tex), gloss, rim);
        static Color Rgb(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1);
    }
}

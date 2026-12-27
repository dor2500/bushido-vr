using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Bushido.Tests
{
    /// The parts that need the engine: real meshes, and whole swings through Blade and CutSystem.
    public class CutSystemTests
    {
        readonly List<Object> made = new List<Object>();
        readonly List<CutInfo> cuts = new List<CutInfo>();
        readonly List<FailReason> fails = new List<FailReason>();
        CutSystem system;
        Blade blade;
        Material skin, inside;

        [SetUp]
        public void SetUp()
        {
            Services.Targets.Clear(); Services.Blades.Clear();
            CutScoring.ResetRun();
            cuts.Clear(); fails.Clear();
            system = New("CutSystem").AddComponent<CutSystem>();
            Call(system, "Awake"); Call(system, "OnEnable");
            GameEvents.Cut += OnCut; GameEvents.CutFailed += OnFailed;
            blade = New("Blade").AddComponent<Blade>();
            blade.def = new WeaponDef();
            Services.Blades.Add(blade);
            skin = new Material(Shader.Find("Hidden/InternalErrorShader")); inside = new Material(skin);
            made.Add(skin); made.Add(inside);
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Cut -= OnCut; GameEvents.CutFailed -= OnFailed;
            Call(system, "OnDisable");
            Services.Targets.Clear(); Services.Blades.Clear();
            foreach (var g in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (g.name.EndsWith(" piece")) Object.DestroyImmediate(g.gameObject);
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        void OnCut(CutInfo c)
        {
            cuts.Add(c);
            // Cuttable registers itself only in play mode
            Services.Targets.Remove(c.target);
            foreach (var p in c.pieces) if (p.TryGetComponent<Cuttable>(out var again)) Services.Targets.Add(again);
        }
        void OnFailed(Cuttable t, Blade b, FailReason r) => fails.Add(r);

        GameObject New(string name) { var g = new GameObject(name); made.Add(g); return g; }

        // Edit mode does not run these by itself
        static void Call(object o, string method) =>
            o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(o, null);

        Mesh ToMesh(SliceBuffers b)
        {
            var m = new Mesh { name = "Test" };
            MeshSlicer.Write(b, m);
            made.Add(m);
            return m;
        }

        Cuttable Target(SliceBuffers shape, Vector3 at, TargetKind kind = TargetKind.Tatami)
        {
            var g = New("Target");
            g.transform.position = at;
            g.AddComponent<MeshFilter>().sharedMesh = ToMesh(shape);
            g.AddComponent<MeshRenderer>().sharedMaterial = skin;
            var c = g.AddComponent<Cuttable>();
            c.kind = kind; c.insideMaterial = inside; c.minSpeed = 2;
            c.centerLocal = g.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            if (!Services.Targets.Contains(c)) Services.Targets.Add(c);
            return c;
        }

        /// Moves the blade from one place to another, one test frame per step.
        void Swing(Vector3 from, Vector3 to, Vector3 along, Vector3 edge, int frames)
        {
            blade.Skip();
            var rot = Quaternion.LookRotation(along, -edge);
            for (int i = 0; i <= frames; i++)
            {
                blade.transform.SetPositionAndRotation(Vector3.Lerp(from, to, i / (float)frames), rot);
                Call(blade, "LateUpdate");
                Call(system, "LateUpdate");
            }
        }

        static readonly Vector3 L = new Vector3(-0.8f, 1, 0.2f), R = new Vector3(0.8f, 1, 0.2f);

        [Test]
        public void MeshSliceRoundTrip()
        {
            var src = ToMesh(TestShapes.Bottle());
            Assert.IsTrue(MeshSlicer.Slice(src, new Vector3(0.2f, 1, 0), new Vector3(0, 0.1f, 0), out var p, out var n));
            made.Add(p); made.Add(n);
            Assert.AreEqual(2, p.subMeshCount); Assert.AreEqual(2, n.subMeshCount);
            Assert.Greater(p.GetTriangles(1).Length, 0);
            Assert.Greater(p.bounds.min.y, 0.08f); Assert.Less(n.bounds.max.y, 0.12f);
            Assert.AreEqual(p.vertexCount, p.normals.Length); Assert.AreEqual(p.vertexCount, p.uv.Length); Assert.AreEqual(p.vertexCount, p.colors32.Length);
            Assert.IsFalse(MeshSlicer.Slice(src, Vector3.up, Vector3.up, out var none, out _));
            Assert.IsNull(none);
        }

        [Test]
        public void SwingCutsOnceThroughTheMiddle([Values(1, 3, 12)] int frames)
        {
            var t = Target(TestShapes.Sphere(0.05f, 16, 10), new Vector3(0, 1, 0.75f));
            Swing(L, R, Vector3.forward, Vector3.right, frames);
            Assert.AreEqual(1, cuts.Count);
            Assert.AreEqual(0, fails.Count);
            var c = cuts[0];
            Assert.AreEqual(1, Mathf.Abs(c.planeNormal.y), 1e-3f);
            Assert.Greater(c.swingDir.x, 0.999f);
            Assert.Greater(c.edgeAlignment, 0.99f);
            Assert.Greater(c.centrality, 0.95f);
            Assert.Less((c.point - new Vector3(0, 1, 0.75f)).magnitude, 0.01f);
            Assert.AreEqual(2, c.pieces.Length);
            Assert.IsFalse(t.gameObject.activeSelf);
            var mats = c.pieces[0].GetComponent<MeshRenderer>().sharedMaterials;
            Assert.AreEqual(2, mats.Length); Assert.AreSame(inside, mats[1]);
        }

        [Test]
        public void EmptyCornersOfTheBoundsDoNotCount()
        {
            // An L: the swing passes through the gap, inside the bounding sphere
            var shape = TestShapes.Cells("###", "#..", "#..");
            var t = Target(shape, new Vector3(-1.5f, 0, 0.2f));
            Swing(new Vector3(1.2f, 4, 0), new Vector3(1.2f, 2.2f, 0), Vector3.forward, Vector3.down, 8);
            Assert.AreEqual(0, cuts.Count + fails.Count);
            Assert.IsTrue(t.gameObject.activeSelf);
        }

        [Test]
        public void FlatBladeBounces()
        {
            Target(TestShapes.Sphere(0.05f, 16, 10), new Vector3(0, 1, 0.75f));
            Swing(L, R, Vector3.forward, Vector3.up, 6);
            Assert.AreEqual(0, cuts.Count);
            CollectionAssert.AreEqual(new[] { FailReason.FlatEdge }, fails);
        }

        [Test]
        public void BackEdgeCutsOnlyWhenDoubleEdged()
        {
            Target(TestShapes.Sphere(0.05f, 16, 10), new Vector3(0, 1, 0.75f));
            Swing(L, R, Vector3.forward, Vector3.left, 6);
            Assert.AreEqual(0, cuts.Count);
            blade.def.doubleEdged = true;
            Swing(L, R, Vector3.forward, Vector3.left, 6);
            Assert.AreEqual(1, cuts.Count);
        }

        [Test]
        public void TipOnlyIsAScratch()
        {
            Target(TestShapes.Sphere(0.05f, 16, 10), new Vector3(0, 1, 0.2f + 0.12f + 0.72f + 0.04f));
            Swing(L, R, Vector3.forward, Vector3.right, 6);
            Assert.AreEqual(0, cuts.Count + fails.Count);
        }

        [Test]
        public void VetoBlocks()
        {
            var t = Target(TestShapes.Sphere(0.05f, 16, 10), new Vector3(0, 1, 0.75f));
            t.canCut = c => false;
            Swing(L, R, Vector3.forward, Vector3.right, 6);
            CollectionAssert.AreEqual(new[] { FailReason.Blocked }, fails);
            Assert.IsTrue(t.gameObject.activeSelf);
        }

        [Test]
        public void OneSwingCutsSeveralTargets()
        {
            for (int i = -1; i <= 1; i++) Target(TestShapes.Sphere(0.05f, 12, 8), new Vector3(i * 0.25f, 1, 0.75f));
            Swing(L, R, Vector3.forward, Vector3.right, 4);
            Assert.AreEqual(3, cuts.Count);
            Assert.AreEqual(3, CutScoring.Combo);
            Assert.Less(cuts[0].point.x, cuts[1].point.x);
        }

        [Test]
        public void MenuCutsScoreNothingAndCallBack()
        {
            var t = Target(TestShapes.Sphere(0.05f, 16, 10), new Vector3(0, 1, 0.75f), TargetKind.Menu);
            int called = 0;
            t.onCut = c => called++;
            Swing(L, R, Vector3.forward, Vector3.right, 6);
            Assert.AreEqual(1, called); Assert.AreEqual(1, cuts.Count);
            Assert.AreEqual(0, cuts[0].score.points); Assert.AreEqual(0, CutScoring.Combo);
        }

        [Test]
        public void AnchoredBaseStaysWithItsStand()
        {
            var t = Target(TestShapes.Cylinder(0.05f, 1.5f, 16), new Vector3(0, 0.2f, 0.75f));
            t.anchored = true; t.maxCuts = 3;
            var stand = New("Stand"); stand.transform.SetParent(t.transform, false);
            var top = New("Top"); top.transform.SetParent(t.transform, false); top.transform.localPosition = Vector3.up * 1.5f;
            Swing(L, R, Vector3.forward, Vector3.right, 6);
            Assert.AreEqual(1, cuts.Count);
            var low = stand.transform.parent.gameObject;
            Assert.AreNotSame(low, top.transform.parent.gameObject);
            Assert.AreEqual(new Vector3(0, 0.2f, 0.75f), low.transform.position);
            var again = low.GetComponent<Cuttable>();
            Assert.IsTrue(again.enabled && again.anchored);
            Assert.AreEqual(2, again.maxCuts);
        }

        [Test]
        public void MultiCutTargetNeedsANewSwing()
        {
            var t = Target(TestShapes.Cylinder(0.05f, 1.5f, 16), new Vector3(0, 0.2f, 0.75f));
            t.anchored = true; t.maxCuts = 3;
            Swing(L, R, Vector3.forward, Vector3.right, 6);
            Assert.AreEqual(1, cuts.Count);
            // Back the other way and lower, edge turned: a second swing on the standing half
            Swing(R + Vector3.down * 0.3f, L + Vector3.down * 0.3f, Vector3.forward, Vector3.left, 6);
            var low = cuts.FindAll(c => c.target.anchored); // the falling half may be caught as well
            Assert.AreEqual(2, low.Count);
            Assert.AreEqual(2, low[1].pieces[0].GetComponent<MeshFilter>().sharedMesh.subMeshCount, "caps share one submesh");
        }

        float Lowest(GameObject g)
        {
            float low = float.MaxValue;
            foreach (var v in g.GetComponent<MeshFilter>().sharedMesh.vertices) low = Mathf.Min(low, g.transform.TransformPoint(v).y);
            return low;
        }

        [Test]
        public void PiecesLandOnTheFloorAndDisappear()
        {
            Target(TestShapes.Cells("###", "#..", "#.."), new Vector3(-0.1f, 0.95f, 0.7f)).transform.localScale = Vector3.one * 0.1f;
            Swing(L + Vector3.up * 0.02f, R + Vector3.up * 0.02f, Vector3.forward, Vector3.right, 6);
            Assert.AreEqual(1, cuts.Count);
            bool landed = false;
            for (int i = 0; i < 2000; i++)
            {
                Call(system, "LateUpdate");
                int alive = 0;
                foreach (var p in cuts[0].pieces)
                {
                    if (p == null) continue;
                    alive++;
                    float low = Lowest(p);
                    Assert.Greater(low, -0.03f, "sank into the floor");
                    if (low < 0.01f) landed = true;
                }
                if (alive == 0) { Assert.IsTrue(landed); return; }
            }
            Assert.Fail("pieces never went away");
        }

        [Test]
        public void TreeTopplesAwayFromThePlayer()
        {
            var t = Target(TestShapes.Cylinder(0.05f, 2, 12), new Vector3(0, 0, 0.75f), TargetKind.Tree);
            t.anchored = true;
            // A cut that slopes down toward the player must still not fall on them
            Swing(L, R, new Vector3(0, -0.2f, 1).normalized, Vector3.right, 6);
            Assert.AreEqual(1, cuts.Count);
            var top = cuts[0].pieces[0].transform.position.y >= 0 && cuts[0].planeNormal.y > 0 ? cuts[0].pieces[0] : cuts[0].pieces[1];
            for (int i = 0; i < 150 && top != null && top.transform.up.y > 0.2f; i++) Call(system, "LateUpdate");
            Assert.IsTrue(top != null, "gone before it fell");
            Assert.LessOrEqual(top.transform.up.y, 0.2f, "still standing");
            Assert.Greater(top.transform.up.z, 0);
        }
    }
}

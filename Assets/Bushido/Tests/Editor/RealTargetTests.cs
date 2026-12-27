using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Bushido.Tests
{
    /// Every shape the game really cuts, sliced from many sides.
    public class RealTargetTests
    {
        public static IEnumerable<TestCaseData> Kinds()
        {
            foreach (TargetKind k in Enum.GetValues(typeof(TargetKind)))
                if (k != TargetKind.Enemy && k != TargetKind.Menu)
                    for (int v = 0; v < TargetFactory.VariantCount(k); v++) yield return new TestCaseData(k, v).SetName("Real_" + k + "_" + v);
        }

        [TestCaseSource(nameof(Kinds))]
        public void SlicesClean(TargetKind kind, int variant)
        {
            var c = TargetFactory.Create(kind, variant);
            try
            {
                var mesh = c.GetComponent<MeshFilter>().sharedMesh;
                var r = new System.Random(5);
                float F() => (float)(r.NextDouble() * 2 - 1);
                Bounds b = mesh.bounds;
                float tol = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 1e-5f;
                double worst = 0;
                for (int i = 0; i < 40; i++)
                {
                    var n = new Vector3(F(), F(), F());
                    if (i % 8 == 0) n = i % 16 == 0 ? Vector3.up : Vector3.right;
                    Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3(F(), F(), F())) * (i % 8 == 0 ? 0 : 0.6f);
                    var w = System.Diagnostics.Stopwatch.StartNew();
                    bool hit = MeshSlicer.Prepare(mesh, n, p, false);
                    if (i > 2) worst = Math.Max(worst, w.Elapsed.TotalMilliseconds);
                    if (!hit) continue;
                    float v = TestShapes.Volume(MeshSlicer.Source);
                    Assert.Greater(v, 0, "faces point inwards");
                    Assert.AreEqual(0, TestShapes.OpenEdges(MeshSlicer.Source, tol), "the target itself is not closed");
                    Assert.AreEqual(v, TestShapes.Volume(MeshSlicer.Positive) + TestShapes.Volume(MeshSlicer.Negative), v * 0.004f, "volume, cut " + i);
                    Assert.AreEqual(0, TestShapes.OpenEdges(MeshSlicer.Positive, tol), "open half, cut " + i);
                    Assert.AreEqual(0, TestShapes.OpenEdges(MeshSlicer.Negative, tol), "open half, cut " + i);
                }
                Debug.Log($"{kind} {variant}: {mesh.triangles.Length / 3} triangles, slowest cut {worst:0.0} ms");
            }
            finally { UnityEngine.Object.DestroyImmediate(c.gameObject); }
        }
    }
}

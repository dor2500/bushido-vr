using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Bushido.Tests
{
    /// The cut itself, on plain buffers. MeshTests covers the way through UnityEngine.Mesh.
    public class MeshSlicerTests
    {
        static readonly SliceBuffers P = new SliceBuffers(), N = new SliceBuffers();

        const int Planes = 60;

        static float Size(SliceBuffers b)
        {
            Vector3 lo = b.verts[0], hi = lo;
            foreach (var v in b.verts) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
            return Mathf.Max(hi.x - lo.x, Mathf.Max(hi.y - lo.y, hi.z - lo.z));
        }

        static void Check(SliceBuffers src, Vector3 n, Vector3 p, string what)
        {
            n = n.normalized;
            Assert.IsTrue(MeshSlicer.Split(src, n, p, false, P, N), what + ": missed");
            float size = Size(src), v = TestShapes.Volume(src), tol = size * 1e-5f;
            Assert.AreEqual(v, TestShapes.Volume(P) + TestShapes.Volume(N), Mathf.Abs(v) * 2e-3f, what + ": volume");
            Assert.AreEqual(0, TestShapes.OpenEdges(P, tol), what + ": positive half is open");
            Assert.AreEqual(0, TestShapes.OpenEdges(N, tol), what + ": negative half is open");
            foreach (var q in P.verts) Assert.GreaterOrEqual(Vector3.Dot(q - p, n), -tol * 2, what + ": positive side");
            foreach (var q in N.verts) Assert.LessOrEqual(Vector3.Dot(q - p, n), tol * 2, what + ": negative side");
            TestShapes.CapArea(N, n, out float sn, out float an);
            TestShapes.CapArea(P, -n, out float sp, out float ap);
            Assert.AreEqual(sn, sp, size * size * 1e-5f, what + ": caps differ");
            Assert.AreEqual(an, sn, size * size * 2e-5f, what + ": cap overlaps or is flipped");
            Assert.AreEqual(ap, sp, size * size * 2e-5f, what + ": cap overlaps or is flipped");
            foreach (var h in new[] { P, N })
            {
                Assert.AreEqual(src.SubCount + 1, h.SubCount);
                Assert.AreEqual(h.verts.Count, h.normals.Count);
                Assert.AreEqual(h.verts.Count, h.uvs.Count);
                Assert.AreEqual(h.verts.Count, h.colors.Count);
                Vector3 facing = h == P ? -n : n;
                foreach (int i in h.Sub(h.SubCount - 1))
                {
                    Assert.Greater(Vector3.Dot(h.normals[i], facing), 0.999f, what + ": cap normal");
                    Assert.IsTrue(h.uvs[i].x >= 0 && h.uvs[i].x <= 1 && h.uvs[i].y >= 0 && h.uvs[i].y <= 1, what + ": cap uv");
                }
            }
        }

        public static IEnumerable<TestCaseData> Shapes()
        {
            TestCaseData C(string name, SliceBuffers b) => new TestCaseData(b).SetName("Slice_" + name);
            yield return C("Box", TestShapes.Box());
            yield return C("U", TestShapes.U());
            yield return C("Ring", TestShapes.Cells("###", "#.#", "###"));
            yield return C("ManyHoles", TestShapes.Cells("#########", "#.#.#.#.#", "#########", "#..#.#..#", "#########", "#.##.##.#", "#########"));
            yield return C("Island", TestShapes.Cells("#####", "#...#", "#.#.#", "#...#", "#####"));
            yield return C("Comb", TestShapes.Cells("#########", "#.#.#.#.#", "#.#.#.#.#", "#.#.#.#.#"));
            yield return C("Cylinder", TestShapes.Cylinder(0.1f, 1, 24));
            yield return C("Sphere", TestShapes.Sphere(0.05f, 32, 20));
            yield return C("Torus", TestShapes.Torus(1, 0.3f, 32, 14));
            yield return C("Bottle", TestShapes.Bottle());
            yield return C("Straw", TestShapes.Straw());
        }

        [TestCaseSource(nameof(Shapes))]
        public void RandomPlanes(SliceBuffers src)
        {
            var r = new System.Random(7);
            float F() => (float)(r.NextDouble() * 2 - 1);
            for (int i = 0; i < Planes; i++)
            {
                // Aim between two random corners so the plane always goes through the solid
                Vector3 a = src.verts[r.Next(src.verts.Count)], b = src.verts[r.Next(src.verts.Count)];
                var n = new Vector3(F(), F(), F());
                if (n.magnitude < 0.1f || Mathf.Abs(Vector3.Dot(b - a, n.normalized)) < Size(src) * 0.01f) continue;
                Check(src, n, Vector3.Lerp(a, b, 0.2f + 0.6f * (float)r.NextDouble()), "plane " + i);
            }
        }

        [TestCaseSource(nameof(Shapes))]
        public void PlanesThroughCorners(SliceBuffers src)
        {
            var r = new System.Random(11);
            int done = 0;
            for (int i = 0; i < Planes * 5 && done < Planes; i++)
            {
                Vector3 a = src.verts[r.Next(src.verts.Count)], b = src.verts[r.Next(src.verts.Count)], c = src.verts[r.Next(src.verts.Count)];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.magnitude < Size(src) * Size(src) * 0.01f) continue;
                n /= n.magnitude;
                float lo = 0, hi = 0;
                foreach (var v in src.verts) { float d = Vector3.Dot(v - a, n); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
                if (hi < Size(src) * 1e-3f || lo > -Size(src) * 1e-3f) continue; // a face of the hull: nothing to cut
                Check(src, n, a, "corners " + i);
                done++;
            }
            Assert.Greater(done, 5);
        }

        [Test]
        public void PlaneAlongInnerFaces()
        {
            // These planes contain whole faces and touch corners from both sides
            foreach (var src in new[] { TestShapes.U(), TestShapes.Cells("###", "#.#", "###"), TestShapes.Cells("#..", "##.", "###"), TestShapes.Cells("##.", ".##") })
            {
                Check(src, Vector3.up, new Vector3(0, 1, 0), "y=1");
                Check(src, Vector3.down, new Vector3(0, 1, 0), "y=1 flipped");
                Check(src, Vector3.right, new Vector3(1, 0, 0), "x=1");
                Check(src, new Vector3(1, 1, 0), new Vector3(1, 1, 0), "diagonal");
                Check(src, new Vector3(1, -1, 0), new Vector3(1, 1, 0), "other diagonal");
            }
        }

        [Test]
        public void KnownVolumes()
        {
            Check(TestShapes.Box(), Vector3.up, new Vector3(0, 0.25f, 0), "box");
            Assert.AreEqual(0.75f, TestShapes.Volume(P), 1e-5f);
            Assert.AreEqual(0.25f, TestShapes.Volume(N), 1e-5f);
            Check(TestShapes.Cells("###", "#.#", "###"), Vector3.forward, new Vector3(0, 0, 0.5f), "ring");
            TestShapes.CapArea(N, Vector3.forward, out float area, out _);
            Assert.AreEqual(8, area, 1e-4f, "the hole must stay open");
        }

        [Test]
        public void BottleStaysHollow()
        {
            Check(TestShapes.Bottle(), Vector3.up, new Vector3(0, 0.1f, 0), "bottle");
            TestShapes.CapArea(N, Vector3.up, out float area, out _);
            float outer = 0.04f + 0.005f * 0.1f / 0.15f, inner = 0.036f + 0.005f * 0.096f / 0.144f;
            Assert.AreEqual(12 * Mathf.Sin(Mathf.PI / 12) * (outer * outer - inner * inner), area, 1e-6f);
        }

        [Test]
        public void MissReturnsFalse()
        {
            var b = TestShapes.Box();
            Assert.IsFalse(MeshSlicer.Split(b, Vector3.up, new Vector3(0, 1.1f, 0), false, P, N));
            Assert.IsFalse(MeshSlicer.Split(b, Vector3.up, new Vector3(0, -0.1f, 0), false, P, N));
            Assert.IsFalse(MeshSlicer.Split(b, Vector3.up, new Vector3(0, 1, 0), false, P, N), "touching a face");
            Assert.IsFalse(MeshSlicer.Split(b, new Vector3(1, 1, 0), new Vector3(1, 1, 0), false, P, N), "touching an edge");
            Assert.IsFalse(MeshSlicer.Split(b, Vector3.zero, Vector3.zero, false, P, N), "no direction");
        }

        [Test]
        public void KeepsSubmeshesAndAttributes()
        {
            var b = TestShapes.New(2);
            var box = TestShapes.Box();
            for (int i = 0; i < box.verts.Count; i += 3)
                TestShapes.Tri(b, box.verts[i], box.verts[i + 1], box.verts[i + 2], box.normals[i].y > 0.5f ? 1 : 0);
            Check(b, Vector3.up, new Vector3(0, 0.5f, 0), "two materials");
            Assert.AreEqual(3, P.SubCount);
            Assert.AreEqual(6, P.Sub(1).Count, "lid stays with the upper half");
            Assert.AreEqual(0, N.Sub(1).Count);
            foreach (int i in P.Sub(0))
            {
                Assert.AreEqual(P.verts[i].x, P.uvs[i].x, 1e-5f);
                Assert.AreEqual(P.verts[i].y, P.uvs[i].y, 1e-5f);
                Assert.AreEqual(200, P.colors[i].r);
                Assert.AreEqual(1, P.normals[i].magnitude, 1e-4f);
            }
        }

        [Test]
        public void SlicingAgainAndAgain()
        {
            var r = new System.Random(3);
            var cur = TestShapes.Torus(1, 0.3f, 24, 10);
            for (int k = 0; k < 5; k++)
            {
                TestShapes.Volume(cur);
                cur.Volume(out Vector3 c);
                var n = new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f).normalized;
                if (!MeshSlicer.Split(cur, n, c, k > 0, P, N)) continue;
                float v = TestShapes.Volume(cur);
                Assert.AreEqual(v, TestShapes.Volume(P) + TestShapes.Volume(N), v * 2e-3f, "cut " + k);
                Assert.AreEqual(0, TestShapes.OpenEdges(P, 3e-5f), "cut " + k);
                Assert.AreEqual(2, P.SubCount, "caps share one submesh");
                var copy = TestShapes.New(2);
                copy.verts.AddRange(P.verts); copy.normals.AddRange(P.normals); copy.uvs.AddRange(P.uvs); copy.colors.AddRange(P.colors);
                copy.Sub(0).AddRange(P.Sub(0)); copy.Sub(1).AddRange(P.Sub(1));
                cur = copy;
            }
        }

        [Test]
        public void OpenMeshDoesNotThrow()
        {
            var b = TestShapes.Cylinder(0.1f, 1, 16);
            b.Sub(0).RemoveRange(30, 45);
            Assert.IsTrue(MeshSlicer.Split(b, new Vector3(0.3f, 1, 0), new Vector3(0, 0.5f, 0), false, P, N));
        }

        [Test]
        public void FastEnough()
        {
            var b = TestShapes.Sphere(0.1f, 50, 31); // 3000 triangles
            MeshSlicer.Split(b, Vector3.up, Vector3.zero, false, P, N);
            var w = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) MeshSlicer.Split(b, new Vector3(1, i * 0.02f, 0.3f), Vector3.zero, false, P, N);
            double ms = w.Elapsed.TotalMilliseconds / 100;
            Console.WriteLine($"{b.Sub(0).Count / 3} triangles: {ms:0.00} ms per cut");
            Assert.Less(ms, 4, "ms per cut"); // the goal is 2; the editor runs unoptimised code
        }
    }
}

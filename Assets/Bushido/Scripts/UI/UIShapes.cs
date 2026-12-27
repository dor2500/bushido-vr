using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// Flat brush shapes that face a viewer looking along +Z. They are opaque and animate by scale, never by fading.
    static class UIShapes
    {
        static readonly List<Vector3> v = new List<Vector3>();
        static readonly List<int> t = new List<int>();

        public static Transform Add(Transform parent, Mesh mesh, Color c, Vector3 localPos)
        {
            var go = new GameObject("Shape");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Look.Unlit(c);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        public static Mesh Rect(float x0, float y0, float x1, float y1)
        {
            Begin();
            Quad(x0, y0, x1, y1);
            return End("Rect");
        }

        /// A dry brush stroke centred on the origin, pressed at the right and running out at the left.
        public static Mesh Stroke(float w, float h, int seed)
        {
            Begin();
            var r = new System.Random(seed);
            const int bristles = 9;
            float b = h / bristles;
            for (int i = 0; i < bristles; i++)
            {
                float y = -h * 0.5f + i * b;
                float edge = Mathf.Abs(i - (bristles - 1) * 0.5f) / bristles; // outer bristles leave the paper first
                float left = -w * 0.5f + w * (0.1f * (float)r.NextDouble() + 0.08f * edge);
                float right = w * 0.5f - w * (0.02f * (float)r.NextDouble() + 0.05f * edge);
                Quad(left, y, right, y + b * 1.02f);
            }
            return End("Stroke");
        }

        /// A pressed ink blot with a few splashes, for the rank stamp and the sun.
        public static Mesh Blot(float radius, float roughness, int splashes, int seed)
        {
            Begin();
            var r = new System.Random(seed);
            Disc(Vector2.zero, radius, 48, roughness, r);
            for (int i = 0; i < splashes; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2, d = radius * (1.12f + 0.3f * (float)r.NextDouble());
                Disc(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, radius * (0.03f + 0.06f * (float)r.NextDouble()), 8, 0.2f, r);
            }
            return End("Blot");
        }

        /// A row of small blade-shaped diamonds, one quad each, so that the index count sets how many show.
        public static Mesh Diamonds(int count, float w, float h, float pitch)
        {
            Begin();
            for (int i = 0; i < count; i++)
            {
                float x = -i * pitch; // lives are read from the right
                int n = v.Count;
                v.Add(new Vector3(x - w * 0.5f, 0)); v.Add(new Vector3(x, h * 0.5f));
                v.Add(new Vector3(x + w * 0.5f, 0)); v.Add(new Vector3(x, -h * 0.5f));
                t.Add(n); t.Add(n + 1); t.Add(n + 2); t.Add(n); t.Add(n + 2); t.Add(n + 3);
            }
            return End("Diamonds");
        }

        /// A closed rod along X.
        public static Mesh Rod(float length, float radius)
        {
            Begin();
            const int seg = 14;
            for (int end = 0; end < 2; end++)
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2 / seg;
                    v.Add(new Vector3((end - 0.5f) * length, Mathf.Sin(a) * radius, Mathf.Cos(a) * radius));
                }
            for (int i = 0; i < seg; i++)
            {
                int j = (i + 1) % seg;
                t.Add(i); t.Add(i + seg); t.Add(j);
                t.Add(j); t.Add(i + seg); t.Add(j + seg);
                if (i == 0 || i == seg - 1) continue;
                t.Add(0); t.Add(i); t.Add(i + 1);
                t.Add(seg); t.Add(seg + i + 1); t.Add(seg + i);
            }
            return End("Rod");
        }

        static void Disc(Vector2 c, float radius, int seg, float roughness, System.Random r)
        {
            int n = v.Count;
            v.Add(c);
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg, d = radius * (1 - roughness * (float)r.NextDouble());
                v.Add(new Vector3(c.x + Mathf.Cos(a) * d, c.y + Mathf.Sin(a) * d));
            }
            for (int i = 0; i < seg; i++) { t.Add(n); t.Add(n + 1 + (i + 1) % seg); t.Add(n + 1 + i); }
        }

        static void Quad(float x0, float y0, float x1, float y1)
        {
            int n = v.Count;
            v.Add(new Vector3(x0, y0)); v.Add(new Vector3(x0, y1)); v.Add(new Vector3(x1, y1)); v.Add(new Vector3(x1, y0));
            t.Add(n); t.Add(n + 1); t.Add(n + 2); t.Add(n); t.Add(n + 2); t.Add(n + 3);
        }

        static void Begin() { v.Clear(); t.Clear(); }

        static Mesh End(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return m;
        }
    }

    static class Ease
    {
        public static float Out(float t) { t = 1 - Mathf.Clamp01(t); return 1 - t * t * t; }
        public static float In(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float InOut(float t) => Mathf.SmoothStep(0, 1, t);
        /// Falls from a larger size onto the paper.
        public static float Stamp(float t) => t <= 0 ? 0.001f : Mathf.Lerp(2.2f, 1, Out(t));
    }
}

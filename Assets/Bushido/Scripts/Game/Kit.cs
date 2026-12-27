using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Bushido
{
    /// Small building blocks shared by the menus and modes.
    static class Kit
    {
        public static readonly Color Bone = new Color(0.95f, 0.91f, 0.8f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.28f);
        public static readonly Color Vermilion = new Color(0.9f, 0.24f, 0.14f);
        public static readonly Color Dim = new Color(0.16f, 0.17f, 0.3f);

        static readonly Dictionary<Color, Material> flat = new Dictionary<Color, Material>();
        static Mesh cube;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { flat.Clear(); cube = null; }

        public static Material Flat(Color c)
        {
            if (!flat.TryGetValue(c, out var m) || m == null) flat[c] = m = Look.Unlit(c);
            return m;
        }

        public static Transform Bar(Transform parent, Vector3 localPos, Vector3 size, Color c)
        {
            if (cube == null)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = p.GetComponent<MeshFilter>().sharedMesh;
                p.SetActive(false);
                Object.Destroy(p);
            }
            var g = new GameObject("Bar", typeof(MeshFilter), typeof(MeshRenderer));
            g.GetComponent<MeshFilter>().sharedMesh = cube;
            g.GetComponent<MeshRenderer>().sharedMaterial = Flat(c);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = size;
            return g.transform;
        }

        /// Turns text so that it reads correctly from where the player's head is.
        public static void FacePlayer(Transform t) =>
            t.rotation = Quaternion.LookRotation(t.position - new Vector3(0, Tuning.Eye, 0));

        /// A point on a circle around the player; 0 degrees is straight ahead, positive is to the right.
        public static Vector3 OnArc(float degrees, float radius, float y)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
        }

        public static string Wrap(string s, int width)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            int line = 0;
            foreach (var word in s.Split(' '))
            {
                if (line > 0 && line + word.Length + 1 > width) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line++; }
                sb.Append(word);
                line += word.Length;
            }
            return sb.ToString();
        }
    }
}

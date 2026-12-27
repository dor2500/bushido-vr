using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// Colour and opacity come from a small texture: one row per colour, alpha along U.
    /// This lets every effect share one material and one draw call without relying on vertex colours.
    internal sealed class FxPalette
    {
        const int W = 32, H = 64;
        readonly Texture2D tex;
        readonly Color32[] keys = new Color32[H], row = new Color32[W];
        readonly int[] lastUse = new int[H];
        readonly int fixedRows;
        int used;

        public Texture2D Texture => tex;

        public FxPalette(params Color[] fixedColors)
        {
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "FxPalette", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            foreach (var c in fixedColors) Write(used++, c);
            fixedRows = used;
            tex.Apply(false);
        }

        void Write(int r, Color32 c)
        {
            keys[r] = c;
            for (int i = 0; i < W; i++) row[i] = new Color32(c.r, c.g, c.b, (byte)(i * 255 / (W - 1)));
            tex.SetPixels32(0, r, W, 1, row);
        }

        public int Row(Color color)
        {
            Color32 c = color;
            for (int i = 0; i < used; i++)
                if (Mathf.Abs(keys[i].r - c.r) + Mathf.Abs(keys[i].g - c.g) + Mathf.Abs(keys[i].b - c.b) < 9) { lastUse[i] = Time.frameCount; return i; }
            int r = used;
            if (used < H) used++;
            else
            {
                r = fixedRows;
                for (int i = fixedRows; i < H; i++) if (lastUse[i] < lastUse[r]) r = i;
            }
            Write(r, c);
            lastUse[r] = Time.frameCount;
            tex.Apply(false);
            return r;
        }

        // Sampling at texel centres keeps rows apart while alpha still blends smoothly
        public static Vector2 UV(int row, float alpha) => new Vector2((0.5f + Mathf.Clamp01(alpha) * (W - 1)) / W, (row + 0.5f) / H);

        public void Dispose() => Object.Destroy(tex);
    }

    /// One world-space mesh rebuilt each frame from fixed arrays. No allocation after the constructor.
    internal sealed class FxBatch
    {
        readonly Vector3[] pos, nrm;
        readonly Vector2[] uv;
        readonly Color32[] white; // the shaders multiply by vertex colour, and its default differs between graphics APIs
        readonly ushort[] idx;
        readonly Mesh mesh;
        readonly GameObject go;
        readonly MeshRenderer renderer;
        int vc, ic;
        public Vector3 Eye;

        const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        public FxBatch(string name, Transform parent, Material mat, int maxVerts, int maxIndices, bool normals)
        {
            pos = new Vector3[maxVerts]; uv = new Vector2[maxVerts]; idx = new ushort[maxIndices];
            if (normals) nrm = new Vector3[maxVerts];
            white = new Color32[maxVerts];
            for (int i = 0; i < maxVerts; i++) white[i] = new Color32(255, 255, 255, 255);
            mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
            mesh.MarkDynamic();
            go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
        }

        public void Begin(Vector3 eye) { vc = ic = 0; Eye = eye; }
        public bool Room(int verts, int indices) => vc + verts <= pos.Length && ic + indices <= idx.Length;

        public int V(Vector3 p, Vector2 t) { pos[vc] = p; uv[vc] = t; return vc++; }
        public int V(Vector3 p, Vector3 n, Vector2 t) { nrm[vc] = n; return V(p, t); }

        public void Tri(int a, int b, int c) { idx[ic++] = (ushort)a; idx[ic++] = (ushort)b; idx[ic++] = (ushort)c; }

        /// Winds the triangle toward the player, so it shows with or without backface culling and never blends twice.
        public void Face(int a, int b, int c)
        {
            Vector3 n = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
            if (Vector3.Dot(n, Eye - pos[a]) >= 0) Tri(a, b, c); else Tri(a, c, b);
        }
        public void FaceQuad(int a, int b, int c, int d) { Face(a, b, c); Face(a, c, d); }

        public void End()
        {
            bool any = ic > 0;
            if (renderer.enabled != any) renderer.enabled = any;
            if (!any) return;
            mesh.Clear(true);
            mesh.SetVertices(pos, 0, vc, Quick);
            if (nrm != null) mesh.SetNormals(nrm, 0, vc, Quick);
            mesh.SetUVs(0, uv, 0, vc, Quick);
            mesh.SetColors(white, 0, vc, Quick);
            mesh.SetIndices(idx, 0, ic, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200);
        }

        public void Dispose() { Object.Destroy(mesh); if (go != null) Object.Destroy(go); }
    }

    /// Own generator, so effects never disturb seeded UnityEngine.Random users.
    internal static class FxRand
    {
        static uint s = 0x6D2B79F5;
        public static float Value { get { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s >> 8) * (1f / 16777216f); } }
        public static float Signed => Value * 2 - 1;
        public static float Range(float a, float b) => a + (b - a) * Value;
        public static int Seed => (int)(Value * 65535);
        public static Vector3 Ball => new Vector3(Signed, Signed, Signed);

        /// Stable 0..1 value, for shapes redrawn every frame.
        public static float Hash(int seed, int i)
        {
            uint h = unchecked((uint)(seed * 73856093) ^ (uint)(i * 19349663));
            h ^= h >> 13; h = unchecked(h * 0x5bd1e995); h ^= h >> 15;
            return (h & 0xFFFFFF) * (1f / 16777216f);
        }
    }
}

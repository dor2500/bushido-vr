using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    // How outlines work: Toon, Metal and Unlit carry an inverted-hull pass that is off by default. AddOutline swaps
    // each renderer's shared material for a cached twin with that pass on. The pass belongs to the material, so
    //  - every submesh is outlined by its own material, and there is no extra GameObject;
    //  - when a mesh is sliced, halves that reuse the materials keep the outline without calling AddOutline again;
    //  - the outline burns away together with an owned, dissolving material.
    // A cap whose insideMaterial has no outline is fine: the hull of the skin around it draws the edge.
    // Glass and Ink draw their own line and are skipped, as is anything transparent (a hull would show through).
    public static partial class Look
    {
        static readonly Dictionary<(Material, float), Material> outlined = new Dictionary<(Material, float), Material>();
        static readonly Dictionary<Material, Material> outlineSource = new Dictionary<Material, Material>();
        static readonly List<Renderer> renderers = new List<Renderer>();
        static readonly List<Material> mats = new List<Material>();
        static readonly Dictionary<Vector3Int, Vector3> smooth = new Dictionary<Vector3Int, Vector3>();
        static readonly List<Vector3> hullVerts = new List<Vector3>();
        static readonly List<Vector3> hullNormals = new List<Vector3>();
        static readonly List<Vector4> hullTangents = new List<Vector4>();

        /// Outlines the object and its children. width is metres at one metre away and grows with distance up to 4 m,
        /// so the line keeps its thickness on screen. Safe to call again, e.g. with another width.
        /// Shared materials are swapped, owned ones are changed in place.
        public static void AddOutline(GameObject g, float width = 0.003f)
        {
            if (!g) return;
            g.GetComponentsInChildren(true, renderers);
            for (int i = 0; i < renderers.Count; i++)
            {
                var r = renderers[i];
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer skin) mesh = skin.sharedMesh;
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f)) mesh = f.sharedMesh;
                if (!mesh) continue;

                r.GetSharedMaterials(mats);
                bool changed = false, any = false;
                for (int k = 0; k < mats.Count; k++)
                {
                    var m = mats[k];
                    if (!m || !IsOurs(m) || m.renderQueue > (int)RenderQueue.GeometryLast) continue;
                    any = true;
                    var o = Outlined(m, width);
                    if (o != m) { mats[k] = o; changed = true; }
                }
                if (changed) r.SetSharedMaterials(mats);
                if (any) BakeHullNormals(mesh);
            }
            renderers.Clear();
            mats.Clear();
        }

        /// The outlined twin of a shared material, for code that assigns materials itself.
        public static Material Outlined(Material m, float width = 0.003f)
        {
            if (!m || !IsOurs(m)) return m;
            if (!shared.Contains(m)) { SetOutline(m, width); return m; }
            if (outlineSource.TryGetValue(m, out var source) && source) m = source;
            if (width <= 0) return m;
            var key = (m, width);
            if (outlined.TryGetValue(key, out var o) && o) return o;
            o = Clone(m);
            SetOutline(o, width);
            shared.Add(o);
            outlineSource[o] = m;
            return outlined[key] = o;
        }

        static void SetOutline(Material m, float width)
        {
            m.SetFloat(Id.OutlineWidth, width);
            m.SetShaderPassEnabled(OutlinePass, width > 0);
        }

        /// Hard edges have split normals, which tears an inverted hull open at the corners. The averaged normal goes
        /// into the tangent, marked with w = 2; a mesh without it (a fresh slice, say) falls back to its own normals.
        public static void BakeHullNormals(Mesh mesh)
        {
            if (!mesh || !mesh.isReadable || mesh.vertexCount == 0 || mesh.vertexCount > 20000) return;
            if (mesh.HasVertexAttribute(VertexAttribute.Tangent))
            {
                mesh.GetTangents(hullTangents);
                if (hullTangents.Count > 0 && hullTangents[0].w > 1.5f) return;
            }
            mesh.GetVertices(hullVerts);
            mesh.GetNormals(hullNormals);
            if (hullNormals.Count != hullVerts.Count) return;

            smooth.Clear();
            for (int i = 0; i < hullVerts.Count; i++)
            {
                var key = Vector3Int.RoundToInt(hullVerts[i] * 10000f);
                smooth.TryGetValue(key, out var sum);
                smooth[key] = sum + hullNormals[i];
            }
            hullTangents.Clear();
            for (int i = 0; i < hullVerts.Count; i++)
            {
                var n = smooth[Vector3Int.RoundToInt(hullVerts[i] * 10000f)];
                // Opposite faces of a thin sheet cancel out
                n = n.sqrMagnitude > 0.01f ? n.normalized : hullNormals[i];
                hullTangents.Add(new Vector4(n.x, n.y, n.z, 2));
            }
            mesh.SetTangents(hullTangents);
        }
    }
}

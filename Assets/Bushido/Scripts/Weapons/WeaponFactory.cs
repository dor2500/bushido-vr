using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    public static class WeaponFactory
    {
        class Model { public Mesh mesh; public Texture2D tex; public Material[] mats; }

        static readonly Dictionary<string, Model> cache = new Dictionary<string, Model>();
        static readonly Blade[] held = new Blade[2];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { cache.Clear(); held[0] = held[1] = null; }

        /// Visual only. Mesh and materials are shared between copies: do not modify or destroy them.
        public static GameObject Build(WeaponDef d)
        {
            var go = new GameObject("Weapon " + d.id);
            var model = GetModel(d);
            go.AddComponent<MeshFilter>().sharedMesh = model.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = model.mats;
            Look.AddOutline(go, 0.0012f);
            return go;
        }

        /// Null clears the hand. WeaponEquipped is raised either way.
        public static Blade Equip(int hand, WeaponDef d)
        {
            hand = hand == 0 ? 0 : 1;
            var old = held[hand];
            held[hand] = null;
            if (old != null)
            {
                // Destroy waits for the end of the frame; hiding takes the blade out of Services.Blades now
                old.gameObject.SetActive(false);
                Object.Destroy(old.gameObject);
            }

            Blade blade = null;
            if (d != null)
            {
                var go = Build(d);
                go.transform.SetParent(Services.Rig?.Hand(hand), false);
                blade = go.AddComponent<Blade>();
                blade.def = d;
                blade.hand = hand;
                held[hand] = blade;
            }
            GameEvents.RaiseWeapon(d, hand);
            return blade;
        }

        static Model GetModel(WeaponDef d)
        {
            // Unity objects may be gone while the dictionary survives
            if (cache.TryGetValue(d.id, out var m) && m.mesh != null && m.tex != null) return m;

            var style = WeaponCatalog.StyleOf(d);
            var parts = new WeaponShape(d, style).m;
            m = new Model { mesh = new Mesh { name = d.id }, tex = new Texture2D(WeaponPaint.W, WeaponPaint.H, TextureFormat.RGBA32, 3, false) };
            m.tex.name = d.id;
            m.tex.wrapMode = TextureWrapMode.Clamp;
            m.tex.filterMode = FilterMode.Bilinear;
            m.tex.anisoLevel = 4;
            m.tex.SetPixels32(WeaponPaint.Pixels(d, style));
            m.tex.Apply(true, true);

            m.mesh.SetVertices(parts.verts);
            m.mesh.SetNormals(parts.normals);
            m.mesh.SetUVs(0, parts.uvs);
            var mats = new List<Material>();
            var used = new List<List<int>>();
            for (int i = 0; i < 3; i++)
                if (parts.tris[i].Count > 0) { used.Add(parts.tris[i]); mats.Add(MaterialFor(i, style, m.tex)); }
            m.mesh.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) m.mesh.SetTriangles(used[i], i);
            m.mesh.RecalculateBounds();
            m.mats = mats.ToArray();
            return cache[d.id] = m;
        }

        static Material MaterialFor(int i, WeaponStyle s, Texture2D tex)
        {
            switch (i)
            {
                case WeaponMesh.SteelMat: return Look.Toon(Color.white, tex, 0.85f, 0.7f);
                case WeaponMesh.FitMat: return Look.Toon(Color.white, tex, 0.2f, 0.5f);
                default: return Look.Unlit(s.glow);
            }
        }
    }
}

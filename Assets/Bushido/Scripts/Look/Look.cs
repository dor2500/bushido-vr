using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// The one source of materials. What Toon, Unlit, Metal, Glass, Ink and Sky return is cached and shared:
    /// never change it. To animate or tweak a material, take a clone with Own and destroy it when done.
    public static partial class Look
    {
        /// Limited cel palette, sRGB.
        public static class Palette
        {
            public static readonly Color Indigo = new Color(0.13f, 0.16f, 0.36f);
            public static readonly Color DeepIndigo = new Color(0.055f, 0.06f, 0.16f);
            public static readonly Color Vermilion = new Color(0.86f, 0.20f, 0.12f);
            public static readonly Color DarkRed = new Color(0.45f, 0.07f, 0.08f);
            public static readonly Color Bone = new Color(0.93f, 0.88f, 0.76f);
            public static readonly Color Paper = new Color(0.97f, 0.93f, 0.82f);
            public static readonly Color Gold = new Color(0.87f, 0.66f, 0.24f);
            public static readonly Color Ink = new Color(0.05f, 0.035f, 0.07f);
            public static readonly Color Straw = new Color(0.80f, 0.69f, 0.40f);
            public static readonly Color Tatami = new Color(0.66f, 0.64f, 0.38f);
            public static readonly Color Bamboo = new Color(0.42f, 0.60f, 0.27f);
            public static readonly Color Leaf = new Color(0.20f, 0.40f, 0.24f);
            public static readonly Color Wood = new Color(0.47f, 0.29f, 0.17f);
            public static readonly Color DarkWood = new Color(0.23f, 0.13f, 0.10f);
            public static readonly Color Stone = new Color(0.45f, 0.45f, 0.52f);
            public static readonly Color Steel = new Color(0.80f, 0.85f, 0.92f);
            public static readonly Color Skin = new Color(0.90f, 0.70f, 0.54f);
            public static readonly Color Moon = new Color(0.98f, 0.95f, 0.82f);
        }

        static class Id
        {
            public static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
            public static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
            public static readonly int Gloss = Shader.PropertyToID("_Gloss");
            public static readonly int Rim = Shader.PropertyToID("_Rim");
            public static readonly int Emission = Shader.PropertyToID("_EmissionColor");
            public static readonly int Dissolve = Shader.PropertyToID("_Dissolve");
            public static readonly int SrcBlend = Shader.PropertyToID("_SrcBlend");
            public static readonly int DstBlend = Shader.PropertyToID("_DstBlend");
            public static readonly int ZWrite = Shader.PropertyToID("_ZWrite");
            public static readonly int Cull = Shader.PropertyToID("_Cull");
            public static readonly int Additive = Shader.PropertyToID("_Additive");
            public static readonly int AlphaOnly = Shader.PropertyToID("_AlphaOnly");
            public static readonly int OutlineWidth = Shader.PropertyToID("_OutlineWidth");
            public static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
        }

        const string OutlinePass = "SRPDefaultUnlit";
        const string DissolveKeyword = "_DISSOLVE";

        static readonly Dictionary<string, Shader> shaders = new Dictionary<string, Shader>();
        static readonly Dictionary<(Color, Texture2D, float, float), Material> toons = new Dictionary<(Color, Texture2D, float, float), Material>();
        static readonly Dictionary<(Color, Texture2D, bool, bool), Material> unlits = new Dictionary<(Color, Texture2D, bool, bool), Material>();
        static readonly Dictionary<(string, Color), Material> simple = new Dictionary<(string, Color), Material>();
        static readonly Dictionary<Material, Material> doubleSided = new Dictionary<Material, Material>();
        static readonly HashSet<Material> shared = new HashSet<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            shaders.Clear(); toons.Clear(); unlits.Clear(); simple.Clear(); doubleSided.Clear(); shared.Clear();
            outlined.Clear(); outlineSource.Clear(); skies.Clear();
            noises.Clear(); brushes.Clear(); papers.Clear(); softDot = stroke = paint = null;
            sun = null; stageReady = false;
        }

        // ---------- Materials ----------

        /// Cel shading in three bands. gloss 0 = matt, 1 = small hard highlight; rim 0..2.
        /// Extra properties for an owned clone: _EmissionColor, _ShadeTint, _Hatch, _Paint, _Band1, _Band2, _Dissolve.
        /// Vertex colours multiply the colour and are read as sRGB.
        public static Material Toon(Color c, Texture2D map = null, float gloss = 0, float rim = 0.5f)
        {
            var key = (c, map, gloss, rim);
            if (toons.TryGetValue(key, out var m) && m) return m;
            m = Make("Toon", c, map);
            m.SetFloat(Id.Gloss, gloss);
            m.SetFloat(Id.Rim, rim);
            return toons[key] = m;
        }

        /// Flat colour. Additive wins over transparent. Vertex colours are used as they come, which is right for
        /// particle, line and trail renderers; for a hand-built mesh with sRGB vertex colours set _VertexGamma to 1 on a clone.
        public static Material Unlit(Color c, Texture2D map = null, bool transparent = false, bool additive = false)
        {
            var key = (c, map, transparent, additive);
            if (unlits.TryGetValue(key, out var m) && m) return m;
            m = Make("Unlit", c, map);
            // Font atlases hold alpha only and sample as black
            if (map && map.format == TextureFormat.Alpha8) m.SetFloat(Id.AlphaOnly, 1);
            if (transparent || additive)
            {
                m.SetFloat(Id.SrcBlend, (float)BlendMode.SrcAlpha);
                m.SetFloat(Id.DstBlend, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                m.SetFloat(Id.ZWrite, 0);
                m.SetFloat(Id.Cull, (float)CullMode.Off);
                m.SetFloat(Id.Additive, additive ? 1 : 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent + (additive ? 10 : 0);
            }
            return unlits[key] = m;
        }

        /// Painted steel: a sky gradient slides over it as it turns.
        public static Material Metal(Color c) => Simple("Metal", c);

        /// Colour alpha is how solid the body looks; 0.15 to 0.3 suits glass. An opaque colour is read as 0.2.
        public static Material Glass(Color c)
        {
            if (c.a >= 0.99f) c.a = 0.2f;
            return Simple("Glass", c);
        }

        /// Flowing ink with a frayed edge. _Dissolve 0..1 and a falling vertex alpha both eat it away.
        public static Material Ink(Color c) => Simple("Ink", c);

        /// Same shared material, drawn from both sides (paper, cloth, leaves).
        public static Material DoubleSided(Material m)
        {
            if (!m) return Toon(Color.white);
            if (doubleSided.TryGetValue(m, out var d) && d) return d;
            d = Clone(m);
            if (d.HasProperty(Id.Cull)) d.SetFloat(Id.Cull, (float)CullMode.Off);
            shared.Add(d);
            return doubleSided[m] = d;
        }

        /// A private clone for per-object animation. The caller destroys it.
        /// Only clones can dissolve: discarding pixels costs early depth rejection on Quest, so shared materials never do it.
        public static Material Own(Material m)
        {
            if (!m) m = Toon(Color.white);
            var o = Clone(m);
            o.EnableKeyword(DissolveKeyword);
            return o;
        }

        static Material Simple(string shader, Color c)
        {
            var key = (shader, c);
            if (simple.TryGetValue(key, out var m) && m) return m;
            return simple[key] = Make(shader, c, null);
        }

        static Material Make(string shader, Color c, Texture2D map)
        {
            EnsureStage();
            var m = new Material(GetShader(shader)) { name = "Bushido " + shader };
            if (m.HasProperty(Id.BaseColor)) m.SetColor(Id.BaseColor, c); else if (m.HasProperty("_Color")) m.color = c;
            if (map && m.HasProperty(Id.BaseMap)) m.SetTexture(Id.BaseMap, map);
            // Only ours: the URP fallback draws its main pass under this very tag
            if (IsOurs(m)) m.SetShaderPassEnabled(OutlinePass, false);
            shared.Add(m);
            return m;
        }

        static Material Clone(Material m)
        {
            var o = new Material(m) { name = m.name };
            // Pass switches are not reliably part of the copy
            bool outline = m.HasProperty(Id.OutlineWidth) && m.GetFloat(Id.OutlineWidth) > 0;
            if (IsOurs(m)) o.SetShaderPassEnabled(OutlinePass, outline);
            return o;
        }

        static bool IsOurs(Material m) => m.HasProperty(Id.OutlineWidth);

        static Shader GetShader(string name)
        {
            if (shaders.TryGetValue(name, out var s) && s) return s;
            s = Resources.Load<Shader>("Bushido/" + name);
            if (!s) s = Shader.Find("Bushido/" + name);
            if (!s || !s.isSupported)
            {
                Debug.LogError($"Look: shader Bushido/{name} is {(s ? "not supported on this GPU" : "missing from Resources/Bushido")}, using a plain fallback");
                foreach (var f in new[] { "Universal Render Pipeline/Unlit", "Sprites/Default", "Hidden/InternalErrorShader" })
                {
                    var alt = Shader.Find(f);
                    if (alt) { s = alt; break; }
                }
            }
            return shaders[name] = s;
        }
    }
}

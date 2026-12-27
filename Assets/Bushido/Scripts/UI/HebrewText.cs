using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// World-space Hebrew text on its own mesh. Reads correctly for a viewer looking along the object's +Z.
    /// The mesh is rebuilt only when the characters change, and without allocating once the glyphs are in the atlas.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class HebrewText : MonoBehaviour
    {
        const float LinePitch = 1.15f;   // in units of the text height
        const float Baseline = 0.22f;    // from the bottom of the line box; centres Hebrew letters in it
        const float OutlineEm = 0.05f;

        class Face { public Font font; public Material mat; }
        static Face display, legible;
        static readonly List<HebrewText> live = new List<HebrewText>();
        static bool rebuilt;
        static HebrewTextDriver driver;

        Face face;
        int px;
        float height, maxWidth;
        TextAnchor anchor;
        Color color = Color.white, outline = Color.black;
        char[] buf = new char[16];
        int len;
        string cached = "";
        bool dirty;

        Mesh mesh;
        Vector3[] pos = new Vector3[0];
        Vector3[] uvs;
        Vector4[] rects;
        Color32[] cols;
        ushort[] tris;
        int glyphs;

        static char[] visual = new char[128];
        static char[] scratch = new char[64];
        static int scratchLen;
        static readonly char[] digits = new char[12];
        static readonly List<int> lines = new List<int>(16); // start, length pairs

        // ---------- API ----------
        public static HebrewText Create(Transform parent, string text, float heightMetres, Color c, TextAnchor anchor = TextAnchor.MiddleCenter)
            => Make(parent, text, heightMetres, c, anchor, false, 0);

        /// Same, in the heavy serif display face.
        public static HebrewText CreateDisplay(Transform parent, string text, float heightMetres, Color c, TextAnchor anchor = TextAnchor.MiddleCenter)
            => Make(parent, text, heightMetres, c, anchor, true, 0);

        /// glyphPixels overrides the atlas size, for text that is scaled by its parent. Keep to 48, 96 or 176.
        internal static HebrewText Make(Transform parent, string text, float h, Color c, TextAnchor anchor, bool displayFace, int glyphPixels)
        {
            LoadFaces();
            var go = new GameObject("Text");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<HebrewText>();
            t.face = displayFace ? display : legible;
            t.height = h;
            t.anchor = anchor;
            t.color = c;
            t.outline = UIColors.Ink;
            // About 25 pixels per degree in the headset, read from 2 to 3 m
            t.px = glyphPixels > 0 ? glyphPixels : h <= 0.075f ? 48 : h <= 0.17f ? 96 : 176;
            t.mesh = new Mesh { name = "Text" };
            t.mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = t.mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = t.face.mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            t.Text = text;
            go.SetActive(true);
            return t;
        }

        public string Text
        {
            get => cached ?? (cached = new string(buf, 0, len));
            set
            {
                scratchLen = 0;
                Push(value);
                if (Commit()) cached = value ?? "";
            }
        }

        public Color Color
        {
            get => color;
            set { if (color == value) return; color = value; Recolor(); }
        }

        /// Transparent removes the outline.
        public Color OutlineColor
        {
            get => outline;
            set { if (outline == value) return; outline = value; Recolor(); }
        }

        public float Alpha
        {
            get => color.a;
            set { if (color.a == value) return; color.a = value; Recolor(); }
        }

        /// Wraps at spaces beyond this width in metres; 0 means no wrapping.
        public float MaxWidth
        {
            get => maxWidth;
            set { if (maxWidth == value) return; maxWidth = value; dirty = true; }
        }

        /// Laid-out size in local metres. Up to date after the frame's LateUpdate, or at once after Refresh.
        public Vector2 Size { get; private set; }

        /// Lays the text out now instead of at the end of the frame.
        public void Refresh() => Flush();

        /// Allocation-free numbers for text that changes often.
        public void SetNumber(int value, string prefix = null, string suffix = null)
        {
            scratchLen = 0;
            Push(prefix); PushNumber(value); Push(suffix);
            Commit();
        }

        /// Minutes and seconds, 1:05.
        public void SetClock(int seconds)
        {
            scratchLen = 0;
            seconds = Mathf.Max(0, seconds);
            PushNumber(seconds / 60); Push(':');
            Push((char)('0' + seconds % 60 / 10)); Push((char)('0' + seconds % 10));
            Commit();
        }

        /// Three numbers on three lines.
        internal void SetColumn(int a, int b, int c)
        {
            scratchLen = 0;
            PushNumber(a); Push('\n'); PushNumber(b); Push('\n'); PushNumber(c);
            Commit();
        }

        // ---------- Character buffer ----------
        static void Push(char c)
        {
            if (scratchLen == scratch.Length) Array.Resize(ref scratch, scratchLen * 2);
            scratch[scratchLen++] = c;
        }

        static void Push(string s)
        {
            if (s != null) for (int i = 0; i < s.Length; i++) Push(s[i]);
        }

        static void PushNumber(int value)
        {
            if (value < 0) Push('-');
            long v = Math.Abs((long)value);
            int n = 0;
            do { digits[n++] = (char)('0' + v % 10); v /= 10; } while (v > 0);
            for (int i = n - 1; i >= 0; i--)
            {
                Push(digits[i]);
                if (i > 0 && i % 3 == 0) Push(',');
            }
        }

        bool Commit()
        {
            if (scratchLen == len)
            {
                int i = 0;
                while (i < len && buf[i] == scratch[i]) i++;
                if (i == len) return false;
            }
            if (buf.Length < scratchLen) buf = new char[Mathf.NextPowerOfTwo(scratchLen)];
            Array.Copy(scratch, buf, scratchLen);
            len = scratchLen;
            cached = null;
            dirty = true;
            return true;
        }

        // ---------- Fonts ----------
        static void LoadFaces()
        {
            if (driver == null)
            {
                driver = new GameObject("HebrewText").AddComponent<HebrewTextDriver>();
                DontDestroyOnLoad(driver.gameObject);
            }
            if (display != null) return;
            var shader = Resources.Load<Shader>("Fonts/BushidoText");
            display = LoadFace("Fonts/SuezOne-Regular", shader);
            legible = LoadFace("Fonts/SecularOne-Regular", shader);
            Font.textureRebuilt += OnRebuilt;
        }

        static Face LoadFace(string path, Shader shader)
        {
            var f = Resources.Load<Font>(path);
            if (f == null)
            {
                Debug.LogError("Missing font " + path);
                f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return new Face { font = f, mat = new Material(shader) { name = f.name, mainTexture = f.material.mainTexture } };
        }

        static void OnRebuilt(Font f)
        {
            Face hit = display != null && f == display.font ? display : legible != null && f == legible.font ? legible : null;
            if (hit == null) return;
            hit.mat.mainTexture = f.material.mainTexture;
            // Every glyph has moved; laying out inside this callback could trigger it again, so only mark
            for (int i = 0; i < live.Count; i++) if (live[i].face == hit) live[i].dirty = true;
            rebuilt = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Font.textureRebuilt -= OnRebuilt;
            display = legible = null;
            driver = null;
            live.Clear();
        }

        /// Requests all glyphs first and builds after, because a request can move glyphs already laid out.
        internal static void Flush()
        {
            for (int pass = 0; pass < 4; pass++)
            {
                rebuilt = false;
                for (int i = 0; i < live.Count; i++) if (live[i].dirty) live[i].RequestGlyphs(pass > 0);
                if (!rebuilt) break;
            }
            for (int i = 0; i < live.Count; i++) if (live[i].dirty) live[i].Build();
        }

        void RequestGlyphs(bool force)
        {
            bool missing = force;
            for (int i = 0; i < len && !missing; i++)
                missing = buf[i] >= ' ' && !face.font.GetCharacterInfo(buf[i], out _, px, FontStyle.Normal);
            // Mirrored brackets differ from the logical text, and early digits keep counters free of allocation
            if (missing) face.font.RequestCharactersInTexture(Text + "0123456789,:+-%()[]", px, FontStyle.Normal);
        }

        void OnEnable() { live.Add(this); dirty = true; }
        void OnDisable() => live.Remove(this);
        void OnDestroy() { if (mesh != null) Destroy(mesh); }

        // ---------- Layout ----------
        float Advance(char c) => face.font.GetCharacterInfo(c, out var ci, px, FontStyle.Normal) ? ci.advance * height / px : 0;

        void BreakLines()
        {
            lines.Clear();
            int start = 0;
            while (start <= len)
            {
                int end = start;
                while (end < len && buf[end] != '\n') end++;
                int s = start;
                if (maxWidth > 0)
                {
                    float w = 0;
                    int space = -1;
                    for (int i = s; i < end; i++)
                    {
                        if (buf[i] == ' ') space = i;
                        w += Advance(buf[i]);
                        if (w <= maxWidth || space <= s) continue;
                        lines.Add(s); lines.Add(space - s);
                        s = space + 1; i = space; w = 0; space = -1;
                    }
                }
                lines.Add(s); lines.Add(end - s);
                start = end + 1;
            }
        }

        void Build()
        {
            dirty = false;
            glyphs = 0;
            BreakLines();
            if (visual.Length < len) visual = new char[Mathf.NextPowerOfTwo(len)];
            EnsureCapacity(len);

            int count = lines.Count / 2, col = (int)anchor % 3, row = (int)anchor / 3;
            float blockH = height * (1 + (count - 1) * LinePitch), widest = 0;
            float top = row == 0 ? 0 : row == 1 ? blockH * 0.5f : blockH;
            float k = height / px, radius = Mathf.Max(1.5f, px * OutlineEm), pad = radius + 1;

            for (int l = 0; l < count; l++)
            {
                int n = Bidi.Reorder(buf, lines[l * 2], lines[l * 2 + 1], visual);
                float w = 0;
                for (int i = 0; i < n; i++) w += Advance(visual[i]);
                widest = Mathf.Max(widest, w);
                float x = col == 0 ? 0 : col == 1 ? -w * 0.5f : -w;
                float y = top - height * (1 - Baseline + l * LinePitch);
                for (int i = 0; i < n; i++)
                {
                    if (!face.font.GetCharacterInfo(visual[i], out var ci, px, FontStyle.Normal)) continue;
                    int gw = ci.maxX - ci.minX, gh = ci.maxY - ci.minY;
                    if (gw > 0 && gh > 0)
                    {
                        // Fills are parked after the space for all outlines and closed up below
                        Quad(glyphs * 4, ci, x, y, k, gw, gh, pad, radius);
                        Quad((len + glyphs) * 4, ci, x, y, k, gw, gh, 0, 0);
                        glyphs++;
                    }
                    x += ci.advance * k;
                }
            }
            if (glyphs < len)
            {
                Array.Copy(pos, len * 4, pos, glyphs * 4, glyphs * 4);
                Array.Copy(uvs, len * 4, uvs, glyphs * 4, glyphs * 4);
                Array.Copy(rects, len * 4, rects, glyphs * 4, glyphs * 4);
            }
            Size = new Vector2(widest, blockH);

            mesh.Clear();
            int verts = glyphs * 8;
            if (verts == 0) return;
            mesh.SetVertices(pos, 0, verts);
            mesh.SetUVs(0, uvs, 0, verts);
            mesh.SetUVs(1, rects, 0, verts);
            FillColors();
            mesh.SetColors(cols, 0, verts);
            mesh.SetIndices(tris, 0, glyphs * 12, MeshTopology.Triangles, 0, true);
        }

        void Quad(int v, CharacterInfo ci, float x, float y, float k, int gw, int gh, float pad, float radius)
        {
            float x0 = x + (ci.minX - pad) * k, x1 = x + (ci.maxX + pad) * k;
            float y0 = y + (ci.minY - pad) * k, y1 = y + (ci.maxY + pad) * k;
            pos[v] = new Vector3(x0, y0); pos[v + 1] = new Vector3(x0, y1);
            pos[v + 2] = new Vector3(x1, y1); pos[v + 3] = new Vector3(x1, y0);

            // Glyphs may lie rotated in the atlas, so the padding follows the glyph's own axes
            Vector2 bl = ci.uvBottomLeft, tl = ci.uvTopLeft, tr = ci.uvTopRight, br = ci.uvBottomRight;
            Vector2 u = (br - bl) * (pad / gw), w = (tl - bl) * (pad / gh);
            uvs[v] = Uv(bl - u - w, radius); uvs[v + 1] = Uv(tl - u + w, radius);
            uvs[v + 2] = Uv(tr + u + w, radius); uvs[v + 3] = Uv(br + u - w, radius);

            Vector2 lo = Vector2.Min(bl, tr), hi = Vector2.Max(bl, tr);
            rects[v] = rects[v + 1] = rects[v + 2] = rects[v + 3] = new Vector4(lo.x, lo.y, hi.x, hi.y);
        }

        static Vector3 Uv(Vector2 p, float radius) => new Vector3(p.x, p.y, radius);

        void EnsureCapacity(int chars)
        {
            if (tris != null && pos.Length >= chars * 8) return;
            int cap = Mathf.NextPowerOfTwo(Mathf.Max(chars, 8));
            pos = new Vector3[cap * 8];
            uvs = new Vector3[cap * 8];
            rects = new Vector4[cap * 8];
            cols = new Color32[cap * 8];
            tris = new ushort[cap * 12];
            for (int q = 0; q < cap * 2; q++)
            {
                int t = q * 6, v = q * 4;
                tris[t] = (ushort)v; tris[t + 1] = (ushort)(v + 1); tris[t + 2] = (ushort)(v + 2);
                tris[t + 3] = (ushort)v; tris[t + 4] = (ushort)(v + 2); tris[t + 5] = (ushort)(v + 3);
            }
        }

        void FillColors()
        {
            Color o = outline;
            o.a *= color.a;
            Color32 ink = o, fill = color;
            int half = glyphs * 4;
            for (int i = 0; i < half; i++) { cols[i] = ink; cols[half + i] = fill; }
        }

        void Recolor()
        {
            if (dirty || glyphs == 0) return;
            FillColors();
            mesh.SetColors(cols, 0, glyphs * 8);
        }
    }
}

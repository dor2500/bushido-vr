using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// Paper scraps and ink flecks of all opponents in one mesh.
    [DefaultExecutionOrder(-10)]
    internal class InkShards : MonoBehaviour
    {
        const int Max = 200;
        const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
        static InkShards self;

        readonly Vector3[] pos = new Vector3[Max], vel = new Vector3[Max], axis = new Vector3[Max];
        readonly float[] age = new float[Max], life = new float[Max], size = new float[Max], turn = new float[Max];
        readonly Vector3[] verts = new Vector3[Max * 4];
        Mesh mesh;
        MeshRenderer rend;
        int next, live;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => self = null;

        public static void Burst(Vector3 at, Vector3 drift, int count, float speed, float spread)
        {
            if (self == null) new GameObject("InkShards").AddComponent<InkShards>();
            var s = self;
            for (int i = 0; i < count; i++)
            {
                int k = s.next; s.next = (s.next + 1) % Max;
                s.pos[k] = at + Random.insideUnitSphere * (0.12f * spread);
                s.vel[k] = drift + Random.insideUnitSphere * speed;
                s.axis[k] = Random.onUnitSphere;
                s.turn[k] = Random.Range(-500f, 500f);
                s.age[k] = 0; s.life[k] = Random.Range(0.6f, 1.5f);
                s.size[k] = Random.Range(0.012f, 0.045f);
            }
            s.live = 1; s.rend.enabled = true;
        }

        void Awake()
        {
            self = this;
            var uv = new Vector2[Max * 4]; var n = new Vector3[Max * 4]; var t = new int[Max * 12];
            for (int i = 0; i < Max; i++)
            {
                Tile tile = i % 5 < 2 ? Tile.Paper : i % 5 == 2 ? Tile.Straw : Tile.Ink;
                int v = i * 4, k = i * 12;
                for (int c = 0; c < 4; c++) { uv[v + c] = EnemyAtlas.UV(tile, c / 2, c % 2); n[v + c] = Vector3.up; }
                t[k] = t[k + 6] = v; t[k + 1] = t[k + 8] = v + 1; t[k + 2] = t[k + 7] = v + 2;
                t[k + 3] = t[k + 9] = v; t[k + 4] = t[k + 11] = v + 2; t[k + 5] = t[k + 10] = v + 3;
            }
            mesh = new Mesh { name = "InkShards" };
            mesh.MarkDynamic();
            mesh.SetVertices(verts); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            rend = gameObject.AddComponent<MeshRenderer>();
            rend.sharedMaterial = EnemyAtlas.Body;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < Max; i++) age[i] = life[i] = 1;
        }

        void OnDestroy() { if (mesh != null) Destroy(mesh); if (self == this) self = null; }

        void LateUpdate()
        {
            if (live == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            live = 0;
            for (int i = 0; i < Max; i++)
            {
                int v = i * 4;
                age[i] += dt;
                if (age[i] >= life[i]) { verts[v] = verts[v + 1] = verts[v + 2] = verts[v + 3] = Vector3.zero; continue; }
                live++;
                // Paper falls slowly and flutters
                vel[i] += (Vector3.down * 2.2f - vel[i] * 1.8f) * dt;
                pos[i] += vel[i] * dt;
                if (pos[i].y < 0.01f) { pos[i].y = 0.01f; vel[i] = Vector3.zero; turn[i] = 0; }
                float s = size[i] * Mathf.Min(1, (life[i] - age[i]) * 3);
                Vector3 a = Quaternion.AngleAxis(turn[i] * age[i], axis[i]) * Vector3.right, b = Vector3.Cross(axis[i], a);
                verts[v] = pos[i] - a * s; verts[v + 1] = pos[i] + b * (s * 0.55f); verts[v + 2] = pos[i] + a * s; verts[v + 3] = pos[i] - b * (s * 0.55f);
            }
            mesh.SetVertices(verts, 0, verts.Length, Quick);
            if (live == 0) rend.enabled = false;
        }
    }

    /// The crescent an opponent's blade leaves in the air, and the glint that announces an attack.
    internal class SwordFx
    {
        const int N = 28;
        const float Keep = 0.16f;
        const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
        readonly Vector3[] a = new Vector3[N], b = new Vector3[N], verts = new Vector3[N * 2];
        readonly float[] age = new float[N];
        readonly Mesh trail, star;
        readonly GameObject trailGo, starGo;
        static readonly Material[] trailMat = new Material[5], starMat = new Material[5]; // shared per design
        int count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { System.Array.Clear(trailMat, 0, trailMat.Length); System.Array.Clear(starMat, 0, starMat.Length); }

        public SwordFx(Transform parent, Foe foe, Color glint)
        {
            int f = (int)foe;
            if (trailMat[f] == null) trailMat[f] = Look.Unlit(new Color(glint.r, glint.g, glint.b, 0.55f), null, true, true);
            if (starMat[f] == null) starMat[f] = Look.Unlit(glint, null, true, true);
            trail = new Mesh { name = "EnemyTrail" };
            trail.MarkDynamic();
            var t = new int[(N - 1) * 12];
            for (int i = 0; i < N - 1; i++)
            {
                int v = i * 2, k = i * 12;
                t[k] = v; t[k + 1] = v + 1; t[k + 2] = v + 3; t[k + 3] = v; t[k + 4] = v + 3; t[k + 5] = v + 2;
                t[k + 6] = v; t[k + 7] = v + 3; t[k + 8] = v + 1; t[k + 9] = v; t[k + 10] = v + 2; t[k + 11] = v + 3;
            }
            trail.SetVertices(verts); trail.SetTriangles(t, 0);
            trail.bounds = new Bounds(Vector3.zero, Vector3.one * 60);
            trailGo = Make("Trail", null, trail, trailMat[f]);

            // Four long points and a small core, seen from both sides
            star = new Mesh { name = "Glint" };
            var sv = new Vector3[9]; var st = new int[48];
            for (int i = 0; i < 8; i++)
            {
                float r = i % 2 == 1 ? 0.07f : i % 4 == 0 ? 1 : 0.55f, an = i * Mathf.PI / 4;
                sv[i + 1] = new Vector3(Mathf.Cos(an) * r, Mathf.Sin(an) * r, 0);
                int j = (i + 1) % 8 + 1;
                st[i * 6] = 0; st[i * 6 + 1] = i + 1; st[i * 6 + 2] = j;
                st[i * 6 + 3] = 0; st[i * 6 + 4] = j; st[i * 6 + 5] = i + 1;
            }
            star.SetVertices(sv); star.SetTriangles(st, 0); star.RecalculateBounds();
            starGo = Make("Glint", parent, star, starMat[f]);
        }

        static GameObject Make(string name, Transform parent, Mesh m, Material mat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            g.SetActive(false);
            return g;
        }

        public void Sample(Vector3 from, Vector3 to)
        {
            for (int i = N - 1; i > 0; i--) { a[i] = a[i - 1]; b[i] = b[i - 1]; age[i] = age[i - 1]; }
            a[0] = from; b[0] = to; age[0] = 0;
            count = Mathf.Min(count + 1, N);
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < count; i++) age[i] += dt;
            while (count > 0 && age[count - 1] > Keep) count--;
            if (trailGo.activeSelf != count > 1) trailGo.SetActive(count > 1);
            if (count < 2) return;
            for (int i = 0; i < N; i++)
            {
                int k = Mathf.Min(i, count - 1);
                float w = Mathf.Max(0, 1 - age[k] / Keep);
                verts[i * 2] = Vector3.Lerp(b[k], a[k], w * 0.85f);
                verts[i * 2 + 1] = b[k];
            }
            trail.SetVertices(verts, 0, verts.Length, Quick);
        }

        /// strength 0 hides it.
        public void Glint(Vector3 at, Vector3 eye, float strength, float turn)
        {
            bool on = strength > 0.01f;
            if (starGo.activeSelf != on) starGo.SetActive(on);
            if (!on) return;
            Vector3 d = eye - at;
            if (d.sqrMagnitude < 1e-4f) return;
            starGo.transform.SetPositionAndRotation(at + d.normalized * 0.03f, Quaternion.LookRotation(d) * Quaternion.Euler(0, 0, turn));
            starGo.transform.localScale = Vector3.one * (0.17f * strength);
        }

        public void Destroy()
        {
            Object.Destroy(trail); Object.Destroy(star);
            if (trailGo != null) Object.Destroy(trailGo);
        }
    }
}

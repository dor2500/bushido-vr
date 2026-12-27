using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// The verdict on one cut: a stamped rank and three bars. Laid out for a distance of one metre and scaled by the real one.
    class VerdictPopup : MonoBehaviour
    {
        const float Life = 1.35f, Row = 0.0276f, RowsY = -0.012f;
        const float BarRight = -0.055f, BarLength = 0.085f, BarHalf = 0.0055f;

        static Mesh blot;

        Transform stamp;
        MeshRenderer stampInk;
        HebrewText letter, numbers, points;
        Mesh bars;
        readonly Vector3[] verts = new Vector3[24]; // three ink backings, then three fills
        CutScore score;
        float age, scale;

        public static VerdictPopup Create(Transform parent)
        {
            var go = new GameObject("Verdict");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<VerdictPopup>();
            p.Build();
            go.SetActive(false);
            return p;
        }

        void Build()
        {
            if (blot == null) blot = UIShapes.Blot(0.052f, 0.09f, 7, 11);
            stamp = new GameObject("Stamp").transform;
            stamp.SetParent(transform, false);
            stamp.localPosition = new Vector3(0.1f, 0, 0);
            stamp.localRotation = Quaternion.Euler(0, 0, -8);
            stampInk = UIShapes.Add(stamp, blot, UIColors.Gold, new Vector3(0, 0, 0.003f)).GetComponent<MeshRenderer>();
            letter = HebrewText.Make(stamp, "S", 0.088f, UIColors.Bone, TextAnchor.MiddleCenter, true, 96);

            var labels = HebrewText.Make(transform, "טכניקה\nמהירות\nסגנון", 0.024f, UIColors.Bone, TextAnchor.MiddleRight, false, 48);
            labels.transform.localPosition = new Vector3(0.033f, RowsY, 0);
            numbers = HebrewText.Make(transform, "", 0.024f, UIColors.Bone, TextAnchor.MiddleRight, false, 48);
            numbers.transform.localPosition = new Vector3(BarRight - BarLength - 0.008f, RowsY, 0);
            points = HebrewText.Make(transform, "", 0.036f, UIColors.Gold, TextAnchor.MiddleRight, false, 48);
            points.transform.localPosition = new Vector3(0.033f, 0.053f, 0);

            bars = new Mesh { name = "Bars" };
            bars.MarkDynamic();
            for (int i = 0; i < 3; i++)
            {
                SetBar(i, BarRight + 0.002f, BarLength + 0.004f, BarHalf + 0.002f, 0.004f);
                SetBar(3 + i, BarRight, 0, BarHalf, 0.002f);
            }
            bars.SetVertices(verts);
            bars.subMeshCount = 2;
            for (int s = 0; s < 2; s++)
            {
                var tris = new int[18];
                for (int i = 0; i < 3; i++)
                {
                    int n = (s * 3 + i) * 4, t = i * 6;
                    tris[t] = n; tris[t + 1] = n + 1; tris[t + 2] = n + 2;
                    tris[t + 3] = n; tris[t + 4] = n + 2; tris[t + 5] = n + 3;
                }
                bars.SetTriangles(tris, s);
            }
            bars.bounds = new Bounds(new Vector3(-0.1f, 0, 0), new Vector3(0.2f, 0.2f, 0.02f));
            UIShapes.Add(transform, bars, UIColors.Ink, Vector3.zero).GetComponent<MeshRenderer>().sharedMaterials =
                new[] { Look.Unlit(UIColors.Ink), Look.Unlit(UIColors.Gold) };
        }

        void SetBar(int i, float right, float length, float half, float z)
        {
            float y = RowsY + Row * (1 - i % 3), left = right - length;
            verts[i * 4] = new Vector3(left, y - half, z); verts[i * 4 + 1] = new Vector3(left, y + half, z);
            verts[i * 4 + 2] = new Vector3(right, y + half, z); verts[i * 4 + 3] = new Vector3(right, y - half, z);
        }

        public void Show(CutScore s, Vector3 pos, Quaternion rot, float distance)
        {
            score = s;
            age = 0;
            scale = distance;
            transform.SetPositionAndRotation(pos, rot);
            stampInk.sharedMaterial = Look.Unlit(UIColors.Of(s.rank));
            letter.Text = UIDirector.RankLetter(s.rank);
            numbers.SetColumn(s.technique, s.speed, s.style);
            points.SetNumber(s.points, "+");
            gameObject.SetActive(true);
            Animate();
        }

        void Update()
        {
            age += UIDirector.Delta;
            if (age >= Life) gameObject.SetActive(false);
            else Animate();
        }

        void Animate()
        {
            stamp.localScale = Vector3.one * Ease.Stamp((age + 0.01f) / 0.16f);
            if (age < 0.5f)
            {
                float grow = BarLength * 0.01f * Ease.Out((age - 0.08f) / 0.3f);
                SetBar(3, BarRight, grow * score.technique, BarHalf, 0.002f);
                SetBar(4, BarRight, grow * score.speed, BarHalf, 0.002f);
                SetBar(5, BarRight, grow * score.style, BarHalf, 0.002f);
                bars.SetVertices(verts, 0, 24, MeshUpdateFlags.DontRecalculateBounds);
            }
            float leave = Ease.In((age - (Life - 0.2f)) / 0.2f);
            transform.localScale = new Vector3(scale, Mathf.Max(0.001f, scale * (1 - leave)), scale);
        }

        void OnDestroy() { if (bars != null) Destroy(bars); }
    }
}

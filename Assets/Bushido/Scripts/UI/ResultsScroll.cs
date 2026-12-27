using UnityEngine;

namespace Bushido
{
    /// A hanging scroll that unrolls with the run's totals; the rank is stamped last.
    class ResultsScroll : MonoBehaviour
    {
        const float Width = 1.24f, Length = 1.56f, Unroll = 1.3f, RowGap = 0.22f, StampAt = 3.6f, Close = 0.3f;
        const int Rows = 7;

        Transform paper, bottomRod, roll, divider, stamp;
        MeshRenderer stampInk;
        HebrewText heading, mode, averages, letter, epithet, record;
        readonly HebrewText[] labels = new HebrewText[Rows], values = new HebrewText[Rows];
        readonly int[] target = new int[Rows];
        readonly float[] rowY = new float[Rows];
        float t, closing;
        bool newRecord, stamped, recordShown;

        public static ResultsScroll Create(Transform parent)
        {
            var go = new GameObject("Results");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<ResultsScroll>();
            s.Build();
            go.SetActive(false);
            return s;
        }

        void Build()
        {
            // Everything hangs from the top rod at local y = 0
            paper = new GameObject("Paper").transform;
            paper.SetParent(transform, false);
            float w = Width * 0.5f;
            UIShapes.Add(paper, UIShapes.Rect(-w, -1, w, 0), UIColors.Indigo, new Vector3(0, 0, 0.03f));
            UIShapes.Add(paper, UIShapes.Rect(-w + 0.07f, -1, w - 0.07f, 0), UIColors.Bone, new Vector3(0, 0, 0.02f));

            var rod = UIShapes.Rod(Width + 0.14f, 0.022f);
            AddRod(rod, UIColors.Gold);
            bottomRod = AddRod(rod, UIColors.Gold);
            roll = AddRod(UIShapes.Rod(Width, 0.06f), UIColors.Indigo);

            heading = Ink(HebrewText.CreateDisplay(transform, "מגילת הדין", 0.15f, UIColors.Ink), 0, -0.15f);
            mode = Ink(HebrewText.Create(transform, "", 0.075f, UIColors.Vermilion), 0, -0.265f);

            string[] names = { "ניקוד", "חתכים", "פספוסים", "רצף שיא", "טכניקה", "מהירות", "סגנון" };
            float y = -0.375f;
            for (int i = 0; i < Rows; i++)
            {
                if (i == 4) y -= 0.115f; // room for the averages heading
                rowY[i] = y;
                labels[i] = Ink(HebrewText.Create(transform, names[i], 0.082f, UIColors.Ink, TextAnchor.MiddleRight), 0.46f, y);
                values[i] = Ink(HebrewText.Create(transform, "", 0.082f, UIColors.Ink, TextAnchor.MiddleLeft), -0.46f, y);
                y -= 0.092f;
            }
            divider = UIShapes.Add(transform, UIShapes.Stroke(0.95f, 0.014f, 21), UIColors.Vermilion, new Vector3(0, rowY[3] - 0.056f, 0.01f));
            averages = Ink(HebrewText.Create(transform, "ממוצע לחתך", 0.07f, UIColors.Vermilion), 0, rowY[4] + 0.092f);

            stamp = new GameObject("Stamp").transform;
            stamp.SetParent(transform, false);
            stamp.localPosition = new Vector3(-0.27f, -1.32f, -0.01f);
            stamp.localRotation = Quaternion.Euler(0, 0, -9);
            stampInk = UIShapes.Add(stamp, UIShapes.Blot(0.15f, 0.07f, 9, 8), UIColors.Vermilion, new Vector3(0, 0, 0.012f)).GetComponent<MeshRenderer>();
            letter = HebrewText.CreateDisplay(stamp, "S", 0.25f, UIColors.Bone);
            epithet = Ink(HebrewText.CreateDisplay(transform, "", 0.13f, UIColors.Ink), 0.22f, -1.27f);
            record = Ink(HebrewText.CreateDisplay(transform, "שיא חדש!", 0.11f, UIColors.Vermilion), 0.22f, -1.42f);
            record.transform.localRotation = Quaternion.Euler(0, 0, 5);
        }

        Transform AddRod(Mesh m, Color c)
        {
            var r = UIShapes.Add(transform, m, c, Vector3.zero);
            r.GetComponent<MeshRenderer>().sharedMaterial = Look.Toon(c);
            return r;
        }

        static HebrewText Ink(HebrewText h, float x, float y)
        {
            h.OutlineColor = Color.clear; // ink on paper needs none
            h.transform.localPosition = new Vector3(x, y, 0);
            return h;
        }

        public void Show(RunResult r, float eye)
        {
            t = closing = 0;
            stamped = recordShown = false;
            newRecord = r.newRecord;
            mode.Text = ModeName(r.mode);
            target[0] = r.points; target[1] = r.cuts; target[2] = r.misses; target[3] = r.bestCombo;
            target[4] = Mathf.RoundToInt(r.technique); target[5] = Mathf.RoundToInt(r.speed); target[6] = Mathf.RoundToInt(r.style);
            stampInk.sharedMaterial = Look.Unlit(UIColors.Of(r.rank));
            letter.Text = UIDirector.RankLetter(r.rank);
            epithet.Text = Epithet(r.rank);
            transform.SetPositionAndRotation(new Vector3(0, eye + 0.9f, 2.5f), Quaternion.identity); // hangs plumb
            gameObject.SetActive(true);
            Animate();
        }

        public void Hide() { if (gameObject.activeSelf && closing <= 0) closing = 0.0001f; }

        void Update()
        {
            t += UIDirector.Delta;
            if (closing > 0 && (closing += UIDirector.Delta) >= Close) { gameObject.SetActive(false); return; }
            Animate();
        }

        void Animate()
        {
            float len = Mathf.Max(0.02f, Length * Ease.InOut(t / Unroll) * (1 - Ease.In(closing / Close)));
            paper.localScale = new Vector3(1, len, 1);
            bottomRod.localPosition = new Vector3(0, -len, 0);
            roll.localPosition = new Vector3(0, -len, 0.03f);
            float thick = Mathf.Lerp(1, 0.2f, len / Length);
            roll.localScale = new Vector3(1, thick, thick);

            Reveal(heading, len); Reveal(mode, len); Reveal(averages, len);
            Set(divider.gameObject, len > -divider.localPosition.y + 0.05f);

            for (int i = 0; i < Rows; i++)
            {
                float since = t - Unroll - i * RowGap;
                bool on = since > 0 && len > -rowY[i] + 0.06f;
                Set(labels[i].gameObject, on); Set(values[i].gameObject, on);
                if (!on) continue;
                labels[i].Alpha = values[i].Alpha = Ease.Out(since / 0.25f);
                values[i].SetNumber(Mathf.RoundToInt(target[i] * Ease.Out(since / 0.5f)));
            }

            float hit = t - StampAt;
            bool open = len > Length * 0.98f;
            Set(stamp.gameObject, open && hit > 0);
            Set(epithet.gameObject, open && hit > 0.3f);
            Set(record.gameObject, open && newRecord && hit > 0.8f);
            stamp.localScale = Vector3.one * Ease.Stamp(hit / 0.18f);
            epithet.Alpha = Ease.Out((hit - 0.3f) / 0.3f);
            record.transform.localScale = Vector3.one * Ease.Stamp((hit - 0.8f) / 0.2f);

            if (!open) return;
            if (!stamped && hit > 0.12f)
            {
                stamped = true;
                AudioDirector.Play("rank", stamp.position);
            }
            if (!recordShown && newRecord && hit > 0.95f)
            {
                recordShown = true;
                AudioDirector.Play("gong", record.transform.position, 0.7f);
            }
        }

        static void Reveal(HebrewText h, float len) => Set(h.gameObject, len > -h.transform.localPosition.y + 0.08f);

        static void Set(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }

        static string ModeName(ModeId m)
        {
            switch (m)
            {
                case ModeId.Trial: return "מבחן הטכניקה";
                case ModeId.Flow: return "מבחן המהירות";
                case ModeId.Duel: return "דו־קרב";
                default: return "אימון חופשי";
            }
        }

        static string Epithet(Rank r)
        {
            switch (r)
            {
                case Rank.S: return "אגדה";
                case Rank.A: return "רב־אמן";
                case Rank.B: return "סמוראי";
                case Rank.C: return "לוחם";
                case Rank.D: return "שוליה";
                default: return "טירון";
            }
        }
    }
}

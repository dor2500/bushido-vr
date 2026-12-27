using System.Collections;
using UnityEngine;

namespace Bushido
{
    /// The exam: twelve stations that each teach one thing and mark it. The best attempt counts.
    class TrialMode : RunMode
    {
        enum Setup { Stand, Throw, Double }

        class Station
        {
            public string name, teach;
            public TargetKind kind;
            public Setup setup;
            public Vector2 line;        // direction the edge should travel, seen by the player; zero = any
            public bool eitherWay;      // the opposite direction is just as good
            public int attempts = 3;
            public float cleanWeight;   // how much of the mark is edge alignment alone
        }

        readonly Station[] stations;
        readonly int[] marks;
        readonly Cuttable[] placed = new Cuttable[2];
        IEnumerator script;
        float wait;

        // Written by the event handlers, read by the script
        CutInfo cut;
        int hits, bounces, bounceHints;
        FailReason lastBounce;
        bool armed, missed;

        Transform guide;
        HebrewText board;
        int current;

        public TrialMode(GameDirector g) : base(g)
        {
            // The first diagonal starts on the side of the sword hand
            float h = SaveData.Current.rightHanded ? 1 : -1;
            string from = h > 0 ? "מימין למעלה לשמאל למטה" : "משמאל למעלה לימין למטה";
            string back = h > 0 ? "משמאל למעלה לימין למטה" : "מימין למעלה לשמאל למטה";
            stations = new[]
            {
                new Station { name = "חתך אופקי", teach = "הוביל את החוד לאורך הקו, מצד לצד", kind = TargetKind.Tatami, line = new Vector2(-h, 0), eitherWay = true },
                new Station { name = "חתך אנכי", teach = "הרם מעל הראש והורד ישר, בלי לסובב את היד", kind = TargetKind.Tatami, line = new Vector2(0, -1) },
                new Station { name = "אלכסון ראשון", teach = from, kind = TargetKind.Tatami, line = new Vector2(-h, -1) },
                new Station { name = "אלכסון שני", teach = back, kind = TargetKind.Tatami, line = new Vector2(h, -1) },
                new Station { name = "בקבוק נקי", teach = "חתוך מהר וחלק. חוד עקום ישפוך הכול", kind = TargetKind.WaterBottle, line = new Vector2(-h, 0), eitherWay = true, cleanWeight = 0.6f },
                new Station { name = "במבוק", teach = "במבוק קשה. תנופה ארוכה ומהירה", kind = TargetKind.Bamboo, line = new Vector2(-h, -1) },
                new Station { name = "נייר", teach = "הנייר בורח מיד כבדה. חד ועדין", kind = TargetKind.Paper, cleanWeight = 0.4f },
                new Station { name = "פרי באוויר", teach = "חכה לו. חתוך כשהוא מגיע אליך", kind = TargetKind.Fruit, setup = Setup.Throw },
                new Station { name = "שוריקן", teach = "עיניים על הכוכב, תנועה קצרה", kind = TargetKind.Shuriken, setup = Setup.Throw },
                new Station { name = "שניים בתנופה", teach = "שני גבעולים, תנופה אחת", kind = TargetKind.Bamboo, setup = Setup.Double, line = new Vector2(-h, 0), eitherWay = true },
                new Station { name = "הנר", teach = "חתוך את הנר בנגיעה אחת, בלי להפיל", kind = TargetKind.Candle, line = new Vector2(-h, 0), eitherWay = true, cleanWeight = 0.4f },
                new Station { name = "העץ", teach = "המבחן האחרון. כל הגוף בתנופה אחת", kind = TargetKind.Tree, attempts = 2 },
            };
            marks = new int[stations.Length];
        }

        public override ModeId Id => ModeId.Trial;

        public override float Grade
        {
            get
            {
                float sum = 0;
                foreach (int m in marks) sum += m;
                return sum / marks.Length;
            }
        }

        public override void Begin()
        {
            board = HebrewText.Create(game.transform, "", 0.09f, Kit.Bone);
            board.transform.position = new Vector3(1.5f, Tuning.Eye + 0.1f, 2.4f);
            Kit.FacePlayer(board.transform);
            script = Exam();
        }

        public override void End()
        {
            base.End();
            HideGuide();
            if (board != null) Object.Destroy(board.gameObject);
            script = null;
        }

        public override void SetVisible(bool visible)
        {
            if (guide != null) guide.gameObject.SetActive(visible);
            if (board != null) board.gameObject.SetActive(visible);
        }

        public override void Tick(float dt)
        {
            if (Done) return;
            wait -= dt;
            if (wait <= 0 && !script.MoveNext()) Done = true;
        }

        public override void OnCut(in CutInfo c)
        {
            if (!armed || !(ReferenceEquals(c.target, placed[0]) || ReferenceEquals(c.target, placed[1]))) return;
            if (hits++ == 0) cut = c;
            else if (c.score.total < cut.score.total) cut = c;   // a double is as good as its weaker half
        }

        public override void OnBounce(Cuttable t, FailReason why)
        {
            if (!armed || t == null) return;
            bounces++;
            lastBounce = why;
        }

        public override void OnMissed(Cuttable t) { if (armed) missed = true; }

        IEnumerator Exam()
        {
            Say("ברוך הבא. שתים עשרה תחנות, ציון אחד", 3f);
            wait = 3.2f;
            yield return null;

            for (current = 0; current < stations.Length; current++)
            {
                var s = stations[current];
                UpdateBoard();
                Say(s.name + "\n" + s.teach, Tuning.TrialIntro + 1.5f);
                AudioDirector.Play("taiko", new Vector3(0, 1.5f, 4), 0.7f);
                wait = s.setup == Setup.Throw ? Tuning.TrialIntro : 1.2f;
                yield return null;

                int best = 0;
                for (int attempt = 0; attempt < s.attempts; attempt++)
                {
                    Set(s, attempt);
                    float age = 0, sinceFirst = 0;
                    bool one = s.setup != Setup.Double;
                    while (!missed && !(one && hits > 0) && !(!one && (hits > 1 || sinceFirst > Tuning.TrialDoubleWindow)))
                    {
                        if (hits > 0) sinceFirst += Time.deltaTime;
                        age += Time.deltaTime;
                        if (bounces > bounceHints)
                        {
                            bounceHints = bounces;
                            Say(lastBounce == FailReason.TooSlow ? "לאט מדי. תן ללהב לרוץ"
                                : lastBounce == FailReason.FlatEdge ? "הלהב שטוח. כוון את החוד לכיוון התנועה" : "לא נחתך. נסה שוב", 1.8f);
                        }
                        if (age > Tuning.TrialRemind) { age = 0; Say(s.teach, 4f); }
                        yield return null;
                    }
                    armed = false;
                    HideGuide();

                    int mark = Mark(s, out string word);
                    best = Mathf.Max(best, mark);
                    bool enough = best >= Tuning.TrialGoodEnough || attempt == s.attempts - 1;
                    Say(word + "\n" + mark + (enough ? "" : " מתוך 100. שוב"), Tuning.TrialBetween);
                    wait = Tuning.TrialBetween;
                    yield return null;
                    bench.Clear();
                    placed[0] = placed[1] = null;
                    if (enough) break;
                }
                marks[current] = best;
            }

            UpdateBoard();
            float g = Grade;
            Say(g >= 90 ? "אין לי עוד מה ללמד אותך" : g >= 75 ? "הלהב מקשיב לך. המשך" : g >= 55 ? "יש דרך. חזור מחר" : "החרב כבדה עדיין. נשום והתחל מחדש", 3f);
            wait = 3.2f;
            yield return null;
        }

        static void Say(string s, float seconds) => UIDirector.Prompt(s, seconds);

        void Set(Station s, int attempt)
        {
            hits = bounces = bounceHints = 0;
            missed = false;
            cut = default;
            placed[0] = placed[1] = null;
            switch (s.setup)
            {
                case Setup.Stand:
                    placed[0] = bench.Place(s.kind, -1, 0, 1);
                    break;
                case Setup.Double:
                    placed[0] = bench.Place(s.kind, 0, 0, 1);
                    placed[1] = bench.Place(s.kind, 0, 0, 1);
                    for (int i = 0; i < 2; i++) placed[i].transform.position += Vector3.right * (i == 0 ? -0.13f : 0.13f);
                    break;
                case Setup.Throw:
                    float side = attempt % 2 == 0 ? 0.18f : -0.18f;
                    bool star = s.kind == TargetKind.Shuriken;
                    placed[0] = game.Mover.Throw(s.kind,
                        new Vector3(side * 1.5f, Tuning.Chest - (star ? 0 : 0.7f), star ? 7.5f : 4.6f),
                        new Vector3(side, Tuning.Chest + 0.05f, 0.72f), star ? 1.6f : 1.8f);
                    break;
            }
            if (s.line != Vector2.zero && placed[0] != null) ShowGuide(s);
            armed = true;
        }

        void ShowGuide(Station s)
        {
            Vector3 dir = ((Vector3)s.line).normalized;
            var t = placed[0];
            var b = t.GetComponent<MeshRenderer>().bounds;
            Vector3 mid = t.Center;
            // The middle of a standing roll or stalk is at hip height: mark it where a sword wants to cut
            if (t.anchored) mid.y = Mathf.Max(Mathf.Min(b.max.y - Tuning.TrialGuideBelowTop, Tuning.Chest), mid.y);
            foreach (var p in placed)
            {
                if (p == null) continue;
                p.hasGuide = true;
                p.guideNormalLocal = p.transform.InverseTransformDirection(Vector3.Cross(dir, Vector3.forward)).normalized;
                p.guidePointLocal = p.transform.InverseTransformPoint(new Vector3(p.Center.x, mid.y, p.Center.z));
            }
            if (s.setup == Setup.Double) mid.x = 0;

            // Floats just in front of the target, so it reads the same on every shape
            guide = new GameObject("Guide").transform;
            guide.SetParent(game.transform, false);
            guide.position = new Vector3(mid.x, mid.y, b.min.z - 0.02f);
            guide.rotation = Quaternion.FromToRotation(Vector3.right, dir);
            float len = s.setup == Setup.Double ? 0.56f : 0.36f;
            Kit.Bar(guide, Vector3.zero, new Vector3(len, 0.007f, 0.003f), Kit.Vermilion);
            for (int end = s.eitherWay ? -1 : 1; end <= 1; end += 2)
                for (int k = -1; k <= 1; k += 2)
                    Kit.Bar(guide, new Vector3(end * (len / 2 - 0.02f), k * 0.018f, 0), new Vector3(0.056f, 0.007f, 0.003f), Kit.Vermilion)
                        .localRotation = Quaternion.Euler(0, 0, -end * k * 42);
        }

        void HideGuide()
        {
            if (guide != null) Object.Destroy(guide.gameObject);
            guide = null;
        }

        int Mark(Station s, out string word)
        {
            if (hits == 0) { word = "עבר אותך"; return 0; }
            float mark = Mathf.Lerp(cut.score.total, cut.edgeAlignment * 100, s.cleanWeight);
            word = null;

            if (s.line != Vector2.zero)
            {
                // The angle comes from the cut itself, only its sign from the swing
                Vector3 l = Vector3.Cross(cut.planeNormal, Vector3.forward);
                Vector2 made = new Vector2(l.x, l.y), want = s.line.normalized;
                if (made.sqrMagnitude < 0.01f) made = cut.swingDir;
                float off = Vector2.Angle(made, want);
                off = Mathf.Min(off, 180 - off);
                mark *= Mathf.Lerp(1, 0.35f, Mathf.InverseLerp(Tuning.TrialAngleFree, Tuning.TrialAngleMax, off));
                if (!s.eitherWay && Vector2.Dot(cut.swingDir, want) < 0) { mark *= 0.6f; word = "הכיוון הפוך"; }
                else if (off > Tuning.TrialAngleFree * 1.6f) word = "סטית מהקו";
            }
            if (s.setup == Setup.Double && hits < 2) { mark = Mathf.Min(mark * 0.5f, 45); word = "רק אחד נפל"; }
            mark -= Mathf.Min(bounces * Tuning.TrialBouncePenalty, Tuning.TrialBouncePenaltyMax);

            int m = Mathf.Clamp(Mathf.RoundToInt(mark), 0, 100);
            word ??= m >= 90 ? "מושלם" : m >= 75 ? "נקי" : cut.edgeAlignment < 0.6f ? "החוד לא הוביל" : cut.score.speed < 50 ? "מהר יותר" : m >= 55 ? "טוב" : "עוד לא";
            return m;
        }

        void UpdateBoard()
        {
            int done = Mathf.Min(current, stations.Length), sum = 0;
            for (int i = 0; i < done; i++) sum += marks[i];
            board.Text = current < stations.Length
                ? "תחנה " + (current + 1) + " מתוך " + stations.Length + "\n" + stations[current].name + (done > 0 ? "\nממוצע " + sum / done : "")
                : "ממוצע " + sum / done;
        }
    }
}

using UnityEngine;

namespace Bushido
{
    /// All in-game text and panels. Everything stands in the world in front of the player and never follows the head.
    public class UIDirector : MonoBehaviour
    {
        const int MaxLives = 8;
        const float LifePitch = 0.075f;
        static readonly string[] RankLetters = { "F", "D", "C", "B", "A", "S" };
        static readonly int[] lifeQuads = QuadIndices(MaxLives);

        static UIDirector me;

        /// Real time, capped so that a loading hitch does not skip an animation.
        internal static float Delta => Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        /// The mouse view ends 20 degrees above the horizon, so whatever hangs high in a headset hangs lower there.
        internal static bool Flat => Services.Rig == null || !Services.Rig.IsVR;
        internal static string RankLetter(Rank r) => RankLetters[(int)r];

        Transform hud, pointsRoot, comboRoot, clockRoot, livesRow;
        HebrewText points, combo, clock;
        Mesh livesMesh;
        int hudPoints = int.MinValue, hudCombo = int.MinValue, hudSeconds = int.MinValue, hudLives = int.MinValue;
        float comboPop = 1, clockPop = 1;

        Banner prompt, callout;
        bool pausePrompt;

        readonly VerdictPopup[] verdicts = new VerdictPopup[3];
        readonly ShoutPopup[] shouts = new ShoutPopup[3];
        int nextVerdict, nextShout;
        Cuttable lastFail;
        float lastFailTime = -1;

        TitleCard title;
        ResultsScroll results;
        GameState state = GameState.Menu;
        int lastCombo;
        float eye = 1.6f;

        // ---------- API ----------
        public static UIDirector Create()
        {
            if (me == null) me = new GameObject("UI").AddComponent<UIDirector>();
            return me;
        }

        /// Unrolls the results scroll. It rolls up by itself when the game leaves the Results state.
        public static void ShowResults(RunResult r)
        {
            if (me == null) return;
            me.MeasureEye();
            me.hud.gameObject.SetActive(false);
            me.prompt.Hide();
            me.callout.Hide();
            me.results.Show(r, me.eye);
        }

        /// One line of guidance. Zero or fewer seconds keeps it until it is replaced; an empty string removes it.
        public static void Prompt(string he, float seconds)
        {
            if (me == null) return;
            me.pausePrompt = false;
            me.ShowPrompt(he, seconds);
        }

        /// Safe to call every frame. A negative value hides its field.
        public static void SetHud(int points, int combo, float secondsLeft, int lives)
        {
            if (me != null) me.ApplyHud(points, combo, secondsLeft, lives);
        }

        // ---------- Construction ----------
        void Awake()
        {
            BuildHud();
            MeasureEye();
            prompt = new Banner(transform, 0.1f, false, UIColors.Bone, 31);
            callout = new Banner(transform, 0.17f, true, UIColors.Gold, 32);
            for (int i = 0; i < verdicts.Length; i++) verdicts[i] = VerdictPopup.Create(transform);
            for (int i = 0; i < shouts.Length; i++) shouts[i] = ShoutPopup.Create(transform);
            title = TitleCard.Create(transform);
            results = ResultsScroll.Create(transform);

            GameEvents.Cut += OnCut;
            GameEvents.CutFailed += OnCutFailed;
            GameEvents.TargetMissed += OnTargetMissed;
            GameEvents.ComboChanged += OnCombo;
            GameEvents.PlayerHit += OnPlayerHit;
            GameEvents.Parried += OnParried;
            GameEvents.StateChanged += OnState;
        }

        void OnDestroy()
        {
            GameEvents.Cut -= OnCut;
            GameEvents.CutFailed -= OnCutFailed;
            GameEvents.TargetMissed -= OnTargetMissed;
            GameEvents.ComboChanged -= OnCombo;
            GameEvents.PlayerHit -= OnPlayerHit;
            GameEvents.Parried -= OnParried;
            GameEvents.StateChanged -= OnState;
            foreach (var f in GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) Destroy(f.sharedMesh);
            if (me == this) me = null;
        }

        void BuildHud()
        {
            hud = new GameObject("Hud").transform;
            hud.SetParent(transform, false);

            pointsRoot = Field(0.62f);
            Label(pointsRoot, "ניקוד");
            points = HebrewText.Create(pointsRoot, "0", 0.17f, UIColors.Bone);
            points.transform.localPosition = new Vector3(0, -0.03f, 0);

            clockRoot = Field(0);
            // The display face has old-style figures that would bob up and down as they count
            clock = HebrewText.Create(clockRoot, "0:00", 0.2f, UIColors.Bone);

            comboRoot = Field(-0.62f);
            Label(comboRoot, "רצף");
            combo = HebrewText.Create(comboRoot, "", 0.17f, UIColors.Gold);
            combo.transform.localPosition = new Vector3(0, -0.03f, 0);

            livesMesh = UIShapes.Diamonds(MaxLives, 0.05f, 0.085f, LifePitch);
            livesRow = UIShapes.Add(hud, livesMesh, UIColors.Vermilion, Vector3.zero);
            hud.gameObject.SetActive(false);
        }

        // Empty until the first SetHud
        Transform Field(float x)
        {
            var t = new GameObject("Field").transform;
            t.SetParent(hud, false);
            t.localPosition = new Vector3(x, 0, 0);
            t.gameObject.SetActive(false);
            return t;
        }

        static void Label(Transform parent, string he)
        {
            var l = HebrewText.Create(parent, he, 0.07f, UIColors.Bone);
            l.transform.localPosition = new Vector3(0, 0.095f, 0);
        }

        static int[] QuadIndices(int count)
        {
            var t = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int n = i * 4;
                t[i * 6] = n; t[i * 6 + 1] = n + 1; t[i * 6 + 2] = n + 2;
                t[i * 6 + 3] = n; t[i * 6 + 4] = n + 2; t[i * 6 + 5] = n + 3;
            }
            return t;
        }

        // ---------- Placement ----------
        void MeasureEye()
        {
            float h = Services.Rig != null ? Services.Rig.EyeHeight : 0;
            eye = h > 0.7f && h < 2.3f ? h : 1.6f;
            Place(hud, new Vector3(0, eye + (Flat ? 0.68f : 0.8f), 2.6f), eye);
        }

        /// Puts t at a world point, turned to be read from where the player stands.
        internal static void Place(Transform t, Vector3 pos, float eyeHeight)
            => t.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - new Vector3(0, eyeHeight, 0)));

        /// Beside and above the point, no nearer than is comfortable to focus on, facing the head as it is now.
        void AtPoint(Vector3 point, float side, float up, out Vector3 pos, out Quaternion rot, out float distance)
        {
            var rig = Services.Rig;
            Vector3 head = rig != null && rig.Head != null ? rig.Head.transform.position : new Vector3(0, eye, 0);
            // A missed target may already be behind the player or on the floor
            point.z = Mathf.Max(point.z, head.z + 0.6f);
            point.x = Mathf.Clamp(point.x, head.x - 0.9f, head.x + 0.9f);
            point.y = Mathf.Clamp(point.y, head.y - 0.65f, head.y + 0.02f);
            point += new Vector3(point.x >= head.x ? side : -side, up, 0);
            Vector3 dir = point - head;
            distance = Mathf.Clamp(dir.magnitude, 1.15f, 3);
            dir.Normalize();
            pos = head + dir * distance;
            rot = Quaternion.LookRotation(dir);
        }

        // ---------- HUD ----------
        void ApplyHud(int p, int c, float secondsLeft, int lives)
        {
            if (p != hudPoints)
            {
                hudPoints = p;
                pointsRoot.gameObject.SetActive(p >= 0);
                if (p >= 0) points.SetNumber(p);
            }
            if (c != hudCombo)
            {
                if (c > hudCombo) comboPop = 0;
                hudCombo = c;
                comboRoot.gameObject.SetActive(c >= 2); // a single cut is not a streak yet
                if (c >= 2) combo.SetNumber(c, "×");
            }
            int s = secondsLeft < 0 ? -1 : Mathf.CeilToInt(secondsLeft);
            if (s != hudSeconds)
            {
                hudSeconds = s;
                clockRoot.gameObject.SetActive(s >= 0);
                if (s >= 0)
                {
                    clock.SetClock(s);
                    clock.Color = s <= 10 ? UIColors.Vermilion : UIColors.Bone;
                    if (s <= 10) clockPop = 0;
                }
            }
            if (lives != hudLives)
            {
                hudLives = lives;
                int n = Mathf.Clamp(lives, 0, MaxLives);
                livesRow.gameObject.SetActive(n > 0);
                livesMesh.SetIndices(lifeQuads, 0, n * 6, MeshTopology.Triangles, 0, false);
                livesRow.localPosition = new Vector3((n - 1) * LifePitch * 0.5f, -0.16f, 0);
            }
        }

        void Update()
        {
            float dt = Delta;
            prompt.Tick(dt);
            callout.Tick(dt);
            Pop(comboRoot, ref comboPop, dt);
            Pop(clockRoot, ref clockPop, dt);
        }

        static void Pop(Transform t, ref float k, float dt)
        {
            if (k >= 1) return;
            k = Mathf.Min(1, k + dt / 0.22f);
            t.localScale = Vector3.one * Mathf.Lerp(1.3f, 1, Ease.Out(k));
        }

        void ShowPrompt(string he, float seconds) => prompt.Show(he, seconds, new Vector3(0, eye + 0.13f, 2.5f), eye);

        void Callout(string he, float seconds, Color c)
        {
            callout.SetColor(c);
            callout.Show(he, seconds, new Vector3(0, eye + 0.43f, 2.45f), eye);
        }

        // ---------- Events ----------
        void OnState(GameState s)
        {
            GameState old = state;
            state = s;
            MeasureEye();
            hud.gameObject.SetActive(s == GameState.Playing || s == GameState.Paused);
            if (s != GameState.Menu) title.Hide();
            else if (!title.gameObject.activeSelf) title.Show(eye);
            if (s != GameState.Results) results.Hide();
            if (s != GameState.Playing) callout.Hide();

            if (s == GameState.Paused)
            {
                if (!prompt.Visible) { ShowPrompt("המשחק מושהה", 0); pausePrompt = true; }
            }
            else if (pausePrompt) { prompt.Hide(); pausePrompt = false; }

            if (s == GameState.Playing && old != GameState.Paused) lastCombo = 0;
        }

        void OnCut(CutInfo c)
        {
            if (state != GameState.Playing || c.target != null && c.target.kind == TargetKind.Menu) return;
            AtPoint(c.point, 0.24f, 0.2f, out var pos, out var rot, out float d);
            // Two cuts in one swing: the later verdict goes above the earlier one
            for (int tries = 0; tries < 2 && Occupied(pos, 0.16f * d); tries++) pos += Vector3.up * (0.17f * d);
            verdicts[nextVerdict].Show(c.score, pos, rot, d);
            nextVerdict = (nextVerdict + 1) % verdicts.Length;
        }

        bool Occupied(Vector3 pos, float within)
        {
            for (int i = 0; i < verdicts.Length; i++)
                if (i != nextVerdict && verdicts[i].gameObject.activeSelf
                    && (verdicts[i].transform.position - pos).sqrMagnitude < within * within) return true;
            return false;
        }

        void OnCutFailed(Cuttable target, Blade blade, FailReason reason)
        {
            Vector3 p = target != null ? target.Center : blade != null ? (blade.Base + blade.Tip) * 0.5f : new Vector3(0, eye - 0.2f, 1);
            Fail(target, p, reason);
        }

        void OnTargetMissed(Cuttable target)
        {
            if (target != null) Fail(target, target.Center, FailReason.Missed);
        }

        void Fail(Cuttable target, Vector3 p, FailReason reason)
        {
            if (state != GameState.Playing || target != null && target.kind == TargetKind.Menu) return;
            // A blade resting on a target may report the same failure every frame
            if (target == lastFail && Time.unscaledTime - lastFailTime < 0.4f) return;
            lastFail = target;
            lastFailTime = Time.unscaledTime;
            switch (reason)
            {
                case FailReason.TooSlow: Shout("לאט מדי", UIColors.Bone, p); break;
                case FailReason.FlatEdge: Shout("הלהב שטוח", UIColors.Bone, p); break;
                case FailReason.Blocked: Shout("נחסם", UIColors.Vermilion, p); break;
                default: Shout("פספוס", UIColors.Vermilion, p); break;
            }
        }

        void OnParried(Vector3 p, Blade b) => Shout("הדיפה!", UIColors.Gold, p);

        void OnPlayerHit(Vector3 from) => Shout("נפגעת!", UIColors.Vermilion, from);

        void Shout(string he, Color c, Vector3 p)
        {
            AtPoint(p, 0, 0.16f, out var pos, out var rot, out float d);
            shouts[nextShout].Show(he, c, pos, rot, d);
            nextShout = (nextShout + 1) % shouts.Length;
        }

        void OnCombo(int n)
        {
            int before = lastCombo;
            lastCombo = n;
            if (state != GameState.Playing) return;
            if (n == 0) { if (before >= 5) Callout("הרצף נשבר", 1.2f, UIColors.Bone); return; }
            // The combo can jump by more than one, so look for a crossed threshold
            string he = Crossed(before, n, 50) ? "אגדה חיה!" : Crossed(before, n, 35) ? "אין לעצור!" : Crossed(before, n, 20) ? "יד אמן!"
                : Crossed(before, n, 10) ? "להב בוער!" : Crossed(before, n, 5) ? "רצף נאה!" : null;
            if (he != null) Callout(he, 1.4f, UIColors.Gold);
        }

        static bool Crossed(int before, int now, int mark) => before < mark && now >= mark;
    }
}

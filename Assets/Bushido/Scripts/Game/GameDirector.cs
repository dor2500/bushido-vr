using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Runs the whole flow: menus, armoury, runs, pause and results. Late order: by the time it runs, input and
    /// targets are up to date for this frame.
    [DefaultExecutionOrder(500)]
    public class GameDirector : MonoBehaviour
    {
        public static GameState State { get; private set; }
        static GameDirector self;

        internal TargetMover Mover { get; private set; }
        internal CutMenu Menu { get; private set; }

        Armory armory;
        RunMode mode;
        PlayerRig rig;
        StageId stage;
        ModeId lastMode;
        bool submenu;
        float resumeIn;

        // Anything that destroys targets waits here: it may have been asked for in the middle of CutSystem's sweep
        readonly Queue<Action> todo = new Queue<Action>();
        readonly List<Cuttable> frozen = new List<Cuttable>();
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly List<Renderer> scratch = new List<Renderer>();

        // ---------- Public API, safe to call at any moment ----------
        public static GameDirector Create()
        {
            self = new GameObject("GameDirector").AddComponent<GameDirector>();
            var d = SaveData.Current;
            StageBuilder.Load(self.stage = (StageId)d.stage);
            self.EquipSaved();
            self.StartCoroutine(TargetFactory.Warmup());
            self.ShowMenu();
            return self;
        }

        public static void StartRun(ModeId m, StageId s) => Later(() => self.Begin(m, s));
        public static void ToMenu() => Later(() => self.ShowMenu());
        public static void OpenArmory() => Later(() => self.ShowArmory());

        static void Later(Action a) { if (self != null) self.todo.Enqueue(a); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { self = null; State = GameState.Menu; }

        // ---------- Life ----------
        void Awake()
        {
            Mover = Child<TargetMover>("Mover");
            Menu = Child<CutMenu>("Menu");
            armory = Child<Armory>("Armory");
            armory.Init(this);
            GameEvents.Cut += OnCut;
            GameEvents.CutFailed += OnCutFailed;
            GameEvents.TargetMissed += OnMissed;
            GameEvents.PlayerHit += OnPlayerHit;
            rig = Services.Rig as PlayerRig;
            if (rig == null) return;
            rig.FocusChanged += OnFocus;
            rig.ModeChanged += OnRigChanged;
        }

        T Child<T>(string n) where T : Component
        {
            var g = new GameObject(n);
            g.transform.SetParent(transform, false);
            return g.AddComponent<T>();
        }

        void OnDestroy()
        {
            GameEvents.Cut -= OnCut;
            GameEvents.CutFailed -= OnCutFailed;
            GameEvents.TargetMissed -= OnMissed;
            GameEvents.PlayerHit -= OnPlayerHit;
            if (rig != null) { rig.FocusChanged -= OnFocus; rig.ModeChanged -= OnRigChanged; }
            mode?.End();
            Time.timeScale = 1;
        }

        void OnCut(CutInfo c)
        {
            if (State != GameState.Playing || mode == null || c.target == null || c.target.kind == TargetKind.Menu) return;
            mode.Count(c);
            mode.OnCut(c);
        }

        void OnCutFailed(Cuttable t, Blade b, FailReason why)
        {
            if (State == GameState.Playing && t != null && t.kind != TargetKind.Menu) mode?.OnBounce(t, why);
        }

        void OnMissed(Cuttable t)
        {
            if (State != GameState.Playing || mode == null) return;
            mode.Misses++;
            mode.OnMissed(t);
        }

        void OnPlayerHit(Vector3 from) { if (State == GameState.Playing) mode?.OnHit(); }

        // Raised from the rig's own update, never from a sweep, so the game can stop on this very frame
        void OnFocus(bool focused) { if (!focused) Pause(); }

        // The headset came up after the game did: every layout changes
        void OnRigChanged() => todo.Enqueue(() =>
        {
            if (State == GameState.Menu) ShowMenu();
            else if (State == GameState.Armory) ShowArmory();
        });

        void Update()
        {
            while (todo.Count > 0) todo.Dequeue()();
            if (Services.Rig != null && Services.Rig.MenuPressed) Back();

            if (State == GameState.Paused && resumeIn > 0)
            {
                resumeIn -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (resumeIn <= 0) Resume();
            }
            else if (State == GameState.Playing && mode != null)
            {
                mode.BestCombo = Mathf.Max(mode.BestCombo, CutScoring.Combo);
                mode.Tick(Time.deltaTime);
                Hud();
                if (mode.Done) Finish();
            }
        }

        void LateUpdate()
        {
            // Slow motion must neither wake a paused game nor leave a running one frozen
            if (State == GameState.Paused) { if (Time.timeScale != 0) Time.timeScale = 0; }
            else if (Time.timeScale == 0) Time.timeScale = 1;
        }

        void Back()
        {
            switch (State)
            {
                case GameState.Playing: Pause(); break;
                case GameState.Paused: if (resumeIn <= 0) StartResume(); break;
                case GameState.Armory: if (!armory.Back()) ShowMenu(); break;
                case GameState.Results: ShowMenu(); break;
                case GameState.Menu: if (submenu) MainMenu(); break;
            }
        }

        static void SetState(GameState s)
        {
            State = s;
            GameEvents.RaiseState(s);
        }

        /// Leaves nothing behind: whatever comes next starts from an empty stage.
        void ClearWorld()
        {
            mode?.End();
            mode = null;
            armory.Close();
            Menu.Clear();
            Mover.Clear();
            foreach (var c in frozen) if (c != null) Bench.Discard(c.gameObject);
            frozen.Clear();
            hidden.Clear();
            for (int i = Services.Targets.Count - 1; i >= 0; i--)
                if (i < Services.Targets.Count && Services.Targets[i] != null) Bench.Discard(Services.Targets[i].gameObject);
            UIDirector.Prompt("", 0);
            resumeIn = 0;
            Time.timeScale = 1;
            hudPoints = hudCombo = hudSeconds = hudLives = int.MinValue;
        }

        // ---------- Weapons ----------
        void EquipSaved()
        {
            var d = SaveData.Current;
            for (int h = 0; h < 2; h++)
                if (WeaponCatalog.Get(d.Weapon(h)) == null) d.SetWeapon(h, null);
            if (d.weaponLeft == "" && d.weaponRight == "" && WeaponCatalog.All.Count > 0)
                d.SetWeapon(d.MainHand, WeaponCatalog.All[0].id);
            for (int h = 0; h < 2; h++) WeaponFactory.Equip(h, WeaponCatalog.Get(d.Weapon(h)));
        }

        // ---------- Menus ----------
        void ShowMenu()
        {
            ClearWorld();
            SetState(GameState.Menu);
            UIDirector.SetHud(-1, -1, -1, -1);
            MainMenu();
        }

        static string ModeName(ModeId m) =>
            m == ModeId.Trial ? "מבחן" : m == ModeId.Flow ? "זרם" : m == ModeId.Duel ? "דו קרב" : "תרגול חופשי";

        void MainMenu()
        {
            submenu = false;
            Menu.Open();
            var modes = new List<(string, Action)>();
            foreach (ModeId m in Enum.GetValues(typeof(ModeId)))
            {
                var pick = m;
                var rec = SaveData.Current.Record(m);
                string label = ModeName(m);
                if (rec.points > 0 && m != ModeId.Zen) label += "\nשיא " + rec.points;
                modes.Add((label, () => Begin(pick, stage)));
            }
            Menu.Row(Tuning.RowHigh, modes.ToArray());

            var rest = new List<(string, Action)> { ("נשקייה", ShowArmory), ("זירה", StageMenu), ("כיול", Calibrate) };
            if (Application.platform == RuntimePlatform.WindowsPlayer) rest.Add(("יציאה", Application.Quit));
            Menu.Row(Tuning.RowLow, rest.ToArray());
        }

        void StageMenu()
        {
            submenu = true;
            Menu.Open("בחר זירה");
            var row = new List<(string, Action)>();
            foreach (StageId s in Enum.GetValues(typeof(StageId)))
            {
                var pick = s;
                row.Add((StageBuilder.NameHe(s), () =>
                {
                    LoadStage(pick);
                    SaveData.Current.stage = (int)pick;
                    SaveData.Current.Save();
                    MainMenu();
                }));
            }
            Menu.Row(Tuning.RowHigh, row.ToArray());
            Menu.Row(Tuning.RowLow, ("חזרה", MainMenu));
        }

        void LoadStage(StageId s)
        {
            if (s != stage) StageBuilder.Load(stage = s);
        }

        void Calibrate()
        {
            Recenter();
            UIDirector.Prompt(SaveData.Current.seated ? "כויל לישיבה" : "כויל לעמידה", 1.5f);
            MainMenu();
        }

        void Recenter()
        {
            var r = Services.Rig;
            if (r == null) return;
            r.Recenter();
            foreach (var b in Services.Blades) b.Skip();
            bool seated = r.EyeHeight < Tuning.SeatedEye;
            if (SaveData.Current.seated == seated) return;
            SaveData.Current.seated = seated;
            SaveData.Current.Save();
        }

        void ShowArmory()
        {
            ClearWorld();
            SetState(GameState.Armory);
            UIDirector.SetHud(-1, -1, -1, -1);
            armory.Open();
        }

        // ---------- Run ----------
        void Begin(ModeId m, StageId s)
        {
            ClearWorld();
            LoadStage(s);
            Recenter();
            CutScoring.ResetRun();
            lastMode = m;
            mode = m switch
            {
                ModeId.Trial => new TrialMode(this),
                ModeId.Flow => new FlowMode(this),
                ModeId.Duel => new DuelMode(this),
                _ => new ZenMode(this),
            };
            SetState(GameState.Playing);
            mode.Begin();
        }

        int hudPoints, hudCombo, hudSeconds, hudLives;

        void Hud()
        {
            bool zen = mode.Id == ModeId.Zen;
            int points = zen ? -1 : mode.Points, combo = CutScoring.Combo;
            int seconds = mode.SecondsLeft < 0 ? -1 : Mathf.CeilToInt(mode.SecondsLeft), lives = mode.Lives;
            if (points == hudPoints && combo == hudCombo && seconds == hudSeconds && lives == hudLives) return;
            hudPoints = points; hudCombo = combo; hudSeconds = seconds; hudLives = lives;
            UIDirector.SetHud(points, combo, seconds, lives);
        }

        void Finish()
        {
            var r = mode.Result();
            r.newRecord = SaveData.Current.Submit(r, mode.Grade, mode.Wave);
            ClearWorld();
            SetState(GameState.Results);
            UIDirector.SetHud(-1, -1, -1, -1);
            UIDirector.ShowResults(r);
            Menu.Open();
            Menu.Row(Tuning.RowLow, ("שוב", () => Begin(lastMode, stage)), ("תפריט", ShowMenu));
        }

        // ---------- Pause ----------
        void Pause()
        {
            bool resuming = State == GameState.Paused && resumeIn > 0;
            if (State != GameState.Playing && !resuming) return;
            resumeIn = 0;
            Time.timeScale = 0;
            Menu.Clear();
            Freeze();
            if (!resuming) SetState(GameState.Paused);

            Menu.Open();
            Menu.Row(Tuning.RowHigh, ("המשך", StartResume), ("מההתחלה", () => Begin(lastMode, stage)));
            Menu.Row(Tuning.RowLow, ("תפריט", ShowMenu));
        }

        // Frozen targets could be cut at leisure and would sit among the menu fruits, so they leave play and sight
        void Freeze()
        {
            var live = Services.Targets;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (i >= live.Count) continue;
                var c = live[i];
                if (c == null) continue;
                if (!frozen.Contains(c)) frozen.Add(c);
                c.enabled = false;
            }
            foreach (var c in frozen)
            {
                if (c == null || c.GetComponentInParent<Enemy>() != null) continue;
                c.GetComponentsInChildren(scratch);
                foreach (var r in scratch) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            }
            mode?.SetVisible(false);
        }

        // Everything is shown again for a moment before it moves, so nobody is ambushed
        void StartResume()
        {
            Menu.Clear();
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
            mode?.SetVisible(true);
            UIDirector.Prompt("היכון", Tuning.ResumeCountdown);
            resumeIn = Tuning.ResumeCountdown;
        }

        void Resume()
        {
            resumeIn = 0;
            foreach (var c in frozen) if (c != null) c.enabled = true;
            frozen.Clear();
            foreach (var b in Services.Blades) b.Skip();
            Time.timeScale = 1;
            SetState(GameState.Playing);
            mode?.Resumed();
        }
    }
}

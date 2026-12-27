using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    // ---------- Weapons ----------
    public enum WeaponClass { Katana, Knife, Sword, Legendary }

    [Serializable]
    public class WeaponDef
    {
        public string id;
        public string nameHe;
        public string descHe;
        public WeaponClass cls;
        public float bladeStart = 0.12f;   // metres from the hand to where the edge starts, along +Z
        public float bladeLength = 0.72f;
        public float curvature = 0.02f;    // how far the middle of the blade bows, metres
        public float mass = 1.1f;          // kg, affects lag and haptics
        [Range(0, 1)] public float sharpness = 0.8f; // forgives low speed
        [Range(0, 1)] public float control = 0.7f;   // forgives edge misalignment
        public bool doubleEdged;
        public Color accent = Color.red;   // trail and handle colour
    }

    // ---------- Cutting ----------
    public enum TargetKind { Tatami, Bamboo, Tree, MilkBottle, WaterBottle, Fruit, Shuriken, Enemy, Lantern, Rope, Candle, Paper, Menu }
    public enum CutMatter { Straw, Wood, Glass, Plastic, Flesh, Metal, Paper, Ink, Wax }

    public struct CutInfo
    {
        public Cuttable target;
        public Blade blade;
        public Vector3 point;        // world
        public Vector3 planeNormal;  // world, unit
        public Vector3 swingDir;     // world, unit
        public float speed;          // m/s at the contact point
        public float edgeAlignment;  // 0..1, 1 = the edge leads perfectly
        public float swingArc;       // degrees swept in this swing so far
        public float centrality;     // 0..1, 1 = through the target's centre (or its marked line)
        public float time;           // Time.time
        public CutScore score;       // filled by CutScoring before GameEvents.Cut is raised
        public GameObject[] pieces;  // the two halves, may be null
    }

    public enum Rank { F, D, C, B, A, S }

    public struct CutScore
    {
        public int technique; // 0..100
        public int speed;     // 0..100
        public int style;     // 0..100
        public int total;     // 0..100 weighted
        public int points;    // total * target value * combo multiplier
        public Rank rank;
    }

    public enum FailReason { TooSlow, FlatEdge, Missed, Blocked }

    // ---------- Global bus: systems talk only through this ----------
    public static class GameEvents
    {
        public static event Action<CutInfo> Cut;
        public static event Action<Cuttable, Blade, FailReason> CutFailed; // blade bounced off
        public static event Action<Cuttable> TargetMissed;
        public static event Action<int> ComboChanged;
        public static event Action<Vector3> PlayerHit;       // world point the attack came from
        public static event Action<Vector3, Blade> Parried;
        public static event Action<GameState> StateChanged;
        public static event Action<WeaponDef, int> WeaponEquipped; // int: 0 left, 1 right
        public static event Action<StageId> StageChanged;

        public static void RaiseCut(CutInfo c) => Cut?.Invoke(c);
        public static void RaiseCutFailed(Cuttable t, Blade b, FailReason r) => CutFailed?.Invoke(t, b, r);
        public static void RaiseTargetMissed(Cuttable t) => TargetMissed?.Invoke(t);
        public static void RaiseCombo(int n) => ComboChanged?.Invoke(n);
        public static void RaisePlayerHit(Vector3 from) => PlayerHit?.Invoke(from);
        public static void RaiseParried(Vector3 p, Blade b) => Parried?.Invoke(p, b);
        public static void RaiseState(GameState s) => StateChanged?.Invoke(s);
        public static void RaiseWeapon(WeaponDef w, int hand) => WeaponEquipped?.Invoke(w, hand);
        public static void RaiseStage(StageId s) => StageChanged?.Invoke(s);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Cut = null; CutFailed = null; TargetMissed = null; ComboChanged = null; PlayerHit = null;
            Parried = null; StateChanged = null; WeaponEquipped = null; StageChanged = null;
        }
    }

    // ---------- Game ----------
    public enum GameState { Menu, Armory, Playing, Paused, Results }
    public enum ModeId { Trial, Flow, Duel, Zen }   // technique exam, speed rush, enemies, free practice
    public enum StageId { Dojo, BambooForest, MoonRooftop }

    public struct RunResult
    {
        public ModeId mode;
        public int points, cuts, misses, bestCombo;
        public float technique, speed, style; // averages 0..100
        public Rank rank;
        public bool newRecord;
    }

    // ---------- Shared services, created by Bootstrap ----------
    public interface IPlayerRig
    {
        Camera Head { get; }
        Transform Hand(int hand);           // 0 left, 1 right; +Z is where the blade points, -Y is where the edge faces
        bool IsVR { get; }
        float EyeHeight { get; }            // calibrated standing or seated eye height, metres
        Vector3 Forward { get; }            // flattened facing
        bool MenuPressed { get; }           // true for one frame
        void Haptic(int hand, float strength, float seconds);
        void Recenter();
        void Shake(float strength);         // desktop only; must do nothing in VR
    }

    public static class Services
    {
        public static IPlayerRig Rig;
        public static readonly List<Cuttable> Targets = new List<Cuttable>(); // live, enabled targets
        public static readonly List<Blade> Blades = new List<Blade>();        // live, enabled blades

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Rig = null; Targets.Clear(); Blades.Clear(); }
    }
}

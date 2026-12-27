using UnityEngine;

namespace Bushido
{
    /// Every difficulty and layout number of the Game module.
    static class Tuning
    {
        // Heights are measured down from the calibrated eyes, so seated play gets the same exam
        public const float ChestBelowEye = 0.36f;
        public const float MinChest = 0.7f, MaxChest = 1.5f;

        // Menus
        // The mouse sword cuts 0.9 m from the eye and the view ends 20 degrees up and 40 down, so its layouts differ.
        // Drops are metres below chest height.
        public static bool Mouse => Services.Rig == null || !Services.Rig.IsVR;
        public static float MenuRadius => Mouse ? 0.86f : 0.74f;
        public static float RowHigh => Mouse ? -0.34f : -0.1f;
        public static float RowLow => Mouse ? -0.02f : 0.24f;
        public const float MenuStep = 20f;           // degrees between fruits
        // A lone choice kept clear of the targets. At 30 degrees its label still ends inside a 16:10 window.
        public static float SideAngle => Mouse ? 30f : 70f;
        public static float SideDrop => Mouse ? -0.46f : 0.2f;
        public const float MenuFruit = 0.075f;       // radius every menu fruit is scaled to
        public const float MenuGrow = 0.35f;         // fruits cannot be cut before they are fully grown
        public const float MenuAfterCut = 0.55f;     // time to see the fruit fall apart
        public const float ResumeCountdown = 1.2f;

        // Armoury
        public static int ArmoryPage => Mouse ? 4 : 5;
        public static float ArmoryRadius => Mouse ? 0.95f : 0.86f;
        public static float ArmoryStep => Mouse ? 11f : 22f;
        public const float ArmoryMouseScale = 0.4f;  // whole weapons have to fit into the window
        public const float TouchRadius = 0.1f;

        // Thrown targets
        public const float ThrowGravity = 2.4f;
        public const float FlatGravity = 0.35f;
        public const float MissZ = -0.25f;
        public const float HitZMin = 0.6f, HitZMax = 0.82f;

        // Flow
        public const float FlowSeconds = 90f;
        public const float FlowLeadIn = 2.2f;
        public const float FlowBeatStart = 0.86f, FlowBeatEnd = 0.46f;
        public const float FlowAirStart = 1.7f, FlowAirEnd = 1.25f;   // seconds from launch to reach
        public const float FlowReachX = 0.34f, FlowReachY = 0.2f;
        public const float FlowMinSwingGap = 0.17f;  // two targets that share a swing
        public const float FlowMinTurnGap = 0.4f;    // the blade has to come back from the other side

        // Duel
        public const int DuelLives = 3;
        public const int DuelBossEvery = 5;
        public const float DuelFirstWait = 2.5f;
        public const float DuelSpawnGap = 2.2f;
        public const float DuelBreather = 7f;
        public const float DuelHitGrace = 1.1f;
        public const int DuelWaveBonus = 100;
        public static int DuelWaveSize(int wave) => wave % DuelBossEvery == 0 ? 1 : Mathf.Min(1 + (wave + 1) / 2, 6);
        public const float DuelLaneGap = 1.5f;       // metres between a newcomer and those already in the fight
        // An opponent is up to 19 renderers plus outlines, and a headset has 120 draws for everything
        public static int DuelAtOnce(int wave) => Mathf.Min(wave < 4 ? 1 : wave < 11 ? 2 : 3, Application.platform == RuntimePlatform.Android ? 2 : 3);

        // Trial
        public const int TrialGoodEnough = 90;       // no further attempts needed
        public const float TrialIntro = 3.2f;
        public const float TrialBetween = 2f;
        public const float TrialRemind = 18f;
        public const float TrialGuideBelowTop = 0.15f;
        public const float TrialAngleFree = 14f, TrialAngleMax = 50f;
        public const int TrialBouncePenalty = 8, TrialBouncePenaltyMax = 24;
        public const float TrialDoubleWindow = 0.35f;

        // Zen
        public const float ZenRespawn = 1.6f;
        public const float ZenThrowGap = 1.9f;

        public const float SeatedEye = 1.35f;
        public static float Chest => Mathf.Clamp((Services.Rig?.EyeHeight ?? 1.65f) - ChestBelowEye, MinChest, MaxChest);
        public static float Eye => Chest + ChestBelowEye;
    }
}

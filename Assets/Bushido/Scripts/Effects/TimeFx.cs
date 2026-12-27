using UnityEngine;

namespace Bushido
{
    /// Short slow motion. Owns Time.timeScale only while an effect runs, and never touches it during a pause (timeScale 0).
    public static class TimeFx
    {
        const float MaxCall = 0.35f, MaxRun = 0.5f, Rest = 0.4f, EaseOut = 0.45f;

        static Runner runner;
        static bool active;
        static float scale, elapsed, length, baseFixed, idle = 10;

        public static bool Active => active;

        /// Overlapping calls merge: the slower scale wins and the whole run is capped, so fast combos never freeze the game.
        public static void SlowMo(float toScale, float realSeconds)
        {
            if (Time.timeScale == 0 || !Application.isPlaying) return;
            toScale = Mathf.Clamp(toScale, 0.05f, 1);
            realSeconds = Mathf.Clamp(realSeconds, 0.05f, MaxCall);
            if (active)
            {
                scale = Mathf.Min(scale, toScale);
                length = Mathf.Min(Mathf.Max(length, elapsed + realSeconds), MaxRun);
                Apply();
                return;
            }
            if (idle < Rest) realSeconds *= 0.5f;
            if (runner == null) runner = new GameObject("TimeFx").AddComponent<Runner>();
            baseFixed = Time.fixedDeltaTime;
            active = true; scale = toScale; elapsed = 0; length = realSeconds;
            Apply();
        }

        static void Apply()
        {
            float start = length * (1 - EaseOut);
            float k = Mathf.SmoothStep(0, 1, (elapsed - start) / (length - start));
            float s = Mathf.Lerp(scale, 1, k);
            Time.timeScale = s;
            Time.fixedDeltaTime = baseFixed * s; // physics keeps stepping every frame, so the slow part stays smooth
        }

        static void Finish()
        {
            if (!active) return;
            active = false; idle = 0;
            Time.fixedDeltaTime = baseFixed;
            if (Time.timeScale != 0) Time.timeScale = 1;
        }

        static void Tick()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!active) { idle += dt; return; }
            if (Time.timeScale == 0) return; // paused: resume from here, so a saved slow scale still ends at 1
            elapsed += dt;
            if (elapsed >= length) Finish(); else Apply();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { runner = null; active = false; idle = 10; }

        class Runner : MonoBehaviour
        {
            void Update() => Tick();
            void OnDisable() => Finish();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    public static class EnemyFactory
    {
        static int spawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => spawned = 0;

        /// Every fifth level brings the boss. Other levels start with one design and mix in the rest.
        public static Enemy Spawn(int level, Vector3 position)
        {
            level = Mathf.Max(1, level);
            var foe = Pick(level);
            var e = new GameObject("Enemy " + foe).AddComponent<Enemy>();
            e.Init(foe, level, position);
            return e;
        }

        static Foe Pick(int level)
        {
            if (level % 5 == 0 && !EnemyTurns.Any(Foe.Boss)) return Foe.Boss;
            int unlocked = Mathf.Min(level, 4);
            if (EnemyTurns.Count == 0) spawned = level - 1; // the first of a wave shows that level's design
            return (Foe)(spawned++ % unlocked);
        }
    }

    /// Who is in the fight and whose turn it is to attack.
    internal static class EnemyTurns
    {
        static readonly List<Enemy> live = new List<Enemy>();
        static Enemy holder;
        static float freeAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { live.Clear(); holder = null; freeAt = 0; }

        public static int Count => live.Count;
        public static void Add(Enemy e) => live.Add(e);
        public static bool Holds(Enemy e) => ReferenceEquals(holder, e);

        public static bool Any(Foe f)
        {
            for (int i = 0; i < live.Count; i++) if (live[i].Design == f) return true;
            return false;
        }

        public static void Remove(Enemy e)
        {
            live.Remove(e);
            Release(e, 0.5f);
        }

        public static bool Request(Enemy e)
        {
            if (Holds(e)) return true;
            if (holder != null || Time.time < freeAt) return false;
            // Whoever has waited longest goes first
            for (int i = 0; i < live.Count; i++) if (live[i].Waiting && live[i].LastTurn < e.LastTurn) return false;
            holder = e;
            e.LastTurn = Time.time;
            return true;
        }

        public static void Release(Enemy e, float gap)
        {
            if (!Holds(e)) return;
            holder = null;
            freeAt = Time.time + gap;
        }

        /// Sideways shove that keeps bodies about an arm's length apart.
        public static Vector3 Apart(Enemy e, Vector3 at)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < live.Count; i++)
            {
                if (ReferenceEquals(live[i], e)) continue;
                Vector3 d = at - live[i].transform.position; d.y = 0;
                float m = d.magnitude;
                if (m < 1 && m > 0.01f) sum += d * ((1 - m) * 3 / m);
            }
            return sum;
        }

        /// Degrees around the player, spread so nobody stands behind anybody.
        public static float Slot(Enemy e)
        {
            int n = live.Count, i = live.IndexOf(e);
            return n <= 1 ? 0 : Mathf.Lerp(-1, 1, i / (n - 1f)) * Mathf.Min(24 * n, 60) * 0.8f;
        }
    }
}

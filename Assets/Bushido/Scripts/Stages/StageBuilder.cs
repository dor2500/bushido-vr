using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    public static class StageBuilder
    {
        static StageRoot current;

        /// Replaces the stage. Floor and sky are there when this returns; the rest arrives over the next frames.
        public static void Load(StageId s)
        {
            if (current)
            {
                current.gameObject.SetActive(false); // Destroy waits for the end of the frame
                StageRoot.Kill(current.gameObject);
            }
            Look.ApplyStage(s);
            var root = current = new GameObject("Stage " + s).AddComponent<StageRoot>();
            root.Haze = RenderSettings.fogColor;
            IEnumerator<bool> steps = s switch
            {
                StageId.BambooForest => BambooStage.Build(root),
                StageId.MoonRooftop => MoonStage.Build(root),
                _ => DojoStage.Build(root)
            };
            // A stage yields true once it can be stood in
            while (steps.MoveNext() && !steps.Current) { }
            if (Application.isPlaying) root.StartCoroutine(root.Run(steps));
            else while (steps.MoveNext()) { }
            GameEvents.RaiseStage(s);
        }

        public static string NameHe(StageId s) => s switch
        {
            StageId.BambooForest => "יער הבמבוק",
            StageId.MoonRooftop => "גג הירח",
            _ => "הדוג'ו"
        };

        // Degrees from straight ahead and metres. All stages keep these lanes free of posts and lanterns.
        static readonly Vector2[] spawns = { new Vector2(0, 6.4f), new Vector2(-18, 6f), new Vector2(18, 6f), new Vector2(-30, 5.3f), new Vector2(30, 5.3f), new Vector2(-9, 6.9f), new Vector2(9, 6.9f) };

        public static Vector3 EnemySpawn(int i)
        {
            var p = spawns[(i % spawns.Length + spawns.Length) % spawns.Length];
            return StageKit.Polar(p.x, p.y);
        }

        /// Floor point for stand i of count, left to right, on an arc 0.75 m in front of the player.
        public static Vector3 PedestalSpot(int i, int count)
        {
            // Shoulder-wide gaps while they fit, then the arc closes up at 150 degrees
            float step = count > 1 ? Mathf.Min(34f, 150f / (count - 1)) : 0;
            return StageKit.Polar((i - (count - 1) * 0.5f) * step, 0.75f);
        }
    }
}

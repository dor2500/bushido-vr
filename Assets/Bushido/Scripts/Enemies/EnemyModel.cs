using System;
using UnityEngine;

namespace Bushido
{
    internal enum Foe { Ronin, Ninja, Fox, Armoured, Boss }

    internal enum Seg
    {
        Head, Torso, Pelvis,
        UpperArmL, UpperArmR, ForearmL, ForearmR,
        ThighL, ThighR, ShinL, ShinR,
        Hat,                    // straw hat or helmet
        Cuirass, SodeL, SodeR,  // plates
        FootL, FootR, Sword, Tail,
        Count
    }

    /// Fixed traits of each design. Lengths are for a scale of 1.
    internal class FoeDef
    {
        public float scale = 1, bladeLen = 0.72f, stance = 0.86f, speed = 1.2f;
        public bool twoHanded = true;
        public int[] attacks;        // weights by Attack order
        public Color glint = new Color(1, 0.86f, 0.5f);

        static readonly FoeDef[] all =
        {
            new FoeDef { attacks = new[] { 3, 3, 3, 1, 1, 1, 0 } },
            new FoeDef { attacks = new[] { 1, 2, 2, 3, 3, 3, 1 }, stance = 0.77f, bladeLen = 0.60f, speed = 1.9f, twoHanded = false, scale = 0.97f },
            new FoeDef { attacks = new[] { 1, 2, 1, 2, 2, 1, 5 }, stance = 0.88f, bladeLen = 0.76f, speed = 1.5f, twoHanded = false },
            new FoeDef { attacks = new[] { 4, 3, 3, 2, 2, 0, 1 }, stance = 0.84f, bladeLen = 0.80f, speed = 0.95f, scale = 1.05f },
            new FoeDef { attacks = new[] { 3, 3, 3, 3, 3, 2, 2 }, stance = 0.88f, bladeLen = 0.84f, speed = 1.1f, scale = 1.17f, glint = new Color(1, 0.45f, 0.25f) },
        };
        public static FoeDef Of(Foe f) => all[(int)f];
    }

    /// Meshes are built once per design and shared by all opponents of that design.
    internal static class EnemyModel
    {
        public const float HipX = 0.09f, HipY = -0.03f, Thigh = 0.43f, Shin = 0.42f, Ankle = 0.08f;
        public const float Waist = 0.09f, ShoulderX = 0.185f, ShoulderY = 0.355f, Neck = 0.392f;
        public const float UpperArm = 0.28f, Forearm = 0.29f;
        public const float BladeStart = 0.09f;

        static Mesh[,] cache = new Mesh[5, (int)Seg.Count];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => cache = new Mesh[5, (int)Seg.Count];

        /// Null when the design has no such part.
        public static Mesh Get(Foe f, Seg s)
        {
            var m = cache[(int)f, (int)s];
            if (m != null) return m;
            // Paired limbs share one symmetric mesh
            if (s == Seg.UpperArmR || s == Seg.ForearmR || s == Seg.ThighR || s == Seg.ShinR || s == Seg.FootR) return cache[(int)f, (int)s] = Get(f, s - 1);
            var b = Build(f, s);
            return b == null ? null : cache[(int)f, (int)s] = b.ToMesh(f + "_" + s);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion Q(float x, float y, float z) => Quaternion.Euler(x, y, z);

        static EnemyMesh Build(Foe f, Seg s)
        {
            switch (s)
            {
                case Seg.Head: return Head(f);
                case Seg.Hat: return f == Foe.Ronin ? StrawHat() : f == Foe.Armoured || f == Foe.Boss ? Helmet(f == Foe.Boss) : null;
                case Seg.Torso: return Torso(f);
                case Seg.Pelvis: return Pelvis(f);
                case Seg.UpperArmL: return UpperArmMesh(f);
                case Seg.ForearmL: return ForearmMesh(f);
                case Seg.ThighL: return ThighMesh(f);
                case Seg.ShinL: return ShinMesh(f);
                case Seg.FootL: return Foot();
                case Seg.Cuirass: return f == Foe.Armoured || f == Foe.Boss ? Cuirass(f == Foe.Boss) : null;
                case Seg.SodeL: return f == Foe.Armoured || f == Foe.Boss ? Sode(f == Foe.Boss, -1) : null;
                case Seg.SodeR: return f == Foe.Armoured || f == Foe.Boss ? Sode(f == Foe.Boss, 1) : null;
                case Seg.Sword: return Sword(f);
                case Seg.Tail: return Tail(f);
            }
            return null;
        }

        static bool Hakama(Foe f) => f == Foe.Ronin || f == Foe.Fox || f == Foe.Boss;
        static Tile Cloth(Foe f) => f == Foe.Ronin ? Tile.Indigo : f == Foe.Ninja ? Tile.InkCloth : f == Foe.Fox ? Tile.White : f == Foe.Armoured ? Tile.Ink : Tile.Purple;
        static Tile Trousers(Foe f) => f == Foe.Ronin ? Tile.Grey : f == Foe.Fox ? Tile.Vermilion : f == Foe.Boss ? Tile.InkCloth : f == Foe.Armoured ? Tile.Vermilion : Tile.Ink;
        static Tile Trim(Foe f) => f == Foe.Ronin ? Tile.Paper : f == Foe.Ninja ? Tile.Vermilion : f == Foe.Fox ? Tile.Purple : Tile.Gold;

        // ---------- Head: pivot at the base of the neck ----------
        static EnemyMesh Head(Foe f)
        {
            var m = new EnemyMesh();
            Tile skull = f == Foe.Ninja ? Tile.InkCloth : f == Foe.Fox ? Tile.HairWhite : f == Foe.Boss ? Tile.HairRed : Tile.HairBlack;
            m.Loft(f == Foe.Ninja ? Tile.Vermilion : Tile.Wrap, 10, 0, (-0.03f, 0.052f, 0.052f, -0.005f), (0.10f, 0.046f, 0.05f, 0));
            m.Loft(skull, 14, 0.1f, (0.055f, 0.03f, 0.04f, 0.01f), (0.08f, 0.056f, 0.072f, 0.008f), (0.13f, 0.072f, 0.09f, 0),
                (0.19f, 0.081f, 0.102f, -0.006f), (0.24f, 0.074f, 0.094f, -0.008f), (0.275f, 0.048f, 0.062f, -0.008f), (0.29f, 0.012f, 0.016f, -0.008f));

            Tile mask = Tile.MaskRonin + (int)f;
            m.Plate(mask, 8, 7, V(0, 0, -0.014f), (u, v) =>
            {
                float x = u * 2 - 1, chin = Mathf.Lerp(0.55f, 1, Mathf.Sqrt(Mathf.Clamp01(v * 1.7f + 0.05f)));
                float bulge = Mathf.Sqrt(Mathf.Max(0.02f, 1 - x * x * 0.72f));
                float brow = 0.008f * Mathf.Exp(-(v - 0.68f) * (v - 0.68f) * 90);
                float nose = Mathf.Exp(-x * x * 26) * Mathf.Exp(-(v - 0.42f) * (v - 0.42f) * 45) * (f == Foe.Fox ? 0.055f : f == Foe.Ninja ? 0.012f : 0.022f);
                return V(x * 0.079f * chin, 0.045f + v * 0.205f, 0.02f + 0.092f * bulge - 0.018f * (1 - v) * x * x + brow + nose);
            });

            switch (f)
            {
                case Foe.Ronin:
                    foreach (int k in new[] { -1, 1 }) // loose locks under the hat
                    {
                        m.Tube(Tile.HairBlack, 5, V(1, 0, 0), 0.018f, 0.012f, 0.1f, V(0.075f * k, 0.22f, 0.05f), V(0.095f * k, 0.12f, 0.065f), V(0.088f * k, 0.02f, 0.075f));
                        m.Tube(Tile.HairBlack, 5, V(0, 0, 1), 0.024f, 0.012f, 0.1f, V(0.082f * k, 0.22f, -0.02f), V(0.105f * k, 0.09f, -0.03f), V(0.11f * k, -0.03f, -0.02f));
                    }
                    m.Tube(Tile.Cord, 5, V(1, 0, 0), 0.006f, 0.006f, 1, V(-0.08f, 0.2f, 0.07f), V(-0.04f, 0.04f, 0.095f), V(0.04f, 0.04f, 0.095f), V(0.08f, 0.2f, 0.07f));
                    break;
                case Foe.Ninja:
                    m.Plate(Tile.Steel, 6, 2, V(0, 0, -0.01f), (u, v) => V((u * 2 - 1) * 0.066f, 0.208f + v * 0.04f, 0.032f + 0.09f * Mathf.Sqrt(1 - (u * 2 - 1) * (u * 2 - 1) * 0.6f) - v * 0.012f));
                    m.Tube(Tile.InkCloth, 6, V(1, 0, 0), 0.03f, 0.022f, 0.15f, V(0, 0.27f, -0.05f), V(0, 0.33f, -0.10f), V(0, 0.33f, -0.19f));
                    break;
                case Foe.Fox:
                    foreach (int k in new[] { -1, 1 })
                    {
                        m.Tube(Tile.White, 6, V(1, 0, 0), 0.032f, 0.014f, 0.05f, V(0.05f * k, 0.225f, 0.06f), V(0.066f * k, 0.30f, 0.055f), V(0.075f * k, 0.385f, 0.03f));
                        m.Tube(Tile.Vermilion, 5, V(1, 0, 0), 0.016f, 0.008f, 0.05f, V(0.053f * k, 0.24f, 0.07f), V(0.066f * k, 0.295f, 0.066f), V(0.073f * k, 0.35f, 0.048f));
                        m.Tube(Tile.HairWhite, 5, V(0, 0, 1), 0.022f, 0.01f, 0.1f, V(0.078f * k, 0.20f, 0.03f), V(0.098f * k, 0.07f, 0.04f), V(0.085f * k, -0.10f, 0.07f));
                        m.Tube(Tile.Cord, 5, V(1, 0, 0), 0.007f, 0.007f, 0.6f, V(0.083f * k, 0.15f, 0.05f), V(0.10f * k, 0.05f, 0.05f), V(0.105f * k, -0.07f, 0.055f));
                    }
                    break;
                case Foe.Armoured:
                    foreach (int k in new[] { -1, 1 })
                        m.Tube(Tile.Horn, 6, V(1, 0, 0), 0.013f, 0.013f, 0.05f, V(0.045f * k, 0.215f, 0.10f), V(0.062f * k, 0.25f, 0.135f), V(0.07f * k, 0.30f, 0.14f));
                    m.Tube(Tile.HairBlack, 6, V(1, 0, 0), 0.02f, 0.01f, 0.05f, V(0, 0.055f, 0.09f), V(0, 0.0f, 0.105f), V(0, -0.05f, 0.09f)); // beard tuft
                    break;
                case Foe.Boss:
                    foreach (int k in new[] { -1, 1 })
                    {
                        m.Tube(Tile.HairWhite, 6, V(1, 0, 0), 0.026f, 0.01f, 0.05f, V(0.03f * k, 0.09f, 0.10f), V(0.05f * k, 0.03f, 0.12f), V(0.055f * k, -0.06f, 0.10f));
                        for (int i = 0; i < 3; i++) // wild mane
                            m.Tube(Tile.HairRed, 5, V(0, 0, 1), 0.04f, 0.018f, 0.05f, V(0.06f * k, 0.22f - i * 0.05f, -0.03f), V((0.13f + i * 0.02f) * k, 0.19f - i * 0.07f, -0.07f), V((0.19f + i * 0.015f) * k, 0.15f - i * 0.11f, -0.09f));
                    }
                    break;
            }
            return m;
        }

        // ---------- Hats share the head's pivot ----------
        static EnemyMesh StrawHat() => new EnemyMesh()
            .Loft(Tile.Straw, 18, 0, (0.365f, 0.004f, 0.004f, -0.01f), (0.34f, 0.05f, 0.05f, -0.01f), (0.265f, 0.17f, 0.17f, 0), (0.195f, 0.265f, 0.265f, 0.01f),
                (0.183f, 0.268f, 0.268f, 0.01f), (0.183f, 0.262f, 0.262f, 0.01f), (0.25f, 0.165f, 0.165f, 0), (0.315f, 0.05f, 0.05f, -0.01f), (0.325f, 0.004f, 0.004f, -0.01f))
            .Hoop(Tile.StrawRim, 18, (0.196f, 0.274f, 0.274f, 0.01f), (0.178f, 0.274f, 0.274f, 0.01f), (0.190f, 0.250f, 0.250f, 0.01f), (0.210f, 0.250f, 0.250f, 0.01f));

        static EnemyMesh Helmet(bool boss)
        {
            Tile bowl = boss ? Tile.LacquerRed : Tile.Lacquer, lace = boss ? Tile.LacingBlue : Tile.LacingRed;
            var m = new EnemyMesh();
            m.Loft(bowl, 16, 0, (0.335f, 0.006f, 0.006f, -0.01f), (0.325f, 0.05f, 0.06f, -0.01f), (0.285f, 0.09f, 0.108f, -0.01f), (0.225f, 0.104f, 0.125f, -0.008f),
                (0.215f, 0.104f, 0.125f, -0.008f), (0.215f, 0.088f, 0.106f, -0.008f), (0.27f, 0.076f, 0.092f, -0.01f), (0.30f, 0.01f, 0.01f, -0.01f));
            // Flared neck guard, open at the face
            m.Plate(lace, 12, 2, V(0, -0.012f, 0), (u, v) =>
            {
                float a = Mathf.Lerp(-0.12f, 1.12f, u) * Mathf.PI, r = Mathf.Lerp(0.10f, 0.185f, 1 - v);
                return V(Mathf.Cos(a) * r, Mathf.Lerp(0.115f, 0.225f, v), -Mathf.Sin(a) * r * 1.1f - 0.008f);
            });
            m.Plate(bowl, 8, 1, V(0, -0.008f, 0), (u, v) => // peak over the brow
            {
                float a = Mathf.Lerp(0.14f, 0.86f, u) * Mathf.PI, r = Mathf.Lerp(0.155f, 0.10f, v);
                return V(Mathf.Cos(a) * r * 0.8f, Mathf.Lerp(0.225f, 0.245f, v), Mathf.Sin(a) * r * 1.12f);
            });
            foreach (int k in new[] { -1, 1 })
            {
                m.Tube(lace, 5, V(0, 1, 0), 0.034f, 0.008f, 0.7f, V(0.095f * k, 0.215f, 0.06f), V(0.125f * k, 0.225f, 0.075f), V(0.15f * k, 0.245f, 0.045f)); // turned-back wings
                if (boss) m.Tube(Tile.Horn, 7, V(1, 0, 0), 0.026f, 0.022f, 0.04f, V(0.06f * k, 0.275f, 0.07f), V(0.15f * k, 0.31f, 0.09f), V(0.215f * k, 0.39f, 0.08f), V(0.215f * k, 0.49f, 0.05f), V(0.17f * k, 0.58f, 0.02f));
                else m.Tube(Tile.Gold, 6, V(0, 0, 1), 0.006f, 0.022f, 0.08f, V(0.0f, 0.265f, 0.118f), V(0.07f * k, 0.295f, 0.125f), V(0.125f * k, 0.36f, 0.12f), V(0.14f * k, 0.45f, 0.11f)); // crescent crest
            }
            if (boss) m.Tube(Tile.Gold, 6, V(1, 0, 0), 0.03f, 0.008f, 0.1f, V(0, 0.24f, 0.118f), V(0, 0.31f, 0.125f), V(0, 0.40f, 0.10f));
            return m;
        }

        // ---------- Torso: pivot at the waist ----------
        static EnemyMesh Torso(Foe f)
        {
            Tile c = Cloth(f), trim = Trim(f);
            var m = new EnemyMesh();
            m.Loft(c, 14, 0.25f, (-0.05f, 0.125f, 0.092f, 0), (0.06f, 0.128f, 0.096f, 0), (0.18f, 0.158f, 0.112f, 0.004f), (0.29f, 0.176f, 0.112f, 0.002f),
                (0.36f, 0.158f, 0.092f, -0.006f), (0.40f, 0.09f, 0.07f, -0.008f), (0.425f, 0.055f, 0.055f, -0.006f));
            foreach (int k in new[] { -1, 1 }) // crossed collar; the left side lies on top
                m.Tube(trim, 6, V(1, 0, 0), 0.026f, 0.010f, 0.9f, V(0.055f * k, 0.41f, -0.02f), V(0.062f * k, 0.375f, 0.055f), V(0.038f * k, 0.27f, 0.117f + 0.004f * k), V(-0.03f * k, 0.12f, 0.110f + 0.004f * k), V(-0.06f * k, 0.03f, 0.098f));
            switch (f)
            {
                case Foe.Ronin: // short straw cape
                    m.Loft(Tile.Straw, 14, 0.2f, (0.425f, 0.075f, 0.075f, -0.01f), (0.385f, 0.17f, 0.115f, -0.015f), (0.30f, 0.232f, 0.15f, -0.02f), (0.20f, 0.262f, 0.175f, -0.03f),
                        (0.19f, 0.25f, 0.165f, -0.03f), (0.29f, 0.215f, 0.135f, -0.02f), (0.37f, 0.15f, 0.10f, -0.015f), (0.40f, 0.05f, 0.05f, -0.01f));
                    break;
                case Foe.Ninja: // scarf rolled at the neck, sash across the chest
                    m.Loft(Tile.Vermilion, 12, 0, (0.375f, 0.07f, 0.07f, 0), (0.385f, 0.105f, 0.095f, 0.005f), (0.42f, 0.11f, 0.10f, 0.01f), (0.45f, 0.08f, 0.078f, 0.008f), (0.455f, 0.05f, 0.05f, 0));
                    m.Tube(Tile.Wrap, 6, V(0, 0, 1), 0.012f, 0.022f, 1, V(0.15f, 0.34f, 0.07f), V(0.05f, 0.22f, 0.118f), V(-0.07f, 0.09f, 0.104f), V(-0.125f, 0.02f, 0.05f));
                    break;
                case Foe.Fox: // stiff wide shoulder wings
                    foreach (int k in new[] { -1, 1 })
                        m.Tube(Tile.Purple, 6, V(0, 0, 1), 0.10f, 0.010f, 0.75f, V(0.05f * k, 0.40f, 0), V(0.17f * k, 0.402f, 0), V(0.29f * k, 0.425f, -0.005f), V(0.36f * k, 0.455f, -0.01f));
                    break;
                case Foe.Boss:
                    m.Loft(Tile.HairWhite, 14, 0, (0.36f, 0.09f, 0.08f, -0.01f), (0.375f, 0.155f, 0.125f, -0.01f), (0.42f, 0.15f, 0.125f, -0.01f), (0.455f, 0.09f, 0.085f, -0.01f), (0.46f, 0.05f, 0.05f, -0.01f)); // fur collar
                    break;
            }
            return m;
        }

        static EnemyMesh Cuirass(bool boss)
        {
            Tile body = boss ? Tile.LacquerRed : Tile.Lacquer;
            var m = new EnemyMesh();
            m.Loft(body, 16, 0.35f, (-0.03f, 0.142f, 0.112f, 0), (0.0f, 0.15f, 0.12f, 0), (0.14f, 0.172f, 0.138f, 0.006f), (0.27f, 0.182f, 0.136f, 0.006f), (0.325f, 0.165f, 0.12f, 0.002f), (0.34f, 0.12f, 0.09f, 0));
            foreach (int k in new[] { -1, 1 })
            {
                m.Tube(Tile.LacingRed, 6, V(1, 0, 0), 0.034f, 0.012f, 1, V(0.105f * k, 0.29f, 0.125f), V(0.105f * k, 0.375f, 0.07f), V(0.105f * k, 0.385f, -0.03f), V(0.105f * k, 0.29f, -0.125f)); // straps
                m.Tube(Tile.Cord, 5, V(1, 0, 0), 0.008f, 0.008f, 1, V(0.0f, 0.25f, 0.146f), V(0.04f * k, 0.21f, 0.152f), V(0.03f * k, 0.14f, 0.15f));
            }
            m.Tube(Tile.Gold, 10, V(1, 0, 0), 0.034f, 0.034f, 0.7f, V(0, 0.25f, 0.13f), V(0, 0.25f, 0.158f));
            return m;
        }

        // ---------- Pelvis: robe skirt, sash, scabbard ----------
        static EnemyMesh Pelvis(Foe f)
        {
            var m = new EnemyMesh();
            m.Loft(Trousers(f), 14, 0.2f, (-0.12f, 0.12f, 0.10f, 0), (-0.05f, 0.152f, 0.122f, 0), (0.04f, 0.136f, 0.104f, 0), (0.12f, 0.12f, 0.09f, 0));
            m.Loft(f == Foe.Ronin ? Tile.Vermilion : f == Foe.Ninja ? Tile.Vermilion : f == Foe.Fox ? Tile.IndigoPattern : f == Foe.Boss ? Tile.WhitePattern : Tile.White, 14, 0.2f,
                (0.0f, 0.13f, 0.10f, 0), (0.005f, 0.150f, 0.118f, 0), (0.095f, 0.142f, 0.110f, 0), (0.10f, 0.12f, 0.09f, 0)); // sash
            float hem = f == Foe.Ninja ? -0.15f : -0.24f, flare = f == Foe.Ninja ? 0.175f : 0.205f;
            m.Loft(Cloth(f), 16, 0.15f, (0.03f, 0.142f, 0.112f, 0), (-0.08f, 0.17f, 0.138f, 0), (hem, flare, flare * 0.86f, -0.005f), (hem - 0.006f, flare - 0.008f, flare * 0.86f - 0.008f, -0.005f), (-0.08f, 0.158f, 0.126f, 0), (0.02f, 0.12f, 0.09f, 0));
            if (f == Foe.Armoured || f == Foe.Boss) // hanging skirt plates
            {
                Tile lace = f == Foe.Boss ? Tile.LacingBlue : Tile.LacingRed;
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 360f / 7;
                    Quaternion q = Q(0, a, 0);
                    m.Plate(lace, 2, 2, q * V(0, 0, -0.010f), (u, v) =>
                    {
                        float x = u * 2 - 1;
                        return q * V(x * Mathf.Lerp(0.088f, 0.062f, v), Mathf.Lerp(-0.25f, -0.01f, v), Mathf.Lerp(0.222f, 0.142f, v) - x * x * 0.014f);
                    });
                }
            }
            // Knot and hanging ends
            m.Tube(Trim(f), 6, V(1, 0, 0), 0.028f, 0.02f, 1, V(-0.05f, 0.05f, 0.118f), V(-0.02f, 0.05f, 0.138f), V(0.02f, 0.05f, 0.138f), V(0.05f, 0.05f, 0.118f));
            m.Tube(Trim(f), 5, V(1, 0, 0), 0.02f, 0.006f, 1.3f, V(0.01f, 0.04f, 0.14f), V(0.025f, -0.08f, 0.178f), V(0.03f, -0.20f, 0.205f));
            if (f == Foe.Ninja) // scabbard slung across the lower back
                m.Tube(Tile.Lacquer, 6, V(0, 1, 0), 0.02f, 0.013f, 0.8f, V(0.20f, 0.12f, -0.13f), V(-0.32f, -0.02f, -0.15f));
            else
                m.Tube(f == Foe.Boss ? Tile.LacquerRed : Tile.Lacquer, 7, V(0, 1, 0), 0.021f, 0.013f, 0.8f, V(-0.145f, 0.08f, 0.14f), V(-0.175f, 0.03f, -0.06f), V(-0.205f, -0.05f, -0.30f), V(-0.23f, -0.12f, -0.55f));
            return m;
        }

        // ---------- Limbs hang along -Y from their joint, front toward +Z ----------
        static EnemyMesh UpperArmMesh(Foe f)
        {
            var m = new EnemyMesh();
            bool wide = f == Foe.Ronin || f == Foe.Fox || f == Foe.Boss;
            float r = wide ? 0.076f : 0.052f;
            m.Loft(Cloth(f), 10, 0, (0.055f, 0.03f, 0.03f, 0), (0.035f, 0.058f, 0.056f, 0), (-0.02f, 0.068f, 0.066f, 0), (-0.14f, Mathf.Lerp(0.06f, r, 0.6f), Mathf.Lerp(0.058f, r, 0.6f), 0), (-0.29f, r, r * 0.95f, 0), (-0.31f, r * 0.55f, r * 0.55f, 0));
            return m;
        }

        static EnemyMesh ForearmMesh(Foe f)
        {
            var m = new EnemyMesh();
            Tile arm = f == Foe.Ninja ? Tile.Wrap : f == Foe.Armoured || f == Foe.Boss ? Tile.Ink : f == Foe.Fox ? Tile.InkCloth : Tile.Wrap;
            m.Loft(arm, 10, 0, (0.035f, 0.03f, 0.03f, 0), (0.0f, 0.046f, 0.046f, 0), (-0.08f, 0.046f, 0.048f, 0), (-0.20f, 0.031f, 0.034f, 0), (-0.235f, 0.029f, 0.032f, 0));
            // Fist
            m.Loft(f == Foe.Fox ? Tile.White : Tile.Ink, 8, 0.4f, (-0.225f, 0.028f, 0.03f, 0), (-0.25f, 0.038f, 0.042f, 0.002f), (-0.295f, 0.040f, 0.045f, 0.004f), (-0.325f, 0.028f, 0.034f, 0.004f));
            if (f == Foe.Ronin || f == Foe.Fox || f == Foe.Boss) // hanging sleeve mouth
                m.Loft(Cloth(f), 12, 0.2f, (0.03f, 0.05f, 0.05f, 0), (0.0f, 0.079f, 0.077f, 0), (-0.13f, 0.088f, 0.112f, -0.025f), (-0.137f, 0.081f, 0.105f, -0.025f), (-0.02f, 0.064f, 0.062f, 0), (0.01f, 0.03f, 0.03f, 0));
            if (f == Foe.Armoured || f == Foe.Boss) // splinted sleeve guard
                m.Plate(f == Foe.Boss ? Tile.LacquerRed : Tile.Lacquer, 5, 2, V(0, 0, -0.01f), (u, v) =>
                {
                    float x = u * 2 - 1;
                    return V(x * 0.05f, Mathf.Lerp(-0.23f, -0.03f, v), 0.022f + 0.038f * Mathf.Sqrt(1 - x * x * 0.8f) + 0.01f * v);
                });
            return m;
        }

        static EnemyMesh ThighMesh(Foe f)
        {
            var m = new EnemyMesh();
            if (Hakama(f))
                m.Loft(Trousers(f), 12, 0.2f, (0.06f, 0.05f, 0.05f, 0), (0.03f, 0.088f, 0.095f, 0), (-0.15f, 0.105f, 0.115f, 0), (-0.42f, 0.118f, 0.128f, 0), (-0.455f, 0.08f, 0.085f, 0));
            else
                m.Loft(Trousers(f), 12, 0.1f, (0.06f, 0.05f, 0.05f, 0), (0.03f, 0.084f, 0.088f, 0), (-0.14f, 0.088f, 0.092f, 0.004f), (-0.34f, 0.072f, 0.078f, 0.004f), (-0.43f, 0.06f, 0.064f, 0), (-0.455f, 0.04f, 0.04f, 0));
            if (f == Foe.Armoured)
                m.Plate(Tile.LacingBlue, 4, 2, V(0, 0, -0.012f), (u, v) => { float x = u * 2 - 1; return V(x * 0.08f, Mathf.Lerp(-0.36f, -0.12f, v), 0.05f + 0.058f * Mathf.Sqrt(1 - x * x * 0.7f)); });
            return m;
        }

        static EnemyMesh ShinMesh(Foe f)
        {
            var m = new EnemyMesh();
            m.Loft(f == Foe.Armoured ? Tile.Ink : Tile.Wrap, 10, 0, (0.04f, 0.035f, 0.035f, 0), (0.0f, 0.056f, 0.058f, 0.002f), (-0.12f, 0.054f, 0.064f, -0.010f), (-0.32f, 0.036f, 0.040f, -0.004f), (-0.43f, 0.034f, 0.040f, 0));
            if (Hakama(f)) // trouser leg flares over the calf
                m.Loft(Trousers(f), 14, 0.2f, (0.06f, 0.07f, 0.075f, 0), (0.0f, 0.120f, 0.130f, 0), (-0.17f, 0.136f, 0.152f, -0.008f), (-0.32f, 0.150f, 0.178f, -0.018f), (-0.328f, 0.142f, 0.170f, -0.018f), (-0.16f, 0.12f, 0.135f, -0.008f), (-0.04f, 0.05f, 0.05f, 0));
            else // greave and knee plate
            {
                Tile g = f == Foe.Armoured ? Tile.Lacquer : Tile.InkCloth;
                m.Plate(g, 6, 3, V(0, 0, -0.012f), (u, v) => { float x = u * 2 - 1; return V(x * Mathf.Lerp(0.045f, 0.06f, v), Mathf.Lerp(-0.37f, -0.06f, v), 0.012f + Mathf.Lerp(0.045f, 0.06f, v) * Mathf.Sqrt(1 - x * x * 0.8f)); });
                m.Loft(f == Foe.Armoured ? Tile.Gold : Tile.InkCloth, 8, 0, (0.05f, 0.02f, 0.012f, 0.05f), (0.02f, 0.052f, 0.03f, 0.05f), (-0.03f, 0.052f, 0.03f, 0.052f), (-0.065f, 0.02f, 0.012f, 0.052f));
            }
            return m;
        }

        // Pivot at the ankle, sole at -0.08
        static EnemyMesh Foot() => new EnemyMesh()
            .Tube(Tile.White, 8, V(1, 0, 0), 0.042f, 0.034f, 0.8f, V(0, -0.028f, -0.075f), V(0, -0.022f, -0.02f), V(0, -0.036f, 0.07f), V(0, -0.050f, 0.15f))
            .Box(Tile.Sandal, V(0, -0.0725f, 0.042f), V(0.092f, 0.015f, 0.25f), Quaternion.identity)
            .Tube(Tile.Cord, 5, V(0, 0, 1), 0.010f, 0.006f, 1, V(-0.044f, -0.062f, 0.01f), V(-0.02f, 0.0f, 0.05f), V(0.02f, 0.0f, 0.05f), V(0.044f, -0.062f, 0.01f));

        // Pivot at the shoulder; side is -1 for left
        static EnemyMesh Sode(bool boss, int side)
        {
            var m = new EnemyMesh();
            Tile lace = boss ? Tile.LacingBlue : Tile.LacingRed;
            m.Plate(lace, 5, 4, V(-0.012f * side, 0, 0), (u, v) =>
            {
                float z = u * 2 - 1;
                return V(side * (Mathf.Lerp(0.125f, 0.085f, v) - z * z * 0.028f), Mathf.Lerp(-0.23f, 0.05f, v), z * Mathf.Lerp(0.115f, 0.10f, v));
            });
            m.Plate(boss ? Tile.LacquerRed : Tile.Lacquer, 5, 2, V(0, -0.012f, 0), (u, v) =>
            {
                float z = u * 2 - 1;
                return V(side * Mathf.Lerp(0.092f, -0.02f, v), 0.05f + 0.035f * v - z * z * 0.02f, z * 0.105f);
            });
            return m;
        }

        // Pivot in the leading hand, edge toward -Y
        static EnemyMesh Sword(Foe f)
        {
            float len = FoeDef.Of(f).bladeLen;
            bool boss = f == Foe.Boss, two = FoeDef.Of(f).twoHanded;
            var m = new EnemyMesh();
            m.Tube(boss || f == Foe.Armoured ? Tile.HiltRed : Tile.Hilt, 8, V(0, 1, 0), 0.019f, 0.014f, 0.95f, V(0, -0.002f, two ? -0.21f : -0.12f), V(0, 0, 0), V(0, 0, 0.075f));
            m.Tube(Tile.Gold, 6, V(0, 1, 0), 0.021f, 0.016f, 1, V(0, -0.002f, two ? -0.225f : -0.135f), V(0, -0.002f, two ? -0.205f : -0.115f));
            if (f == Foe.Ninja) m.Box(Tile.Lacquer, V(0, 0, 0.08f), V(0.07f, 0.07f, 0.009f), Quaternion.identity);
            else m.Tube(boss ? Tile.LacquerRed : Tile.Gold, 12, V(0, 1, 0), 0.041f, 0.037f, 1, V(0, 0, 0.075f), V(0, 0, 0.084f));
            m.Sword(boss ? Tile.BladeBlack : Tile.Blade, 0.08f, len + 0.01f, boss ? 0.046f : f == Foe.Armoured ? 0.04f : 0.034f, 0.0085f, f == Foe.Ninja ? 0.002f : len * 0.045f);
            return m;
        }

        // Pivot at its root, hanging along -Y: trails behind the movement
        static EnemyMesh Tail(Foe f)
        {
            var m = new EnemyMesh();
            switch (f)
            {
                case Foe.Ninja: // two scarf ends
                    m.Tube(Tile.Vermilion, 6, V(1, 0, 0), 0.05f, 0.008f, 1.3f, V(0.02f, 0, 0), V(0.03f, -0.16f, -0.03f), V(0.05f, -0.34f, 0.0f), V(0.045f, -0.52f, -0.04f), V(0.07f, -0.70f, -0.01f));
                    m.Tube(Tile.Vermilion, 6, V(1, 0, 0), 0.045f, 0.008f, 1.2f, V(-0.02f, 0, 0), V(-0.04f, -0.14f, 0.02f), V(-0.05f, -0.30f, -0.02f), V(-0.075f, -0.50f, 0.01f));
                    return m;
                case Foe.Fox: // long white hair
                    m.Tube(Tile.HairWhite, 8, V(1, 0, 0), 0.055f, 0.03f, 0.1f, V(0, 0.02f, 0), V(0.01f, -0.15f, -0.02f), V(-0.012f, -0.35f, 0.0f), V(0.012f, -0.55f, -0.025f), V(0, -0.72f, 0.02f));
                    m.Tube(Tile.Cord, 6, V(1, 0, 0), 0.058f, 0.034f, 1, V(0.006f, -0.10f, -0.014f), V(0.008f, -0.135f, -0.018f));
                    return m;
                case Foe.Boss: // red mane
                    for (int k = -1; k <= 1; k++)
                        m.Tube(Tile.HairRed, 6, V(1, 0, 0), 0.05f, 0.026f, 0.06f, V(0.03f * k, 0.02f, 0), V(0.07f * k, -0.18f, -0.03f - 0.02f * k), V(0.08f * k, -0.40f, 0.01f), V(0.13f * k, -0.64f + 0.06f * Mathf.Abs(k), -0.02f));
                    return m;
            }
            return null;
        }

        /// Bounding sphere for a segment that can be cut.
        public static void Bounds(Mesh m, out Vector3 centre, out float radius)
        {
            centre = m.bounds.center;
            Vector3 e = m.bounds.extents;
            radius = Mathf.Max(e.x, Mathf.Max(e.y, e.z)) * 1.05f;
        }
    }
}

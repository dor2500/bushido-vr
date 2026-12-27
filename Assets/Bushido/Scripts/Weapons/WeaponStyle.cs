using UnityEngine;

namespace Bushido
{
    enum WeaponProfile { Ridge, RidgeGroove, RidgeGlow, Knife, Kitchen, Diamond, Fuller, FullerGlow, Slab, SabreFuller }
    enum WeaponHamon { None, Straight, Wave, Scallop, Clove }
    enum WeaponSteel { Plain, Folded, Black, Cracked, Mirror }
    enum WeaponGrip { Diamond, Wood, Leather, Cord, Ribbed, Scales }
    enum WeaponGripShape { Waist, Straight, Swell, Fingers }
    enum WeaponGuard { None, Round, Mokko, Square, Hex, Openwork, Wheel, Sun, Moon, Cross, Rapier, Wings, Dish, Block, Horns }
    enum WeaponPommel { None, Cap, Wheel, Ring, Ball, Urn, Hook, Spike }

    /// How a weapon looks. Gameplay numbers stay in WeaponDef.
    class WeaponStyle
    {
        // Blade. Widths are (t, metres) keys; the tip closes over the last tipLen of the blade.
        public Vector2[] width = { new Vector2(0, 0.031f), new Vector2(1, 0.022f) };
        public float thick = 0.0036f;        // half thickness at the base
        public float tipLen = 0.05f;
        public float tipPow = 1.6f;          // 1 = straight cut, higher = rounder
        public float tipRise = 1f;           // share of the closing done by the edge; the rest is the spine dropping
        public WeaponProfile profile = WeaponProfile.Ridge;
        public float grooveEnd = 0.8f;
        public WeaponHamon hamon = WeaponHamon.Wave;
        public WeaponSteel steel = WeaponSteel.Plain;
        public Color steelColor = new Color(0.66f, 0.71f, 0.78f);
        public float waveAmp; public float waveCount;
        public float tooth; public int teeth;
        public int shards;                   // > 1 splits the blade around a glowing core

        // Hilt
        public float habaki = 0.022f;
        public WeaponGuard guard = WeaponGuard.Round;
        public float guardSize = 0.039f;
        public WeaponGrip grip = WeaponGrip.Diamond;
        public WeaponGripShape gripShape = WeaponGripShape.Waist;
        public float gripLen = 0.25f;
        public Vector2 gripRadius = new Vector2(0.0125f, 0.0175f);
        public float gripBend;               // how far the butt drifts along Y
        public WeaponPommel pommel = WeaponPommel.Cap;
        public bool menuki, tassel;

        public Color guardColor = new Color(0.17f, 0.17f, 0.2f);
        public Color trim = new Color(0.86f, 0.66f, 0.27f);
        public Color wrap = new Color(0.12f, 0.13f, 0.2f);
        public Color under = new Color(0.9f, 0.86f, 0.74f);   // rayskin or second tone
        public Color glow = Color.black;     // only used by parts in the glow material
    }
}

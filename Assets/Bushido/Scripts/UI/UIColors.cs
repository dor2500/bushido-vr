using UnityEngine;

namespace Bushido
{
    static class UIColors
    {
        public static Color Ink => Look.Palette.Ink;
        public static Color Bone => Look.Palette.Bone;
        public static Color Gold => Look.Palette.Gold;
        public static Color Vermilion => Look.Palette.Vermilion;
        public static Color Indigo => Look.Palette.Indigo;

        public static Color Of(Rank r) => r == Rank.S ? Gold : r == Rank.A ? Vermilion : r == Rank.F ? Ink : Indigo;
    }
}

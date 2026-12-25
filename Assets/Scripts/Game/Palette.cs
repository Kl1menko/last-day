using Front.Core;
using UnityEngine;

namespace Front.Game
{
    public enum Highlight { Move, Fire, Danger, Ambush, Spot, Hover, Blocked, Selection }

    /// <summary>World colours. The interface keeps its own in Hud.uss.</summary>
    public static class Palette
    {
        public static readonly Color Amber = Hex(0xE8A33A);
        public static readonly Color Blue = Hex(0x4BA3E0);
        public static readonly Color Heat = Hex(0xFF5A2A);
        public static readonly Color Soot = Hex(0x26231F);

        public static Color Of(Side side) => side == Side.A ? Amber : Blue;

        public static Color Of(Highlight highlight)
        {
            switch (highlight)
            {
                case Highlight.Move: return Hex(0x6CF08A);
                case Highlight.Fire: return Hex(0xFF4A32);
                case Highlight.Danger: return Hex(0xFF3DBB);
                case Highlight.Ambush: return Hex(0xB48CFF);
                case Highlight.Spot: return Hex(0xFFE14D);
                case Highlight.Blocked: return Hex(0x9A5B52);
                default: return Color.white;
            }
        }

        public static Highlight HighlightOf(OrderType type)
        {
            switch (type)
            {
                case OrderType.Fire: return Highlight.Fire;
                case OrderType.Ambush: return Highlight.Ambush;
                case OrderType.Spot: return Highlight.Spot;
                default: return Highlight.Move;
            }
        }

        private static Color Hex(int rgb) =>
            new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    }
}

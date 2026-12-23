using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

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
        public static readonly Color Slab = Hex(0x54432F);
        public static readonly Color Bark = Hex(0x5B4530);
        public static readonly Color Leaves = Hex(0x3F7A3C);
        public static readonly Color Wall = Hex(0xE2D8C3);
        public static readonly Color Roof = Hex(0xB4573A);

        private static readonly Color FogTint = Hex(0x2E3A46);

        public static Color Of(Side side) => side == Side.A ? Amber : Blue;

        public static Color Of(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Hill: return Hex(0xB9A468);
                case Terrain.Forest: return Hex(0x5F7F48);
                case Terrain.City: return Hex(0xB5AC9C);
                case Terrain.Ruins: return Hex(0x7B7066);
                case Terrain.River: return Hex(0x3C95C2);
                case Terrain.Bridge: return Hex(0xAD7B49);
                case Terrain.Road: return Hex(0xC9B68C);
                default: return Hex(0x829A5E);
            }
        }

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

        /// <summary>Cells out of sight turn cold and dark, but keep a trace of their terrain.</summary>
        public static Color Fogged(Color color)
        {
            Color grey = Color.Lerp(color, new Color(color.grayscale, color.grayscale, color.grayscale), 0.5f);
            return Color.Lerp(grey * 0.55f, FogTint, 0.55f);
        }

        private static Color Hex(int rgb) =>
            new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    }
}

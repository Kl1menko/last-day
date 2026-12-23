using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    /// <summary>Colours from the game concept.</summary>
    public static class Palette
    {
        public static readonly Color Earth = Hex(0x3B342C);
        public static readonly Color Swamp = Hex(0x5B6148);
        public static readonly Color Fog = Hex(0xA9ADA6);
        public static readonly Color Paper = Hex(0xD8CBB0);
        public static readonly Color Amber = Hex(0xC08A3E);
        public static readonly Color IceBlue = Hex(0x5E8CA8);
        public static readonly Color Heat = Hex(0xF0592A);

        public static Color Of(Side side) => side == Side.A ? Amber : IceBlue;

        public static Color Of(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Hill: return Hex(0x9A9068);
                case Terrain.Forest: return Hex(0x46523A);
                case Terrain.City: return Hex(0x8C8880);
                case Terrain.Ruins: return Hex(0x5A544E);
                case Terrain.River: return Hex(0x3E5F70);
                case Terrain.Bridge: return Hex(0x8A6B48);
                case Terrain.Road: return Hex(0xA39578);
                default: return Hex(0x767C5E);
            }
        }

        private static Color Hex(int rgb) =>
            new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    }
}

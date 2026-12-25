using System;

namespace Front.Core
{
    /// <summary>What a cell is covered with. How high it lies is a separate thing. New kinds go to the end.</summary>
    public enum Terrain { Plain, Forest, City, Ruins, River, Bridge, Road, Mountain, Village, Highway, Swamp, Port, Quarry, Base }

    public sealed class Board
    {
        private readonly Terrain[,] cells;
        private readonly int[,] levels;

        public int Width => cells.GetLength(0);
        public int Height => cells.GetLength(1);

        public Board(int width, int height)
        {
            cells = new Terrain[width, height];
            levels = new int[width, height];
        }

        public Terrain this[Cell cell]
        {
            get => cells[cell.X, cell.Y];
            set => cells[cell.X, cell.Y] = value;
        }

        /// <summary>Height of the cell from 0, the plain, to <see cref="Rules.HighestLevel"/>.</summary>
        public int LevelOf(Cell cell) => levels[cell.X, cell.Y];

        public void SetLevel(Cell cell, int level) => levels[cell.X, cell.Y] = level;

        public bool Contains(Cell cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

        public bool CanEnter(UnitType type, Cell cell)
        {
            if (!Contains(cell)) return false;
            if (type == UnitType.Drone) return true;
            switch (this[cell])
            {
                case Terrain.River:
                case Terrain.Mountain: return false;
                case Terrain.Swamp: return !Rules.IsVehicle(type);
                case Terrain.Forest: return type != UnitType.Tank;
                default: return true;
            }
        }

        public Board Clone()
        {
            var copy = new Board(Width, Height);
            Array.Copy(cells, copy.cells, cells.Length);
            Array.Copy(levels, copy.levels, levels.Length);
            return copy;
        }
    }
}

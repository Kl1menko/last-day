using System;

namespace Front.Core
{
    public enum Terrain { Plain, Hill, Forest, City, Ruins, River, Bridge, Road }

    public sealed class Board
    {
        private readonly Terrain[,] cells;

        public int Width => cells.GetLength(0);
        public int Height => cells.GetLength(1);

        public Board(int width, int height)
        {
            cells = new Terrain[width, height];
        }

        public Terrain this[Cell cell]
        {
            get => cells[cell.X, cell.Y];
            set => cells[cell.X, cell.Y] = value;
        }

        public bool Contains(Cell cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

        public bool CanEnter(UnitType type, Cell cell)
        {
            if (!Contains(cell)) return false;
            if (type == UnitType.Drone) return true;
            if (this[cell] == Terrain.River) return false;
            return type != UnitType.Tank || this[cell] != Terrain.Forest;
        }

        public Board Clone()
        {
            var copy = new Board(Width, Height);
            Array.Copy(cells, copy.cells, cells.Length);
            return copy;
        }

        /// <summary>
        /// Builds a fair board from its lower half: the upper half is the same terrain turned by 180 degrees.
        /// Legend: . plain, H hill, F forest, C city, ~ river, = bridge, R road.
        /// </summary>
        public static Board FromLowerHalf(params string[] rows)
        {
            int width = rows[0].Length;
            var board = new Board(width, rows.Length * 2);
            for (int y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length != width) throw new ArgumentException($"Row {y} has a different length.");
                for (int x = 0; x < width; x++)
                {
                    Terrain terrain = Parse(rows[y][x]);
                    board.cells[x, y] = terrain;
                    board.cells[width - 1 - x, board.Height - 1 - y] = terrain;
                }
            }
            return board;
        }

        private static Terrain Parse(char symbol)
        {
            switch (symbol)
            {
                case '.': return Terrain.Plain;
                case 'H': return Terrain.Hill;
                case 'F': return Terrain.Forest;
                case 'C': return Terrain.City;
                case '~': return Terrain.River;
                case '=': return Terrain.Bridge;
                case 'R': return Terrain.Road;
                default: throw new ArgumentException($"Unknown terrain symbol '{symbol}'.");
            }
        }
    }
}

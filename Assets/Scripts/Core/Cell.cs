using System;

namespace Front.Core
{
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X;
        public readonly int Y;

        public Cell(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>Distance where a diagonal step counts as one.</summary>
        public int DistanceTo(Cell other) => Math.Max(Math.Abs(X - other.X), Math.Abs(Y - other.Y));

        /// <summary>Whether the other cell lies in a circle of this radius.</summary>
        public bool Within(Cell other, int range)
        {
            int dx = X - other.X, dy = Y - other.Y;
            return 4 * (dx * dx + dy * dy) <= (2 * range + 1) * (2 * range + 1);
        }

        public bool Equals(Cell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => X * 397 ^ Y;
        public override string ToString() => $"({X},{Y})";

        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public static Cell operator +(Cell a, Cell b) => new Cell(a.X + b.X, a.Y + b.Y);
    }
}

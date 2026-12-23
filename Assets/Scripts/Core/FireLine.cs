using System;

namespace Front.Core
{
    /// <summary>Direct fire. Infantry reaches adjacent cells, a tank shoots along rows and columns.</summary>
    public static class FireLine
    {
        /// <summary>Whether terrain alone lets the shooter hit something standing in the target cell.</summary>
        public static bool Reaches(Board board, Unit shooter, Cell target)
        {
            if (!board.Contains(target) || target == shooter.Position) return false;
            if (shooter.Type == UnitType.Infantry) return shooter.Position.DistanceTo(target) == 1;
            if (shooter.Type != UnitType.Tank || !TryGetDirection(shooter.Position, target, out Cell step)) return false;

            for (Cell cell = shooter.Position + step; cell != target; cell += step)
            {
                if (board[cell] == Terrain.City || !PassesForest(board, shooter, cell)) return false;
            }
            return board[target] != Terrain.Forest;
        }

        /// <summary>The first ground unit of either side that the shot meets, or null.</summary>
        public static Unit FindTarget(GameState state, Unit shooter, Cell aim)
        {
            if (shooter.Type == UnitType.Infantry)
            {
                return Reaches(state.Board, shooter, aim) ? state.GroundUnitAt(aim) : null;
            }
            if (shooter.Type != UnitType.Tank || !TryGetDirection(shooter.Position, aim, out Cell step)) return null;

            for (Cell cell = shooter.Position + step; state.Board.Contains(cell); cell += step)
            {
                if (state.Board[cell] == Terrain.Forest)
                {
                    if (!PassesForest(state.Board, shooter, cell)) return null;
                    continue;
                }
                Unit unit = state.GroundUnitAt(cell);
                if (unit != null) return unit;
                if (state.Board[cell] == Terrain.City) return null;
            }
            return null;
        }

        private static bool PassesForest(Board board, Unit shooter, Cell cell) =>
            board[cell] != Terrain.Forest || board[shooter.Position] == Terrain.Hill;

        private static bool TryGetDirection(Cell from, Cell to, out Cell step)
        {
            step = new Cell(Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
            return from != to && (from.X == to.X || from.Y == to.Y);
        }
    }
}

using System;

namespace Front.Core
{
    /// <summary>Direct fire. Infantry reaches the cells around it, a tank everything it sees in a circle.</summary>
    public static class FireLine
    {
        /// <summary>Whether the land lets the shooter hit something standing in the target cell.</summary>
        public static bool Reaches(Board board, Unit shooter, Cell target)
        {
            if (!board.Contains(target) || target == shooter.Position) return false;
            if (shooter.Type == UnitType.Infantry) return shooter.Position.DistanceTo(target) == 1;
            if (shooter.Type != UnitType.Tank || !shooter.Position.Within(target, Rules.TankFireRange)) return false;
            return board[target] != Terrain.Forest && board[target] != Terrain.Mountain && IsOpen(board, shooter.Position, target);
        }

        /// <summary>The enemy the shooter hits when it aims at a cell: the one there, or the nearest one beside it.</summary>
        public static Unit FindTarget(GameState state, Unit shooter, Cell aim)
        {
            Unit best = null;
            int bestScore = int.MaxValue;
            foreach (Unit unit in state.Units)
            {
                if (!unit.IsAlive || !unit.IsGround || unit.Side == shooter.Side) continue;
                if (unit.Position.DistanceTo(aim) > 1 || !Reaches(state.Board, shooter, unit.Position)) continue;
                int dx = unit.Position.X - shooter.Position.X, dy = unit.Position.Y - shooter.Position.Y;
                int score = unit.Position == aim ? 0 : dx * dx + dy * dy;
                if (score >= bestScore) continue;
                best = unit;
                bestScore = score;
            }
            return best;
        }

        /// <summary>Nothing between the two cells stops a shot: no houses, no mountain, no forest and no higher ground.</summary>
        private static bool IsOpen(Board board, Cell from, Cell to)
        {
            int dx = to.X - from.X, dy = to.Y - from.Y, count = Math.Max(Math.Abs(dx), Math.Abs(dy));
            int own = board.LevelOf(from), highest = Math.Max(own, board.LevelOf(to));
            for (int i = 1; i < count; i++)
            {
                var cell = new Cell(from.X + Part(dx, i, count), from.Y + Part(dy, i, count));
                Terrain terrain = board[cell];
                if (terrain == Terrain.Mountain || Rules.IsUrban(terrain) || board.LevelOf(cell) > highest) return false;
                if (terrain == Terrain.Forest && own <= board.LevelOf(cell)) return false;
            }
            return true;
        }

        /// <summary>The rounded part of a distance, the same to both sides.</summary>
        private static int Part(int whole, int index, int count) => Math.Sign(whole) * ((2 * Math.Abs(whole) * index + count) / (2 * count));
    }
}

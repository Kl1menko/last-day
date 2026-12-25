using System;
using System.Collections.Generic;

namespace Front.Core
{
    /// <summary>
    /// Finds ways over the land. A way costs points: less on roads, more through forests, swamps and uphill.
    /// A long way takes several turns.
    /// </summary>
    public static class Routes
    {
        private const int Straight = 10, Unreachable = int.MaxValue;
        /// <summary>More than any single step costs.</summary>
        private const int Dearest = 64;

        private static readonly Cell[] Steps =
        {
            new Cell(1, 1), new Cell(-1, 1), new Cell(1, -1), new Cell(-1, -1), new Cell(0, 1), new Cell(1, 0), new Cell(-1, 0), new Cell(0, -1)
        };

        /// <summary>Points for one step between neighbouring cells, or -1 when it is impossible.</summary>
        public static int StepCost(Board board, UnitType type, Cell from, Cell to)
        {
            if (!board.CanEnter(type, to)) return -1;
            bool diagonal = from.X != to.X && from.Y != to.Y;
            // Nobody cuts the corner of a river or a mountain.
            if (diagonal && !(board.CanEnter(type, new Cell(from.X, to.Y)) && board.CanEnter(type, new Cell(to.X, from.Y)))) return -1;

            Terrain ground = board[to];
            int cost = Straight;
            if (Rules.IsVehicle(type) && Rules.IsRoad(ground) && Rules.IsRoad(board[from]))
            {
                cost = Rules.IsHighway(ground) && Rules.IsHighway(board[from]) ? Rules.HighwayCost : Rules.RoadCost;
            }
            else if (ground == Terrain.Swamp) cost = Rules.SwampCost;
            else if (ground == Terrain.Forest) cost = Rules.IsVehicle(type) ? Rules.ForestVehicleCost : Rules.ForestCost;
            if (diagonal) cost = cost * 14 / 10;
            return cost + Rules.ClimbCost * Math.Max(0, board.LevelOf(to) - board.LevelOf(from));
        }

        /// <summary>Cells the unit can reach in this turn, with the points it spends.</summary>
        public static Dictionary<Cell, int> Reach(GameState state, Unit unit)
        {
            int points = Rules.MovePoints(unit.Type);
            int[,] costs = Costs(state.Board, unit.Type, unit.Position, null, Resting(state, unit, null), Math.Max(points, Dearest));
            var reach = new Dictionary<Cell, int>();
            for (int y = 0; y < state.Board.Height; y++)
            {
                for (int x = 0; x < state.Board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    int cost = costs[x, y];
                    if (cost == 0 || cost == Unreachable) continue;
                    // The first step is always possible, whatever it costs.
                    bool step = cell.DistanceTo(unit.Position) == 1 && cost == StepCost(state.Board, unit.Type, unit.Position, cell);
                    if (cost <= points || step) reach[cell] = cost;
                }
            }
            return reach;
        }

        /// <summary>The cheapest way, without the first cell. Null when there is none.</summary>
        /// <param name="moving">Own units that leave their cells in this turn. Those that stay are walked around.</param>
        public static List<Cell> Find(GameState state, Unit unit, Cell target, ICollection<int> moving = null)
        {
            if (!state.Board.Contains(target) || target == unit.Position || !state.Board.CanEnter(unit.Type, target)) return null;
            return Walk(state, unit, target, Resting(state, unit, moving)) ?? Walk(state, unit, target, new HashSet<Cell>());
        }

        /// <summary>How many cells of the way are done in one turn.</summary>
        public static int CellsPerTurn(Board board, Unit unit, List<Cell> way, int from = 0)
        {
            int left = Rules.MovePoints(unit.Type), count = 0;
            Cell at = from == 0 ? unit.Position : way[from - 1];
            for (int i = from; i < way.Count; i++)
            {
                left -= StepCost(board, unit.Type, at, way[i]);
                if (left < 0 && count > 0) break;
                count++;
                if (left < 0) break;
                at = way[i];
            }
            return count;
        }

        /// <summary>Turns needed for the whole way.</summary>
        public static int Turns(Board board, Unit unit, List<Cell> way)
        {
            int turns = 0;
            for (int done = 0; done < way.Count; turns++) done += CellsPerTurn(board, unit, way, done);
            return turns;
        }

        private static List<Cell> Walk(GameState state, Unit unit, Cell target, HashSet<Cell> blocked)
        {
            blocked.Remove(target);
            int[,] left = Costs(state.Board, unit.Type, target, unit.Position, blocked, Unreachable);
            if (left[unit.Position.X, unit.Position.Y] == Unreachable) return null;
            // Equal ways are chosen as seen by the player, so the board gives no side an advantage.
            int view = unit.Side == state.South ? 1 : -1;
            var way = new List<Cell>();
            for (Cell at = unit.Position; at != target;)
            {
                foreach (Cell step in Steps)
                {
                    var next = new Cell(at.X + step.X * view, at.Y + step.Y * view);
                    if (!state.Board.Contains(next) || left[next.X, next.Y] == Unreachable) continue;
                    int cost = StepCost(state.Board, unit.Type, at, next);
                    if (cost < 0 || left[next.X, next.Y] + cost != left[at.X, at.Y]) continue;
                    way.Add(next);
                    at = next;
                    break;
                }
            }
            return way;
        }

        /// <summary>Costs from the start to every cell, or back from the goal of a march until the unit is found.</summary>
        private static int[,] Costs(Board board, UnitType type, Cell start, Cell? unit, HashSet<Cell> blocked, int limit)
        {
            var costs = new int[board.Width, board.Height];
            for (int x = 0; x < board.Width; x++) for (int y = 0; y < board.Height; y++) costs[x, y] = Unreachable;
            costs[start.X, start.Y] = 0;
            // Steps are short whole numbers, so cells wait in a ring of queues, one for every cost.
            var waiting = new List<Cell>[Dearest];
            for (int i = 0; i < Dearest; i++) waiting[i] = new List<Cell>();
            waiting[0].Add(start);
            int left = 1;
            for (int cost = 0; left > 0; cost++)
            {
                List<Cell> now = waiting[cost % Dearest];
                for (int n = 0; n < now.Count; n++)
                {
                    Cell at = now[n];
                    if (costs[at.X, at.Y] != cost) continue;
                    if (at == unit) return costs;
                    foreach (Cell step in Steps)
                    {
                        Cell next = at + step;
                        if (!board.CanEnter(type, next) || costs[next.X, next.Y] <= cost || blocked.Contains(next)) continue;
                        int price = unit != null ? StepCost(board, type, next, at) : StepCost(board, type, at, next), total = cost + price;
                        if (price < 0 || total >= costs[next.X, next.Y] || total > limit) continue;
                        costs[next.X, next.Y] = total;
                        waiting[total % Dearest].Add(next);
                        left++;
                    }
                }
                left -= now.Count;
                now.Clear();
            }
            return costs;
        }

        private static HashSet<Cell> Resting(GameState state, Unit unit, ICollection<int> moving)
        {
            var cells = new HashSet<Cell>();
            foreach (Unit other in state.Units)
            {
                if (other == unit || other.Side != unit.Side || !other.IsAlive || !other.IsGround) continue;
                if (moving != null ? !moving.Contains(other.Id) : other.Destination == null) cells.Add(other.Position);
            }
            return cells;
        }
    }
}

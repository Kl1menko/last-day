using System;
using System.Collections.Generic;

namespace Front.Core
{
    public enum OrderError
    {
        None,
        TooManyOrders,
        UnknownUnit,
        NotYourUnit,
        UnitDestroyed,
        SecondOrderForUnit,
        NotAvailableForUnit,
        UnitPinned,
        OutOfReach,
        AllyInTheWay
    }

    /// <summary>Checks plans. The interface uses it for highlights, the server for refusing illegal plans.</summary>
    public static class OrderRules
    {
        public static OrderError CheckPlan(GameState state, Side side, IReadOnlyList<Order> orders)
        {
            if (orders.Count > Rules.OrdersPerTurn) return OrderError.TooManyOrders;

            var destinations = new Dictionary<int, Cell>();
            var ordered = new HashSet<int>();
            foreach (Order order in orders)
            {
                OrderError error = CheckOrder(state, side, order);
                if (error != OrderError.None) return error;
                if (!ordered.Add(order.UnitId)) return OrderError.SecondOrderForUnit;
                if (order.Type == OrderType.Move) destinations[order.UnitId] = order.Target;
            }

            var taken = new HashSet<Cell>();
            foreach (Unit unit in state.Units)
            {
                if (unit.Side != side || !unit.IsAlive || !unit.IsGround) continue;
                if (!taken.Add(destinations.TryGetValue(unit.Id, out Cell cell) ? cell : unit.Position))
                {
                    return OrderError.AllyInTheWay;
                }
            }

            foreach (Order order in orders)
            {
                if (order.Type != OrderType.Move) continue;
                Unit mover = state.Find(order.UnitId);
                if (!mover.IsGround) continue;
                foreach (Cell cell in GetPath(state.Board, mover, order.Target))
                {
                    Unit other = state.GroundUnitAt(cell);
                    if (other != null && other.Side == side && !destinations.ContainsKey(other.Id))
                    {
                        return OrderError.AllyInTheWay;
                    }
                }
            }
            return OrderError.None;
        }

        /// <summary>Checks one order on its own, without the rest of the plan.</summary>
        public static OrderError CheckOrder(GameState state, Side side, Order order)
        {
            Unit unit = state.Find(order.UnitId);
            if (unit == null) return OrderError.UnknownUnit;
            if (unit.Side != side) return OrderError.NotYourUnit;
            if (!unit.IsAlive) return OrderError.UnitDestroyed;
            if (!state.Board.Contains(order.Target)) return OrderError.OutOfReach;

            switch (order.Type)
            {
                case OrderType.Move:
                    if (unit.PinnedOnTurn == state.Turn) return OrderError.UnitPinned;
                    return ReachableIf(GetPath(state.Board, unit, order.Target) != null);

                case OrderType.Fire:
                    if (unit.Type == UnitType.Howitzer)
                    {
                        int distance = unit.Position.DistanceTo(order.Target);
                        return ReachableIf(distance >= Rules.HowitzerMinRange && distance <= Rules.HowitzerMaxRange);
                    }
                    if (!Rules.HasDirectFire(unit.Type)) return OrderError.NotAvailableForUnit;
                    return ReachableIf(FireLine.Reaches(state.Board, unit, order.Target));

                case OrderType.Ambush:
                    if (!Rules.HasDirectFire(unit.Type)) return OrderError.NotAvailableForUnit;
                    return ReachableIf(FireLine.Reaches(state.Board, unit, order.Target));

                case OrderType.Spot:
                    if (unit.Type != UnitType.Drone) return OrderError.NotAvailableForUnit;
                    return ReachableIf(unit.Position.DistanceTo(order.Target) <= Rules.MoveRange(UnitType.Drone));

                default:
                    return OrderError.NotAvailableForUnit;
            }
        }

        /// <summary>Every cell that makes a legal order of this type, for highlighting on the map.</summary>
        public static List<Cell> LegalTargets(GameState state, Unit unit, OrderType type)
        {
            var targets = new List<Cell>();
            for (int y = 0; y < state.Board.Height; y++)
            {
                for (int x = 0; x < state.Board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    if (CheckOrder(state, unit.Side, new Order(unit.Id, type, cell)) == OrderError.None) targets.Add(cell);
                }
            }
            return targets;
        }

        /// <summary>Cells entered on the way, target included. Null when the unit cannot get there in one turn.</summary>
        public static List<Cell> GetPath(Board board, Unit unit, Cell target)
        {
            int dx = target.X - unit.Position.X;
            int dy = target.Y - unit.Position.Y;
            int length = unit.Position.DistanceTo(target);
            if (length == 0 || !board.Contains(target)) return null;

            if (unit.Type == UnitType.Drone)
            {
                return length <= Rules.MoveRange(unit.Type) ? new List<Cell> { target } : null;
            }

            bool straight = dx == 0 || dy == 0;
            bool diagonal = Math.Abs(dx) == Math.Abs(dy);
            if (!straight && (!diagonal || unit.Type == UnitType.Tank)) return null;

            var path = new List<Cell>();
            var step = new Cell(Math.Sign(dx), Math.Sign(dy));
            bool allRoad = true;
            for (int i = 0; i < length; i++)
            {
                Cell cell = (i == 0 ? unit.Position : path[i - 1]) + step;
                if (!board.CanEnter(unit.Type, cell)) return null;
                allRoad &= board[cell] == Terrain.Road || board[cell] == Terrain.Bridge;
                path.Add(cell);
            }

            int range = Rules.MoveRange(unit.Type);
            if (allRoad && Rules.IsVehicle(unit.Type)) range += Rules.RoadBonus;
            return length <= range ? path : null;
        }

        private static OrderError ReachableIf(bool condition) => condition ? OrderError.None : OrderError.OutOfReach;
    }
}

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
        OutOfReach
    }

    /// <summary>Checks plans. The interface uses it for highlights, the server for refusing illegal plans.</summary>
    public static class OrderRules
    {
        public static OrderError CheckPlan(GameState state, Side side, IReadOnlyList<Order> orders)
        {
            int counted = 0;
            var ordered = new HashSet<int>();
            foreach (Order order in orders)
            {
                if (order.Type != OrderType.Halt && ++counted > Rules.OrdersPerTurn) return OrderError.TooManyOrders;
                OrderError error = CheckOrder(state, side, order);
                if (error != OrderError.None) return error;
                if (!ordered.Add(order.UnitId)) return OrderError.SecondOrderForUnit;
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
                    return ReachableIf(unit.IsGround && Routes.Find(state, unit, order.Target) != null);

                case OrderType.Fire:
                    if (unit.Type == UnitType.Howitzer)
                    {
                        return ReachableIf(!unit.Position.Within(order.Target, Rules.HowitzerMinRange - 1)
                            && unit.Position.Within(order.Target, Rules.HowitzerReach(state.Board.LevelOf(unit.Position))));
                    }
                    if (!Rules.HasDirectFire(unit.Type)) return OrderError.NotAvailableForUnit;
                    return ReachableIf(FireLine.Reaches(state.Board, unit, order.Target));

                case OrderType.Ambush:
                    if (!Rules.HasDirectFire(unit.Type)) return OrderError.NotAvailableForUnit;
                    return ReachableIf(FireLine.Reaches(state.Board, unit, order.Target));

                case OrderType.Spot:
                    if (unit.Type != UnitType.Drone) return OrderError.NotAvailableForUnit;
                    return ReachableIf(unit.Position.Within(order.Target, Rules.DroneRange));

                case OrderType.Halt:
                    return unit.Destination != null ? OrderError.None : OrderError.NotAvailableForUnit;

                default:
                    return OrderError.NotAvailableForUnit;
            }
        }

        /// <summary>Cells for highlighting on the map. For a move these are the ones reached in this turn.</summary>
        public static List<Cell> LegalTargets(GameState state, Unit unit, OrderType type)
        {
            if (type == OrderType.Move)
            {
                bool still = !unit.IsGround || unit.PinnedOnTurn == state.Turn;
                return still ? new List<Cell>() : new List<Cell>(Routes.Reach(state, unit).Keys);
            }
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

        private static OrderError ReachableIf(bool condition) => condition ? OrderError.None : OrderError.OutOfReach;
    }
}

using System.Collections.Generic;
using Front.Core;

namespace Front.Game
{
    /// <summary>Orders one player is putting together. It never holds an illegal plan.</summary>
    public sealed class PlanDraft
    {
        private readonly GameState state;
        private readonly Side side;
        private List<Order> orders = new List<Order>();

        public PlanDraft(GameState state, Side side)
        {
            this.state = state;
            this.side = side;
        }

        public IReadOnlyList<Order> Orders => orders;

        public bool TryGet(int unitId, out Order order)
        {
            int index = orders.FindIndex(o => o.UnitId == unitId);
            order = index >= 0 ? orders[index] : default;
            return index >= 0;
        }

        /// <summary>Adds the order, or replaces the one this unit already has.</summary>
        public OrderError TrySet(Order order)
        {
            List<Order> changed = With(order);
            OrderError error = OrderRules.CheckPlan(state, side, changed);
            if (error == OrderError.None) orders = changed;
            return error;
        }

        /// <summary>Removing a move can leave an ally heading into the cell, so such moves are removed too.</summary>
        public void Cancel(int unitId)
        {
            orders.RemoveAll(o => o.UnitId == unitId);
            while (OrderRules.CheckPlan(state, side, orders) != OrderError.None)
            {
                orders.RemoveAt(orders.FindLastIndex(o => o.Type == OrderType.Move));
            }
        }

        public List<Cell> Targets(Unit unit, OrderType type) =>
            OrderRules.LegalTargets(state, unit, type).FindAll(cell =>
                OrderRules.CheckPlan(state, side, With(new Order(unit.Id, type, cell))) != OrderError.AllyInTheWay);

        /// <summary>Whether the shot can hit an own unit, judging by this plan. Enemy units are left out on purpose.</summary>
        public bool EndangersAllies(Order order)
        {
            if (order.Type != OrderType.Fire) return false;
            GameState own = state.Clone();
            own.Units.RemoveAll(u => u.Side != side);
            foreach (Order move in orders)
            {
                if (move.Type == OrderType.Move) own.Find(move.UnitId).Position = move.Target;
            }
            Unit shooter = own.Find(order.UnitId);
            return shooter.Type == UnitType.Howitzer
                ? own.GroundUnitAt(order.Target) != null
                : FireLine.FindTarget(own, shooter, order.Target) != null;
        }

        private List<Order> With(Order order)
        {
            List<Order> changed = orders.FindAll(o => o.UnitId != order.UnitId);
            changed.Add(order);
            return changed;
        }
    }
}

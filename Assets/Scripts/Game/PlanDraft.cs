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

        /// <summary>Orders that count towards the limit of a turn.</summary>
        public int Spent => orders.FindAll(o => o.Type != OrderType.Halt).Count;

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

        public void Cancel(int unitId) => orders.RemoveAll(o => o.UnitId == unitId);

        /// <summary>The way of a unit if the rest of the plan is carried out.</summary>
        public March MarchOf(Unit unit, Cell target)
        {
            GameState planned = state.Clone();
            foreach (Order order in orders)
            {
                planned.Find(order.UnitId).Destination = order.Type == OrderType.Move ? order.Target : (Cell?)null;
            }
            return March.Plan(planned, planned.Find(unit.Id), target);
        }

        /// <summary>Where the own units stand when the shells fall, judging by this plan.</summary>
        public HashSet<Cell> OwnPlaces()
        {
            var places = new HashSet<Cell>();
            foreach (Unit unit in state.Units)
            {
                if (unit.Side != side || !unit.IsAlive || !unit.IsGround) continue;
                Cell? goal = TryGet(unit.Id, out Order order) ? order.Type == OrderType.Move ? order.Target : (Cell?)null : unit.Destination;
                places.Add(goal == null || unit.PinnedOnTurn == state.Turn ? unit.Position : MarchOf(unit, goal.Value)?.AfterThisTurn ?? unit.Position);
            }
            return places;
        }

        /// <summary>Whether a shell can hit an own unit. Direct fire never does.</summary>
        public bool EndangersAllies(Order order) =>
            order.Type == OrderType.Fire && state.Find(order.UnitId).Type == UnitType.Howitzer && OwnPlaces().Contains(order.Target);

        private List<Order> With(Order order)
        {
            List<Order> changed = orders.FindAll(o => o.UnitId != order.UnitId);
            changed.Add(order);
            return changed;
        }
    }
}

using System;
using System.Collections.Generic;

namespace Front.Core
{
    /// <summary>
    /// Plays both plans at once. Nothing here is random, so the game and the server always get the same battle.
    /// </summary>
    public sealed class TurnResolver
    {
        private struct Hit
        {
            public Unit Attacker;
            public Unit Target;
            public int Damage;
        }

        private readonly GameState state;
        private readonly List<TurnEvent> events = new List<TurnEvent>();
        private readonly Dictionary<int, Order> orders = new Dictionary<int, Order>();
        private readonly HashSet<Cell> spottedByA = new HashSet<Cell>();
        private readonly HashSet<Cell> spottedByB = new HashSet<Cell>();
        private TurnStep step;
        private int tick;

        private TurnResolver(GameState state)
        {
            this.state = state;
        }

        /// <summary>Returns the next state and leaves the given one untouched.</summary>
        public static TurnResult Resolve(GameState state, IReadOnlyList<Order> planA, IReadOnlyList<Order> planB)
        {
            if (state.Outcome != Outcome.InProgress) throw new InvalidOperationException("The match is over.");
            RequireLegal(state, Side.A, planA);
            RequireLegal(state, Side.B, planB);

            var resolver = new TurnResolver(state.Clone());
            resolver.Accept(planA);
            resolver.Accept(planB);
            resolver.Recon();
            resolver.Movement();
            resolver.DirectFire();
            resolver.Artillery();
            resolver.Finish();
            return new TurnResult { State = resolver.state, Events = resolver.events };
        }

        private static void RequireLegal(GameState state, Side side, IReadOnlyList<Order> plan)
        {
            OrderError error = OrderRules.CheckPlan(state, side, plan);
            if (error != OrderError.None) throw new ArgumentException($"Illegal plan of side {side}: {error}.");
        }

        private void Accept(IReadOnlyList<Order> plan)
        {
            foreach (Order order in plan)
            {
                orders[order.UnitId] = order;
                state.Find(order.UnitId).Ambush = order.Type == OrderType.Ambush ? order.Target : (Cell?)null;
            }
        }

        private void Recon()
        {
            step = TurnStep.Recon;
            foreach (Unit unit in state.Units)
            {
                if (unit.Type != UnitType.Drone || !orders.TryGetValue(unit.Id, out Order order)) continue;
                if (unit.Position != order.Target)
                {
                    Emit(TurnEventType.DroneFlew, unit, null, unit.Position, order.Target);
                    unit.Position = order.Target;
                }
                if (order.Type != OrderType.Spot) continue;
                SpottedBy(unit.Side).Add(order.Target);
                Emit(TurnEventType.CellSpotted, unit, null, unit.Position, order.Target);
            }
        }

        private void Movement()
        {
            step = TurnStep.Movement;
            var paths = new Dictionary<int, Queue<Cell>>();
            foreach (Unit unit in state.Units)
            {
                if (!unit.IsGround || !orders.TryGetValue(unit.Id, out Order order) || order.Type != OrderType.Move) continue;
                paths[unit.Id] = new Queue<Cell>(OrderRules.GetPath(state.Board, unit, order.Target));
            }

            var spentAmbushes = new HashSet<int>();
            for (tick = 1; paths.Count > 0; tick++)
            {
                var next = new Dictionary<int, Cell>();
                foreach (KeyValuePair<int, Queue<Cell>> path in paths) next[path.Key] = path.Value.Peek();

                MeetOnBorders(next);
                while (SettleOneConflict(next)) { }

                var entered = new List<Unit>();
                foreach (Unit unit in state.Units)
                {
                    if (!paths.ContainsKey(unit.Id)) continue;
                    if (!unit.IsAlive || !next.TryGetValue(unit.Id, out Cell cell))
                    {
                        paths.Remove(unit.Id);
                        continue;
                    }
                    Emit(TurnEventType.Moved, unit, null, unit.Position, cell);
                    unit.Position = cell;
                    unit.CoverUsed = false;
                    if (unit.Type == UnitType.CommandPost) unit.RevealedOnTurn = state.Turn;
                    entered.Add(unit);
                    paths[unit.Id].Dequeue();
                    if (paths[unit.Id].Count == 0) paths.Remove(unit.Id);
                }

                foreach (Unit stopped in FireAmbushes(entered, spentAmbushes)) paths.Remove(stopped.Id);
            }
            tick = 0;
        }

        /// <summary>Enemies swapping cells meet on the border between them.</summary>
        private void MeetOnBorders(Dictionary<int, Cell> next)
        {
            foreach (Unit a in state.Units)
            {
                if (a.Side != Side.A || !next.TryGetValue(a.Id, out Cell target)) continue;
                Unit b = state.GroundUnitAt(target);
                if (b == null || b.Side == a.Side || !next.TryGetValue(b.Id, out Cell back) || back != a.Position) continue;
                Collide(a, b, target, next);
            }
        }

        /// <summary>
        /// Finds one cell that two units claim and settles it. Every call removes a claim or a unit, so repeating it ends.
        /// </summary>
        private bool SettleOneConflict(Dictionary<int, Cell> next)
        {
            foreach (Unit mover in state.Units)
            {
                if (!mover.IsAlive || !next.TryGetValue(mover.Id, out Cell cell)) continue;

                Unit standing = state.Units.Find(u =>
                    u.IsAlive && u.IsGround && u.Position == cell && !next.ContainsKey(u.Id));
                if (standing != null)
                {
                    if (standing.Side == mover.Side) Block(mover, standing, cell, next);
                    else Collide(mover, standing, cell, next);
                    return true;
                }

                Unit rival = state.Units.Find(u =>
                    u != mover && u.IsAlive && next.TryGetValue(u.Id, out Cell other) && other == cell);
                if (rival != null)
                {
                    if (rival.Side == mover.Side) Block(rival, mover, cell, next);
                    else Collide(mover, rival, cell, next);
                    return true;
                }
            }
            return false;
        }

        private void Block(Unit unit, Unit by, Cell cell, Dictionary<int, Cell> next)
        {
            next.Remove(unit.Id);
            Emit(TurnEventType.MoveBlocked, unit, by, unit.Position, cell);
        }

        private void Collide(Unit first, Unit second, Cell cell, Dictionary<int, Cell> next)
        {
            Emit(TurnEventType.Collided, first, second, first.Position, cell);
            int difference = Rules.Weight(first.Type) - Rules.Weight(second.Type);
            if (difference <= 0) Harm(first, second, difference == 0 ? 1 : 2);
            if (difference >= 0) Harm(second, first, difference == 0 ? 1 : 2);
            if (difference <= 0) next.Remove(first.Id);
            if (difference >= 0) next.Remove(second.Id);
        }

        private List<Unit> FireAmbushes(List<Unit> entered, HashSet<int> spent)
        {
            var hits = new List<Hit>();
            foreach (Unit shooter in state.Units)
            {
                if (!shooter.IsAlive || shooter.Ambush == null || spent.Contains(shooter.Id)) continue;
                Unit target = entered.Find(u => u.IsAlive && u.Side != shooter.Side && u.Position == shooter.Ambush.Value);
                if (target == null || FireLine.FindTarget(state, shooter, target.Position) != target) continue;
                spent.Add(shooter.Id);
                Emit(TurnEventType.AmbushFired, shooter, target, shooter.Position, target.Position);
                hits.Add(MakeHit(shooter, target));
            }
            ApplyHits(hits);
            return hits.ConvertAll(hit => hit.Target);
        }

        private void DirectFire()
        {
            step = TurnStep.DirectFire;
            var hits = new List<Hit>();
            foreach (Unit shooter in state.Units)
            {
                if (!shooter.IsAlive || !orders.TryGetValue(shooter.Id, out Order order) || order.Type != OrderType.Fire) continue;

                if (shooter.Type == UnitType.Howitzer)
                {
                    bool spotted = SpottedBy(shooter.Side).Contains(order.Target);
                    state.Shells.Add(new Shell
                    {
                        HowitzerId = shooter.Id,
                        Target = order.Target,
                        LandsOnTurn = spotted ? state.Turn : state.Turn + 1
                    });
                    Emit(TurnEventType.ShellLaunched, shooter, null, shooter.Position, order.Target);
                    continue;
                }

                Unit target = FireLine.FindTarget(state, shooter, order.Target);
                Emit(TurnEventType.Fired, shooter, target, shooter.Position, target?.Position ?? order.Target);
                if (target != null) hits.Add(MakeHit(shooter, target));
            }
            ApplyHits(hits);
        }

        private void Artillery()
        {
            step = TurnStep.Artillery;
            List<Shell> landing = state.Shells.FindAll(s => s.LandsOnTurn <= state.Turn);
            state.Shells.RemoveAll(s => s.LandsOnTurn <= state.Turn);

            var hits = new List<Hit>();
            foreach (Shell shell in landing)
            {
                Unit howitzer = state.Find(shell.HowitzerId);
                Unit target = state.GroundUnitAt(shell.Target);
                Emit(TurnEventType.ShellLanded, howitzer, target, shell.Target, shell.Target);
                if (target != null) hits.Add(MakeHit(howitzer, target));
            }
            ApplyHits(hits);

            foreach (Shell shell in landing)
            {
                if (state.Board[shell.Target] != Terrain.City) continue;
                state.Board[shell.Target] = Terrain.Ruins;
                Emit(TurnEventType.CityRuined, null, null, shell.Target, shell.Target);
            }
        }

        private void Finish()
        {
            bool lostA = !state.Units.Exists(u => u.Side == Side.A && u.Type == UnitType.CommandPost && u.IsAlive);
            bool lostB = !state.Units.Exists(u => u.Side == Side.B && u.Type == UnitType.CommandPost && u.IsAlive);
            if (lostA || lostB)
            {
                state.Outcome = lostA && lostB ? Outcome.Draw : lostA ? Outcome.WinB : Outcome.WinA;
            }
            else if (state.Turn >= Rules.TurnLimit)
            {
                int difference = state.Losses(Side.A) - state.Losses(Side.B);
                state.Outcome = difference == 0 ? Outcome.Draw : difference > 0 ? Outcome.WinB : Outcome.WinA;
            }
            state.Turn++;
        }

        private Hit MakeHit(Unit attacker, Unit target) => new Hit
        {
            Attacker = attacker,
            Target = target,
            Damage = Rules.Damage(attacker.Type, target.Type, state.Board[target.Position])
        };

        /// <summary>Simultaneous hits. The strongest one goes first, so city cover does not depend on unit order.</summary>
        private void ApplyHits(List<Hit> hits)
        {
            hits.Sort((a, b) =>
            {
                if (a.Target != b.Target) return a.Target.Id.CompareTo(b.Target.Id);
                return a.Damage != b.Damage ? b.Damage.CompareTo(a.Damage) : a.Attacker.Id.CompareTo(b.Attacker.Id);
            });

            foreach (Hit hit in hits)
            {
                Unit target = hit.Target;
                if (!target.IsAlive) continue;

                bool infantry = target.Type == UnitType.Infantry;
                if (infantry && state.Board[target.Position] == Terrain.City && !target.CoverUsed)
                {
                    target.CoverUsed = true;
                    Emit(TurnEventType.CoverAbsorbed, target, hit.Attacker, target.Position, target.Position);
                }
                else
                {
                    Harm(target, hit.Attacker, hit.Damage);
                }

                if (!infantry || !target.IsAlive || target.PinnedOnTurn == state.Turn + 1) continue;
                target.PinnedOnTurn = state.Turn + 1;
                Emit(TurnEventType.Pinned, target, hit.Attacker, target.Position, target.Position);
            }
        }

        private void Harm(Unit unit, Unit by, int levels)
        {
            unit.Health = (Health)Math.Min((int)Health.Destroyed, (int)unit.Health + levels);
            if (!unit.IsAlive) unit.Ambush = null;
            Emit(unit.IsAlive ? TurnEventType.Damaged : TurnEventType.Destroyed, unit, by, unit.Position, unit.Position);
        }

        private HashSet<Cell> SpottedBy(Side side) => side == Side.A ? spottedByA : spottedByB;

        private void Emit(TurnEventType type, Unit unit, Unit other, Cell from, Cell to)
        {
            events.Add(new TurnEvent
            {
                Step = step,
                Tick = tick,
                Type = type,
                UnitId = unit?.Id ?? 0,
                OtherId = other?.Id ?? 0,
                From = from,
                To = to
            });
        }
    }
}

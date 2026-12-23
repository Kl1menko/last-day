using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Front.Core.Tests
{
    public class TurnResolverTests
    {
        private static readonly Order[] NoOrders = new Order[0];

        private GameState state;

        [SetUp]
        public void SetUp()
        {
            state = new GameState { Board = new Board(12, 12) };
            Add(Side.A, UnitType.CommandPost, 0, 0);
            Add(Side.B, UnitType.CommandPost, 11, 11);
        }

        // Movement

        [Test]
        public void TankMovesFourCellsStraight()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Assert.AreEqual(OrderError.None, Check(Move(tank, 3, 7)));
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(tank, 3, 8)));
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(tank, 5, 5)));
        }

        [Test]
        public void RoadGivesVehiclesOneMoreCell()
        {
            for (int y = 0; y < 12; y++) state.Board[new Cell(3, y)] = Terrain.Road;
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit infantry = Add(Side.A, UnitType.Infantry, 3, 9);
            Assert.AreEqual(OrderError.None, Check(Move(tank, 3, 8)));
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(infantry, 3, 11)));
        }

        [Test]
        public void RiverIsCrossedOnlyByBridge()
        {
            state.Board[new Cell(3, 4)] = Terrain.River;
            state.Board[new Cell(4, 4)] = Terrain.Bridge;
            Unit left = Add(Side.A, UnitType.Tank, 3, 3);
            Unit right = Add(Side.A, UnitType.Tank, 4, 3);
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(left, 3, 5)));
            Assert.AreEqual(OrderError.None, Check(Move(right, 4, 5)));
        }

        [Test]
        public void ForestStopsTanksButNotInfantry()
        {
            state.Board[new Cell(4, 3)] = Terrain.Forest;
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 2);
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(tank, 4, 3)));
            Assert.AreEqual(OrderError.None, Check(Move(infantry, 4, 3)));
        }

        // Plans

        [Test]
        public void PlanAllowsFourOrders()
        {
            Order[] orders = Enumerable.Range(0, 5)
                .Select(i => Move(Add(Side.A, UnitType.Infantry, i * 2, 3), i * 2, 4)).ToArray();
            Assert.AreEqual(OrderError.TooManyOrders, OrderRules.CheckPlan(state, Side.A, orders));
            Assert.AreEqual(OrderError.None, OrderRules.CheckPlan(state, Side.A, orders.Take(4).ToArray()));
        }

        [Test]
        public void PlanRefusesAlliesInOneCell()
        {
            Unit first = Add(Side.A, UnitType.Infantry, 3, 3);
            Unit second = Add(Side.A, UnitType.Infantry, 5, 3);
            Assert.AreEqual(OrderError.AllyInTheWay, Check(Move(first, 4, 3), Move(second, 4, 3)));
            Assert.AreEqual(OrderError.None, Check(Move(first, 4, 3)));
        }

        [Test]
        public void PlanRefusesDrivingThroughStandingAlly()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit infantry = Add(Side.A, UnitType.Infantry, 3, 5);
            Assert.AreEqual(OrderError.AllyInTheWay, Check(Move(tank, 3, 6)));
            Assert.AreEqual(OrderError.None, Check(Move(tank, 3, 6), Move(infantry, 4, 5)));
        }

        [Test]
        public void PlanRefusesEnemyUnitsAndSecondOrders()
        {
            Unit mine = Add(Side.A, UnitType.Infantry, 3, 3);
            Unit enemy = Add(Side.B, UnitType.Infantry, 8, 8);
            Assert.AreEqual(OrderError.NotYourUnit, Check(Move(enemy, 8, 7)));
            Assert.AreEqual(OrderError.SecondOrderForUnit, Check(Move(mine, 3, 4), Fire(mine, 3, 4)));
        }

        // Collisions

        [Test]
        public void HeavierUnitWinsTheCell()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit infantry = Add(Side.B, UnitType.Infantry, 3, 5);
            Play(new[] { Move(tank, 3, 5) });
            AssertUnit(tank, Health.Intact, 3, 5);
            Assert.AreEqual(Health.Destroyed, Now(infantry).Health);
        }

        [Test]
        public void EqualUnitsDamageEachOtherAndGoBack()
        {
            Unit a = Add(Side.A, UnitType.Tank, 3, 3);
            Unit b = Add(Side.B, UnitType.Tank, 3, 7);
            Play(new[] { Move(a, 3, 5) }, new[] { Move(b, 3, 5) });
            AssertUnit(a, Health.Damaged, 3, 4);
            AssertUnit(b, Health.Damaged, 3, 6);
        }

        [Test]
        public void SwappingEnemiesCollideOnTheBorder()
        {
            Unit a = Add(Side.A, UnitType.Infantry, 3, 3);
            Unit b = Add(Side.B, UnitType.Infantry, 3, 4);
            Play(new[] { Move(a, 3, 4) }, new[] { Move(b, 3, 3) });
            AssertUnit(a, Health.Damaged, 3, 3);
            AssertUnit(b, Health.Damaged, 3, 4);
        }

        [Test]
        public void DroneFliesOverEverything()
        {
            Unit drone = Add(Side.A, UnitType.Drone, 3, 3);
            Unit tank = Add(Side.B, UnitType.Tank, 3, 6);
            Play(new[] { Move(drone, 3, 6) });
            AssertUnit(drone, Health.Intact, 3, 6);
            AssertUnit(tank, Health.Intact, 3, 6);
        }

        // Ambush

        [Test]
        public void AmbushHitsAndStopsTheFirstEnemy()
        {
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 5);
            Unit tank = Add(Side.B, UnitType.Tank, 3, 7);
            TurnResult result = Play(new[] { Ambush(infantry, 3, 5) }, new[] { Move(tank, 3, 3) });
            AssertUnit(tank, Health.Damaged, 3, 5);
            Assert.IsTrue(result.Events.Any(e => e.Type == TurnEventType.AmbushFired && e.OtherId == tank.Id));
        }

        [Test]
        public void AmbushStaysWithoutNewOrders()
        {
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 5);
            Unit tank = Add(Side.B, UnitType.Tank, 3, 7);
            Play(new[] { Ambush(infantry, 3, 5) });
            Play(NoOrders, new[] { Move(tank, 3, 4) });
            AssertUnit(tank, Health.Damaged, 3, 5);
        }

        [Test]
        public void NewOrderCancelsAmbush()
        {
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 5);
            Unit tank = Add(Side.B, UnitType.Tank, 3, 7);
            Play(new[] { Ambush(infantry, 3, 5) });
            Play(new[] { Move(infantry, 5, 5) }, new[] { Move(tank, 3, 4) });
            AssertUnit(tank, Health.Intact, 3, 4);
        }

        [Test]
        public void AmbushIgnoresAllies()
        {
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 5);
            Unit tank = Add(Side.A, UnitType.Tank, 3, 7);
            Play(new[] { Ambush(infantry, 3, 5), Move(tank, 3, 4) });
            AssertUnit(tank, Health.Intact, 3, 4);
        }

        // Direct fire

        [Test]
        public void MutualShotsHitBoth()
        {
            Unit a = Add(Side.A, UnitType.Tank, 3, 3);
            Unit b = Add(Side.B, UnitType.Tank, 3, 8);
            a.Health = Health.Damaged;
            b.Health = Health.Damaged;
            Play(new[] { Fire(a, 3, 8) }, new[] { Fire(b, 3, 3) });
            Assert.AreEqual(Health.Destroyed, Now(a).Health);
            Assert.AreEqual(Health.Destroyed, Now(b).Health);
        }

        [Test]
        public void TankShotHitsTheFirstUnitEvenAnAlly()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit ally = Add(Side.A, UnitType.Infantry, 3, 5);
            Unit enemy = Add(Side.B, UnitType.Infantry, 3, 7);
            Play(new[] { Fire(tank, 3, 7) });
            Assert.AreEqual(Health.Destroyed, Now(ally).Health);
            Assert.AreEqual(Health.Intact, Now(enemy).Health);
        }

        [Test]
        public void ForestStopsTheShotUnlessTankIsOnAHill()
        {
            state.Board[new Cell(3, 5)] = Terrain.Forest;
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit enemy = Add(Side.B, UnitType.Howitzer, 3, 7);
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(tank, 3, 7)));
            state.Board[tank.Position] = Terrain.Hill;
            Play(new[] { Fire(tank, 3, 7) });
            Assert.AreEqual(Health.Destroyed, Now(enemy).Health);
        }

        [Test]
        public void CityAbsorbsOnlyTheFirstHit()
        {
            state.Board[new Cell(3, 6)] = Terrain.City;
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit infantry = Add(Side.B, UnitType.Infantry, 3, 6);
            Play(new[] { Fire(tank, 3, 6) });
            Assert.AreEqual(Health.Intact, Now(infantry).Health);
            Play(new[] { Fire(tank, 3, 6) });
            Assert.AreEqual(Health.Destroyed, Now(infantry).Health);
        }

        [Test]
        public void InfantryDestroysATankInTheCity()
        {
            state.Board[new Cell(3, 4)] = Terrain.City;
            Unit infantry = Add(Side.A, UnitType.Infantry, 3, 3);
            Unit tank = Add(Side.B, UnitType.Tank, 3, 4);
            Play(new[] { Fire(infantry, 3, 4) });
            Assert.AreEqual(Health.Destroyed, Now(tank).Health);
        }

        // Artillery

        [Test]
        public void ShellFliesForOneTurn()
        {
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 3);
            Unit infantry = Add(Side.B, UnitType.Infantry, 3, 8);
            Play(new[] { Fire(howitzer, 3, 8) });
            Assert.AreEqual(Health.Intact, Now(infantry).Health);
            Play();
            Assert.AreEqual(Health.Destroyed, Now(infantry).Health);
            Assert.IsEmpty(state.Shells);
        }

        [Test]
        public void SpottedShellLandsAtOnce()
        {
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 3);
            Unit drone = Add(Side.A, UnitType.Drone, 3, 4);
            Unit infantry = Add(Side.B, UnitType.Infantry, 3, 8);
            Play(new[] { Fire(howitzer, 3, 8), Spot(drone, 3, 8) });
            Assert.AreEqual(Health.Destroyed, Now(infantry).Health);
        }

        [Test]
        public void EnemyDroneDoesNotSpeedUpTheShell()
        {
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 3);
            Unit drone = Add(Side.B, UnitType.Drone, 3, 9);
            Play(new[] { Fire(howitzer, 3, 8) }, new[] { Spot(drone, 3, 8) });
            Assert.AreEqual(1, state.Shells.Count);
        }

        [Test]
        public void WhoLeavesTheCellSurvivesTheShell()
        {
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 3);
            Unit drone = Add(Side.A, UnitType.Drone, 3, 4);
            Unit infantry = Add(Side.B, UnitType.Infantry, 3, 8);
            Play(new[] { Fire(howitzer, 3, 8), Spot(drone, 3, 8) }, new[] { Move(infantry, 4, 8) });
            AssertUnit(infantry, Health.Intact, 4, 8);
        }

        [Test]
        public void HowitzerReachesFourToSevenCells()
        {
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 3);
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(howitzer, 3, 6)));
            Assert.AreEqual(OrderError.None, Check(Fire(howitzer, 3, 7)));
            Assert.AreEqual(OrderError.None, Check(Fire(howitzer, 3, 10)));
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(howitzer, 3, 11)));
        }

        [Test]
        public void ShelledCityFallsAndPinsInfantryForOneTurn()
        {
            state.Board[new Cell(3, 8)] = Terrain.City;
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 3);
            Unit drone = Add(Side.A, UnitType.Drone, 3, 4);
            Unit infantry = Add(Side.B, UnitType.Infantry, 3, 8);
            Play(new[] { Fire(howitzer, 3, 8), Spot(drone, 3, 8) });
            Assert.AreEqual(Terrain.Ruins, state.Board[new Cell(3, 8)]);
            Assert.AreEqual(Health.Intact, Now(infantry).Health);
            Assert.AreEqual(OrderError.UnitPinned, OrderRules.CheckOrder(state, Side.B, Move(infantry, 4, 8)));
            Play();
            Assert.AreEqual(OrderError.None, OrderRules.CheckOrder(state, Side.B, Move(infantry, 4, 8)));
        }

        // Vision

        [Test]
        public void MovedCommandPostIsVisibleForOneTurn()
        {
            Unit post = state.Units[1];
            Assert.IsFalse(Vision.CanSee(state, Side.A, post));
            Play(NoOrders, new[] { Move(post, 10, 11) });
            Assert.IsTrue(Vision.CanSee(state, Side.A, Now(post)));
            Play();
            Assert.IsFalse(Vision.CanSee(state, Side.A, Now(post)));
        }

        [Test]
        public void ForestHidesInfantryUntilAdjacent()
        {
            state.Board[new Cell(3, 5)] = Terrain.Forest;
            Unit watcher = Add(Side.A, UnitType.Infantry, 3, 3);
            Unit hidden = Add(Side.B, UnitType.Infantry, 3, 5);
            Assert.IsFalse(Vision.CanSee(state, Side.A, hidden));
            watcher.Position = new Cell(3, 4);
            Assert.IsTrue(Vision.CanSee(state, Side.A, hidden));
        }

        // Match end

        [Test]
        public void DestroyingTheCommandPostWins()
        {
            Unit post = state.Units[1];
            post.Health = Health.Damaged;
            Unit infantry = Add(Side.A, UnitType.Infantry, 10, 10);
            Play(new[] { Fire(infantry, 11, 11) });
            Assert.AreEqual(Outcome.WinA, state.Outcome);
        }

        [Test]
        public void FewerLossesWinAtTheTurnLimit()
        {
            Add(Side.B, UnitType.Infantry, 8, 8).Health = Health.Destroyed;
            for (int i = 1; i < Rules.TurnLimit; i++) Play();
            Assert.AreEqual(Outcome.InProgress, state.Outcome);
            Play();
            Assert.AreEqual(Outcome.WinA, state.Outcome);
        }

        // Whole matches

        [Test]
        public void ResolveDoesNotChangeTheGivenState()
        {
            GameState start = DuelSetup.Create();
            string before = Describe(start, false);
            TurnResolver.Resolve(start, RandomPlan(start, Side.A, new Random(1)), RandomPlan(start, Side.B, new Random(2)));
            Assert.AreEqual(before, Describe(start, false));
        }

        [Test]
        public void RandomMatchesKeepRulesAndFavourNoSide()
        {
            int collisions = 0, ambushes = 0, finished = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                var random = new Random(seed);
                GameState match = DuelSetup.Create();
                while (match.Outcome == Outcome.InProgress)
                {
                    List<Order> planA = RandomPlan(match, Side.A, random);
                    List<Order> planB = RandomPlan(match, Side.B, random);
                    TurnResult result = TurnResolver.Resolve(match, planA, planB);
                    TurnResult mirrored = TurnResolver.Resolve(Mirror(match), Mirror(planB), Mirror(planA));

                    string context = $"seed {seed}, turn {match.Turn}\nA: {string.Join("; ", planA)}\nB: {string.Join("; ", planB)}";
                    Assert.AreEqual(Describe(result.State, false), Describe(mirrored.State, true), context);

                    List<Unit> ground = result.State.Units.FindAll(u => u.IsAlive && u.IsGround);
                    Assert.AreEqual(ground.Count, ground.Select(u => u.Position).Distinct().Count(), context);
                    Assert.IsTrue(ground.All(u => match.Board.CanEnter(u.Type, u.Position)), context);

                    collisions += result.Events.Count(e => e.Type == TurnEventType.Collided);
                    ambushes += result.Events.Count(e => e.Type == TurnEventType.AmbushFired);
                    match = result.State;
                }
                finished++;
            }
            Assert.AreEqual(300, finished);
            Assert.Greater(collisions, 0, "random matches never exercised collisions");
            Assert.Greater(ambushes, 0, "random matches never exercised ambushes");
        }

        // Helpers

        private Unit Add(Side side, UnitType type, int x, int y)
        {
            var unit = new Unit { Id = state.Units.Count + 1, Side = side, Type = type, Position = new Cell(x, y) };
            state.Units.Add(unit);
            return unit;
        }

        private Unit Now(Unit unit) => state.Find(unit.Id);

        private OrderError Check(params Order[] orders) => OrderRules.CheckPlan(state, Side.A, orders);

        private TurnResult Play(Order[] planA = null, Order[] planB = null)
        {
            TurnResult result = TurnResolver.Resolve(state, planA ?? NoOrders, planB ?? NoOrders);
            state = result.State;
            return result;
        }

        private void AssertUnit(Unit unit, Health health, int x, int y)
        {
            Assert.AreEqual(health, Now(unit).Health);
            Assert.AreEqual(new Cell(x, y), Now(unit).Position);
        }

        private static Order Move(Unit unit, int x, int y) => new Order(unit.Id, OrderType.Move, new Cell(x, y));
        private static Order Fire(Unit unit, int x, int y) => new Order(unit.Id, OrderType.Fire, new Cell(x, y));
        private static Order Ambush(Unit unit, int x, int y) => new Order(unit.Id, OrderType.Ambush, new Cell(x, y));
        private static Order Spot(Unit unit, int x, int y) => new Order(unit.Id, OrderType.Spot, new Cell(x, y));

        private static List<Order> RandomPlan(GameState match, Side side, Random random)
        {
            var plan = new List<Order>();
            foreach (Unit unit in match.Units.Where(u => u.Side == side && u.IsAlive).OrderBy(u => random.Next()).ToList())
            {
                var type = (OrderType)random.Next(4);
                List<Cell> targets = OrderRules.LegalTargets(match, unit, type);
                if (targets.Count == 0) continue;
                plan.Add(new Order(unit.Id, type, targets[random.Next(targets.Count)]));
                if (OrderRules.CheckPlan(match, side, plan) != OrderError.None) plan.RemoveAt(plan.Count - 1);
            }
            return plan;
        }

        private static Cell Mirror(Cell cell) => new Cell(11 - cell.X, 11 - cell.Y);
        private static Side Mirror(Side side) => side == Side.A ? Side.B : Side.A;
        private static int Mirror(int unitId) => unitId <= 7 ? unitId + 7 : unitId - 7;

        private static List<Order> Mirror(List<Order> plan) =>
            plan.ConvertAll(o => new Order(Mirror(o.UnitId), o.Type, Mirror(o.Target)));

        /// <summary>The same match with the sides swapped and the board turned around. The duel board is symmetric.</summary>
        private static GameState Mirror(GameState match)
        {
            GameState mirrored = match.Clone();
            for (int y = 0; y < 12; y++)
            {
                for (int x = 0; x < 12; x++) mirrored.Board[Mirror(new Cell(x, y))] = match.Board[new Cell(x, y)];
            }
            foreach (Unit unit in mirrored.Units)
            {
                unit.Id = Mirror(unit.Id);
                unit.Side = Mirror(unit.Side);
                unit.Position = Mirror(unit.Position);
                if (unit.Ambush != null) unit.Ambush = Mirror(unit.Ambush.Value);
            }
            mirrored.Units.Sort((a, b) => a.Id.CompareTo(b.Id));
            mirrored.Shells = mirrored.Shells.ConvertAll(s => new Shell
            {
                HowitzerId = Mirror(s.HowitzerId),
                Target = Mirror(s.Target),
                LandsOnTurn = s.LandsOnTurn
            });
            return mirrored;
        }

        private static string Describe(GameState match, bool mirror)
        {
            if (mirror)
            {
                match = Mirror(match);
                if (match.Outcome == Outcome.WinA) match.Outcome = Outcome.WinB;
                else if (match.Outcome == Outcome.WinB) match.Outcome = Outcome.WinA;
            }
            IEnumerable<string> units = match.Units.Select(u =>
                $"#{u.Id} {u.Type} {u.Position} {u.Health} ambush={u.Ambush} pinned={u.PinnedOnTurn} revealed={u.RevealedOnTurn} cover={u.CoverUsed}");
            IEnumerable<string> shells = match.Shells.Select(s => $"shell #{s.HowitzerId} {s.Target} {s.LandsOnTurn}").OrderBy(s => s);
            var terrain = new List<string>();
            for (int y = 0; y < 12; y++)
            {
                for (int x = 0; x < 12; x++) terrain.Add(((int)match.Board[new Cell(x, y)]).ToString());
            }
            return $"turn {match.Turn} {match.Outcome}\n{string.Join("\n", units.Concat(shells))}\n{string.Concat(terrain)}";
        }
    }
}

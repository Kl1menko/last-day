using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Front.Core.Tests
{
    public class TurnResolverTests
    {
        private static GameState Map(string name) => MapFile.Load(System.IO.File.ReadAllText($"Assets/Maps/{name}.txt"));

        private static readonly Order[] NoOrders = new Order[0];
        private const int BoardSize = 24;
        private static readonly int SideSize = Map("Duel").Units.Count / 2;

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
        public void TankCrossesThreeCellsOfOpenGround()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Assert.AreEqual(3, FirstTurn(tank, 3, 9));
            Assert.AreEqual(3, WayOf(tank, 6, 6).Count, "diagonal steps are allowed");
            Assert.AreEqual(OrderError.None, Check(Move(tank, 3, 9)), "a far place is a march of several turns");
        }

        [Test]
        public void RoadsMakeVehiclesFaster()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit infantry = Add(Side.A, UnitType.Infantry, 3, 2);
            for (int y = 0; y < 12; y++) state.Board[new Cell(3, y)] = Terrain.Highway;
            Assert.AreEqual(5, FirstTurn(tank, 3, 11));
            Assert.AreEqual(2, FirstTurn(infantry, 5, 2));
            for (int y = 0; y < 12; y++) state.Board[new Cell(3, y)] = Terrain.Road;
            Assert.AreEqual(30 / Rules.RoadCost, FirstTurn(tank, 3, 11));
        }

        [Test]
        public void WayPrefersARoadThatIsLonger()
        {
            for (int x = 1; x < 11; x++) state.Board[new Cell(x, 6)] = Terrain.Forest;
            foreach (int y in new[] { 5, 6, 7 }) state.Board[new Cell(2, y)] = Terrain.Road;
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 5);
            CollectionAssert.Contains(WayOf(howitzer, 3, 7), new Cell(2, 6));
        }

        [Test]
        public void RiverIsCrossedOnlyByBridge()
        {
            for (int x = 0; x < 12; x++) state.Board[new Cell(x, 5)] = Terrain.River;
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(tank, 3, 7)));
            state.Board[new Cell(8, 5)] = Terrain.Bridge;
            CollectionAssert.Contains(WayOf(tank, 3, 7), new Cell(8, 5));
        }

        [Test]
        public void NobodyCutsTheCornerOfARiver()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Assert.AreEqual(1, WayOf(tank, 4, 4).Count);
            state.Board[new Cell(4, 3)] = Terrain.River;
            Assert.AreEqual(2, WayOf(tank, 4, 4).Count);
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

        [Test]
        public void MountainStopsGroundUnitsAndShotsButNotDrones()
        {
            state.Board[new Cell(3, 5)] = Terrain.Mountain;
            state.Board.SetLevel(new Cell(3, 4), 3);
            Unit tank = Add(Side.A, UnitType.Tank, 3, 4);
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 4);
            Unit drone = Add(Side.A, UnitType.Drone, 5, 5);
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(infantry, 3, 5)));
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(tank, 3, 6)));
            Assert.AreEqual(OrderError.None, Check(Spot(drone, 3, 5)));
        }

        [Test]
        public void SwampStopsVehiclesAndSlowsInfantry()
        {
            for (int y = 0; y < 12; y++) state.Board[new Cell(4, y)] = Terrain.Swamp;
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit infantry = Add(Side.A, UnitType.Infantry, 3, 2);
            Assert.AreEqual(OrderError.OutOfReach, Check(Move(tank, 4, 3)));
            Assert.AreEqual(1, FirstTurn(infantry, 5, 2));
        }

        [Test]
        public void ClimbingIsSlower()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            for (int x = 0; x < 12; x++) for (int y = 5; y < 12; y++) state.Board.SetLevel(new Cell(x, y), 1);
            Assert.AreEqual(2, FirstTurn(tank, 3, 8));
        }

        [Test]
        public void ReachIsWhatTheFirstTurnCovers()
        {
            GameState map = Map("Frontline");
            foreach (Unit unit in map.Units.Where(u => u.IsGround))
            {
                Dictionary<Cell, int> reach = Routes.Reach(map, unit);
                Assert.IsNotEmpty(reach, $"{unit.Type} at {unit.Position} is stuck");
                foreach (Cell cell in reach.Keys)
                {
                    List<Cell> way = Routes.Find(map, unit, cell);
                    Assert.AreEqual(way.Count, Routes.CellsPerTurn(map.Board, unit, way), $"{unit.Type} {unit.Position} -> {cell}");
                }
            }
        }

        // Marches

        [Test]
        public void MarchGoesOnWithoutNewOrders()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Play(new[] { Move(tank, 3, 8) });
            AssertUnit(tank, Health.Intact, 3, 6);
            Play();
            AssertUnit(tank, Health.Intact, 3, 8);
            Assert.IsNull(Now(tank).Destination);
        }

        [Test]
        public void HaltEndsTheMarchAndCostsNoOrder()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            var halt = new Order(tank.Id, OrderType.Halt, tank.Position);
            Assert.AreEqual(OrderError.NotAvailableForUnit, Check(halt));
            Play(new[] { Move(tank, 3, 9) });
            Order[] moves = Enumerable.Range(0, Rules.OrdersPerTurn).Select(i => Move(Add(Side.A, UnitType.Infantry, i + 4, 1), i + 4, 2)).ToArray();
            Assert.AreEqual(OrderError.None, Check(moves.Append(halt).ToArray()));
            Play(new[] { halt });
            AssertUnit(tank, Health.Intact, 3, 6);
        }

        [Test]
        public void MeetingTheEnemyEndsTheMarch()
        {
            Unit a = Add(Side.A, UnitType.Tank, 3, 3);
            Unit b = Add(Side.B, UnitType.Tank, 3, 6);
            for (int y = 0; y < 12; y++) state.Board[new Cell(2, y)] = state.Board[new Cell(4, y)] = Terrain.River;
            Play(new[] { Move(a, 3, 10) });
            AssertUnit(a, Health.Damaged, 3, 5);
            Assert.IsNull(Now(a).Destination);
            Assert.AreEqual(Health.Damaged, Now(b).Health);
        }

        [Test]
        public void ColumnDrivesOneBehindAnother()
        {
            for (int y = 0; y < 12; y++) state.Board[new Cell(2, y)] = state.Board[new Cell(4, y)] = Terrain.River;
            Unit rear = Add(Side.A, UnitType.Tank, 3, 2);
            Unit front = Add(Side.A, UnitType.Tank, 3, 3);
            Play(new[] { Move(rear, 3, 9), Move(front, 3, 10) });
            AssertUnit(front, Health.Intact, 3, 6);
            AssertUnit(rear, Health.Intact, 3, 5);
        }

        [Test]
        public void AlliesSentToOnePlaceStandSideBySide()
        {
            Unit first = Add(Side.A, UnitType.Infantry, 3, 3);
            Unit second = Add(Side.A, UnitType.Infantry, 5, 3);
            Play(new[] { Move(first, 4, 3), Move(second, 4, 3) });
            AssertUnit(first, Health.Intact, 4, 3);
            AssertUnit(second, Health.Intact, 5, 3);
        }

        [Test]
        public void StandingAllyIsWalkedAround()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Add(Side.A, UnitType.Infantry, 3, 5);
            CollectionAssert.DoesNotContain(WayOf(tank, 3, 7), new Cell(3, 5));
        }

        // Heights

        [Test]
        public void HeightAddsSight()
        {
            Unit infantry = Add(Side.A, UnitType.Infantry, 5, 5);
            var far = new Cell(5, 10);
            Assert.IsFalse(Vision.CanSee(state, Side.A, far));
            state.Board.SetLevel(infantry.Position, 3);
            Assert.IsTrue(Vision.CanSee(state, Side.A, far));
        }

        [Test]
        public void RidgeHidesWhatIsBehindIt()
        {
            state.Board.SetLevel(new Cell(3, 5), 1);
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit enemy = Add(Side.B, UnitType.Howitzer, 3, 6);
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(tank, 3, 6)));
            Assert.AreEqual(OrderError.None, Check(Fire(tank, 3, 5)));
            Play(new[] { Fire(tank, 3, 5) });
            Assert.AreEqual(Health.Intact, Now(enemy).Health);
            state.Board.SetLevel(new Cell(3, 3), 1);
            Assert.AreEqual(OrderError.None, Check(Fire(tank, 3, 6)));
        }

        [Test]
        public void HowitzerShootsFartherFromAHeight()
        {
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 3, 1);
            var far = Fire(howitzer, 3, 2 + Rules.HowitzerMaxRange);
            Assert.AreEqual(OrderError.OutOfReach, Check(far));
            state.Board.SetLevel(howitzer.Position, Rules.HowitzerHighLevel);
            Assert.AreEqual(OrderError.None, Check(far));
        }

        // Maps

        [TestCase("Duel")]
        [TestCase("Frontline")]
        public void SidesMeetOnlyOverBridges(string name)
        {
            GameState map = Map(name);
            Cell from = Post(map, Side.A), to = Post(map, Side.B);
            foreach (UnitType type in new[] { UnitType.Infantry, UnitType.Tank })
            {
                Assert.IsTrue(Reaches(map.Board, new Unit { Type = type, Position = from }, to), $"{type} has no way");
            }
            for (int y = 0; y < map.Board.Height; y++)
            {
                for (int x = 0; x < map.Board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    if (map.Board[cell] == Terrain.Bridge) map.Board[cell] = Terrain.River;
                }
            }
            Assert.IsFalse(Reaches(map.Board, new Unit { Type = UnitType.Infantry, Position = from }, to), "the river has a gap");
        }

        [Test]
        public void MapKeepsNorthOnTopAndNamesCells()
        {
            GameState map = MapFile.Load("terrain:\nF.\n.~\n\nheights:\n00\n30\n\nunits:\nA Infantry A1\n\nplaces:\nB1 Old mill");
            Assert.AreEqual(Terrain.Forest, map.Board[new Cell(0, 1)]);
            Assert.AreEqual(Terrain.River, map.Board[new Cell(1, 0)]);
            Assert.AreEqual(3, map.Board.LevelOf(new Cell(0, 0)));
            Assert.AreEqual(new Cell(0, 0), map.Units[0].Position);
            Assert.AreEqual("Old mill", map.Places[0].Name);
            Assert.Throws<FormatException>(() => MapFile.Load("terrain:\n~\n\nheights:\n0\n\nunits:\nA Tank A1"));
        }

        // Plans

        [Test]
        public void PlanAllowsSixOrders()
        {
            Order[] orders = Enumerable.Range(0, Rules.OrdersPerTurn + 1)
                .Select(i => Move(Add(Side.A, UnitType.Infantry, i, 3), i, 4)).ToArray();
            Assert.AreEqual(OrderError.TooManyOrders, OrderRules.CheckPlan(state, Side.A, orders));
            Assert.AreEqual(OrderError.None, OrderRules.CheckPlan(state, Side.A, orders.Take(Rules.OrdersPerTurn).ToArray()));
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
            Play(new[] { Spot(drone, 3, 6) });
            AssertUnit(drone, Health.Intact, 3, 6);
            AssertUnit(tank, Health.Intact, 3, 6);
        }

        // Ambush

        [Test]
        public void AmbushHitsAndStopsTheFirstEnemy()
        {
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 5);
            Unit tank = Add(Side.B, UnitType.Tank, 3, 7);
            TurnResult result = Play(new[] { Ambush(infantry, 3, 5) }, new[] { Move(tank, 3, 4) });
            AssertUnit(tank, Health.Damaged, 3, 6);
            Assert.IsTrue(result.Events.Any(e => e.Type == TurnEventType.AmbushFired && e.OtherId == tank.Id));
        }

        [Test]
        public void AmbushStaysWithoutNewOrders()
        {
            Unit infantry = Add(Side.A, UnitType.Infantry, 4, 5);
            Unit tank = Add(Side.B, UnitType.Tank, 3, 7);
            Play(new[] { Ambush(infantry, 3, 5) });
            Play(NoOrders, new[] { Move(tank, 3, 4) });
            AssertUnit(tank, Health.Damaged, 3, 6);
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
            Unit b = Add(Side.B, UnitType.Tank, 3, 6);
            a.Health = Health.Damaged;
            b.Health = Health.Damaged;
            Play(new[] { Fire(a, 3, 6) }, new[] { Fire(b, 3, 3) });
            Assert.AreEqual(Health.Destroyed, Now(a).Health);
            Assert.AreEqual(Health.Destroyed, Now(b).Health);
        }

        [Test]
        public void TankShootsInACircleAndSparesAllies()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit ally = Add(Side.A, UnitType.Infantry, 4, 4);
            Unit enemy = Add(Side.B, UnitType.Infantry, 5, 5);
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(tank, 6, 6)), "the corner is farther than the side");
            Play(new[] { Fire(tank, 5, 5) });
            Assert.AreEqual(Health.Intact, Now(ally).Health);
            Assert.AreEqual(Health.Destroyed, Now(enemy).Health);
        }

        [Test]
        public void ShotFollowsAnEnemyThatMovedNearby()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit enemy = Add(Side.B, UnitType.Infantry, 3, 5);
            Play(new[] { Fire(tank, 3, 5) }, new[] { Move(enemy, 4, 5) });
            Assert.AreEqual(Health.Destroyed, Now(enemy).Health);
        }

        [Test]
        public void TankShotEndsAtItsRange()
        {
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit far = Add(Side.B, UnitType.Infantry, 3, 7);
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(tank, 3, 7)));
            Play(new[] { Fire(tank, 3, 6) });
            Assert.AreEqual(Health.Intact, Now(far).Health);
        }

        [Test]
        public void ForestStopsTheShotUnlessTankIsOnAHill()
        {
            state.Board[new Cell(3, 5)] = Terrain.Forest;
            Unit tank = Add(Side.A, UnitType.Tank, 3, 3);
            Unit enemy = Add(Side.B, UnitType.Howitzer, 3, 6);
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(tank, 3, 6)));
            state.Board.SetLevel(tank.Position, 1);
            Play(new[] { Fire(tank, 3, 6) });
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
        public void HowitzerShootsInARing()
        {
            Unit howitzer = Add(Side.A, UnitType.Howitzer, 2, 2);
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(howitzer, 3, 3)));
            Assert.AreEqual(OrderError.None, Check(Fire(howitzer, 2, 4)));
            Assert.AreEqual(OrderError.None, Check(Fire(howitzer, 2, 11)));
            Assert.AreEqual(OrderError.OutOfReach, Check(Fire(howitzer, 9, 9)));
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
            Unit infantry = Add(Side.A, UnitType.Infantry, 10, 10);
            for (int i = 1; i < Rules.CommandPostStrength; i++) Play(new[] { Fire(infantry, 11, 11) });
            Assert.AreEqual(Health.Damaged, Now(post).Health);
            Assert.AreEqual(Outcome.InProgress, state.Outcome);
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
            GameState start = Map("Duel");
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
                GameState match = Map("Duel");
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

        private List<Cell> WayOf(Unit unit, int x, int y) => Routes.Find(state, unit, new Cell(x, y));

        private int FirstTurn(Unit unit, int x, int y) => Routes.CellsPerTurn(state.Board, unit, WayOf(unit, x, y));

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

        private static bool Reaches(Board board, Unit walker, Cell goal)
        {
            var seen = new HashSet<Cell> { walker.Position };
            var queue = new Queue<Cell>(seen);
            while (queue.Count > 0)
            {
                Cell cell = queue.Dequeue();
                if (cell == goal) return true;
                for (int i = 0; i < 9; i++)
                {
                    Cell next = cell + new Cell(i % 3 - 1, i / 3 - 1);
                    if (board.CanEnter(walker.Type, next) && seen.Add(next)) queue.Enqueue(next);
                }
            }
            return false;
        }

        private static Cell Post(GameState map, Side side) => map.Units.Find(u => u.Side == side && u.Type == UnitType.CommandPost).Position;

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
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    int reach = type == OrderType.Fire && unit.Type == UnitType.Howitzer ? Rules.HowitzerMaxRange : unit.Type == UnitType.Drone ? Rules.DroneRange : 5;
                    var target = new Cell(unit.Position.X + random.Next(-reach, reach + 1), unit.Position.Y + random.Next(-reach, reach + 1));
                    var order = new Order(unit.Id, type, target);
                    if (OrderRules.CheckOrder(match, side, order) != OrderError.None) continue;
                    plan.Add(order);
                    if (OrderRules.CheckPlan(match, side, plan) != OrderError.None) plan.RemoveAt(plan.Count - 1);
                    break;
                }
            }
            return plan;
        }

        private static Cell Mirror(Cell cell) => new Cell(BoardSize - 1 - cell.X, BoardSize - 1 - cell.Y);
        private static Side Mirror(Side side) => side == Side.A ? Side.B : Side.A;
        private static int Mirror(int unitId) => unitId <= SideSize ? unitId + SideSize : unitId - SideSize;

        private static List<Order> Mirror(List<Order> plan) =>
            plan.ConvertAll(o => new Order(Mirror(o.UnitId), o.Type, Mirror(o.Target)));

        /// <summary>The same match with the sides swapped and the board turned around. The duel board is symmetric.</summary>
        private static GameState Mirror(GameState match)
        {
            GameState mirrored = match.Clone();
            for (int y = 0; y < BoardSize; y++)
            {
                for (int x = 0; x < BoardSize; x++) 
                {
                    var cell = new Cell(x, y);
                    mirrored.Board[Mirror(cell)] = match.Board[cell];
                    mirrored.Board.SetLevel(Mirror(cell), match.Board.LevelOf(cell));
                }
            }
            foreach (Unit unit in mirrored.Units)
            {
                unit.Id = Mirror(unit.Id);
                unit.Side = Mirror(unit.Side);
                unit.Position = Mirror(unit.Position);
                if (unit.Ambush != null) unit.Ambush = Mirror(unit.Ambush.Value);
                if (unit.Destination != null) unit.Destination = Mirror(unit.Destination.Value);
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
                $"#{u.Id} {u.Type} {u.Position} {u.Health} ambush={u.Ambush} goal={u.Destination} pinned={u.PinnedOnTurn} revealed={u.RevealedOnTurn} hits={u.HitsTaken} cover={u.CoverUsed}");
            IEnumerable<string> shells = match.Shells.Select(s => $"shell #{s.HowitzerId} {s.Target} {s.LandsOnTurn}").OrderBy(s => s);
            var terrain = new List<string>();
            for (int y = 0; y < BoardSize; y++)
            {
                for (int x = 0; x < BoardSize; x++) terrain.Add(((int)match.Board[new Cell(x, y)]).ToString());
            }
            return $"turn {match.Turn} {match.Outcome}\n{string.Join("\n", units.Concat(shells))}\n{string.Concat(terrain)}";
        }
    }
}

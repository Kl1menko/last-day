using System.Collections.Generic;

namespace Front.Core
{
    public enum Outcome { InProgress, WinA, WinB, Draw }

    public struct Shell
    {
        public int HowitzerId;
        public Cell Target;
        public int LandsOnTurn;
    }

    /// <summary>A named place of the map, such as a bridge or a village.</summary>
    public struct Place
    {
        public Cell Cell;
        public string Name;
    }

    public sealed class GameState
    {
        public Board Board;
        /// <summary>Never changes during a match, so copies share it.</summary>
        public List<Place> Places = new List<Place>();
        /// <summary>The side that starts further south and looks north. Never changes.</summary>
        public Side South;
        public int Turn = 1;
        public Outcome Outcome;
        public List<Unit> Units = new List<Unit>();
        public List<Shell> Shells = new List<Shell>();

        public Unit Find(int id) => Units.Find(u => u.Id == id);

        public Unit GroundUnitAt(Cell cell) => Units.Find(u => u.IsAlive && u.IsGround && u.Position == cell);

        public int Losses(Side side) => Units.FindAll(u => u.Side == side && !u.IsAlive).Count;

        public GameState Clone()
        {
            return new GameState
            {
                Board = Board.Clone(),
                Places = Places,
                South = South,
                Turn = Turn,
                Outcome = Outcome,
                Units = Units.ConvertAll(u => u.Clone()),
                Shells = new List<Shell>(Shells)
            };
        }
    }
}

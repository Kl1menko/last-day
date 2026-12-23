namespace Front.Core
{
    /// <summary>The prototype duel: 12x12, identical sides, third infantry in place of the sixth unit.</summary>
    public static class DuelSetup
    {
        public static GameState Create()
        {
            var state = new GameState
            {
                Board = Board.FromLowerHalf(
                    ".....R......",
                    ".F...RC..H..",
                    ".FF..R...F..",
                    "..C..R.C.FF.",
                    ".H.F.R......",
                    "~~=~~==.....")
            };
            Deploy(state, Side.A);
            Deploy(state, Side.B);
            return state;
        }

        private static void Deploy(GameState state, Side side)
        {
            Add(state, side, UnitType.Infantry, 2, 3);
            Add(state, side, UnitType.Infantry, 4, 3);
            Add(state, side, UnitType.Infantry, 7, 3);
            Add(state, side, UnitType.Tank, 5, 2);
            Add(state, side, UnitType.Howitzer, 7, 1);
            Add(state, side, UnitType.Drone, 6, 1);
            Add(state, side, UnitType.CommandPost, 9, 0);
        }

        private static void Add(GameState state, Side side, UnitType type, int x, int y)
        {
            var cell = side == Side.A
                ? new Cell(x, y)
                : new Cell(state.Board.Width - 1 - x, state.Board.Height - 1 - y);
            state.Units.Add(new Unit { Id = state.Units.Count + 1, Side = side, Type = type, Position = cell });
        }
    }
}

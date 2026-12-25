namespace Front.Core
{
    /// <summary>Fog of war. A server sends a player only what this class says the side can see.</summary>
    public static class Vision
    {
        public static bool CanSee(GameState state, Side side, Cell cell)
        {
            foreach (Unit unit in state.Units)
            {
                if (unit.Side != side || !unit.IsAlive) continue;
                int range = Rules.SightRange(unit.Type);
                if (unit.IsGround) range += state.Board.LevelOf(unit.Position);
                if (unit.Position.Within(cell, range)) return true;
            }
            return false;
        }

        public static bool CanSee(GameState state, Side side, Unit target)
        {
            if (target.Side == side) return true;
            if (target.Type == UnitType.CommandPost && target.RevealedOnTurn > 0 && target.RevealedOnTurn == state.Turn - 1)
            {
                return true;
            }
            if (target.Type == UnitType.Infantry && state.Board[target.Position] == Terrain.Forest)
            {
                return state.Units.Exists(u => u.Side == side && u.IsAlive && u.Position.DistanceTo(target.Position) <= 1);
            }
            return CanSee(state, side, target.Position);
        }
    }
}

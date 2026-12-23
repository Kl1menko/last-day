namespace Front.Core
{
    /// <summary>All balance numbers live here, so playtests change values and not logic.</summary>
    public static class Rules
    {
        public const int BoardSize = 12;
        public const int OrdersPerTurn = 4;
        public const int TurnLimit = 15;
        public const int HowitzerMinRange = 4;
        public const int HowitzerMaxRange = 7;
        public const int RoadBonus = 1;
        public const int HillSightBonus = 2;

        public static int MoveRange(UnitType type)
        {
            switch (type)
            {
                case UnitType.Tank: return 4;
                case UnitType.Drone: return 6;
                default: return 1;
            }
        }

        public static int SightRange(UnitType type)
        {
            switch (type)
            {
                case UnitType.Drone: return 3;
                case UnitType.Infantry:
                case UnitType.CommandPost: return 2;
                default: return 1;
            }
        }

        /// <summary>Decides collisions: the heavier unit stays, equal ones damage each other.</summary>
        public static int Weight(UnitType type)
        {
            switch (type)
            {
                case UnitType.Tank:
                case UnitType.CommandPost: return 3;
                case UnitType.Infantry: return 2;
                default: return 1;
            }
        }

        public static bool IsVehicle(UnitType type) => type != UnitType.Infantry && type != UnitType.Drone;

        public static bool HasDirectFire(UnitType type) => type == UnitType.Infantry || type == UnitType.Tank;

        /// <summary>Health levels lost to one hit: 1 damages, 2 destroys.</summary>
        public static int Damage(UnitType attacker, UnitType target, Terrain targetTerrain)
        {
            if (target == UnitType.Howitzer) return 2;
            if (target == UnitType.CommandPost) return 1;

            switch (attacker)
            {
                case UnitType.Infantry:
                    return target == UnitType.Tank && targetTerrain == Terrain.City ? 2 : 1;
                case UnitType.Howitzer:
                    return target == UnitType.Infantry && targetTerrain != Terrain.Forest ? 2 : 1;
                default:
                    return target == UnitType.Infantry ? 2 : 1;
            }
        }
    }
}

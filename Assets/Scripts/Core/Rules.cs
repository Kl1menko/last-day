namespace Front.Core
{
    /// <summary>All balance numbers live here, so playtests change values and not logic.</summary>
    public static class Rules
    {
        public const int OrdersPerTurn = 6;
        public const int TurnLimit = 40;
        /// <summary>Hits that destroy a command post. Other units fall after two.</summary>
        public const int CommandPostStrength = 4;
        // Distances are in cells, and a cell is one kilometre.
        public const int TankFireRange = 3;
        public const int HowitzerMinRange = 2;
        public const int HowitzerMaxRange = 9;
        /// <summary>Longer range of a howitzer that stands at least this high.</summary>
        public const int HowitzerHighLevel = 2;
        public const int HighestLevel = 3;
        public const int DroneRange = 5;

        // Points for one kilometre. Open ground costs ten.
        public const int RoadCost = 8, HighwayCost = 6, ForestCost = 14, ForestVehicleCost = 20, SwampCost = 26;
        /// <summary>Points for every level up.</summary>
        public const int ClimbCost = 4;

        /// <summary>Points a unit on the ground spends in one turn.</summary>
        public static int MovePoints(UnitType type)
        {
            switch (type)
            {
                case UnitType.Tank: return 30;
                case UnitType.Infantry: return 20;
                case UnitType.Howitzer: return 18;
                default: return 14;
            }
        }

        public static int HowitzerReach(int level) => level >= HowitzerHighLevel ? HowitzerMaxRange + 1 : HowitzerMaxRange;

        /// <summary>Hard ground on which vehicles go faster.</summary>
        public static bool IsRoad(Terrain terrain) =>
            terrain == Terrain.Road || terrain == Terrain.Highway || terrain == Terrain.Bridge || terrain == Terrain.Base;

        public static bool IsHighway(Terrain terrain) => terrain == Terrain.Highway || terrain == Terrain.Bridge;

        /// <summary>Houses stop shots that fly past and are deadly for tanks.</summary>
        public static bool IsUrban(Terrain terrain) => terrain == Terrain.City || terrain == Terrain.Village || terrain == Terrain.Port;

        /// <summary>The place takes the first hit for the infantry in it.</summary>
        public static bool GivesCover(Terrain terrain) => IsUrban(terrain) || terrain == Terrain.Quarry || terrain == Terrain.Base;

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
                    return target == UnitType.Tank && IsUrban(targetTerrain) ? 2 : 1;
                case UnitType.Howitzer:
                    return target == UnitType.Infantry && targetTerrain != Terrain.Forest ? 2 : 1;
                default:
                    return target == UnitType.Infantry ? 2 : 1;
            }
        }
    }
}

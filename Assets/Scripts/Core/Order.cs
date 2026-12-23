namespace Front.Core
{
    public enum OrderType
    {
        /// <summary>Drive or walk in a straight line to the target cell.</summary>
        Move,
        /// <summary>Direct fire, or a howitzer shell at the target cell.</summary>
        Fire,
        /// <summary>Stay put and shoot the first enemy that enters the target cell.</summary>
        Ambush,
        /// <summary>Drone only: fly to the target cell and light it up for artillery.</summary>
        Spot
    }

    public readonly struct Order
    {
        public readonly int UnitId;
        public readonly OrderType Type;
        public readonly Cell Target;

        public Order(int unitId, OrderType type, Cell target)
        {
            UnitId = unitId;
            Type = type;
            Target = target;
        }

        public override string ToString() => $"#{UnitId} {Type} {Target}";
    }
}

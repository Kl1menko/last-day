namespace Front.Core
{
    public enum OrderType
    {
        /// <summary>Go to the target by the best way, for several turns if it is far.</summary>
        Move,
        /// <summary>Direct fire, or a howitzer shell at the target cell.</summary>
        Fire,
        /// <summary>Stay put and shoot the first enemy that comes to the target cell or next to it.</summary>
        Ambush,
        /// <summary>Drone only: fly to the target cell and light it up for artillery.</summary>
        Spot,
        /// <summary>Forget the long march and stay. It does not count as an order.</summary>
        Halt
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

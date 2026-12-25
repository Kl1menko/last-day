namespace Front.Core
{
    public enum Side { A, B }

    public enum UnitType { Infantry, Tank, Howitzer, Drone, CommandPost }

    public enum Health { Intact, Damaged, Destroyed }

    public sealed class Unit
    {
        public int Id;
        public Side Side;
        public UnitType Type;
        public Cell Position;
        public Health Health;

        /// <summary>Hits taken by a command post, which is stronger than other units.</summary>
        public int HitsTaken;

        /// <summary>Watched cell, or null when the unit has no ambush. Lasts until the unit gets a new order.</summary>
        public Cell? Ambush;

        /// <summary>Where a long march leads. The unit goes on every turn until it gets there, meets the enemy or gets a new order.</summary>
        public Cell? Destination;

        /// <summary>The unit cannot move on this turn. Zero when it has never been pinned.</summary>
        public int PinnedOnTurn;

        /// <summary>The last turn on which the command post moved and gave itself away.</summary>
        public int RevealedOnTurn;

        /// <summary>The city has already absorbed a hit for this infantry. Reset when it moves.</summary>
        public bool CoverUsed;

        public bool IsAlive => Health != Health.Destroyed;
        public bool IsGround => Type != UnitType.Drone;

        public Unit Clone() => (Unit)MemberwiseClone();
    }
}

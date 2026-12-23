using System.Collections.Generic;

namespace Front.Core
{
    /// <summary>Execution order inside a turn. Smoke and EW are reserved for units after the prototype.</summary>
    public enum TurnStep { SmokeAndEw = 1, Recon = 2, Movement = 3, DirectFire = 4, Artillery = 5 }

    public enum TurnEventType
    {
        DroneFlew,
        CellSpotted,
        Moved,
        MoveBlocked,
        Collided,
        AmbushFired,
        Fired,
        ShellLaunched,
        ShellLanded,
        CoverAbsorbed,
        Damaged,
        Destroyed,
        Pinned,
        CityRuined
    }

    /// <summary>One thing that happened, in playback order. Clients show these and never compute the battle.</summary>
    public struct TurnEvent
    {
        public TurnStep Step;
        /// <summary>Movement only: which cell of the path is being entered. Equal ticks play together.</summary>
        public int Tick;
        public TurnEventType Type;
        /// <summary>The unit it happened to, or that acted. Zero when there is none.</summary>
        public int UnitId;
        /// <summary>The other side of the event: who hit the unit, or whom it met. Zero when there is none.</summary>
        public int OtherId;
        public Cell From;
        public Cell To;

        public override string ToString() => $"{Step}.{Tick} {Type} #{UnitId} other=#{OtherId} {From}->{To}";
    }

    public sealed class TurnResult
    {
        public GameState State;
        public List<TurnEvent> Events;
    }
}

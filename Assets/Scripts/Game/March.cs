using System.Collections.Generic;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>The way of one unit: what it does in this turn and what is left for the next ones.</summary>
    public sealed class March
    {
        public List<Cell> Way;
        /// <summary>Cells done by the end of every turn.</summary>
        public List<int> Stops = new List<int>();
        /// <summary>Kilometres.</summary>
        public float Length;

        public int Turns => Stops.Count;
        public Cell AfterThisTurn => Way[Stops[0] - 1];

        /// <summary>Null when the unit cannot get there.</summary>
        public static March Plan(GameState state, Unit unit, Cell target)
        {
            List<Cell> way = Routes.Find(state, unit, target);
            if (way == null) return null;
            var march = new March { Way = way };
            for (int done = 0; done < way.Count;) march.Stops.Add(done += Routes.CellsPerTurn(state.Board, unit, way, done));
            Cell last = unit.Position;
            foreach (Cell cell in way)
            {
                march.Length += cell.X != last.X && cell.Y != last.Y ? 1.4f : 1f;
                last = cell;
            }
            return march;
        }

        /// <summary>A point of a smooth way between two cells. The neighbours round off the turns.</summary>
        public static Vector3 Between(Vector3 before, Vector3 from, Vector3 to, Vector3 after, float t)
        {
            Vector3 leave = (to - before) * 0.5f, arrive = (after - from) * 0.5f;
            float square = t * t, cube = square * t;
            return (2f * cube - 3f * square + 1f) * from + (cube - 2f * square + t) * leave + (3f * square - 2f * cube) * to + (cube - square) * arrive;
        }
    }
}

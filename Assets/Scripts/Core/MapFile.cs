using System;
using System.Collections.Generic;

namespace Front.Core
{
    /// <summary>
    /// Reads a map from text: the terrain, the heights, where both sides start and the names of places.
    /// Rows go from north to south, as on paper. Cells are named as on the screen: C22 is column C, row 22 from the south.
    /// </summary>
    public static class MapFile
    {
        /// <summary>One symbol for every terrain, in the order of the enum.</summary>
        private const string Symbols = ".FCX~=R^VWSPQB";

        public static GameState Load(string text)
        {
            Dictionary<string, List<string>> sections = Split(text);
            List<string> terrain = Section(sections, "terrain"), heights = Section(sections, "heights");
            int width = terrain[0].Length, height = terrain.Count;
            if (heights.Count != height) throw new FormatException("Terrain and heights have different numbers of rows.");

            var state = new GameState { Board = new Board(width, height) };
            for (int row = 0; row < height; row++)
            {
                if (terrain[row].Length != width || heights[row].Length != width) throw new FormatException($"Row {row + 1} has a different length.");
                for (int x = 0; x < width; x++)
                {
                    var cell = new Cell(x, height - 1 - row);
                    int kind = Symbols.IndexOf(terrain[row][x]), level = heights[row][x] - '0';
                    if (kind < 0) throw new FormatException($"Unknown terrain '{terrain[row][x]}' in row {row + 1}.");
                    if (level < 0 || level > Rules.HighestLevel) throw new FormatException($"Unknown height '{heights[row][x]}' in row {row + 1}.");
                    state.Board[cell] = (Terrain)kind;
                    state.Board.SetLevel(cell, level);
                }
            }
            foreach (string line in Section(sections, "units")) AddUnit(state, line);
            state.South = PostRow(state, Side.A) <= PostRow(state, Side.B) ? Side.A : Side.B;
            if (sections.TryGetValue("places", out List<string> places))
            {
                foreach (string line in places)
                {
                    string[] parts = line.Split(new[] { ' ' }, 2);
                    state.Places.Add(new Place { Cell = ParseCell(state.Board, parts[0]), Name = parts[1].Trim() });
                }
            }
            return state;
        }

        private static int PostRow(GameState state, Side side) =>
            state.Units.Find(u => u.Side == side && u.Type == UnitType.CommandPost)?.Position.Y ?? 0;

        private static void AddUnit(GameState state, string line)
        {
            string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var unit = new Unit
            {
                Id = state.Units.Count + 1,
                Side = (Side)Enum.Parse(typeof(Side), parts[0]),
                Type = (UnitType)Enum.Parse(typeof(UnitType), parts[1]),
                Position = ParseCell(state.Board, parts[2])
            };
            if (!state.Board.CanEnter(unit.Type, unit.Position)) throw new FormatException($"'{line}' cannot stand there.");
            if (unit.IsGround && state.GroundUnitAt(unit.Position) != null) throw new FormatException($"'{line}' stands on another unit.");
            state.Units.Add(unit);
        }

        private static Cell ParseCell(Board board, string name)
        {
            var cell = new Cell(name[0] - 'A', int.Parse(name.Substring(1)) - 1);
            if (!board.Contains(cell)) throw new FormatException($"There is no cell {name}.");
            return cell;
        }

        /// <summary>A section starts with its name and a colon. Lines with '#' in front are notes.</summary>
        private static Dictionary<string, List<string>> Split(string text)
        {
            var sections = new Dictionary<string, List<string>>();
            List<string> current = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line[line.Length - 1] == ':') sections[line.Substring(0, line.Length - 1)] = current = new List<string>();
                else if (current != null) current.Add(line);
                else throw new FormatException($"'{line}' stands before the first section.");
            }
            return sections;
        }

        private static List<string> Section(Dictionary<string, List<string>> sections, string name) =>
            sections.TryGetValue(name, out List<string> lines) && lines.Count > 0 ? lines : throw new FormatException($"The map has no '{name}'.");
    }
}

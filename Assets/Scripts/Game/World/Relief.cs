using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    /// <summary>
    /// The shape of the land, computed from the board: heights, the river, the road, forests and fields.
    /// The land goes on past the board. Nothing here affects the rules.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Relief
    {
        /// <summary>Side of a cell in world units. Units keep their own size, so bigger cells give them more country.</summary>
        public const float CellSize = 3f;
        public const float WaterLevel = -0.2f;
        public const float DeckLevel = 0.12f;
        public const float Reach = 100f;
        private const float RiverBed = -0.85f;
        public const float ParcelX = 9f, ParcelZ = 6f;

        private struct Segment
        {
            public Vector2 From, To;
            /// <summary>Added to every distance: above zero for a narrow brook, below zero for a pond.</summary>
            public float Extra;
        }

        /// <summary>One bridge over one or more cells.</summary>
        public struct Crossing
        {
            public float X0, X1, Z0, Z1;
            public bool Road;
            /// <summary>Leads from west to east instead of from south to north.</summary>
            public bool AlongX;
            public Vector2 Middle => new Vector2(X0 + X1, Z0 + Z1) / 2f;
            public float Width => AlongX ? Z1 - Z0 : X1 - X0;
            public float Length => AlongX ? X1 - X0 : Z1 - Z0;
            public float HalfDeck => Width > CellSize * 1.5f ? Width * 0.405f : 0.48f;
            /// <summary>Distance from the middle line of the bridge.</summary>
            public float Aside(float x, float z) => AlongX ? Mathf.Abs(z - Middle.y) : Mathf.Abs(x - Middle.x);
            /// <summary>Distance past the nearer end; below zero on the bridge.</summary>
            public float Past(float x, float z) => AlongX ? Mathf.Max(X0 - x, x - X1) : Mathf.Max(Z0 - z, z - Z1);
            /// <summary>A place near one end, seen by somebody who leaves the bridge there.</summary>
            public Vector2 AtEnd(int end, float past, float aside) => AlongX
                ? new Vector2(end < 0 ? X0 - past : X1 + past, Middle.y + aside)
                : new Vector2(Middle.x + aside, end < 0 ? Z0 - past : Z1 + past);
        }

        /// <summary>An old shell hole, always inside one cell and away from its middle.</summary>
        public struct Pit
        {
            public float X, Z, Size;
            public int Seed;
        }

        private const float DeckReach = 0.35f;

        private readonly Terrain[,] cells;
        private readonly int[,] levels;
        private readonly List<Segment> river = new List<Segment>();
        private readonly List<Segment> road = new List<Segment>();
        private readonly List<Segment> highway = new List<Segment>();

        /// <summary>The land of the current match. Everything placed on the board stands on it.</summary>
        public static Relief Current { get; set; }

        /// <summary>Size of the board in cells.</summary>
        public int Columns { get; }
        public int Rows { get; }
        /// <summary>Size of the board in world units, as all the points below.</summary>
        public float Width => Columns * CellSize;
        public float Height => Rows * CellSize;

        public List<Crossing> Bridges { get; } = new List<Crossing>();
        public List<Pit> Pits { get; } = new List<Pit>();
        private readonly List<Pit>[,] pitsOf;
        private readonly Highlands highlands;

        public Relief(Board board)
        {
            Columns = board.Width;
            Rows = board.Height;
            cells = new Terrain[Columns, Rows];
            levels = new int[Columns, Rows];
            pitsOf = new List<Pit>[Columns, Rows];
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    cells[x, y] = board[new Cell(x, y)];
                    levels[x, y] = board.LevelOf(new Cell(x, y));
                }
            }
            FindBridges();
            Trace();
            highlands = new Highlands(this);
            DigPits();
            Measure();
        }

        public bool Fits(Board board)
        {
            if (board.Width != Columns || board.Height != Rows) return false;
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    if (board[new Cell(x, y)] != cells[x, y] || board.LevelOf(new Cell(x, y)) != levels[x, y]) return false;
                }
            }
            return true;
        }

        /// <summary>What a unit stands on: the ground, a bridge deck or the water.</summary>
        public float Surface(float x, float z)
        {
            float deck = WaterLevel;
            foreach (Crossing bridge in Bridges)
            {
                bool inCell = x >= bridge.X0 && x <= bridge.X1 && z >= bridge.Z0 && z <= bridge.Z1;
                bool onEnd = bridge.Aside(x, z) < bridge.HalfDeck && bridge.Past(x, z) <= DeckReach;
                if (inCell || onEnd) deck = DeckLevel;
            }
            return Mathf.Max(Ground(x, z), deck);
        }

        /// <summary>Height of the ground, taken from the survey where there is one.</summary>
        public float Ground(float x, float z) => (landMap != null && landMap.Covers(x, z) ? landMap.At(x, z) : Land(x, z)) - Hollow(x, z, 1f);

        private float Land(float x, float z)
        {
            float outside = Outside(x, z);
            float toRiver = RiverDistance(x, z, 14f);

            float land = (Noise.Fractal(x * 0.075f, z * 0.075f, 4, 11) - 0.5f) * (1.25f + Mathf.Min(outside, 30f) * 0.11f);
            if (outside < Highlands.Margin) land += highlands.At(x, z);

            float far = Smooth(9f, 52f, outside);
            if (far > 0f)
            {
                far *= Smooth(1f, 14f, toRiver) * Smooth(0.5f, 9f, RoadDistance(x, z, 9f));
                // Long low hills close the horizon.
                float crest = Noise.Fractal(x * 0.036f, z * 0.036f, 5, 40);
                land += far * (1.2f + 15f * crest * crest);
            }

            // Banks stay close to the water level, so the river never hangs above its valley.
            float valley = Mathf.Lerp(1f, Smooth(1.4f, 9f, toRiver), Mathf.Clamp01(outside / 3f));
            land = Mathf.Lerp(0.02f, land, valley);
            // Inside the board banks rise gently too, but only close to the water.
            if (outside <= 0f) land = Mathf.Lerp(0.03f, land, Smooth(1.1f, 2.6f, toRiver));
            land = Mathf.Lerp(land, RiverBed, 1f - Smooth(0.42f, 1.22f, toRiver));
            float swamp = Swamp(x, z);
            if (swamp > 0f)
            {
                // Hummocks and pools. The middle of a cell stays dry for the unit there.
                float fromMiddle = new Vector2(Mathf.Repeat(x, CellSize) - CellSize / 2f, Mathf.Repeat(z, CellSize) - CellSize / 2f).magnitude;
                float bog = WaterLevel + (Noise.Fractal(x * 0.55f, z * 0.55f, 3, 45) - 0.5f) * 0.62f + 0.10f * (1f - Smooth(0.4f, 0.95f, fromMiddle));
                land = Mathf.Lerp(land, Mathf.Clamp(bog, -0.5f, 0.02f), swamp);
            }
            foreach (Crossing bridge in Bridges)
            {
                float away = bridge.Past(x, z), aside = bridge.Aside(x, z);
                if (away < DeckReach * 0.7f || away > 1.9f || aside > bridge.HalfDeck + 0.6f) continue;
                // An earth ramp leads up to the deck.
                float ramp = (1f - Smooth(DeckReach, 1.9f, away)) * (1f - Smooth(bridge.HalfDeck, bridge.HalfDeck + 0.6f, aside));
                land = Mathf.Lerp(land, DeckLevel - 0.012f, ramp);
            }
            return land;
        }

        public float RiverDistance(float x, float z, float limit)
        {
            if (limit <= MapLimit && riverMap != null && riverMap.Covers(x, z)) return Mathf.Min(limit, riverMap.At(x, z));
            Wander(ref x, ref z, 21);
            return Distance(river, x, z, limit);
        }

        public float RoadDistance(float x, float z, float limit)
        {
            if (limit <= MapLimit && roadMap != null && roadMap.Covers(x, z)) return Mathf.Min(limit, roadMap.At(x, z));
            Wander(ref x, ref z, 27);
            return Distance(road, x, z, limit);
        }

        /// <summary>Distance to the middle of the nearest asphalt road.</summary>
        public float HighwayDistance(float x, float z, float limit)
        {
            // An asphalt road is a road too, so nothing has to be measured far from all of them.
            if (RoadDistance(x, z, Mathf.Min(limit + 0.1f, MapLimit)) >= limit + 0.1f) return limit;
            Wander(ref x, ref z, 27);
            return Distance(highway, x, z, limit);
        }

        /// <summary>0..1: how much of a swamp the point is. Roads cross it on a bank of earth.</summary>
        public float Swamp(float x, float z)
        {
            float share = Share(Terrain.Swamp, x, z);
            return share <= 0f ? 0f : Smooth(0.3f, 0.7f, share) * Smooth(0.45f, 0.85f, RoadDistance(x, z, 0.9f));
        }

        public int LevelAtPoint(float x, float z) =>
            levels[Mathf.Clamp(Mathf.FloorToInt(x / CellSize), 0, Columns - 1), Mathf.Clamp(Mathf.FloorToInt(z / CellSize), 0, Rows - 1)];

        public float Outside(float x, float z)
        {
            float dx = Mathf.Max(-x, x - Width, 0f), dz = Mathf.Max(-z, z - Height, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>0..1: how much the point belongs to cells of this kind.</summary>
        public float Share(Terrain terrain, float x, float z)
        {
            float sum = 0f, weight = 0f;
            x /= CellSize;
            z /= CellSize;
            int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
            // Most of the land has one kind of terrain around, or none of the wanted kind.
            int around = Around(cx, cz), wanted = 1 << (int)terrain;
            if ((around & wanted) == 0) return 0f;
            if (around == wanted) return 1f;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    float w = Weight(x, z, cx + i, cz + j, 1f);
                    weight += w;
                    if (At(cx + i, cz + j) == terrain) sum += w;
                }
            }
            return weight > 0f ? sum / weight : 0f;
        }

        /// <summary>A bit for every kind of terrain in the square of three by three cells.</summary>
        private int Around(int x, int z)
        {
            const int border = 6;
            if (kindsAround == null)
            {
                var kinds = new int[Columns + 2 * border, Rows + 2 * border];
                for (int j = -border; j < Rows + border; j++)
                {
                    for (int i = -border; i < Columns + border; i++)
                    {
                        for (int n = 0; n < 9; n++) kinds[i + border, j + border] |= 1 << (int)At(i + n % 3 - 1, j + n / 3 - 1);
                    }
                }
                kindsAround = kinds;
            }
            // Further away there are only plains.
            return x < -border || z < -border || x >= Columns + border || z >= Rows + border ? 1 << (int)Terrain.Plain : kindsAround[x + border, z + border];
        }

        private int[,] kindsAround;

        public float Forest(float x, float z)
        {
            float amount = Share(Terrain.Forest, x, z);
            float outside = Outside(x, z);
            if (outside > 0.5f)
            {
                float wild = Smooth(0.42f, 0.47f, Noise.Fractal(x * 0.075f, z * 0.075f, 3, 60)) * Smooth(0.5f, 2f, outside);
                amount = Mathf.Max(amount, wild * Smooth(1.3f, 2f, RiverDistance(x, z, 2.5f)) * Smooth(0.8f, 1.3f, RoadDistance(x, z, 1.8f)));
            }
            return amount;
        }

        /// <summary>Farmland lies in parcels of nine by six units with a strip of grass between them.</summary>
        public float Field(float x, float z, out float kind, out float direction)
        {
            float outside = Outside(x, z), realX = x, realZ = z;
            // Past the board nothing has to match the cells, so the parcels bend with the land.
            float bend = Smooth(0f, 5f, outside) * 13f;
            x += (Noise.Value(realX * 0.06f, realZ * 0.06f, 70) - 0.5f) * bend;
            z += (Noise.Value(realX * 0.06f, realZ * 0.06f, 71) - 0.5f) * bend;
            int px = Mathf.FloorToInt(x / ParcelX), pz = Mathf.FloorToInt(z / ParcelZ);
            kind = Noise.Hash(px, pz, 5);
            direction = Mathf.Round(Noise.Hash(px, pz, 6) * 3f) / 4f + 0.06f;
            if (Noise.Hash(px, pz, 7) > 0.62f || outside > 36f) return 0f;
            float dx = x - px * ParcelX, dz = z - pz * ParcelZ;
            if (highlands.At(realX, realZ) > 0.45f) return 0f;
            float margin = Mathf.Min(Mathf.Min(dx, ParcelX - dx), Mathf.Min(dz, ParcelZ - dz));
            return Smooth(0.08f, 0.3f, margin) * Smooth(0.55f, 0.85f, Share(Terrain.Plain, realX, realZ)) * Smooth(1.4f, 1.9f, RiverDistance(realX, realZ, 2.2f)) * Smooth(0.45f, 0.7f, RoadDistance(realX, realZ, 0.9f)) * Smooth(36f, 26f, outside);
        }

        /// <summary>Terrain of a cell. Mountains and forests go on a little past the edge of the board.</summary>
        public Terrain At(int x, int z)
        {
            int nearX = Mathf.Clamp(x, 0, Columns - 1), nearZ = Mathf.Clamp(z, 0, Rows - 1);
            Terrain near = cells[nearX, nearZ];
            int away = Mathf.Max(Mathf.Abs(x - nearX), Mathf.Abs(z - nearZ));
            if (away == 0) return near;
            return near == Terrain.Mountain && away <= 4 || near == Terrain.Forest && away <= 2 ? near : Terrain.Plain;
        }

        public Terrain AtPoint(float x, float z) => At(Mathf.FloorToInt(x / CellSize), Mathf.FloorToInt(z / CellSize));

        /// <summary>Rise of the land for one step aside; 1 is a slope of 45 degrees.</summary>
        public float Steepness(float x, float z)
        {
            const float reach = 0.2f;
            float dx = Ground(x + reach, z) - Ground(x - reach, z), dz = Ground(x, z + reach) - Ground(x, z - reach);
            return Mathf.Sqrt(dx * dx + dz * dz) / (2f * reach);
        }

        /// <summary>How deep an old shell hole is at this point.</summary>
        /// <param name="reach">Below one, only the inner part of the hole counts.</param>
        public float Hollow(float x, float z, float reach)
        {
            int cx = Mathf.FloorToInt(x / CellSize), cz = Mathf.FloorToInt(z / CellSize);
            if (cx < 0 || cz < 0 || cx >= Columns || cz >= Rows || pitsOf[cx, cz] == null) return 0f;
            float deepest = 0f;
            foreach (Pit pit in pitsOf[cx, cz])
            {
                float dx = x - pit.X, dz = z - pit.Z, away = Mathf.Sqrt(dx * dx + dz * dz) / (pit.Size * reach);
                if (away < 0.62f) deepest = Mathf.Max(deepest, pit.Size * 0.42f * (1f - Smooth(0.06f, 0.62f, away)));
            }
            return deepest;
        }

        private const float MapLimit = 3f;
        private Survey landMap, riverMap, roadMap;

        /// <summary>Thousands of plants and stones ask for the same land, so it is measured once.</summary>
        private void Measure()
        {
            Survey river = new Survey(this, 6f, 0.13f, (x, z) => RiverDistance(x, z, MapLimit)), road = new Survey(this, 6f, 0.13f, (x, z) => RoadDistance(x, z, MapLimit));
            riverMap = river;
            roadMap = road;
            landMap = new Survey(this, 6f, 0.18f, Land);
        }

        /// <summary>Values measured on a square grid around the board.</summary>
        private sealed class Survey
        {
            private readonly float[] values;
            private readonly int columns, rows;
            private readonly float margin, step;

            public Survey(Relief relief, float margin, float step, System.Func<float, float, float> measure)
            {
                this.margin = margin;
                this.step = step;
                columns = Mathf.CeilToInt((relief.Width + 2f * margin) / step) + 1;
                rows = Mathf.CeilToInt((relief.Height + 2f * margin) / step) + 1;
                values = new float[columns * rows];
                System.Threading.Tasks.Parallel.For(0, rows, j =>
                {
                    for (int i = 0; i < columns; i++) values[j * columns + i] = measure(i * step - margin, j * step - margin);
                });
            }

            public bool Covers(float x, float z) => x > -margin && z > -margin && x < (columns - 1) * step - margin && z < (rows - 1) * step - margin;

            public float At(float x, float z)
            {
                x = (x + margin) / step;
                z = (z + margin) / step;
                int i = Mathf.Clamp((int)x, 0, columns - 2), j = Mathf.Clamp((int)z, 0, rows - 2), at = j * columns + i;
                float u = x - i, v = z - j, near = values[at] + (values[at + 1] - values[at]) * u, far = values[at + columns] + (values[at + columns + 1] - values[at + columns]) * u;
                return near + (far - near) * v;
            }
        }

        public static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static float Weight(float x, float z, int cx, int cz, float reach)
        {
            float dx = x - cx - 0.5f, dz = z - cz - 0.5f;
            float w = 1f - (dx * dx + dz * dz) / (reach * reach);
            return w <= 0f ? 0f : w * w * w;
        }

        // River and road

        private void Trace()
        {
            float[,] extra = Widths();
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    Link(extra, x, y, 1, 0);
                    Link(extra, x, y, 0, 1);
                    Link(extra, x, y, 1, 1);
                    Link(extra, x, y, 1, -1);
                }
            }
            for (int i = 0; i < Rows; i++)
            {
                if (LeavesBoard(0, i, 0, 1)) ExtendRoad(0, i, Vector2.left, 5);
                if (LeavesBoard(Columns - 1, i, 0, 1)) ExtendRoad(Columns - 1, i, Vector2.right, 6);
            }
            for (int i = 0; i < Columns; i++)
            {
                if (LeavesBoard(i, 0, 1, 0)) ExtendRoad(i, 0, Vector2.down, 3);
                if (LeavesBoard(i, Rows - 1, 1, 0)) ExtendRoad(i, Rows - 1, Vector2.up, 4);
            }
            ExtendWater(Rows, i => new Vector2Int(0, i), Vector2.left, 1);
            ExtendWater(Rows, i => new Vector2Int(Columns - 1, i), Vector2.right, 2);
            ExtendWater(Columns, i => new Vector2Int(i, 0), Vector2.down, 7);
            ExtendWater(Columns, i => new Vector2Int(i, Rows - 1), Vector2.up, 8);
        }

        /// <summary>A road that runs along the edge leaves the board only at its end.</summary>
        private bool LeavesBoard(int x, int y, int alongX, int alongY)
        {
            if (!IsRoad(cells[x, y]) || cells[x, y] == Terrain.Bridge) return false;
            bool Goes(int nx, int ny) => nx >= 0 && ny >= 0 && nx < Columns && ny < Rows && IsRoad(cells[nx, ny]);
            bool before = Goes(x - alongX, y - alongY), after = Goes(x + alongX, y + alongY);
            // In a corner the road goes on in its own direction.
            bool inner = Goes(x + alongY, y + alongX) || Goes(x - alongY, y - alongX);
            bool corner = (x == 0 || x == Columns - 1) && (y == 0 || y == Rows - 1);
            return !(before && after) && (inner || !corner);
        }

        private void ExtendRoad(int x, int y, Vector2 direction, int seed)
        {
            bool asphalt = cells[x, y] == Terrain.Highway;
            Extend(road, Middle(x, y), direction, seed, asphalt ? HighwayWider : 0f);
            if (asphalt) Extend(highway, Middle(x, y), direction, seed);
        }

        /// <summary>A river goes on as a river. A shore of several cells opens into wide water.</summary>
        private void ExtendWater(int count, System.Func<int, Vector2Int> cellAt, Vector2 direction, int seed)
        {
            for (int first = 0; first < count; first++)
            {
                if (cells[cellAt(first).x, cellAt(first).y] != Terrain.River) continue;
                int last = first;
                while (last + 1 < count && cells[cellAt(last + 1).x, cellAt(last + 1).y] == Terrain.River) last++;
                Vector2 from = Middle(cellAt(first).x, cellAt(first).y), to = Middle(cellAt(last).x, cellAt(last).y);
                if (last == first)
                {
                    Extend(river, from, direction, seed);
                }
                else
                {
                    // Straight fingers fill the corners up to the place where the round start of the wide water fits.
                    float half = (to - from).magnitude / 2f;
                    for (int i = first; i <= last; i++)
                    {
                        Vector2 start = Middle(cellAt(i).x, cellAt(i).y);
                        river.Add(new Segment { From = start, To = start + direction * (half + 2f) });
                    }
                    Extend(river, (from + to) / 2f + direction * (half + 1f), direction, seed, -half);
                }
                first = last;
            }
        }

        private static Vector2 Middle(int x, int y) => new Vector2(x + 0.5f, y + 0.5f) * CellSize;

        /// <summary>The way of the water from edge to edge is the river. What joins it is a brook, and what stands alone is a pond.</summary>
        private float[,] Widths()
        {
            const float wide = -0.3f, brook = 0.2f, pond = -0.45f;
            var from = new Dictionary<Vector2Int, Vector2Int>();
            var queue = new Queue<Vector2Int>();
            for (int y = 0; y < Rows; y++)
            {
                if (IsWater(cells[0, y])) { queue.Enqueue(new Vector2Int(0, y)); from[new Vector2Int(0, y)] = new Vector2Int(0, y); }
            }
            var main = new HashSet<Vector2Int>();
            while (queue.Count > 0)
            {
                Vector2Int at = queue.Dequeue();
                if (at.x == Columns - 1 && main.Count == 0)
                {
                    for (Vector2Int back = at; main.Add(back);) back = from[back];
                }
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        var next = new Vector2Int(at.x + i, at.y + j);
                        if (next.x < 0 || next.y < 0 || next.x >= Columns || next.y >= Rows || !IsWater(cells[next.x, next.y]) || from.ContainsKey(next)) continue;
                        from[next] = at;
                        queue.Enqueue(next);
                    }
                }
            }
            KeepLongWater(main);
            var extra = new float[Columns, Rows];
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    var at = new Vector2Int(x, y);
                    extra[x, y] = main.Contains(at) ? wide : from.ContainsKey(at) ? brook : pond;
                }
            }
            return extra;
        }

        /// <summary>Only a short arm is a brook. Long arms are rivers too, and so are lakes.</summary>
        private void KeepLongWater(HashSet<Vector2Int> main)
        {
            const int brookCells = 6;
            var seen = new HashSet<Vector2Int>(main);
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    if (!IsWater(cells[x, y]) || !seen.Add(new Vector2Int(x, y))) continue;
                    var arm = new List<Vector2Int> { new Vector2Int(x, y) };
                    for (int n = 0; n < arm.Count; n++)
                    {
                        for (int k = 0; k < 9; k++)
                        {
                            var next = new Vector2Int(arm[n].x + k % 3 - 1, arm[n].y + k / 3 - 1);
                            if (next.x < 0 || next.y < 0 || next.x >= Columns || next.y >= Rows || !IsWater(cells[next.x, next.y]) || !seen.Add(next)) continue;
                            arm.Add(next);
                        }
                    }
                    if (arm.Count > brookCells) main.UnionWith(arm);
                }
            }
        }

        private void FindBridges()
        {
            var taken = new bool[Columns, Rows];
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    if (cells[x, y] != Terrain.Bridge || taken[x, y]) continue;
                    int wide = 1, deep = 1;
                    while (x + wide < Columns && cells[x + wide, y] == Terrain.Bridge && !taken[x + wide, y]) wide++;
                    while (y + deep < Rows && Row(x, y + deep, wide)) deep++;
                    // A bridge goes the way that has roads at both its ends. Another road may run along the bank beside it.
                    bool before = false, after = false, low = false, high = false;
                    for (int i = x; i < x + wide; i++)
                    {
                        for (int j = y; j < y + deep; j++) taken[i, j] = true;
                        low |= IsRoad(At(i, y - 1));
                        high |= IsRoad(At(i, y + deep));
                    }
                    for (int j = y; j < y + deep; j++)
                    {
                        before |= IsRoad(At(x - 1, j));
                        after |= IsRoad(At(x + wide, j));
                    }
                    int endsX = (before ? 1 : 0) + (after ? 1 : 0), endsZ = (low ? 1 : 0) + (high ? 1 : 0);
                    bool alongX = endsX > endsZ || endsX == endsZ && wide > deep, road = endsX + endsZ > 0;
                    Bridges.Add(new Crossing { AlongX = alongX, X0 = x * CellSize, X1 = (x + wide) * CellSize, Z0 = y * CellSize, Z1 = (y + deep) * CellSize, Road = road });
                }
            }

            bool Row(int x, int y, int wide)
            {
                for (int i = x; i < x + wide; i++) if (cells[i, y] != Terrain.Bridge || taken[i, y]) return false;
                return true;
            }
        }

        /// <summary>War has been here before: most holes lie in the middle of the board, in groups.</summary>
        private void DigPits()
        {
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    if (cells[x, y] != Terrain.Plain) continue;
                    float middle = 1f - Mathf.Abs(y + 0.5f - Rows / 2f) / (Rows / 2f);
                    if (Noise.Hash(x, y, 50) > 0.10f + 0.34f * middle) continue;
                    int count = 1 + Mathf.FloorToInt(Noise.Hash(x, y, 51) * 3.4f);
                    for (int i = 0; i < count; i++)
                    {
                        float size = Mathf.Lerp(0.22f, 0.52f, Mathf.Pow(Noise.Hash(x, y, 52 + i), 1.6f)), angle = (i + Noise.Hash(x, y, 60 + i) * 0.7f) * 2f * Mathf.PI / count;
                        float away = CellSize / 2f - size - 0.02f;
                        var at = Middle(x, y) + new Vector2(Mathf.Clamp(Mathf.Cos(angle) * 1.2f, -1f, 1f), Mathf.Clamp(Mathf.Sin(angle) * 1.2f, -1f, 1f)) * away;
                        if (Steepness(at.x, at.y) > 0.3f || RiverDistance(at.x, at.y, 3f) < 1.4f + size || RoadDistance(at.x, at.y, 2f) < 0.45f + size) continue;
                        var pit = new Pit { X = at.x, Z = at.y, Size = size, Seed = x * 31 + y * 7 + i };
                        Pits.Add(pit);
                        (pitsOf[x, y] = pitsOf[x, y] ?? new List<Pit>()).Add(pit);
                    }
                }
            }
        }

        private void Link(float[,] extra, int x, int y, int dx, int dy)
        {
            int nx = x + dx, ny = y + dy;
            if (nx >= Columns || ny >= Rows || ny < 0) return;
            Terrain a = cells[x, y], b = cells[nx, ny];
            var segment = new Segment { From = Middle(x, y), To = Middle(nx, ny) };
            if (IsWater(a) && IsWater(b)) river.Add(new Segment { From = segment.From, To = segment.To, Extra = Mathf.Max(extra[x, y], extra[nx, ny]) });
            bool straight = dx == 0 || dy == 0;
            if (!straight || !IsStreet(a) || !IsStreet(b) || a == Terrain.Bridge && b == Terrain.Bridge) return;
            bool asphalt = IsHard(a) && IsHard(b);
            road.Add(new Segment { From = segment.From, To = segment.To, Extra = asphalt ? HighwayWider : 0f });
            if (asphalt) highway.Add(segment);
        }

        /// <summary>Added to the distance to a road, as asphalt is wider than a dirt road.</summary>
        private const float HighwayWider = -0.14f;

        private static bool IsRoad(Terrain terrain) => terrain == Terrain.Road || terrain == Terrain.Highway || terrain == Terrain.Bridge;

        /// <summary>Roads go on through a town as its streets, which cross in the middle of every cell.</summary>
        private static bool IsStreet(Terrain terrain) => IsRoad(terrain) || terrain == Terrain.City;

        private static bool IsHard(Terrain terrain) => terrain == Terrain.Highway || terrain == Terrain.Bridge || terrain == Terrain.City;

        private static bool IsWater(Terrain terrain) => terrain == Terrain.River || terrain == Terrain.Bridge;

        /// <summary>Leads a line from the edge of the board to the edge of the land in slow bends.</summary>
        private static void Extend(List<Segment> line, Vector2 from, Vector2 direction, int seed, float extra = 0f)
        {
            var side = new Vector2(-direction.y, direction.x);
            Vector2 start = from, last = from;
            for (float along = 1.5f; along < Reach + 8f; along += 3f)
            {
                float bend = (Noise.Value(along * 0.07f, 0.5f, 80 + seed) - Noise.Value(0f, 0.5f, 80 + seed)) * Mathf.Min(along * 0.7f, 22f);
                Vector2 next = start + direction * along + side * bend;
                line.Add(new Segment { From = last, To = next, Extra = extra });
                last = next;
            }
        }

        /// <summary>Bends the straight lines between cells, but leaves them alone in towns and near bridges, where road and river have to meet.</summary>
        private void Wander(ref float x, ref float z, int seed)
        {
            // Streets are straight.
            float calm = 1f - Smooth(0f, 0.5f, Share(Terrain.City, x, z));
            foreach (Crossing bridge in Bridges)
            {
                float ax = Mathf.Max(bridge.X0 - x, x - bridge.X1, 0f), az = Mathf.Max(bridge.Z0 - z, z - bridge.Z1, 0f);
                if (ax < 3f && az < 3f) calm = Mathf.Min(calm, Smooth(0.4f, 3f, Mathf.Sqrt(ax * ax + az * az)));
            }
            float dx = (Noise.Value(x * 0.42f, z * 0.42f, seed) - 0.5f) * 0.95f + (Noise.Value(x * 1.3f, z * 1.3f, seed + 2) - 0.5f) * 0.22f;
            float dz = (Noise.Value(x * 0.42f, z * 0.42f, seed + 1) - 0.5f) * 0.95f + (Noise.Value(x * 1.3f, z * 1.3f, seed + 3) - 0.5f) * 0.22f;
            x += dx * calm;
            z += dz * calm;
        }

        private static float Distance(List<Segment> line, float x, float z, float limit)
        {
            float best = limit;
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 a = line[i].From, b = line[i].To;
                float extra = line[i].Extra, reach = best - extra;
                if (x < Mathf.Min(a.x, b.x) - reach || x > Mathf.Max(a.x, b.x) + reach) continue;
                if (z < Mathf.Min(a.y, b.y) - reach || z > Mathf.Max(a.y, b.y) + reach) continue;
                float ex = b.x - a.x, ez = b.y - a.y;
                float t = Mathf.Clamp01(((x - a.x) * ex + (z - a.y) * ez) / (ex * ex + ez * ez));
                float dx = a.x + ex * t - x, dz = a.y + ez * t - z;
                best = Mathf.Min(best, Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) + extra));
            }
            return best;
        }
    }
}

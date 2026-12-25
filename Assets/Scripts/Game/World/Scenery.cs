using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    /// <summary>Everything that stands on the land: grass, stones, villages and bridges, and the places of trees for the woods.</summary>
    public sealed class Scenery
    {
        private const float ChunkSize = 16f;
        private const float TreeReach = 40f;

        // Which fields grow what; Ground.shader paints wheat under the same number.
        private const float WheatKind = 0.16f, SunflowerKind = 0.30f;

        // Past this distance from the board trees are always light.
        private const float TreeDetailReach = 4f;

        // Linear colours, as the shader takes them from vertices unchanged.
        private static readonly Color Autumn = new Color(2.6f, 1.15f, 0.55f);
        private static readonly Color Wire = new Color(0.05f, 0.05f, 0.055f);

        /// <summary>One thing of a village, placed from the middle of the cell in world units.</summary>
        private readonly struct Item
        {
            public readonly string Name, Ruin;
            public readonly float X, Z, Turn, Up;

            public Item(string name, string ruin, float x, float z, float turn, float up = 0f)
            {
                Name = name;
                Ruin = ruin;
                X = x;
                Z = z;
                Turn = turn;
                Up = up;
            }
        }

        // The middle of the cell is left to the unit that holds the town.
        private static readonly Item[][] Villages =
        {
            new[]
            {
                new Item("hut0", "ruin1", -0.88f, 0.71f, 0f), new Item("brick", "ruin0", 0.82f, 0.65f, 180f), new Item("hut1", "ruin1", 0.88f, -0.74f, 180f),
                new Item("shed", null, -1.11f, -0.34f, 0f), new Item("well", "well", -0.60f, -0.74f, 20f), new Item("firewood", null, -1.14f, -0.88f, 90f), new Item("stack", null, -0.78f, -1.16f, 0f),
            },
            new[]
            {
                new Item("flats", "ruinflats", -0.85f, 0.03f, 180f), new Item("twofloors", "ruin2", 0.82f, 0.68f, 90f), new Item("brick", "ruin0", 0.85f, -0.80f, 0f),
            },
            new[]
            {
                new Item("barn", "ruinbarn", 0.81f, 0.07f, 0f), new Item("wooden", "ruin1", -0.88f, 0.71f, 180f), new Item("watertower", "watertower", -1.02f, -0.99f, 0f),
                new Item("logs", "logs", -0.88f, -0.31f, 90f), new Item("bale", null, 0.07f, 1.22f, 30f), new Item("bale", null, -0.17f, 1.14f, 75f), new Item("bale", null, 0.03f, -1.22f, 10f), new Item("shed", null, -0.40f, -1.11f, 90f),
            },
            new[]
            {
                new Item("twofloors", "ruin2", -0.75f, 0.60f, 0f), new Item("hut1", "ruin1", 0.85f, 0.71f, 0f), new Item("wooden", "ruin0", 0.85f, -0.71f, 180f), new Item("hut0", "ruin1", -0.88f, -0.78f, 90f),
            },
        };

        private static readonly Item[][] Harbours =
        {
            new[]
            {
                new Item("hangar", null, -0.94f, 0.05f, 0f), new Item("container0", null, 0.72f, 0.95f, 90f), new Item("container1", null, 0.72f, 0.68f, 90f), new Item("container2", null, 0.76f, 0.95f, 88f, 0.265f),
                new Item("container1", null, 1.20f, -0.10f, 0f), new Item("truck0", null, 0.70f, -0.62f, 90f), new Item("barrel", null, 0.62f, -1.02f, 0f), new Item("barrel", null, 0.70f, -0.98f, 0f), new Item("crate", null, 0.95f, -1.05f, 10f),
            },
            new[]
            {
                new Item("crane", null, -0.86f, 0.62f, -90f), new Item("container0", null, 0.90f, 0.90f, 0f), new Item("container1", null, 1.18f, 0.92f, 0f), new Item("container0", null, 1.17f, 0.90f, 2f, 0.265f), new Item("container2", null, 0.62f, 0.94f, 0f),
                new Item("container2", null, 0.95f, -0.85f, 90f), new Item("container1", null, 0.98f, -1.12f, 92f), new Item("crate", null, -0.62f, -0.92f, 40f), new Item("crate", null, -0.80f, -0.80f, 85f), new Item("truck0", null, -0.98f, -0.40f, 90f),
            },
        };

        private static readonly Item[][] Camps =
        {
            new[]
            {
                new Item("panel5", null, -0.92f, 0.10f, 180f), new Item("truck0", null, 0.90f, 0.30f, 90f), new Item("truck0", null, 0.90f, 0.62f, 90f), new Item("truck0", null, 0.90f, 0.94f, 90f), new Item("crate", null, 0.62f, -0.70f, 15f),
                new Item("sandbags", null, 0.05f, -1.30f, 0f), new Item("barrier", null, 0.42f, -1.34f, 0f), new Item("barrier", null, 0.68f, -1.34f, 0f), new Item("barrier", null, -0.34f, -1.34f, 0f),
            },
            new[]
            {
                new Item("hangar", null, -0.94f, 0.10f, 0f), new Item("truck0", null, 0.72f, -0.70f, 90f), new Item("truck0", null, 0.72f, -1.02f, 90f), new Item("container2", null, 1.10f, 0.60f, 0f), new Item("container2", null, 0.80f, 0.62f, 1f), new Item("crate", null, 0.60f, 0.10f, 60f),
                new Item("barrel", null, 0.55f, 1.05f, 0f), new Item("barrel", null, 0.64f, 1.07f, 0f), new Item("barrel", null, 0.59f, 1.14f, 0f),
            },
        };

        private const float CarSize = 1.05f;
        private static readonly string[] WholeCars = { "sedan0", "sedan1", "van0", "coveredcar" }, BrokenCars = { "sedan2", "van1" }, BurntCars = { "sedan3", "van2", "sedan3", "sedan2" };

        private readonly Relief relief;
        private readonly Woods woods;
        private readonly VillageStock stock;
        private readonly Meadow meadow;
        private readonly System.Random random = new System.Random(2026);
        private readonly Dictionary<Vector2Int, VillageBatch> batches = new Dictionary<Vector2Int, VillageBatch>();
        private readonly Dictionary<Vector2Int, MeshBuilder> chunks = new Dictionary<Vector2Int, MeshBuilder>();

        public Scenery(Relief relief, Woods woods, VillageStock stock)
        {
            this.relief = relief;
            this.woods = woods;
            this.stock = stock;
            meadow = new Meadow(relief);
        }

        /// <summary>The cell has buildings that a battle can change or that belong to a base.</summary>
        public static bool IsBuilt(Terrain terrain) => Rules.IsUrban(terrain) || terrain == Terrain.Ruins || terrain == Terrain.Base;

        /// <summary>People have changed the ground here, so nothing wild grows on it.</summary>
        private static bool IsUsed(Terrain terrain) => IsBuilt(terrain) || terrain == Terrain.Quarry;

        public IEnumerable<Mesh> Build()
        {
            for (int z = 0; z < relief.Rows; z++)
            {
                for (int x = 0; x < relief.Columns; x++)
                {
                    Terrain terrain = relief.At(x, z);
                    if (terrain == Terrain.Forest) PlantCell(x, z);
                    if (terrain == Terrain.Village || terrain == Terrain.Ruins) Garden(x, z);
                    if (terrain == Terrain.City) Alley(x, z);
                }
            }
            PlantAround();
            PlantSlopes();
            PlantRoads();
            ScatterGrass();
            Sunflowers();
            Wires();
            foreach (MeshBuilder chunk in chunks.Values) yield return chunk.ToMesh("Scenery");
        }

        /// <summary>Middle and size of the places where something has burnt. Known after BuildVillage.</summary>
        public List<Vector3> Burnt { get; } = new List<Vector3>();

        /// <summary>Patches of grass; known after Build.</summary>
        public IEnumerable<Mesh> BuildGrass() => meadow.Build();

        /// <summary>Everything from the village models that no battle can change.</summary>
        public IEnumerable<Mesh> BuildVillage()
        {
            // The deck lies on both banks.
            const float banks = 0.75f;
            foreach (Relief.Crossing bridge in relief.Bridges)
            {
                Vector2 middle = bridge.Middle;
                if (bridge.Width > Relief.CellSize * 1.5f)
                {
                    Batch(middle.x, middle.y).Add("bridgebig", new Vector3(middle.x, Relief.DeckLevel - 0.004f, middle.y), Quaternion.Euler(0f, bridge.AlongX ? 90f : 0f, 0f), new Vector3(bridge.HalfDeck * 2f / 3.4f, 1f, (bridge.Length + banks) / 5f), 1f);
                    continue;
                }
                // The model covers one cell and both its banks. A longer bridge is made of several, one after another.
                const float model = 29f * VillageStock.Metre;
                int count = Mathf.Max(1, Mathf.RoundToInt(bridge.Length / Relief.CellSize));
                float part = (bridge.Length + banks) / count;
                for (int i = 0; i < count; i++)
                {
                    float along = (i - (count - 1) / 2f) * part, x = middle.x + (bridge.AlongX ? along : 0f), z = middle.y + (bridge.AlongX ? 0f : along);
                    Batch(x, z).Add(bridge.Road ? "bridgeroad" : "bridgewood", new Vector3(x, Relief.DeckLevel - 0.004f, z), Quaternion.Euler(0f, bridge.AlongX ? 90f : 0f, 0f), new Vector3(1f, 1f, part / model), 1f);
                }
            }
            ScatterStones();
            Hamlets();
            Roadblocks();
            Wrecks();
            Timber();
            Hay();
            foreach (VillageBatch batch in batches.Values) yield return batch.ToMesh("Village");
        }

        public Mesh Town(int x, int z, bool ruined)
        {
            var mesh = new VillageBatch(stock);
            var dice = new System.Random(x * 31 + z * 17);
            Terrain terrain = relief.At(x, z);
            if (terrain == Terrain.City)
            {
                Quarter(mesh, dice, x, z, ruined);
                return mesh.ToMesh(ruined ? "Ruins" : "Town");
            }
            Item[] plan = terrain == Terrain.Port ? Harbours[(x + z) % 2] : terrain == Terrain.Base ? Camps[(x + z) % 2] : Villages[dice.Next(Villages.Length)];
            int quarter = dice.Next(4);
            bool rural = terrain == Terrain.Village || terrain == Terrain.Ruins;
            Quaternion turn = Quaternion.Euler(0f, quarter * 90f, 0f);
            var middle = new Vector3((x + 0.5f) * Relief.CellSize, 0f, (z + 0.5f) * Relief.CellSize);
            foreach (Item item in plan)
            {
                Vector3 at = middle + turn * new Vector3(item.X, 0f, item.Z);
                float lean = Spread(dice, rural ? 5f : 1f), light = 0.88f + 0.24f * (float)dice.NextDouble();
                string name = ruined ? item.Ruin : item.Name;
                // Nothing stands in the water.
                if (relief.RiverDistance(at.x, at.z, 2f) < 1.3f) continue;
                // Every ruin looks from its own side, so two of a kind do not repeat each other.
                if (name != null) mesh.Add(name, Foot(at.x, at.z) + Vector3.up * item.Up, quarter * 90f + item.Turn + lean + (ruined ? 180f * dice.Next(2) : 0f), 1f, ruined ? light * 0.9f : light);
            }
            // A car or two in the yard, on the side that all the plans leave free.
            string[] cars = ruined ? BurntCars : dice.NextDouble() < 0.3 ? BrokenCars : WholeCars;
            for (int i = 0; rural && i < 2; i++)
            {
                if (dice.NextDouble() > 0.75) continue;
                Vector3 at = middle + turn * new Vector3(Spread(dice, 0.03f), 0f, i == 0 ? -0.95f : 0.90f);
                if (relief.RiverDistance(at.x, at.z, 2f) > 1.4f) mesh.Add(cars[dice.Next(cars.Length)], Foot(at.x, at.z), quarter * 90f + 180f * dice.Next(2) + Spread(dice, 14f), CarSize);
            }
            for (int side = 0; rural && side < 4; side++)
            {
                Quaternion face = Quaternion.Euler(0f, side * 90f, 0f);
                for (int i = -2; i <= 2; i++)
                {
                    Vector3 at = middle + face * new Vector3(i * 0.62f, 0f, 1.45f);
                    bool stands = dice.NextDouble() < (ruined ? 0.3 : 0.72);
                    if (i == 0 || !stands || relief.RoadDistance(at.x, at.z, 1f) < 0.7f || relief.RiverDistance(at.x, at.z, 2f) < 1.4f) continue;
                    mesh.Add("fence", Foot(at.x, at.z), side * 90f + Spread(dice, 2f));
                }
            }
            return mesh.ToMesh(ruined ? "Ruins" : "Town");
        }

        /// <summary>A piece of a city. Streets cross in the middle, tall blocks stand between four cells, low houses at the edge of the town.</summary>
        private void Quarter(VillageBatch mesh, System.Random dice, int x, int z, bool ruined)
        {
            const float yard = 0.98f, kerb = 0.33f;
            var middle = new Vector3((x + 0.5f) * Relief.CellSize, 0f, (z + 0.5f) * Relief.CellSize);
            bool City(int cx, int cz) => relief.At(cx, cz) == Terrain.City;
            bool Block(int cx, int cz) => City(cx, cz) && City(cx + 1, cz) && City(cx, cz + 1) && City(cx + 1, cz + 1);
            float light = (ruined ? 0.8f : 0.88f) + 0.2f * (float)dice.NextDouble();
            if (Block(x, z))
            {
                Vector3 at = middle + new Vector3(0.5f, 0f, 0.5f) * Relief.CellSize;
                float kind = Noise.Hash(x, z, 61);
                string name = kind < 0.3f ? "panel9" : kind < 0.55f ? "panel9b" : "panel5";
                Build(ruined ? name == "panel5" ? "ruin5" : "ruin9" : name, at, dice.Next(4) * 90f, 2.3f);
            }
            for (int side = 0; side < 4; side++)
            {
                int sx = side % 2 * 2 - 1, sz = side / 2 * 2 - 1;
                if (Block(sx > 0 ? x : x - 1, sz > 0 ? z : z - 1)) continue;
                // Two yards that meet at the border between cells share one long house.
                bool shared = City(x + sx, z);
                if (shared && sx < 0) continue;
                var at = middle + new Vector3(shared ? 0.5f * Relief.CellSize : sx * yard, 0f, sz * yard);
                string[] kinds = shared ? new[] { "flats", "shop", "flats" } : new[] { "twofloors", "brick", "twofloors" };
                string name = kinds[dice.Next(kinds.Length)];
                Build(ruined ? shared ? "ruinflats" : "ruin2" : name, at, shared ? sz > 0 ? 90f : -90f : dice.Next(4) * 90f, 1.7f);
            }
            string[] cars = ruined ? BurntCars : WholeCars;
            for (int side = 0; side < 4; side++)
            {
                if (dice.NextDouble() < 0.45) continue;
                Vector3 at = middle + Quaternion.Euler(0f, side * 90f, 0f) * new Vector3(kerb, 0f, 0.75f + 0.55f * (float)dice.NextDouble());
                if (relief.RiverDistance(at.x, at.z, 2f) > 1.4f && relief.RoadDistance(at.x, at.z, 1f) < 0.4f) mesh.Add(cars[dice.Next(cars.Length)], Foot(at.x, at.z), side * 90f + 180f * dice.Next(2) + Spread(dice, ruined ? 30f : 3f), CarSize);
            }

            void Build(string name, Vector3 at, float turn, float room)
            {
                if (relief.RiverDistance(at.x, at.z, 3f) > room) mesh.Add(name, Foot(at.x, at.z), turn, 1f, light);
            }
        }

        // Plants

        /// <summary>Trees leave a glade in the middle of a cell, so that a unit there stays in sight.</summary>
        private void PlantCell(int x, int z)
        {
            const int side = 7;
            for (int j = 0; j < side; j++)
            {
                for (int i = 0; i < side; i++)
                {
                    float dx = ((i + 0.5f + Spread(random, 0.42f)) / side - 0.5f) * Relief.CellSize, dz = ((j + 0.5f + Spread(random, 0.42f)) / side - 0.5f) * Relief.CellSize;
                    float away = Mathf.Sqrt(dx * dx + dz * dz), px = (x + 0.5f) * Relief.CellSize + dx, pz = (z + 0.5f) * Relief.CellSize + dz;
                    if (away < 0.85f) continue;
                    if (Dry(px, pz, 1.25f, 0.5f)) Tree(px, pz, (away < 1.1f ? 0.55f : 0.72f) + 0.42f * Next());
                    if (Next() < 0.35f && Dry(px, pz, 1.2f, 0.5f)) Plant(TreeKind.Bush, px + Spread(random, 0.15f), pz + Spread(random, 0.15f), 0.7f + 0.5f * Next());
                }
            }
        }

        /// <summary>Fruit trees and bushes in the corners of a village.</summary>
        private void Garden(int x, int z)
        {
            for (int i = 0; i < 14; i++)
            {
                float px = (x + 0.5f) * Relief.CellSize + (Next() < 0.5f ? -1f : 1f) * (1.3f + 0.22f * Next()), pz = (z + 0.5f) * Relief.CellSize + Spread(random, 1.5f);
                if (Next() < 0.5f) (px, pz) = (pz - (z + 0.5f) * Relief.CellSize + (x + 0.5f) * Relief.CellSize, px - (x + 0.5f) * Relief.CellSize + (z + 0.5f) * Relief.CellSize);
                if (!Dry(px, pz, 1.4f, 0.55f)) continue;
                if (Next() < 0.45f) Plant(TreeKind.Oak, px, pz, 0.4f + 0.25f * Next());
                else Plant(TreeKind.Bush, px, pz, 0.6f + 0.5f * Next());
            }
        }

        /// <summary>Trees along the streets of a city.</summary>
        private void Alley(int x, int z)
        {
            for (int i = 0; i < 14; i++)
            {
                float along = (0.62f + 0.85f * Next()) * (Next() < 0.5f ? -1f : 1f), aside = Next() < 0.5f ? -0.52f : 0.52f;
                float px = (x + 0.5f) * Relief.CellSize + (i % 2 == 0 ? along : aside), pz = (z + 0.5f) * Relief.CellSize + (i % 2 == 0 ? aside : along);
                if (Dry(px, pz, 1.4f, 0.3f)) Plant(i % 5 == 0 ? TreeKind.Poplar : TreeKind.Oak, px, pz, 0.38f + 0.22f * Next());
            }
        }

        private void PlantAround()
        {
            const float step = 1.4f;
            float x0 = -TreeReach, x1 = relief.Width + TreeReach, z1 = relief.Height + TreeReach;
            for (float z = -TreeReach; z < z1; z += step)
            {
                for (float x = x0; x < x1; x += step)
                {
                    float px = x + Next() * step, pz = z + Next() * step, chance = Next();
                    float outside = relief.Outside(px, pz);
                    if (outside < 0.4f) continue;
                    // Far woods are thinner: there the haze and the dark forest floor do the rest.
                    float density = Mathf.Lerp(0.95f, 0.5f, outside / 30f);
                    if (chance < relief.Forest(px, pz) * density) Tree(px, pz, 0.72f + 0.42f * Next());
                    else if (chance > 0.985f && Dry(px, pz, 1.6f, 0.8f)) Tree(px, pz, 0.75f);
                }
            }
        }

        /// <summary>Conifers climb the mountains as far as the rock lets them, and single trees stand on hills and meadows.</summary>
        private void PlantSlopes()
        {
            for (int i = 0; i < relief.Width * relief.Height * 1.4f; i++)
            {
                float x = Next() * relief.Width, z = Next() * relief.Height, chance = Next();
                Terrain terrain = relief.AtPoint(x, z);
                if (!Dry(x, z, 1.6f, 0.7f)) continue;
                if (terrain == Terrain.Mountain)
                {
                    float high = relief.Ground(x, z);
                    if (chance < Mathf.Lerp(1.3f, 0f, high / 5.5f) && relief.Steepness(x, z) < 1.05f && !NearMiddle(x, z, 0.6f)) Plant(Next() < 0.7f ? TreeKind.Spruce : TreeKind.Pine, x, z, 0.5f + 0.4f * Next());
                    continue;
                }
                if (terrain != Terrain.Plain || NearMiddle(x, z, 0.8f) || relief.Field(x, z, out _, out _) > 0.2f) continue;
                float wild = Noise.Value(x * 0.22f, z * 0.22f, 95);
                if (chance < 0.065f * wild) Tree(x, z, 0.55f + 0.45f * Next());
                else if (chance < 0.27f * wild) Plant(TreeKind.Bush, x, z, 0.5f + 0.8f * Next());
            }
        }

        /// <summary>Rows of trees between the fields and the road.</summary>
        private void PlantRoads()
        {
            for (int i = 0; i < relief.Width * relief.Height * 5; i++)
            {
                float x = Next() * relief.Width, z = Next() * relief.Height, away = relief.RoadDistance(x, z, 1.2f);
                if (away < 0.68f || away > 0.92f || Next() > 0.17f || !Dry(x, z, 1.6f, 0f) || NearMiddle(x, z, 0.6f)) continue;
                Terrain terrain = relief.AtPoint(x, z);
                if (terrain != Terrain.Road && terrain != Terrain.Highway && terrain != Terrain.Plain) continue;
                float alley = Noise.Value(x * 0.12f, z * 0.12f, 97);
                if (alley > 0.55f) Plant(TreeKind.Poplar, x, z, 0.95f + 0.35f * Next());
                else if (alley > 0.35f) Tree(x, z, 0.5f + 0.25f * Next());
                else Plant(TreeKind.Bush, x, z, 0.6f + 0.6f * Next());
            }
        }

        /// <summary>Free ground: not in water, on a road or in a shell hole.</summary>
        private bool Dry(float x, float z, float toRiver, float toRoad) =>
            relief.RiverDistance(x, z, toRiver + 0.1f) > toRiver && relief.RoadDistance(x, z, toRoad + 0.1f) >= toRoad && relief.Hollow(x, z, 1.5f) <= 0f;

        /// <summary>The place of a unit in its cell.</summary>
        private static bool NearMiddle(float x, float z, float reach)
        {
            float dx = Mathf.Repeat(x, Relief.CellSize) - Relief.CellSize / 2f, dz = Mathf.Repeat(z, Relief.CellSize) - Relief.CellSize / 2f;
            return dx * dx + dz * dz < reach * reach;
        }

        /// <param name="height">One is a grown tree.</param>
        private void Tree(float x, float z, float height)
        {
            // Kinds of trees grow in groups.
            bool conifer = Noise.Value(x * 0.35f, z * 0.35f, 90) + Spread(random, 0.25f) < 0.55f;
            float group = Noise.Value(x * 0.5f, z * 0.5f, 91) + Spread(random, 0.3f);
            Plant(conifer ? group < 0.5f ? TreeKind.Pine : TreeKind.Spruce : group < 0.45f ? TreeKind.Birch : TreeKind.Oak, x, z, height);
        }

        private void Plant(TreeKind kind, float x, float z, float height)
        {
            float ground = relief.Ground(x, z);
            if (ground > 16f) return;
            bool leafy = kind == TreeKind.Birch || kind == TreeKind.Oak;
            // The models are as tall as grown trees: 14 to 18 metres.
            float metre = height * VillageStock.Metre, wide = metre * (0.95f + 0.25f * Next());
            Color tint = Color.Lerp(Color.white, Autumn, leafy ? Mathf.Clamp01((Next() - 0.93f) * 8f) : 0f) * (0.75f + 0.4f * Next());
            woods.Plant(kind, random.Next(), new Vector3(x, ground - 0.02f, z), Next() * 360f, new Vector3(wide, metre, wide), tint, relief.Outside(x, z) > TreeDetailReach);
        }

        /// <summary>Grass grows in clumps: high along fields and water, dry on mown wheat, trodden down where a unit stands.</summary>
        private void ScatterGrass()
        {
            for (int i = 0; i < Mathf.RoundToInt(relief.Width * relief.Height * 23f); i++)
            {
                float x = Next() * (relief.Width + 6f) - 3f, z = Next() * (relief.Height + 6f) - 3f, chance = Next();
                float river = relief.RiverDistance(x, z, 2f), road = relief.RoadDistance(x, z, 0.8f);
                if (road < 0.44f || river < 1.12f || relief.Hollow(x, z, 1.1f) > 0f) continue;
                Terrain terrain = relief.AtPoint(x, z);
                if (terrain == Terrain.Bridge || IsUsed(terrain) && (terrain != Terrain.Village || chance < 0.75f)) continue;
                float field = relief.Field(x, z, out float kind, out _);
                if (field > 0.45f)
                {
                    if (kind < WheatKind && !NearMiddle(x, z, 0.35f)) meadow.Plant(GrassKind.Dry, x, z, 0.20f + 0.10f * Next(), random);
                    continue;
                }
                float clump = Noise.Value(x * 0.9f, z * 0.9f, 98) * 0.65f + Noise.Value(x * 0.21f, z * 0.21f, 99) * 0.45f;
                bool middle = NearMiddle(x, z, 0.45f), forest = relief.Forest(x, z) > 0.5f, wet = river < 1.55f || terrain == Terrain.Swamp && relief.Ground(x, z) > Relief.WaterLevel - 0.06f;
                if (relief.Ground(x, z) < Relief.WaterLevel - 0.06f) continue;
                if (!wet && chance > clump * (middle ? 0.6f : 1.15f) - (forest ? 0.25f : 0f)) continue;
                if (terrain == Terrain.Mountain && relief.Steepness(x, z) > 0.7f) continue;
                bool tall = !middle && (wet && Next() < 0.7f || field > 0.02f && Next() < 0.35f || clump > 0.72f && Next() < 0.2f);
                meadow.Plant(tall ? GrassKind.Tall : GrassKind.Lush, x, z, tall ? 0.24f + 0.14f * Next() : 0.20f + 0.14f * Next(), random);
            }
            // Bushes and young trees along the strips between fields.
            for (int i = 0; i < relief.Width * relief.Height * 2f; i++)
            {
                float x = Next() * relief.Width, z = Next() * relief.Height;
                float alongX = Mathf.Abs(x / Relief.ParcelX - Mathf.Round(x / Relief.ParcelX)) * Relief.ParcelX, alongZ = Mathf.Abs(z / Relief.ParcelZ - Mathf.Round(z / Relief.ParcelZ)) * Relief.ParcelZ;
                if (Mathf.Min(alongX, alongZ) > 0.16f || !Dry(x, z, 1.5f, 0.7f) || relief.Share(Terrain.Plain, x, z) < 0.6f) continue;
                if (Next() < 0.16f) Tree(x, z, 0.5f + 0.4f * Next());
                else Plant(TreeKind.Bush, x, z, 0.6f + 0.7f * Next());
            }
        }

        /// <summary>Fields of sunflowers in straight rows.</summary>
        private void Sunflowers()
        {
            for (float z = 0.1f; z < relief.Height; z += 0.23f)
            {
                for (float x = 0.1f; x < relief.Width; x += 0.21f)
                {
                    float px = x + Spread(random, 0.03f), pz = z + Spread(random, 0.03f);
                    if (relief.Field(px, pz, out float kind, out _) < 0.6f || kind < WheatKind || kind > SunflowerKind) continue;
                    // The place of a unit is trodden down.
                    if (relief.Hollow(px, pz, 1.2f) > 0f || NearMiddle(px, pz, 0.42f) || Next() < 0.08f) continue;
                    meadow.Plant(GrassKind.Sunflower, px, pz, 0.26f + 0.05f * Next(), random);
                }
            }
        }

        private void ScatterStones()
        {
            for (int i = 0; i < relief.Width * relief.Height * 5; i++)
            {
                float x = Next() * (relief.Width + 12f) - 6f, z = Next() * (relief.Height + 12f) - 6f;
                float mountain = Mathf.Clamp01(relief.Share(Terrain.Mountain, x, z) * 1.6f);
                float rocky = mountain * 0.30f + relief.LevelAtPoint(x, z) * 0.015f + relief.Share(Terrain.Quarry, x, z) * 0.18f + 0.005f;
                float river = relief.RiverDistance(x, z, 2f);
                bool shingle = river > 0.8f && river < 1.35f;
                if (shingle) rocky += 0.45f;
                if (Next() > rocky || relief.RoadDistance(x, z, 0.8f) < 0.55f || river < 0.6f || relief.AtPoint(x, z) == Terrain.Bridge) continue;
                float size = (0.03f + 0.10f * Next() * Next() + 0.24f * mountain * Mathf.Pow(Next(), 6f)) * (shingle ? 0.7f : 1f);
                bool big = size > 0.075f;
                if (big && (NearMiddle(x, z, 0.55f) || relief.Steepness(x, z) > 0.75f)) continue;
                string name = big ? size > 0.2f && Next() < 0.3f ? "boulder" : "rock" + random.Next(5) : "pebble" + random.Next(2);
                Batch(x, z).Add(name, Foot(x, z) + Vector3.down * (size * 0.12f), Quaternion.Euler(Spread(random, 14f), Next() * 360f, Spread(random, 14f)), Vector3.one * (size / (1.15f * VillageStock.Metre)), 0.8f + 0.45f * Next());
            }
        }

        // Villages and small things

        private void Hamlets()
        {
            var places = new[] { new Vector2(6f, -12f), new Vector2(-13f, 20f), new Vector2(relief.Width + 13f, 9f), new Vector2(27f, relief.Height + 12f), new Vector2(-18f, -9f), new Vector2(relief.Width + 18f, relief.Height + 8f), new Vector2(34f, -14f), new Vector2(relief.Width + 14f, 33f) };
            string[] kinds = { "hut0", "hut1", "brick", "wooden", "hut0", "twofloors", "barn", "brick", "hut1" };
            var taken = new List<Vector3>();
            for (int p = 0; p < places.Length; p++)
            {
                for (int i = 0; i < 26; i++)
                {
                    string name = i == 0 ? p % 2 == 0 ? "church" : "watertower" : kinds[random.Next(kinds.Length)];
                    float x = places[p].x + Spread(random, 5.2f), z = places[p].y + Spread(random, 5.2f);
                    bool busy = taken.Exists(t => (t - new Vector3(x, 0f, z)).sqrMagnitude < 1.9f);
                    if (busy || relief.Outside(x, z) < 1.5f || relief.Forest(x, z) > 0.3f || !Dry(x, z, 1.9f, 1.1f)) continue;
                    taken.Add(new Vector3(x, 0f, z));
                    Batch(x, z).Add(name, Foot(x, z), random.Next(4) * 90f + Spread(random, 12f), 1f, 0.85f + 0.3f * Next());
                }
            }
        }

        /// <summary>Cars that never got through: burnt ones where shells fell, broken and left ones along the roads.</summary>
        private void Wrecks()
        {
            string[] roadside = { "sedan2", "van1", "truck1", "sedan3", "truck2", "van2", "sedan0", "truck0", "sedan1", "van0" }, field = { "sedan3", "truck2", "van2", "truck1" };
            var taken = new List<Vector2>();
            for (int i = 0; i < 6000 && taken.Count < 72; i++)
            {
                float x = Next() * relief.Width, z = Next() * relief.Height, road = relief.RoadDistance(x, z, 1.2f);
                Terrain terrain = relief.AtPoint(x, z);
                bool beside = road > 0.46f && road < 0.62f;
                if (!beside && (road < 1.1f || terrain != Terrain.Plain || taken.Count % 3 != 0) || terrain == Terrain.Forest || terrain == Terrain.Swamp || IsUsed(terrain) || terrain == Terrain.Mountain) continue;
                if (NearMiddle(x, z, 0.5f) || relief.RiverDistance(x, z, 2f) < 1.6f || relief.Hollow(x, z, 2f) > 0f || relief.Steepness(x, z) > 0.3f) continue;
                if (taken.Exists(t => (t - new Vector2(x, z)).sqrMagnitude < 5.5f)) continue;
                taken.Add(new Vector2(x, z));
                string name = beside ? roadside[random.Next(roadside.Length)] : field[random.Next(field.Length)];
                bool burnt = name == "sedan3" || name == "truck2" || name == "van2";
                // Along the road, unless it was thrown aside.
                bool alongZ = relief.RoadDistance(x + 0.5f, z, 2f) + relief.RoadDistance(x - 0.5f, z, 2f) > relief.RoadDistance(x, z + 0.5f, 2f) + relief.RoadDistance(x, z - 0.5f, 2f);
                float turn = beside ? (alongZ ? 0f : 90f) + 180f * random.Next(2) + Spread(random, burnt ? 40f : 9f) : Next() * 360f;
                Lay(name, x, z, turn, CarSize);
                if (burnt) Burnt.Add(new Vector3(x, z, 0.42f));
                if (!burnt && Next() < 0.6f) continue;
                for (int part = 0; part < 3; part++)
                {
                    float px = x + Spread(random, 0.4f), pz = z + Spread(random, 0.4f);
                    if ((new Vector2(px, pz) - new Vector2(x, z)).magnitude > 0.24f) Lay(Next() < 0.6f ? "tyre" : "barrel", px, pz, Next() * 360f, 1.1f);
                }
            }
        }

        /// <summary>Concrete blocks, hedgehogs and sandbags beside the bridges and crossroads, bus stops near villages, heaps of rubbish.</summary>
        private void Roadblocks()
        {
            foreach (Relief.Crossing bridge in relief.Bridges)
            {
                if (!bridge.Road) continue;
                for (int end = -1; end <= 1; end += 2)
                {
                    float half = Mathf.Min(bridge.HalfDeck, 0.6f), turn = bridge.AlongX ? 90f : 0f;
                    Guard("sandbags", 1.05f, half + 0.12f, turn + (end < 0 ? 0f : 180f));
                    Guard("crate", 0.92f, half + 0.10f, 20f);
                    for (int i = 0; i < 3; i++) Guard("barrier", 0.95f + i * 0.21f, 0.04f - half, turn + 90f + Spread(random, 8f));
                    for (int i = 0; i < 3; i++) Guard("hedgehog", 1.05f + Spread(random, 0.06f), -half - 0.22f - i * 0.2f, Next() * 360f);

                    void Guard(string name, float past, float aside, float angle)
                    {
                        Vector2 at = bridge.AtEnd(end, past, end * aside);
                        Post(name, at.x, at.y, angle, 1.2f);
                    }
                }
            }
            for (int z = 0; z < relief.Rows; z++)
            {
                for (int x = 0; x < relief.Columns; x++)
                {
                    float mx = (x + 0.5f) * Relief.CellSize, mz = (z + 0.5f) * Relief.CellSize, chance = Next();
                    Terrain terrain = relief.At(x, z);
                    if (terrain == Terrain.Road)
                    {
                        bool alongZ = relief.At(x, z + 1) == Terrain.Road && relief.At(x, z - 1) == Terrain.Road, alongX = relief.At(x + 1, z) == Terrain.Road && relief.At(x - 1, z) == Terrain.Road;
                        if (alongZ == alongX) continue;
                        bool village = Rules.IsUrban(relief.At(x + 1, z)) || Rules.IsUrban(relief.At(x - 1, z)) || Rules.IsUrban(relief.At(x, z + 1)) || Rules.IsUrban(relief.At(x, z - 1));
                        if (village && chance < 0.6f) Post("busstop", mx + (alongZ ? -0.68f : 0.3f), mz + (alongZ ? 0.3f : 0.68f), alongZ ? -90f : 0f, 1f);
                        else if (chance > 0.90f) for (int i = 0; i < 4; i++) Post("hedgehog", mx + (alongZ ? -0.72f + i * 0.02f : i * 0.21f - 0.3f), mz + (alongZ ? i * 0.21f - 0.3f : -0.72f), Next() * 360f, 1.2f);
                    }
                    else if (terrain == Terrain.Village || terrain == Terrain.Ruins)
                    {
                        if (chance < 0.5f) Post("booth", mx + 1.45f, mz + 0.35f, 90f, 0.8f);
                        if (chance > 0.4f) Post("dump", mx - 1.42f, mz + 0.40f, Next() * 360f, 0.8f);
                    }
                    else if (terrain == Terrain.Plain && chance < 0.05f)
                    {
                        float angle = Next() * 6.28f, px = mx + Mathf.Cos(angle) * 1.1f, pz = mz + Mathf.Sin(angle) * 1.1f;
                        Post("sandbags", px, pz, Next() * 360f, 1.2f);
                        Post("crate", px + 0.05f, pz + 0.05f, Next() * 360f, 1.2f);
                        Post("barrel", px - 0.2f, pz + 0.12f, 0f, 1.1f);
                    }
                }
            }

            void Post(string name, float x, float z, float turn, float size)
            {
                if (relief.RiverDistance(x, z, 2f) > 1.25f && relief.RoadDistance(x, z, 0.5f) > 0.3f && relief.Hollow(x, z, 1.4f) <= 0f && relief.Steepness(x, z) < 0.6f) Lay(name, x, z, turn, size);
            }
        }

        /// <summary>Fallen trunks and stumps in the forests, stacks of logs beside them.</summary>
        private void Timber()
        {
            for (int z = 0; z < relief.Rows; z++)
            {
                for (int x = 0; x < relief.Columns; x++)
                {
                    Terrain terrain = relief.At(x, z);
                    bool forest = terrain == Terrain.Forest;
                    bool edge = !forest && terrain == Terrain.Plain && (relief.At(x + 1, z) == Terrain.Forest || relief.At(x - 1, z) == Terrain.Forest || relief.At(x, z + 1) == Terrain.Forest || relief.At(x, z - 1) == Terrain.Forest);
                    if (terrain == Terrain.Swamp) DeadWood(x, z);
                    if (!forest && !edge && !(terrain == Terrain.Plain && Next() < 0.12f)) continue;
                    int count = forest ? 3 : 2;
                    for (int i = 0; i < count; i++)
                    {
                        float angle = Next() * 6.28f, away = (forest ? 0.7f : 0.95f) + 0.35f * Next(), chance = Next();
                        float px = (x + 0.5f) * Relief.CellSize + Mathf.Cos(angle) * away, pz = (z + 0.5f) * Relief.CellSize + Mathf.Sin(angle) * away;
                        if (!Dry(px, pz, 1.7f, 0.85f) || relief.Steepness(px, pz) > 0.35f) continue;
                        string name = chance < 0.4f ? "fallen" + random.Next(2) : chance < 0.82f || forest ? "stump" : "logs";
                        // Long things lie along the slope and around the unit, not across its place.
                        float turn = 90f - angle * Mathf.Rad2Deg + 90f + Spread(random, 18f), size = name == "logs" ? 0.75f : name == "stump" ? 0.7f + 0.3f * Next() : 1.1f + 0.5f * Next();
                        Lay(name, px, pz, turn, size);
                    }
                }
            }
        }

        /// <summary>Bare trunks and bushes on the hummocks of a swamp.</summary>
        private void DeadWood(int x, int z)
        {
            for (int i = 0; i < 9; i++)
            {
                float px = (x + Next()) * Relief.CellSize, pz = (z + Next()) * Relief.CellSize;
                if (NearMiddle(px, pz, 0.55f) || !Dry(px, pz, 1.4f, 0.6f) || relief.Ground(px, pz) < Relief.WaterLevel) continue;
                Lay(Next() < 0.6f ? "stump" : "fallen" + random.Next(2), px, pz, Next() * 360f, 0.7f + 0.4f * Next());
            }
        }

        /// <summary>Bales on mown wheat, and a stack of hay on some meadows.</summary>
        private void Hay()
        {
            for (int i = 0; i < relief.Width * relief.Height * 0.45f; i++)
            {
                float x = Next() * relief.Width, z = Next() * relief.Height, field = relief.Field(x, z, out float kind, out _);
                if (NearMiddle(x, z, 0.6f) || !Dry(x, z, 1.8f, 0.8f) || relief.Steepness(x, z) > 0.35f) continue;
                if (field > 0.6f && kind < WheatKind) Lay("bale", x, z, Next() * 360f, 1.1f);
                else if (field < 0.05f && relief.AtPoint(x, z) == Terrain.Plain && Next() < 0.05f) Lay("stack", x, z, 0f, 0.9f);
            }
        }

        /// <summary>Puts a thing on the land and tilts it as the land goes.</summary>
        private void Lay(string name, float x, float z, float turn, float size)
        {
            const float reach = 0.25f;
            var up = new Vector3(relief.Ground(x - reach, z) - relief.Ground(x + reach, z), 2f * reach, relief.Ground(x, z - reach) - relief.Ground(x, z + reach));
            Batch(x, z).Add(name, Foot(x, z), Quaternion.FromToRotation(Vector3.up, up.normalized) * Quaternion.Euler(0f, turn, 0f), Vector3.one * size, 0.85f + 0.3f * Next());
        }

        /// <summary>A power line along every straight piece of road.</summary>
        private void Wires()
        {
            for (int x = 0; x < relief.Columns; x++) Line(x, 0, 0, 1, relief.Rows);
            for (int z = 0; z < relief.Rows; z++) Line(0, z, 1, 0, relief.Columns);

            void Line(int x, int z, int dx, int dz, int count)
            {
                Vector3? last = null;
                int lastAt = 0;
                var across = new Vector3(dz, 0f, -dx);
                for (int i = 0; i < count; i++, x += dx, z += dz)
                {
                    bool along = relief.At(x, z) == Terrain.Road && (IsRoad(x + dx, z + dz) || IsRoad(x - dx, z - dz));
                    if (!along) continue;
                    var at = new Vector3((x + 0.5f) * Relief.CellSize, 0f, (z + 0.5f) * Relief.CellSize) + across * 0.86f;
                    if (relief.RiverDistance(at.x, at.z, 1.5f) < 1.3f || relief.RoadDistance(at.x, at.z, 0.6f) < 0.5f) continue;
                    Vector3 foot = Foot(at.x, at.z);
                    Batch(at.x, at.z).Add("pole", foot, dx == 0 ? 0f : 90f);
                    if (last != null && i - lastAt <= 3)
                    {
                        for (int wire = -1; wire <= 1; wire++)
                        {
                            Vector3 top = new Vector3(0f, (wire == 0 ? 9.2f : 8.6f) * VillageStock.Metre, 0f) + across * (wire * 0.9f * VillageStock.Metre);
                            Sag(last.Value + top, foot + top);
                        }
                    }
                    last = foot;
                    lastAt = i;
                }
            }

            void Sag(Vector3 from, Vector3 to)
            {
                const int parts = 5;
                float depth = Vector3.Distance(from, to) * 0.035f;
                Vector3 before = from;
                for (int i = 1; i <= parts; i++)
                {
                    float t = i / (float)parts;
                    Vector3 next = Vector3.Lerp(from, to, t) + Vector3.down * (4f * depth * t * (1f - t));
                    Chunk(from.x, from.z).Beam(before, next, 0.007f, 0.007f, Wire);
                    before = next;
                }
            }

            bool IsRoad(int x, int z) => x >= 0 && z >= 0 && x < relief.Columns && z < relief.Rows && relief.At(x, z) == Terrain.Road;
        }

        private Vector3 Foot(float x, float z) => new Vector3(x, relief.Ground(x, z), z);

        private VillageBatch Batch(float x, float z)
        {
            var key = new Vector2Int(Mathf.FloorToInt(x / ChunkSize), Mathf.FloorToInt(z / ChunkSize));
            if (!batches.TryGetValue(key, out VillageBatch batch)) batches[key] = batch = new VillageBatch(stock);
            return batch;
        }

        private MeshBuilder Chunk(float x, float z)
        {
            var key = new Vector2Int(Mathf.FloorToInt(x / ChunkSize), Mathf.FloorToInt(z / ChunkSize));
            if (!chunks.TryGetValue(key, out MeshBuilder chunk)) chunks[key] = chunk = new MeshBuilder();
            return chunk;
        }

        private float Next() => (float)random.NextDouble();

        private static float Spread(System.Random dice, float reach) => ((float)dice.NextDouble() * 2f - 1f) * reach;
    }
}

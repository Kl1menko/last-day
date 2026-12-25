using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Front.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    [Serializable]
    public struct LandscapeMaterials
    {
        public Material Ground, Props, Grass, Water, Mist, Smoke, Fire, Blast;
        public TreeArt Trees;
        public VillageArt Village;
    }

    /// <summary>The visible land with its river, scenery and mist, and the fog of war lying on it.</summary>
    public sealed class Landscape
    {
        private const int CoverSize = 2048;
        private const float CoverMargin = 40f;
        private const int HeightSize = 256;
        private const float FogFade = 0.45f;

        private readonly Transform root;
        private readonly LandscapeMaterials materials;
        private readonly Relief relief;
        private readonly Scenery scenery;
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly Dictionary<Cell, bool> towns = new Dictionary<Cell, bool>();
        private readonly Dictionary<Cell, MeshFilter> townViews = new Dictionary<Cell, MeshFilter>();
        private readonly Texture2D detail;
        private readonly Texture2D fog;
        private readonly Color32[] detailPixels = new Color32[CoverSize * CoverSize];
        private readonly float[] hidden;
        private readonly float[] hiddenGoal;
        private readonly Color32[] fogPixels;
        private bool fogReady;

        public Landscape(Transform root, LandscapeMaterials materials, Board board)
        {
            this.root = root;
            this.materials = materials;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            relief = new Relief(board);
            var woods = new Woods(materials.Trees);
            var stock = new VillageStock(materials.Village);
            scenery = new Scenery(relief, woods, stock);

            BuildGround();
            foreach (Mesh mesh in scenery.Build()) Add("Scenery", mesh, materials.Props, true);
            foreach (Mesh mesh in scenery.BuildVillage()) Add("Village", mesh, materials.Village.Material, true);
            foreach (Mesh mesh in scenery.BuildGrass()) Add("Grass", mesh, materials.Grass, false);
            BuildPits();
            foreach (Mesh mesh in woods.Build(root)) owned.Add(mesh);
            // Without the material the board stays clear.
            if (materials.Mist != null) BuildMist();

            detail = NewTexture(CoverSize, CoverSize, TextureWrapMode.Clamp);
            PaintCover();
            foreach (Vector3 place in scenery.Burnt) Scorch(place.x, place.y, place.z, 230f);
            Upload(detail, detailPixels);
            fog = NewTexture(board.Width + 2, board.Height + 2, TextureWrapMode.Clamp);
            hidden = new float[fog.width * fog.height];
            hiddenGoal = new float[hidden.Length];
            fogPixels = new Color32[hidden.Length];
            Shader.SetGlobalTexture("_FrontFog", fog);
            Shader.SetGlobalTexture("_FrontNoise", BuildNoise());
            Shader.SetGlobalVector("_FrontBoard", new Vector4(relief.Width, relief.Height, Relief.CellSize, 0f));
            Relief.Current = relief;
            Debug.Log($"Land is ready in {clock.ElapsedMilliseconds} ms");
        }

        public bool Fits(Board board) => relief.Fits(board);

        public void Destroy()
        {
            foreach (UnityEngine.Object item in owned) UnityEngine.Object.Destroy(item);
            foreach (MeshFilter town in townViews.Values) UnityEngine.Object.Destroy(town.sharedMesh);
            UnityEngine.Object.Destroy(root.gameObject);
        }

        public void Refresh(Board board, Func<Cell, bool> isVisible)
        {
            bool scorched = false;
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    hiddenGoal[(y + 1) * fog.width + x + 1] = isVisible(cell) ? 0f : 1f;
                    Terrain terrain = board[cell];
                    if (Scenery.IsBuilt(terrain)) scorched |= ShowTown(cell, terrain == Terrain.Ruins);
                }
            }
            if (scorched) Upload(detail, detailPixels);
            if (!fogReady) SettleFog();
        }

        /// <summary>Another player looks now: the old fog must not be seen even for a moment.</summary>
        public void SettleFog()
        {
            fogReady = true;
            Array.Copy(hiddenGoal, hidden, hidden.Length);
            UploadFog();
        }

        public void Update(float deltaTime)
        {
            bool changed = false;
            for (int i = 0; i < hidden.Length; i++)
            {
                if (hidden[i] == hiddenGoal[i]) continue;
                hidden[i] = Mathf.MoveTowards(hidden[i], hiddenGoal[i], deltaTime / FogFade);
                changed = true;
            }
            if (changed) UploadFog();
        }

        private void UploadFog()
        {
            for (int i = 0; i < hidden.Length; i++) fogPixels[i] = new Color32((byte)(hidden[i] * 255f), 0, 0, 255);
            Upload(fog, fogPixels);
        }

        private bool ShowTown(Cell cell, bool ruined)
        {
            if (towns.TryGetValue(cell, out bool shown) && shown == ruined) return false;
            towns[cell] = ruined;
            if (!townViews.TryGetValue(cell, out MeshFilter view))
            {
                townViews[cell] = view = Add("Town", null, materials.Village.Material, true);
            }
            UnityEngine.Object.Destroy(view.sharedMesh);
            view.sharedMesh = scenery.Town(cell.X, cell.Y, ruined);
            Scorch((cell.X + 0.5f) * Relief.CellSize, (cell.Y + 0.5f) * Relief.CellSize, 0.75f * Relief.CellSize, ruined ? 200f : 0f);
            return true;
        }

        private void Scorch(float atX, float atZ, float size, float strength)
        {
            int reach = Mathf.CeilToInt(size / PixelStep(0));
            int cx = Mathf.RoundToInt((atX + CoverMargin) / PixelStep(0)), cz = Mathf.RoundToInt((atZ + CoverMargin) / PixelStep(1));
            for (int z = cz - reach; z <= cz + reach; z++)
            {
                for (int x = cx - reach; x <= cx + reach; x++)
                {
                    float away = new Vector2(x - cx, z - cz).magnitude / reach;
                    detailPixels[z * CoverSize + x].g = (byte)(strength * (1f - Relief.Smooth(0.4f, 1f, away)));
                }
            }
        }

        // Ground and water

        private void BuildGround()
        {
            float[] xs = Lines(relief.Width), zs = Lines(relief.Height);
            int columns = xs.Length, count = columns * zs.Length;
            var vertices = new Vector3[count];
            var wet = new Color[count];
            var nearRiver = new bool[count];
            Parallel.For(0, zs.Length, j =>
            {
                for (int i = 0; i < columns; i++)
                {
                    // Under an old hole the ground lies deeper, so the finer mesh of the hole always covers it.
                    float y = relief.Ground(xs[i], zs[j]) - (relief.Hollow(xs[i], zs[j], 0.9f) > 0f ? 0.07f : 0f);
                    int index = j * columns + i;
                    vertices[index] = new Vector3(xs[i], y, zs[j]);
                    wet[index] = new Color(Mathf.Clamp01(Relief.WaterLevel - y), 0f, 0f);
                    nearRiver[index] = y < Relief.WaterLevel + 0.02f && (relief.RiverDistance(xs[i], zs[j], 3f) < 1.8f || relief.Swamp(xs[i], zs[j]) > 0.05f);
                }
            });

            var land = new List<int>(count * 6);
            var water = new List<int>();
            for (int j = 0; j < zs.Length - 1; j++)
            {
                for (int i = 0; i < columns - 1; i++)
                {
                    int a = j * columns + i, b = a + 1, c = a + columns, d = c + 1;
                    AddQuad(land, a, b, c, d);
                    if (nearRiver[a] || nearRiver[b] || nearRiver[c] || nearRiver[d]) AddQuad(water, a, b, c, d);
                }
            }
            Mesh ground = NewMesh("Ground", vertices, land);
            ground.RecalculateNormals();
            Add("Ground", ground, materials.Ground, true);

            for (int i = 0; i < count; i++) vertices[i].y = Relief.WaterLevel;
            Mesh river = NewMesh("River", vertices, water);
            river.colors = wet;
            Add("River", river, materials.Water, false);
        }

        /// <summary>Grid lines: dense on the board, wider and wider towards the horizon.</summary>
        private static float[] Lines(float size)
        {
            const float fine = 0.2f, border = 4f;
            var outer = new List<float>();
            float step = fine;
            for (float at = border; at < Relief.Reach;)
            {
                step = Mathf.Min(step * 1.12f, 1.8f);
                at += step;
                outer.Add(at);
            }
            var lines = new List<float>();
            for (int i = outer.Count - 1; i >= 0; i--) lines.Add(-outer[i]);
            int inner = Mathf.RoundToInt((size + 2f * border) / fine);
            for (int i = 0; i <= inner; i++) lines.Add(i * fine - border);
            foreach (float at in outer) lines.Add(size + at);
            return lines.ToArray();
        }

        private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(b);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(d);
        }

        private void BuildPits()
        {
            var parts = new CombineInstance[relief.Pits.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                Relief.Pit pit = relief.Pits[i];
                parts[i].mesh = Craters.Hole(relief, pit.X, pit.Z, pit.Size, pit.Seed, relief.Field(pit.X, pit.Z, out _, out _) > 0.4f ? 0f : 0.35f + 0.65f * Noise.Hash(pit.Seed, 3));
                parts[i].transform = Matrix4x4.identity;
            }
            var pits = new Mesh { name = "Old craters", indexFormat = IndexFormat.UInt32 };
            pits.CombineMeshes(parts);
            foreach (CombineInstance part in parts) UnityEngine.Object.Destroy(part.mesh);
            Add("Old craters", pits, materials.Props, false);
        }

        /// <summary>A box over all the land. The shader fills it with mist that follows the heights stored here.</summary>
        private void BuildMist()
        {
            const float reach = Relief.Reach + 5f;
            var center = new Vector3(relief.Width / 2f, 2f, relief.Height / 2f);
            var half = new Vector3(reach + relief.Width / 2f, 2.5f, reach + relief.Height / 2f);
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                corners[i] = center + Vector3.Scale(half, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
            }
            var triangles = new List<int>();
            AddQuad(triangles, 0, 2, 1, 3);
            AddQuad(triangles, 4, 5, 6, 7);
            AddQuad(triangles, 0, 1, 4, 5);
            AddQuad(triangles, 2, 6, 3, 7);
            AddQuad(triangles, 0, 4, 2, 6);
            AddQuad(triangles, 1, 3, 5, 7);
            Add("Mist", NewMesh("Mist", corners, triangles), materials.Mist, false);

            var heights = new float[HeightSize * HeightSize];
            float stepX = (relief.Width + 2f * CoverMargin) / HeightSize, stepZ = (relief.Height + 2f * CoverMargin) / HeightSize;
            Parallel.For(0, HeightSize, j =>
            {
                for (int i = 0; i < HeightSize; i++) heights[j * HeightSize + i] = relief.Ground((i + 0.5f) * stepX - CoverMargin, (j + 0.5f) * stepZ - CoverMargin);
            });
            var texture = new Texture2D(HeightSize, HeightSize, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp };
            owned.Add(texture);
            texture.SetPixelData(heights, 0);
            texture.Apply();
            Shader.SetGlobalTexture("_FrontHeight", texture);
        }

        // Textures

        private float PixelStep(int axis) => ((axis == 0 ? relief.Width : relief.Height) + 2f * CoverMargin) / CoverSize;

        private void PaintCover()
        {
            Color32[] cover = new Color32[CoverSize * CoverSize], made = new Color32[CoverSize * CoverSize];
            float stepX = PixelStep(0), stepZ = PixelStep(1);
            // Far land is painted in blocks: nobody sees it closely, and it is most of the texture.
            const int block = 4;
            const float close = 5.5f;
            Parallel.For(0, CoverSize / block, j =>
            {
                for (int i = 0; i < CoverSize / block; i++)
                {
                    int left = i * block, low = j * block;
                    if (relief.Outside((left + 2) * stepX - CoverMargin, (low + 2) * stepZ - CoverMargin) < close)
                    {
                        for (int n = 0; n < block * block; n++) Paint(left + n % block, low + n / block, 0.5f);
                        continue;
                    }
                    Paint(left, low, block / 2f);
                    for (int n = 1; n < block * block; n++)
                    {
                        cover[(low + n / block) * CoverSize + left + n % block] = cover[low * CoverSize + left];
                        detailPixels[(low + n / block) * CoverSize + left + n % block] = detailPixels[low * CoverSize + left];
                        made[(low + n / block) * CoverSize + left + n % block] = made[low * CoverSize + left];
                    }
                }
            });

            void Paint(int i, int j, float middle)
            {
                float x = (i + middle) * stepX - CoverMargin, z = (j + middle) * stepZ - CoverMargin;
                float field = relief.Field(x, z, out float kind, out float direction);
                float forest = relief.Forest(x, z);
                float road = 1f - relief.RoadDistance(x, z, 0.5f) / 0.5f;
                float town = relief.Outside(x, z) > 2f ? 0f : relief.Share(Terrain.Village, x, z) + relief.Share(Terrain.Ruins, x, z);
                float paved = relief.Outside(x, z) > 2f ? 0f : relief.Share(Terrain.Base, x, z) + relief.Share(Terrain.Port, x, z) + 0.55f * relief.Share(Terrain.City, x, z);
                float bank = 1f - Relief.Smooth(1.05f, 1.75f, relief.RiverDistance(x, z, 2f));
                cover[j * CoverSize + i] = Pack(forest, field * (1f - forest), road, town);
                made[j * CoverSize + i] = Pack(1f - relief.HighwayDistance(x, z, 0.6f) / 0.6f, relief.Swamp(x, z), relief.Share(Terrain.Quarry, x, z), paved);
                detailPixels[j * CoverSize + i] = Pack(bank, 0f, kind, direction);
            }

            Texture2D coverTexture = NewTexture(CoverSize, CoverSize, TextureWrapMode.Clamp);
            Upload(coverTexture, cover);
            Texture2D madeTexture = NewTexture(CoverSize, CoverSize, TextureWrapMode.Clamp);
            Upload(madeTexture, made);
            Shader.SetGlobalTexture("_FrontMade", madeTexture);
            Upload(detail, detailPixels);
            Shader.SetGlobalTexture("_FrontCover", coverTexture);
            Shader.SetGlobalTexture("_FrontDetail", detail);
            Shader.SetGlobalVector("_FrontLand", new Vector4(-CoverMargin, -CoverMargin, stepX * CoverSize, stepZ * CoverSize));
        }

        /// <summary>Four independent tiling noises, stretched to the full range.</summary>
        private Texture2D BuildNoise()
        {
            const int size = 256, period = 8;
            var values = new float[4][];
            Parallel.For(0, 4, channel =>
            {
                values[channel] = new float[size * size];
                float low = 1f, high = 0f;
                for (int i = 0; i < size * size; i++)
                {
                    float value = Noise.Fractal(i % size * period / (float)size, i / size * period / (float)size, 5, 200 + channel * 10, period);
                    values[channel][i] = value;
                    low = Mathf.Min(low, value);
                    high = Mathf.Max(high, value);
                }
                for (int i = 0; i < size * size; i++) values[channel][i] = (values[channel][i] - low) / (high - low);
            });
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Pack(values[0][i], values[1][i], values[2][i], values[3][i]);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat };
            owned.Add(texture);
            Upload(texture, pixels);
            return texture;
        }

        private static Color32 Pack(float r, float g, float b, float a) =>
            new Color32(ToByte(r), ToByte(g), ToByte(b), ToByte(a));

        private static byte ToByte(float value) => (byte)(Mathf.Clamp01(value) * 255f + 0.5f);

        private Texture2D NewTexture(int width, int height, TextureWrapMode wrap)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true) { wrapMode = wrap };
            owned.Add(texture);
            return texture;
        }

        private static void Upload(Texture2D texture, Color32[] pixels)
        {
            texture.SetPixels32(pixels);
            texture.Apply();
        }

        private static Mesh NewMesh(string name, Vector3[] vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, vertices = vertices };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private MeshFilter Add(string name, Mesh mesh, Material material, bool shadows)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(root, false);
            var filter = item.GetComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            if (mesh != null) owned.Add(mesh);
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return filter;
        }
    }
}

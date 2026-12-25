using System;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    /// <summary>
    /// Holes left by shells for the rest of the match. A player sees only those in sight or seen before,
    /// otherwise the ground itself would give away a strike hidden in the fog of war.
    /// </summary>
    public sealed class Craters
    {
        private const int Rings = 12;
        private const int Sectors = 26;

        private sealed class Crater
        {
            public Cell Cell;
            public int Turn;
            public GameObject View;
            public readonly bool[] SeenBy = new bool[2];
        }

        private readonly Transform root;
        private readonly Material material;
        private readonly Dictionary<(int, Cell, int), Crater> craters = new Dictionary<(int, Cell, int), Crater>();
        private readonly List<Mesh> meshes = new List<Mesh>();

        public Craters(Transform root, Material material)
        {
            this.root = root;
            this.material = material;
        }

        public void Destroy()
        {
            foreach (Mesh mesh in meshes) UnityEngine.Object.Destroy(mesh);
        }

        /// <summary>Both players and every replay report the same shell, but it leaves one hole.</summary>
        public void Add(Board board, TurnEvent landed, int turn, Side? knownTo)
        {
            Terrain terrain = board[landed.To];
            if (terrain == Terrain.River || terrain == Terrain.Bridge) return;
            var key = (turn, landed.To, landed.UnitId);
            if (!craters.TryGetValue(key, out Crater crater))
            {
                int seed = turn * 37 + landed.UnitId;
                craters[key] = crater = new Crater { Cell = landed.To, Turn = turn, View = Dig(landed.To, terrain, seed) };
            }
            if (knownTo != null) crater.SeenBy[(int)knownTo.Value] = true;
        }

        /// <summary>During a replay holes of that turn wait until their shells land again.</summary>
        public void Refresh(Side? viewer, Func<Cell, bool> isVisible, int? playedTurn, HashSet<(int, Cell, int)> landed)
        {
            foreach (KeyValuePair<(int, Cell, int), Crater> pair in craters)
            {
                Crater crater = pair.Value;
                bool happened = playedTurn == null || crater.Turn < playedTurn || landed.Contains(pair.Key);
                if (happened && viewer != null && isVisible(crater.Cell)) crater.SeenBy[(int)viewer.Value] = true;
                crater.View.SetActive(happened && (viewer == null || crater.SeenBy[(int)viewer.Value]));
            }
        }

        private GameObject Dig(Cell cell, Terrain terrain, int seed)
        {
            float size = Scenery.IsBuilt(terrain) ? 0.5f : 0.66f;
            float cx = (cell.X + 0.5f + (Noise.Hash(cell.X, cell.Y, seed) - 0.5f) * 0.45f) * Relief.CellSize;
            float cz = (cell.Y + 0.5f + (Noise.Hash(cell.X, cell.Y, seed + 1) - 0.5f) * 0.45f) * Relief.CellSize;
            Mesh mesh = Hole(Relief.Current, cx, cz, size, seed, 0f);
            meshes.Add(mesh);

            var view = new GameObject("Crater", typeof(MeshFilter), typeof(MeshRenderer));
            view.transform.SetParent(root, false);
            view.GetComponent<MeshFilter>().sharedMesh = mesh;
            view.GetComponent<MeshRenderer>().sharedMaterial = material;
            view.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return view;
        }

        /// <param name="age">0 for a fresh hole, 1 for one with grass coming back.</param>
        public static Mesh Hole(Relief relief, float cx, float cz, float size, int seed, float age)
        {

            var shape = new Vector3[(Rings + 1) * (Sectors + 1)];
            var ground = new Vector3[shape.Length];
            var colors = new Color[shape.Length];
            var triangles = new List<int>();
            for (int ring = 0; ring <= Rings; ring++)
            {
                for (int sector = 0; sector <= Sectors; sector++)
                {
                    int index = ring * (Sectors + 1) + sector;
                    float angle = sector * 2f * Mathf.PI / Sectors, t = ring / (float)Rings;
                    float dx = Mathf.Cos(angle), dz = Mathf.Sin(angle);
                    float rough = Noise.Value(dx * 2.3f + seed, dz * 2.3f + t * 3f, 14);
                    float radius = t * size * (0.8f + 0.4f * Noise.Value(dx * 1.7f + seed, dz * 1.7f, 15));
                    float x = cx + dx * radius, z = cz + dz * radius;

                    // The rim stands a little above the grass. The light sees a deeper bowl than there really is.
                    float rim = Mathf.Exp(-Mathf.Pow((t - 0.55f) / 0.17f, 2f));
                    float skirt = Relief.Smooth(0.72f, 1f, t);
                    float lift = 0.008f + rim * (0.024f + 0.022f * rough) - skirt * 0.03f;
                    float bowl = -0.2f * (1f - Relief.Smooth(0.05f, 0.55f, t)) + rim * (0.05f + 0.03f * rough) - skirt * 0.02f;
                    ground[index] = new Vector3(x, relief.Ground(x, z) + lift, z);
                    shape[index] = new Vector3(x, bowl, z);
                    Color soil = Color.Lerp(new Color(0.02f, 0.017f, 0.014f), new Color(0.17f, 0.115f, 0.07f), Relief.Smooth(0.1f, 0.6f, t) * (0.55f + 0.6f * rough));
                    soil = Color.Lerp(soil, new Color(0.085f, 0.095f, 0.036f) * (0.7f + 0.6f * rough), age * Relief.Smooth(0.35f, 0.75f, rough + t * 0.35f));
                    colors[index] = Color.Lerp(soil, new Color(0.10f, 0.095f, 0.045f), skirt);
                    if (ring == Rings || sector == Sectors) continue;
                    int next = index + Sectors + 1;
                    triangles.AddRange(new[] { index, index + 1, next, index + 1, next + 1, next });
                }
            }
            var mesh = new Mesh { name = "Crater", vertices = shape, colors = colors, uv = new Vector2[shape.Length] };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < normals.Length; i++)
            {
                if (normals[i].y < 0f) normals[i] = -normals[i];
                if (i <= Sectors) normals[i] = Vector3.up;
            }
            mesh.vertices = ground;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

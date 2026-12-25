using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Front.Game
{
    /// <summary>Buildings, bridges and small things: the models of Tools/make_village.py and their material.</summary>
    [Serializable]
    public struct VillageArt
    {
        /// <summary>Meshes in metres; need Read/Write.</summary>
        public Mesh[] Models;
        public Material Material;
    }

    /// <summary>Copies of the village models joined into one mesh.</summary>
    public sealed class VillageBatch
    {
        private readonly VillageStock stock;
        private readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        private readonly List<Vector4> uvs = new List<Vector4>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();

        public VillageBatch(VillageStock stock) => this.stock = stock;

        public void Add(string name, Vector3 foot, float turn, float size = 1f, float light = 1f) =>
            Add(name, foot, Quaternion.Euler(0f, turn, 0f), Vector3.one * size, light);

        public void Add(string name, Vector3 foot, Quaternion turn, Vector3 size, float light)
        {
            VillageStock.Model model = stock.Find(name);
            // A missing model must not stop the match.
            if (model == null) return;
            var place = Matrix4x4.TRS(foot, turn, size * VillageStock.Metre);
            int start = vertices.Count;
            for (int i = 0; i < model.Vertices.Length; i++)
            {
                vertices.Add(place.MultiplyPoint3x4(model.Vertices[i]));
                normals.Add(turn * model.Normals[i]);
                uvs.Add(model.Uvs[i]);
                colors.Add(model.Colors[i] * light);
            }
            foreach (int index in model.Triangles) triangles.Add(start + index);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }

    public sealed class VillageStock
    {
        /// <summary>Size of one metre on the map, for houses, trees, cars and guns alike. Only soldiers are larger by half, or nobody would see them.</summary>
        public const float Metre = 0.1f;

        public sealed class Model
        {
            public Vector3[] Vertices, Normals;
            public Vector4[] Uvs;
            public Color[] Colors;
            public int[] Triangles;
        }

        private readonly Dictionary<string, Model> models = new Dictionary<string, Model>();

        public VillageStock(VillageArt art)
        {
            foreach (Mesh mesh in art.Models ?? Array.Empty<Mesh>())
            {
                if (mesh == null) continue;
                Vector2[] place = mesh.uv, kind = mesh.uv2;
                var uvs = new Vector4[place.Length];
                for (int i = 0; i < uvs.Length; i++) uvs[i] = new Vector4(place[i].x, place[i].y, kind[i].x, 0f);
                models[mesh.name] = new Model { Vertices = mesh.vertices, Normals = mesh.normals, Uvs = uvs, Colors = mesh.colors, Triangles = mesh.triangles };
            }
            if (models.Count == 0) Debug.LogWarning("No village models are set in BattleView: there will be no houses and bridges.");
        }

        public Model Find(string name) => models.TryGetValue(name, out Model model) ? model : null;
    }
}

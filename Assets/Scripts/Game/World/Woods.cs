using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Front.Game
{
    /// <summary>What trees are made of: the models of Tools/make_trees.py and their material.</summary>
    [Serializable]
    public struct TreeArt
    {
        /// <summary>Meshes named like "birch0" with a light twin "birch0_far"; needs Read/Write.</summary>
        public Mesh[] Models;
        public Material Material;
    }

    public enum TreeKind { Poplar, Birch, Oak, Spruce, Pine, Bush }

    /// <summary>Joins thousands of trees into a few meshes. Squares near the camera show full trees, the others light twins.</summary>
    public sealed class Woods
    {
        private const float SquareSize = 10f;
        private const int Variants = 2;
        // Part of the screen height a square takes when full trees start to matter.
        private const float NearView = 0.42f;

        private readonly TreeArt art;
        private readonly Dictionary<string, Model> models = new Dictionary<string, Model>();
        private readonly Dictionary<Vector2Int, Square> squares = new Dictionary<Vector2Int, Square>();

        public Woods(TreeArt art)
        {
            this.art = art;
            foreach (Mesh mesh in art.Models ?? Array.Empty<Mesh>())
            {
                if (mesh != null) models[mesh.name] = new Model(mesh);
            }
            if (models.Count == 0) Debug.LogWarning("No tree models are set in BattleView: the land will be bare.");
        }

        public int Count { get; private set; }

        /// <param name="scale">Size of one metre of the model on the map.</param>
        /// <param name="alwaysFar">For woods behind the board, which the camera never comes close to.</param>
        public void Plant(TreeKind kind, int variant, Vector3 foot, float turn, Vector3 scale, Color tint, bool alwaysFar)
        {
            string name = kind.ToString().ToLowerInvariant() + variant % Variants;
            // A missing model must not stop the match.
            if (!models.TryGetValue(name, out Model full) || !models.TryGetValue(name + "_far", out Model far)) return;
            var key = new Vector2Int(Mathf.FloorToInt(foot.x / SquareSize), Mathf.FloorToInt(foot.z / SquareSize));
            if (!squares.TryGetValue(key, out Square square)) squares[key] = square = new Square();
            var place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), scale);
            square.Far.Add(far, place, tint);
            square.Near.Add(alwaysFar ? far : full, place, tint);
            square.HasFull |= !alwaysFar;
            Count++;
        }

        /// <summary>Creates the objects and returns the meshes, which the caller has to destroy.</summary>
        public IEnumerable<Mesh> Build(Transform root)
        {
            foreach (Square square in squares.Values)
            {
                Mesh far = square.Far.ToMesh("Trees far");
                yield return far;
                Renderer light = Show(root, far, ShadowCastingMode.On);
                if (!square.HasFull) continue;

                Mesh near = square.Near.ToMesh("Trees");
                yield return near;
                // Shadows always come from the light twins: nobody can tell, and it is several times cheaper.
                Renderer full = Show(root, near, ShadowCastingMode.Off), shadow = Show(root, far, ShadowCastingMode.ShadowsOnly);
                var group = new GameObject("Trees", typeof(LODGroup)).GetComponent<LODGroup>();
                group.transform.SetParent(root, false);
                group.SetLODs(new[] { new LOD(NearView, new[] { full, shadow }), new LOD(0f, new[] { light }) });
                group.RecalculateBounds();
            }
        }

        private Renderer Show(Transform root, Mesh mesh, ShadowCastingMode shadows)
        {
            var item = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(root, false);
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = art.Material;
            renderer.shadowCastingMode = shadows;
            return renderer;
        }

        private sealed class Square
        {
            public readonly Batch Near = new Batch(), Far = new Batch();
            public bool HasFull;
        }

        private sealed class Model
        {
            public readonly Vector3[] Vertices, Normals;
            public readonly Vector4[] Uvs;
            public readonly int[] Triangles;

            public Model(Mesh mesh)
            {
                Vertices = mesh.vertices;
                Normals = mesh.normals;
                Triangles = mesh.triangles;
                Vector2[] picture = mesh.uv, shade = mesh.uv2;
                Uvs = new Vector4[picture.Length];
                for (int i = 0; i < Uvs.Length; i++) Uvs[i] = new Vector4(picture[i].x, picture[i].y, shade[i].x, shade[i].y);
            }
        }

        private sealed class Batch
        {
            private readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
            private readonly List<Vector4> uvs = new List<Vector4>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> triangles = new List<int>();

            public void Add(Model model, Matrix4x4 place, Color tint)
            {
                int start = vertices.Count;
                for (int i = 0; i < model.Vertices.Length; i++)
                {
                    vertices.Add(place.MultiplyPoint3x4(model.Vertices[i]));
                    normals.Add(place.MultiplyVector(model.Normals[i]).normalized);
                    uvs.Add(model.Uvs[i]);
                    colors.Add(model.Uvs[i].w > 0f ? tint : Color.white);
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
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}

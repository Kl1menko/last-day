using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Front.Game
{
    public enum GrassKind { Lush, Tall, Dry, Sunflower }

    /// <summary>Patches of grass: cards with pictures of scanned plants from Tools/make_grass.py.</summary>
    public sealed class Meadow
    {
        private const float SquareSize = 12f;

        private sealed class Square
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector4> Uvs = new List<Vector4>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();
        }

        private readonly Relief relief;
        private readonly Dictionary<Vector2Int, Square> squares = new Dictionary<Vector2Int, Square>();

        public Meadow(Relief relief) => this.relief = relief;

        /// <param name="size">Width of the patch; the grass in it is about a third as high, the tall kinds a half.</param>
        public void Plant(GrassKind kind, float x, float z, float size, System.Random random)
        {
            int picture = kind == GrassKind.Lush ? random.Next(2) * 2 : kind == GrassKind.Tall ? 3 + random.Next(3) : kind == GrassKind.Dry ? 6 + random.Next(2) : 1;
            var key = new Vector2Int(Mathf.FloorToInt(x / SquareSize), Mathf.FloorToInt(z / SquareSize));
            if (!squares.TryGetValue(key, out Square square)) squares[key] = square = new Square();
            float angle = (float)random.NextDouble() * Mathf.PI, light = 0.85f + 0.3f * (float)random.NextDouble();
            float left = picture % 4 / 4f, bottom = picture < 4 ? 0.5f : 0f;
            // Dry crops keep their own colour, the rest takes the colour of the meadow around.
            var color = new Color(light, light, light, kind == GrassKind.Lush || kind == GrassKind.Tall ? 1f : 0f);
            bool flower = kind == GrassKind.Sunflower;
            const float reach = 0.2f;
            // Lit like the ground they grow from.
            Vector3 normal = new Vector3(relief.Ground(x - reach, z) - relief.Ground(x + reach, z), 2f * reach, relief.Ground(x, z - reach) - relief.Ground(x, z + reach)).normalized;
            // Loose cards leaning to all sides: a regular cross would be seen from above.
            int cards = flower ? 2 : 3;
            for (int card = 0; card < cards; card++, angle += Mathf.PI / cards + ((float)random.NextDouble() - 0.5f) * 0.7f)
            {
                float turned = angle + (random.Next(2) == 0 ? 0f : Mathf.PI), tall = size * (0.8f + 0.4f * (float)random.NextDouble()), wide = flower ? size : tall * 0.8f;
                var side = new Vector3(Mathf.Cos(turned), 0f, Mathf.Sin(turned)) * (wide / 2f);
                Vector3 lean = new Vector3(-side.z, 0f, side.x).normalized * (tall * (flower ? 0.08f : 0.45f * (float)random.NextDouble()));
                float cx = x, cz = z;
                if (!flower)
                {
                    cx += ((float)random.NextDouble() - 0.5f) * size;
                    cz += ((float)random.NextDouble() - 0.5f) * size;
                }
                int start = square.Vertices.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    float across = corner % 2 * 2 - 1, up = corner / 2;
                    float px = cx + side.x * across, pz = cz + side.z * across;
                    square.Vertices.Add(new Vector3(px, relief.Ground(px, pz) - 0.006f + up * tall, pz) + lean * up);
                    square.Normals.Add(normal);
                    square.Uvs.Add(new Vector4(left + (corner % 2 * 0.98f + 0.01f) / 4f, bottom + (up * 0.98f + 0.005f) / 2f, up > 0f ? 1.35f : 0.8f, up));
                    square.Colors.Add(color);
                }
                foreach (int index in new[] { 0, 2, 1, 1, 2, 3 }) square.Triangles.Add(start + index);
            }
        }

        public IEnumerable<Mesh> Build()
        {
            foreach (Square square in squares.Values)
            {
                var mesh = new Mesh { name = "Grass", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(square.Vertices);
                mesh.SetNormals(square.Normals);
                mesh.SetUVs(0, square.Uvs);
                mesh.SetColors(square.Colors);
                mesh.SetTriangles(square.Triangles, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                yield return mesh;
            }
        }
    }
}

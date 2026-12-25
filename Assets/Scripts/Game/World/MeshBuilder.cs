using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Front.Game
{
    /// <summary>Collects many small shapes into one mesh for the Front/Prop shader.</summary>
    public sealed class MeshBuilder
    {
        private static readonly Vector3[] BlobPoints = Icosahedron();
        private static readonly int[] BlobFaces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector2> wind = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        public bool IsEmpty => triangles.Count == 0;

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, wind);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A layer of a conifer. Its tip sways more than its base.</summary>
        public void Cone(Vector3 foot, float radius, float height, int sides, float turn, Color color, float sway)
        {
            Vector3 tip = foot + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Around(turn + i * 2f * Mathf.PI / sides), b = Around(turn + (i + 1) * 2f * Mathf.PI / sides);
                Vector3 up = Vector3.up * 0.5f;
                Vertex(foot + a * radius, a + up, color * 0.62f, sway * 0.6f);
                Vertex(tip, (a + b) * 0.5f + up, color * 1.15f, sway);
                Vertex(foot + b * radius, b + up, color * 0.62f, sway * 0.6f);
                Face();
            }
        }

        /// <summary>A crown, a bush or a stone.</summary>
        public void Blob(Vector3 center, Vector3 size, System.Random random, Color color, float sway)
        {
            var points = new Vector3[BlobPoints.Length];
            for (int i = 0; i < points.Length; i++) points[i] = BlobPoints[i] * (0.8f + 0.4f * (float)random.NextDouble());
            foreach (int index in BlobFaces)
            {
                Vector3 point = points[index];
                float light = Mathf.Lerp(0.6f, 1.15f, point.y * 0.5f + 0.5f);
                Vertex(center + Vector3.Scale(point, size), point, color * light, sway);
                if (vertices.Count % 3 == 0) Face();
            }
        }

        public void Box(Vector3 center, Vector3 size, Quaternion turn, Color color)
        {
            Vector3 x = turn * Vector3.right * size.x / 2f, y = turn * Vector3.up * size.y / 2f, z = turn * Vector3.forward * size.z / 2f;
            Quad(center + x, y, z, x, color);
            Quad(center - x, y, z, -x, color);
            Quad(center + y, x, z, y, color);
            Quad(center - y, x, z, -y, color);
            Quad(center + z, x, y, z, color);
            Quad(center - z, x, y, -z, color);
        }

        /// <summary>A round bar, or a cone when the radii differ. Both ends are closed.</summary>
        public void Tube(Vector3 from, Vector3 to, float startRadius, float endRadius, int sides, Color color)
        {
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, to - from);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = turn * Around(i * 2f * Mathf.PI / sides), b = turn * Around((i + 1) * 2f * Mathf.PI / sides);
                Vertex(from + a * startRadius, a, color, 0f);
                Vertex(to + a * endRadius, a, color, 0f);
                Vertex(to + b * endRadius, b, color, 0f);
                Face();
                Vertex(from + a * startRadius, a, color, 0f);
                Vertex(to + b * endRadius, b, color, 0f);
                Vertex(from + b * startRadius, b, color, 0f);
                Face();
                Flat(from, from + a * startRadius, from + b * startRadius, from - to, color * 0.9f);
                Flat(to, to + a * endRadius, to + b * endRadius, to - from, color * 0.9f);
            }
        }

        /// <summary>A square bar between two points.</summary>
        public void Beam(Vector3 from, Vector3 to, float width, float height, Color color) =>
            Box((from + to) / 2f, new Vector3(width, height, (to - from).magnitude), Quaternion.LookRotation(to - from), color);

        /// <summary>A block with sloping sides. Sizes are width and length, the top may be shifted along z.</summary>
        public void Slab(Vector3 foot, Vector2 bottom, Vector2 top, float height, float shift, Color color)
        {
            var low = new Vector3[4];
            var high = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float x = i == 0 || i == 3 ? -0.5f : 0.5f, z = i < 2 ? -0.5f : 0.5f;
                low[i] = foot + new Vector3(x * bottom.x, 0f, z * bottom.y);
                high[i] = foot + new Vector3(x * top.x, height, z * top.y + shift);
            }
            Vector3 middle = foot + new Vector3(0f, height / 2f, shift / 2f);
            for (int i = 0; i < 4; i++) Plate(low[i], low[(i + 1) % 4], high[(i + 1) % 4], high[i], middle, color);
            Plate(high[0], high[1], high[2], high[3], middle, color * 1.08f);
            Plate(low[0], low[1], low[2], low[3], middle, color * 0.7f);
        }

        /// <summary>A smooth rounded shape without random dents.</summary>
        public void Ball(Vector3 center, Vector3 size, Color color)
        {
            foreach (int index in BlobFaces)
            {
                Vertex(center + Vector3.Scale(BlobPoints[index], size), BlobPoints[index], color, 0f);
                if (vertices.Count % 3 == 0) Face();
            }
        }

        /// <summary>Cloth that hangs to the right of its pole and waves in the wind.</summary>
        public void Flag(Vector3 top, float length, float height, Color color)
        {
            const int steps = 5;
            for (int i = 0; i < steps; i++)
            {
                float a = i / (float)steps, b = (i + 1f) / steps;
                Vector3 left = top + Vector3.right * length * a + Vector3.forward * Mathf.Sin(a * 6f) * 0.02f;
                Vector3 right = top + Vector3.right * length * b + Vector3.forward * Mathf.Sin(b * 6f) * 0.02f;
                Vector3 down = Vector3.down * height;
                var normal = new Vector3(-0.3f, 0.4f, -1f);
                Color shade = color * (0.85f + 0.3f * (i % 2));
                Vertex(left, normal, shade, a * 2f);
                Vertex(right, normal, shade, b * 2f);
                Vertex(right + down, normal, shade, b * 2f);
                Face();
                Vertex(left, normal, shade, a * 2f);
                Vertex(right + down, normal, shade, b * 2f);
                Vertex(left + down, normal, shade, a * 2f);
                Face();
            }
        }

        /// <summary>A pitched roof standing on top of walls of this size, with gables of the wall colour.</summary>
        public void Roof(Vector3 foot, Vector3 size, Quaternion turn, Color color, Color wall)
        {
            Vector3 x = turn * Vector3.right * size.x / 2f, z = turn * Vector3.forward * size.z / 2f, y = Vector3.up * size.y;
            Slope(foot, x * 1.15f, y, z * 1.12f, color);
            Slope(foot, -x * 1.15f, y, z * 1.12f, color * 0.9f);
            Flat(foot + x + z, foot + y + z, foot - x + z, z, wall);
            Flat(foot + x - z, foot + y - z, foot - x - z, -z, wall);
        }

        private void Slope(Vector3 foot, Vector3 x, Vector3 y, Vector3 z, Color color)
        {
            Vector3 normal = Vector3.Cross(z, y - x).normalized;
            if (Vector3.Dot(normal, x) < 0f) normal = -normal;
            Vector3 lift = Vector3.up * 0.008f;
            Flat(foot + x - z + lift, foot + x + z + lift, foot + y + z + lift, normal, color);
            Flat(foot + x - z + lift, foot + y + z + lift, foot + y - z + lift, normal, color);
        }

        private void Plate(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color color)
        {
            Vector3 normal = Vector3.Cross(c - a, d - b);
            if (Vector3.Dot(normal, (a + b + c + d) / 4f - inside) < 0f) normal = -normal;
            Flat(a, b, c, normal, color);
            Flat(a, c, d, normal, color);
        }

        private void Quad(Vector3 center, Vector3 a, Vector3 b, Vector3 normal, Color color)
        {
            normal.Normalize();
            Flat(center - a - b, center + a - b, center + a + b, normal, color);
            Flat(center - a - b, center + a + b, center - a + b, normal, color);
        }

        private void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color)
        {
            Vertex(a, normal, color, 0f);
            Vertex(b, normal, color, 0f);
            Vertex(c, normal, color, 0f);
            Face();
        }

        private void Vertex(Vector3 position, Vector3 normal, Color color, float sway)
        {
            // The second number is random for every pair of faces: soot covers a hit unit in patches.
            wind.Add(new Vector2(sway, Noise.Hash(vertices.Count / 6, 0, 9)));
            vertices.Add(position);
            normals.Add(normal.normalized);
            colors.Add(color);
        }

        private void Face()
        {
            for (int corner = 3; corner > 0; corner--) triangles.Add(vertices.Count - corner);
        }

        private static Vector3 Around(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        private static Vector3[] Icosahedron()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var points = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < points.Length; i++) points[i].Normalize();
            return points;
        }
    }
}

using System.Collections.Generic;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>Makes the simple shapes everything on the board is built from, and shares their materials.</summary>
    public sealed class ModelKit
    {
        // Orders must stay readable, so they are drawn over the mist.
        private const int OverlayQueue = 3100;

        private readonly Material solid;
        private readonly Material overlay;
        private readonly Dictionary<Color, Material> solids = new Dictionary<Color, Material>();
        private readonly Dictionary<Highlight, Material> rings = new Dictionary<Highlight, Material>();
        private readonly Dictionary<Color, Material> lines = new Dictionary<Color, Material>();
        private readonly Texture2D ringTexture = RingTexture();
        private readonly Dictionary<int, Mesh> cones = new Dictionary<int, Mesh>();

        public ModelKit(Material solid, Material overlay)
        {
            this.solid = solid;
            this.overlay = overlay;
        }

        public GameObject Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Object.Destroy(shape.GetComponent<Collider>());
            Place(shape, parent, position, scale);
            shape.GetComponent<Renderer>().sharedMaterial = Solid(color);
            return shape;
        }

        /// <summary>Base in the origin, one unit tall and wide. Four sides make a roof, more make a tree.</summary>
        public GameObject Cone(int sides, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var shape = new GameObject("Cone", typeof(MeshFilter), typeof(MeshRenderer));
            Place(shape, parent, position, scale);
            shape.GetComponent<MeshFilter>().sharedMesh = ConeMesh(sides);
            shape.GetComponent<Renderer>().sharedMaterial = Solid(color);
            return shape;
        }

        /// <summary>A ring draped over the land.</summary>
        public MeshFilter Overlay(Transform parent, Vector3 at, float size, Highlight highlight)
        {
            var shape = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnedMesh));
            shape.transform.SetParent(parent, false);
            Drape(shape.GetComponent<MeshFilter>(), at, size);
            Plain(shape.GetComponent<Renderer>(), RingMaterial(highlight));
            return shape.GetComponent<MeshFilter>();
        }

        /// <summary>Lays the ring on another place.</summary>
        public void Drape(MeshFilter filter, Vector3 at, float size)
        {
            const int steps = 14, side = steps + 1;
            var vertices = new Vector3[side * side];
            var uv = new Vector2[side * side];
            var triangles = new List<int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                uv[i] = new Vector2(i % side, i / side) / steps;
                Vector3 point = BoardView.OnSurface(at + new Vector3(uv[i].x - 0.5f, 0f, uv[i].y - 0.5f) * size);
                // A ring near a bridge does not hang down into the river.
                point.y = Mathf.Max(point.y, at.y - 0.25f) + 0.09f;
                vertices[i] = point;
                if (i % side == steps || i / side == steps) continue;
                triangles.AddRange(new[] { i, i + side, i + 1, i + 1, i + side, i + side + 1 });
            }
            Show(filter, vertices, uv, triangles);
        }

        /// <summary>A flat line through the points. It lies on the land, or stands on its edge as the trace of a shot.</summary>
        public void Ribbon(Transform parent, List<Vector3> points, float width, Color color, float alpha, bool upright)
        {
            var shape = new GameObject("Line", typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnedMesh));
            shape.transform.SetParent(parent, false);
            var vertices = new Vector3[points.Count * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new List<int>();
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 along = points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)];
                Vector3 aside = upright ? Vector3.up : new Vector3(along.z, 0f, -along.x).normalized;
                vertices[i * 2] = points[i] - aside * (width / 2f);
                vertices[i * 2 + 1] = points[i] + aside * (width / 2f);
                if (i == 0) continue;
                int a = i * 2 - 2;
                triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                if (upright) triangles.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
            }
            Show(shape.GetComponent<MeshFilter>(), vertices, uv, triangles);
            color.a = alpha;
            if (!lines.TryGetValue(color, out Material material))
            {
                lines[color] = material = new Material(overlay) { color = color, renderQueue = OverlayQueue, mainTexture = null };
            }
            Plain(shape.GetComponent<Renderer>(), material);
        }

        private static void Show(MeshFilter filter, Vector3[] vertices, Vector2[] uv, List<int> triangles)
        {
            var mesh = new Mesh { name = "Mark", vertices = vertices, uv = uv };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (filter.sharedMesh != null) Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = mesh;
        }

        private static void Plain(Renderer renderer, Material material)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
        }

        public Material Solid(Color color)
        {
            if (!solids.TryGetValue(color, out Material found))
            {
                found = new Material(solid) { color = color };
                solids[color] = found;
            }
            return found;
        }

        public Material RingMaterial(Highlight highlight)
        {
            if (!rings.TryGetValue(highlight, out Material found))
            {
                rings[highlight] = found = new Material(overlay) { color = Palette.Of(highlight), renderQueue = OverlayQueue, mainTexture = ringTexture };
            }
            return found;
        }

        /// <summary>The selection breathes slowly, so the eye finds it first.</summary>
        public void Pulse(float time)
        {
            if (!rings.TryGetValue(Highlight.Selection, out Material material)) return;
            Color color = material.color;
            color.a = 0.75f + 0.25f * Mathf.Sin(time * 4f);
            material.color = color;
        }

        private static void Place(GameObject shape, Transform parent, Vector3 position, Vector3 scale)
        {
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
        }

        private static Texture2D RingTexture()
        {
            const int size = 128;
            const float radius = 56f, half = 3.6f;
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float away = new Vector2(i % size + 0.5f - size / 2f, i / size + 0.5f - size / 2f).magnitude;
                float line = Mathf.Clamp01(half + 0.5f - Mathf.Abs(away - radius));
                // A light glow inside keeps the ring in sight over motley ground.
                float glow = away < radius ? 0.30f * Mathf.Pow(away / radius, 5f) : 0f;
                pixels[i] = new Color(1f, 1f, 1f, Mathf.Max(line, glow));
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Mesh ConeMesh(int sides)
        {
            if (cones.TryGetValue(sides, out Mesh mesh)) return mesh;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                // Every side has its own vertices, which keeps the edges sharp. The offset squares a roof with its house.
                vertices.Add(Rim(i, sides));
                vertices.Add(Vector3.up);
                vertices.Add(Rim(i + 1, sides));
                for (int corner = 3; corner > 0; corner--) triangles.Add(vertices.Count - corner);
            }
            mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            cones[sides] = mesh;
            return mesh;
        }

        private static Vector3 Rim(int index, int sides)
        {
            float angle = (index + 0.5f) * 2f * Mathf.PI / sides;
            return new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
        }
    }
}

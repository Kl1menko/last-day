using System.Collections.Generic;
using UnityEngine;

namespace Front.Game
{
    /// <summary>Makes the simple shapes everything on the board is built from, and shares their materials.</summary>
    public sealed class ModelKit
    {
        private readonly Material solid;
        private readonly Material overlay;
        private readonly Dictionary<Color, Material> solids = new Dictionary<Color, Material>();
        private readonly Dictionary<Highlight, Material> fills = new Dictionary<Highlight, Material>();
        private readonly Dictionary<Highlight, Material> frames = new Dictionary<Highlight, Material>();
        private readonly Texture2D fillTexture = RoundedSquare(0.38f);
        private readonly Texture2D frameTexture = RoundedSquare(0f);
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

        /// <summary>A flat translucent square lying on the ground.</summary>
        public Renderer Overlay(Transform parent, Vector3 position, float size, Highlight highlight, bool frameOnly)
        {
            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(shape.GetComponent<Collider>());
            Place(shape, parent, position, Vector3.one * size);
            shape.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = shape.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = OverlayMaterial(highlight, frameOnly);
            return renderer;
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

        public Material OverlayMaterial(Highlight highlight, bool frameOnly)
        {
            Dictionary<Highlight, Material> cache = frameOnly ? frames : fills;
            if (!cache.TryGetValue(highlight, out Material found))
            {
                found = new Material(overlay) { color = Palette.Of(highlight) };
                found.mainTexture = frameOnly ? frameTexture : fillTexture;
                cache[highlight] = found;
            }
            return found;
        }

        /// <summary>Targets and the selection breathe slowly, so the eye finds them first.</summary>
        public void Pulse(float time)
        {
            float wave = 0.75f + 0.25f * Mathf.Sin(time * 4f);
            SetAlpha(fills, Highlight.Fire, wave);
            SetAlpha(fills, Highlight.Danger, wave);
            SetAlpha(frames, Highlight.Selection, wave);
        }

        private static void SetAlpha(Dictionary<Highlight, Material> cache, Highlight highlight, float alpha)
        {
            if (!cache.TryGetValue(highlight, out Material material)) return;
            Color color = material.color;
            color.a = alpha;
            material.color = color;
        }

        private static void Place(GameObject shape, Transform parent, Vector3 position, Vector3 scale)
        {
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
        }

        private static Texture2D RoundedSquare(float fill)
        {
            const int size = 128;
            const float radius = 20f, border = 9f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float half = size / 2f - 2f;
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - size / 2f) - (half - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - size / 2f) - (half - radius), 0f);
                    float inside = radius - Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Min(half - Mathf.Abs(x + 0.5f - size / 2f), half - Mathf.Abs(y + 0.5f - size / 2f));
                    float depth = dx > 0f && dy > 0f ? inside : edge;
                    float alpha = Mathf.Clamp01(depth) * Mathf.Lerp(1f, fill, Mathf.Clamp01((depth - border) / 2f));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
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

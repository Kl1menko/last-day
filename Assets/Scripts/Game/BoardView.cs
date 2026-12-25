using System;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>What the player sees on the land: the fog of war, the area an order can reach and the cursor.</summary>
    public sealed class BoardView
    {
        private readonly ModelKit kit;
        private readonly Transform root;
        private readonly Landscape landscape;
        private const int AreaPixels = 10;
        private static readonly int AreaMap = Shader.PropertyToID("_FrontArea"), AreaColor = Shader.PropertyToID("_FrontAreaColor");

        private readonly int width, height;
        private readonly Texture2D area;
        private readonly byte[] areaPixels;
        private readonly MeshFilter cursor;
        private const float CursorSize = 0.4f;

        public BoardView(ModelKit kit, Transform root, Landscape landscape, Board board)
        {
            this.kit = kit;
            this.root = root;
            this.landscape = landscape;
            width = board.Width;
            height = board.Height;
            area = new Texture2D(width * AreaPixels, height * AreaPixels, TextureFormat.RG16, false, true) { wrapMode = TextureWrapMode.Clamp };
            areaPixels = new byte[area.width * area.height * 2];
            Shader.SetGlobalTexture(AreaMap, area);
            Shader.SetGlobalColor(AreaColor, Color.clear);
            cursor = kit.Overlay(root, Surface(new Cell(0, 0)), CursorSize * Relief.CellSize, Highlight.Hover);
            cursor.gameObject.SetActive(false);
        }

        /// <summary>The middle of a cell, on the ground, a bridge or the water.</summary>
        public static Vector3 Surface(Cell cell) => OnSurface(new Vector3((cell.X + 0.5f) * Relief.CellSize, 0f, (cell.Y + 0.5f) * Relief.CellSize));

        public static Vector3 OnSurface(Vector3 point) => new Vector3(point.x, Relief.Current.Surface(point.x, point.z), point.z);

        public static Cell CellAt(Vector3 point) => new Cell(Mathf.FloorToInt(point.x / Relief.CellSize), Mathf.FloorToInt(point.z / Relief.CellSize));

        /// <summary>The point where a ray meets the land.</summary>
        public static bool Hit(Ray ray, out Vector3 point)
        {
            const float step = 0.1f, highest = 14f;
            point = ray.origin;
            if (ray.direction.y >= -0.01f) return false;
            float distance = Mathf.Max(0f, (highest - ray.origin.y) / ray.direction.y);
            float last = (Relief.WaterLevel - 0.5f - ray.origin.y) / ray.direction.y;
            for (; distance < last; distance += step)
            {
                point = ray.GetPoint(distance);
                if (Relief.Current.Outside(point.x, point.z) > 0f) continue;
                if (point.y <= Relief.Current.Surface(point.x, point.z)) return true;
            }
            return false;
        }

        public void Refresh(Board board, Func<Cell, bool> isVisible) => landscape.Refresh(board, isVisible);

        /// <summary>Marks an area with a soft line around it. The land shaders draw it from a small blurred map, so no squares are seen.</summary>
        /// <param name="dangerous">Places where the shot would hit an ally.</param>
        public void SetArea(Highlight kind, ICollection<Cell> cells, ICollection<Cell> dangerous)
        {
            Color color = Palette.Of(kind).linear;
            color.a = cells.Count > 0 ? 1f : 0f;
            Shader.SetGlobalColor(AreaColor, color);
            if (cells.Count == 0) return;
            float[] reached = Blurred(cells), risky = dangerous.Count > 0 ? Blurred(dangerous) : null;
            for (int i = 0; i < reached.Length; i++)
            {
                areaPixels[i * 2] = (byte)(reached[i] * 255f + 0.5f);
                areaPixels[i * 2 + 1] = risky == null ? (byte)0 : (byte)(risky[i] * 255f + 0.5f);
            }
            area.SetPixelData(areaPixels, 0);
            area.Apply(false);
        }

        private float[] Blurred(ICollection<Cell> cells)
        {
            int wide = area.width, high = area.height;
            var map = new float[wide * high];
            foreach (Cell cell in cells)
            {
                for (int y = cell.Y * AreaPixels; y < (cell.Y + 1) * AreaPixels; y++)
                {
                    for (int x = cell.X * AreaPixels; x < (cell.X + 1) * AreaPixels; x++) map[y * wide + x] = 1f;
                }
            }
            var other = new float[map.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                Smear(map, other, wide, high, 1, wide);
                Smear(other, map, high, wide, wide, 1);
            }
            return map;
        }

        /// <summary>A running average along every line. Beyond the board there is nothing to reach.</summary>
        private static void Smear(float[] from, float[] to, int length, int lines, int step, int next)
        {
            const int radius = 4;
            for (int line = 0; line < lines; line++)
            {
                float sum = 0f;
                for (int i = 0; i < radius; i++) sum += from[line * next + i * step];
                for (int i = 0; i < length; i++)
                {
                    if (i + radius < length) sum += from[line * next + (i + radius) * step];
                    if (i - radius - 1 >= 0) sum -= from[line * next + (i - radius - 1) * step];
                    to[line * next + i * step] = sum / (2 * radius + 1);
                }
            }
        }

        public void SetCursor(Cell? cell, Highlight highlight)
        {
            cursor.gameObject.SetActive(cell != null);
            if (cell == null) return;
            kit.Drape(cursor, Surface(cell.Value), CursorSize * Relief.CellSize);
            cursor.GetComponent<Renderer>().sharedMaterial = kit.RingMaterial(highlight);
        }
    }
}

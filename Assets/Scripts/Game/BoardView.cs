using System;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    /// <summary>The ground: terrain, fog of war and coloured cells.</summary>
    public sealed class BoardView
    {
        private sealed class CellView
        {
            public Terrain Terrain;
            public GameObject Root;
            public Renderer[] Parts;
            public Color[] Colors;
            public bool? Fogged;
            public Renderer Overlay;
        }

        private readonly ModelKit kit;
        private readonly Transform root;
        private readonly CellView[,] cells;
        private readonly Renderer cursor;

        public BoardView(ModelKit kit, Transform root, Board board)
        {
            this.kit = kit;
            this.root = root;
            cells = new CellView[board.Width, board.Height];
            var size = new Vector3(board.Width + 0.7f, 0.4f, board.Height + 0.7f);
            kit.Shape(PrimitiveType.Cube, root, new Vector3(board.Width / 2f, -0.62f, board.Height / 2f), size, Palette.Slab);
            cursor = kit.Overlay(root, Vector3.zero, 1f, Highlight.Hover, true);
            cursor.gameObject.SetActive(false);
        }

        public static Vector3 Center(Cell cell) => new Vector3(cell.X + 0.5f, 0f, cell.Y + 0.5f);

        public static float GroundHeight(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Hill: return 0.3f;
                case Terrain.River: return -0.14f;
                default: return 0f;
            }
        }

        public static Vector3 Surface(Board board, Cell cell) => Center(cell) + Vector3.up * GroundHeight(board[cell]);

        public void Refresh(Board board, Func<Cell, bool> isVisible)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    if (cells[x, y] == null || cells[x, y].Terrain != board[cell]) Rebuild(board, cell);
                    SetFogged(cells[x, y], !isVisible(cell));
                }
            }
        }

        public void SetHighlights(Board board, IReadOnlyDictionary<Cell, Highlight> highlights)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    CellView view = cells[x, y];
                    bool lit = highlights != null && highlights.ContainsKey(cell);
                    if (lit && view.Overlay == null)
                    {
                        view.Overlay = kit.Overlay(root, Surface(board, cell) + Vector3.up * 0.02f, 0.94f, highlights[cell], false);
                    }
                    if (view.Overlay == null) continue;
                    view.Overlay.gameObject.SetActive(lit);
                    if (lit) view.Overlay.sharedMaterial = kit.OverlayMaterial(highlights[cell], false);
                }
            }
        }

        public void SetCursor(Board board, Cell? cell, Highlight highlight)
        {
            cursor.gameObject.SetActive(cell != null);
            if (cell == null) return;
            cursor.transform.localPosition = Surface(board, cell.Value) + Vector3.up * 0.04f;
            cursor.sharedMaterial = kit.OverlayMaterial(highlight, true);
        }

        private void SetFogged(CellView view, bool fogged)
        {
            if (view.Fogged == fogged) return;
            view.Fogged = fogged;
            for (int i = 0; i < view.Parts.Length; i++)
            {
                view.Parts[i].sharedMaterial = kit.Solid(fogged ? Palette.Fogged(view.Colors[i]) : view.Colors[i]);
            }
        }

        private void Rebuild(Board board, Cell cell)
        {
            CellView old = cells[cell.X, cell.Y];
            if (old != null) UnityEngine.Object.Destroy(old.Root);

            Terrain terrain = board[cell];
            var view = new CellView { Terrain = terrain, Root = new GameObject($"{Texts.Name(cell)} {terrain}"), Overlay = old?.Overlay };
            Transform parent = view.Root.transform;
            parent.SetParent(root, false);
            parent.localPosition = Center(cell);

            // Neighbouring cells differ slightly, which shows the grid without drawing it everywhere.
            float shade = (cell.X + cell.Y) % 2 == 0 ? 1f : 0.93f;
            Color ground = Palette.Of(terrain) * shade;
            ground.a = 1f;
            float height = GroundHeight(terrain);
            kit.Shape(PrimitiveType.Cube, parent, Vector3.up * (height - 0.25f), new Vector3(0.98f, 0.5f, 0.98f), ground);
            Decorate(parent, terrain, new System.Random(cell.X * 31 + cell.Y * 17));

            view.Parts = view.Root.GetComponentsInChildren<Renderer>();
            view.Colors = Array.ConvertAll(view.Parts, part => part.sharedMaterial.color);
            cells[cell.X, cell.Y] = view;
        }

        /// <summary>Details stay near the corners, so that a unit fits in the middle.</summary>
        private void Decorate(Transform parent, Terrain terrain, System.Random random)
        {
            if (terrain == Terrain.Bridge)
            {
                kit.Shape(PrimitiveType.Cube, parent, new Vector3(-0.45f, 0.09f, 0f), new Vector3(0.06f, 0.16f, 0.98f), Palette.Bark);
                kit.Shape(PrimitiveType.Cube, parent, new Vector3(0.45f, 0.09f, 0f), new Vector3(0.06f, 0.16f, 0.98f), Palette.Bark);
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                float jitter = (float)random.NextDouble();
                var corner = new Vector3(i % 2 == 0 ? -0.34f : 0.34f, 0f, i < 2 ? -0.34f : 0.34f);
                corner += new Vector3(jitter - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.08f;
                switch (terrain)
                {
                    case Terrain.Forest:
                        float size = 0.8f + 0.4f * jitter;
                        Color leaves = Color.Lerp(Palette.Leaves, Palette.Of(Terrain.Forest), Mathf.Round(jitter * 3f) / 9f);
                        kit.Shape(PrimitiveType.Cylinder, parent, corner + Vector3.up * 0.07f, new Vector3(0.06f, 0.07f, 0.06f), Palette.Bark);
                        kit.Cone(7, parent, corner + Vector3.up * 0.12f, new Vector3(0.36f, 0.36f, 0.36f) * size, leaves);
                        kit.Cone(7, parent, corner + Vector3.up * (0.12f + 0.2f * size), new Vector3(0.27f, 0.34f, 0.27f) * size, leaves);
                        break;
                    case Terrain.City:
                        float height = 0.18f + 0.2f * jitter;
                        kit.Shape(PrimitiveType.Cube, parent, corner + Vector3.up * height / 2f, new Vector3(0.24f, height, 0.24f), Palette.Wall);
                        // A four-sided cone is measured across its corners, hence the factor.
                        kit.Cone(4, parent, corner + Vector3.up * height, new Vector3(0.28f * 1.41f, 0.16f, 0.28f * 1.41f), Palette.Roof);
                        break;
                    case Terrain.Ruins:
                        GameObject rubble = kit.Shape(PrimitiveType.Cube, parent, corner + Vector3.up * 0.06f,
                            new Vector3(0.24f, 0.08f + 0.12f * jitter, 0.12f), i % 2 == 0 ? Palette.Soot : Palette.Wall * 0.6f);
                        rubble.transform.localRotation = Quaternion.Euler(0f, jitter * 90f, jitter * 20f);
                        break;
                }
            }
        }
    }
}

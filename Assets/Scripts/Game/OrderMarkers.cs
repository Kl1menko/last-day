using System.Collections.Generic;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>Ways, arcs and rings that show orders on the land.</summary>
    public sealed class OrderMarkers
    {
        private const float Lift = 0.13f;
        private const int StepsPerCell = 10;

        private readonly ModelKit kit;
        private readonly Transform root;

        public OrderMarkers(ModelKit kit, Transform root)
        {
            this.kit = kit;
            this.root = root;
        }

        public void Clear()
        {
            foreach (Transform child in root) Object.Destroy(child.gameObject);
        }

        public void Selection(Vector3 at) => Ring(at, Highlight.Selection, 0.62f);

        public void Shell(Cell cell) => Ring(cell, Highlight.Fire, 0.5f);

        public void Target(Cell cell) => Ring(cell, Highlight.Fire, 0.6f);

        /// <summary>Everything but a move.</summary>
        public void Order(Unit unit, Order order, bool dangerous)
        {
            Highlight highlight = dangerous ? Highlight.Danger : Palette.HighlightOf(order.Type);
            Ring(order.Target, highlight, 0.6f);
            if (order.Target == unit.Position) return;
            Vector3 from = BoardView.Surface(unit.Position), to = BoardView.Surface(order.Target);
            float arc = order.Type == OrderType.Spot ? 0.9f : unit.Type == UnitType.Howitzer ? Vector3.Distance(from, to) * 0.28f : 0.12f;
            Arc(from, to, arc, Palette.Of(highlight));
        }

        /// <summary>The way over the land. This turn is bright, the later ones are pale, and a dot stands where every turn ends.</summary>
        /// <param name="old">An order of an earlier turn that is still being carried out.</param>
        public void March(Unit unit, March march, bool old)
        {
            var corners = new List<Vector3> { UnitModel.StandingPoint(unit) };
            foreach (Cell cell in march.Way) corners.Add(BoardView.Surface(cell));
            Color color = Palette.Of(Highlight.Move);
            if (old) color = Color.Lerp(color, Color.white, 0.55f);
            int now = march.Stops[0];
            Line(corners, 0, now, 0.13f, color, old ? 0.6f : 0.95f);
            if (now < march.Way.Count) Line(corners, now, march.Way.Count, 0.08f, color, old ? 0.35f : 0.55f);
            for (int i = 0; i < march.Stops.Count - 1; i++) Ring(march.Way[march.Stops[i] - 1], Highlight.Move, 0.16f);
            Ring(march.Way[march.Way.Count - 1], Highlight.Move, old ? 0.36f : 0.5f);
        }

        public void Tracer(Vector3 from, Vector3 to, Color color)
        {
            var points = new List<Vector3> { from + Vector3.up * 0.3f, to + Vector3.up * 0.2f };
            kit.Ribbon(root, points, 0.05f, color, 1f, true);
        }

        /// <param name="size">In cells.</param>
        public void Ring(Cell cell, Highlight highlight, float size) => Ring(BoardView.Surface(cell), highlight, size);

        public void Ring(Vector3 at, Highlight highlight, float size) => kit.Overlay(root, at, size * Relief.CellSize, highlight);

        private void Line(List<Vector3> corners, int from, int to, float width, Color color, float alpha)
        {
            var points = new List<Vector3>();
            for (int i = from; i < to; i++)
            {
                Vector3 a = corners[i], b = corners[i + 1];
                Vector3 before = i > 0 ? corners[i - 1] : a, after = i + 2 < corners.Count ? corners[i + 2] : b;
                for (int step = i == from ? 0 : 1; step <= StepsPerCell; step++)
                {
                    points.Add(BoardView.OnSurface(Game.March.Between(before, a, b, after, step / (float)StepsPerCell)) + Vector3.up * Lift);
                }
            }
            kit.Ribbon(root, points, width, color, alpha, false);
        }

        private void Arc(Vector3 from, Vector3 to, float height, Color color)
        {
            const int steps = 40;
            var points = new List<Vector3>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 point = Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t) + 0.25f);
                point.y = Mathf.Max(point.y, BoardView.OnSurface(point).y + Lift);
                points.Add(point);
            }
            kit.Ribbon(root, points, 0.07f, color, 0.85f, true);
        }
    }
}

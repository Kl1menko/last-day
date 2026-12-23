using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>Arrows and frames that show orders on the board.</summary>
    public sealed class OrderMarkers
    {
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

        public void Selection(Board board, Cell cell) => Frame(board, cell, Highlight.Selection, 1.02f);

        public void Shell(Board board, Cell cell) => Frame(board, cell, Highlight.Fire, 0.6f);

        public void Order(Board board, Unit unit, Order order, bool dangerous)
        {
            Highlight highlight = dangerous ? Highlight.Danger : Palette.HighlightOf(order.Type);
            Vector3 from = BoardView.Surface(board, unit.Position) + Vector3.up * 0.35f;
            Vector3 to = BoardView.Surface(board, order.Target) + Vector3.up * 0.35f;
            Frame(board, order.Target, highlight, 0.86f);
            if (order.Target == unit.Position) return;
            switch (order.Type)
            {
                case OrderType.Move:
                    Arrow(from, to, Palette.Of(highlight));
                    break;
                case OrderType.Spot:
                    Dashes(from, to, 0.8f, Palette.Of(highlight));
                    break;
                default:
                    float arc = unit.Type == UnitType.Howitzer ? Vector3.Distance(from, to) * 0.3f : 0f;
                    Dashes(from, to, arc, Palette.Of(highlight));
                    break;
            }
        }

        public void Tracer(Vector3 from, Vector3 to, Color color) => Bar(from + Vector3.up * 0.35f, to + Vector3.up * 0.25f, 0.06f, color);

        public void Frame(Board board, Cell cell, Highlight highlight, float size) =>
            kit.Overlay(root, BoardView.Surface(board, cell) + Vector3.up * 0.03f, size, highlight, true);

        private void Arrow(Vector3 from, Vector3 to, Color color)
        {
            Vector3 direction = (to - from).normalized;
            Vector3 neck = to - direction * 0.3f;
            Bar(from, neck, 0.1f, color);
            GameObject head = kit.Cone(4, root, neck, new Vector3(0.34f, 0.34f, 0.34f), color);
            head.transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(90f, 0f, 0f);
        }

        private void Dashes(Vector3 from, Vector3 to, float arc, Color color)
        {
            int count = Mathf.Max(3, Mathf.RoundToInt(Vector3.Distance(from, to) * 2.5f));
            for (int i = 0; i < count; i++) Bar(OnArc(from, to, arc, (i + 0.2f) / count), OnArc(from, to, arc, (i + 0.8f) / count), 0.08f, color);
        }

        private static Vector3 OnArc(Vector3 from, Vector3 to, float arc, float t) =>
            Vector3.Lerp(from, to, t) + Vector3.up * (4f * arc * t * (1f - t));

        private void Bar(Vector3 from, Vector3 to, float width, Color color)
        {
            Vector3 along = to - from;
            if (along.sqrMagnitude < 0.0001f) return;
            GameObject bar = kit.Shape(PrimitiveType.Cube, root, (from + to) / 2f, new Vector3(width, width * 0.6f, along.magnitude), color);
            bar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bar.transform.rotation = Quaternion.LookRotation(along);
        }
    }
}

using System;
using Front.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Front.Game
{
    public enum IconKind
    {
        Infantry, Tank, Howitzer, Drone, CommandPost,
        Move, Fire, Ambush, Spot, Cancel,
        TurnLeft, TurnRight, Plus, Minus, TopView, Home, SoundOn, SoundOff,
        Menu, Play, Folder, Gear, Puzzle, Info, Power, Down
    }

    /// <summary>A line icon on a 24x24 grid. Over a side mark it is a unit sign: a square is ours, a diamond is theirs.</summary>
    public sealed class Icon : VisualElement
    {
        private static readonly Color Ink = new Color(0.09f, 0.11f, 0.13f);

        private readonly IconKind kind;
        private readonly Side? mark;
        private readonly Color color;
        private float unit;
        private Vector2 origin;

        public Icon(IconKind kind, Color color, Side? mark = null)
        {
            this.kind = kind;
            this.mark = mark;
            this.color = mark == null ? color : Ink;
            pickingMode = PickingMode.Ignore;
            AddToClassList("icon");
            generateVisualContent += Draw;
        }

        public static IconKind Of(UnitType type) => (IconKind)(int)type;

        public static IconKind Of(OrderType type)
        {
            switch (type)
            {
                case OrderType.Move: return IconKind.Move;
                case OrderType.Fire: return IconKind.Fire;
                case OrderType.Ambush: return IconKind.Ambush;
                default: return IconKind.Spot;
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float size = Mathf.Min(rect.width, rect.height);
            if (size <= 0f) return;
            Painter2D p = context.painter2D;
            if (mark != null)
            {
                Place(rect, size);
                p.fillColor = Palette.Of(mark.Value);
                if (mark == Side.A) Polygon(p, true, 1f, 1f, 23f, 1f, 23f, 23f, 1f, 23f);
                else Polygon(p, true, 12f, -1f, 25f, 12f, 12f, 25f, -1f, 12f);
                size *= mark == Side.A ? 0.8f : 0.66f;
            }
            Place(rect, size);
            p.strokeColor = p.fillColor = color;
            p.lineWidth = 2f * unit;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            DrawKind(p);
        }

        private void Place(Rect rect, float size)
        {
            unit = size / 24f;
            origin = rect.center - Vector2.one * size / 2f;
        }

        private void DrawKind(Painter2D p)
        {
            switch (kind)
            {
                case IconKind.Infantry:
                    Circle(p, 12f, 6f, 3.6f, true);
                    Polygon(p, true, 6f, 21f, 7f, 13f, 12f, 11f, 17f, 13f, 18f, 21f);
                    break;
                case IconKind.Tank:
                    Polygon(p, true, 2f, 14f, 22f, 14f, 19f, 20f, 5f, 20f);
                    Polygon(p, true, 6f, 13f, 8f, 8f, 15f, 8f, 16f, 13f);
                    Line(p, 14f, 9.5f, 23f, 7.5f);
                    break;
                case IconKind.Howitzer:
                    Circle(p, 9f, 17f, 4f, false);
                    p.lineWidth = 3.2f * unit;
                    Line(p, 8f, 14f, 21f, 4f);
                    p.lineWidth = 2f * unit;
                    Line(p, 9f, 17f, 2f, 20f);
                    break;
                case IconKind.Drone:
                    Line(p, 6f, 6f, 18f, 18f);
                    Line(p, 18f, 6f, 6f, 18f);
                    Circle(p, 5f, 5f, 3f, false);
                    Circle(p, 19f, 5f, 3f, false);
                    Circle(p, 5f, 19f, 3f, false);
                    Circle(p, 19f, 19f, 3f, false);
                    break;
                case IconKind.CommandPost:
                    Line(p, 6f, 3f, 6f, 21f);
                    Polygon(p, true, 6f, 4f, 20f, 8f, 6f, 13f);
                    break;
                case IconKind.SoundOn:
                case IconKind.SoundOff:
                    Polygon(p, true, 3f, 9f, 7f, 9f, 12f, 4f, 12f, 20f, 7f, 15f, 3f, 15f);
                    if (kind == IconKind.SoundOff)
                    {
                        Line(p, 16f, 9f, 22f, 15f);
                        Line(p, 22f, 9f, 16f, 15f);
                        break;
                    }
                    Line(p, 16f, 9f, 17.5f, 12f, 16f, 15f);
                    Line(p, 19.5f, 6f, 22f, 12f, 19.5f, 18f);
                    break;
                case IconKind.Move:
                    Line(p, 4f, 12f, 19f, 12f);
                    Line(p, 13f, 6f, 19f, 12f, 13f, 18f);
                    break;
                case IconKind.Fire:
                    Circle(p, 12f, 12f, 6.5f, false);
                    Line(p, 12f, 2f, 12f, 8f);
                    Line(p, 12f, 16f, 12f, 22f);
                    Line(p, 2f, 12f, 8f, 12f);
                    Line(p, 16f, 12f, 22f, 12f);
                    break;
                case IconKind.Ambush:
                    Line(p, 2f, 12f, 7f, 7f, 12f, 5.5f, 17f, 7f, 22f, 12f, 17f, 17f, 12f, 18.5f, 7f, 17f, 2f, 12f);
                    Circle(p, 12f, 12f, 3f, true);
                    break;
                case IconKind.Spot:
                    Circle(p, 12f, 12f, 3.5f, true);
                    for (int i = 0; i < 8; i++)
                    {
                        float x = Mathf.Cos(i * Mathf.PI / 4f), y = Mathf.Sin(i * Mathf.PI / 4f);
                        Line(p, 12f + x * 7f, 12f + y * 7f, 12f + x * 10f, 12f + y * 10f);
                    }
                    break;
                case IconKind.Cancel:
                    Line(p, 6f, 6f, 18f, 18f);
                    Line(p, 18f, 6f, 6f, 18f);
                    break;
                case IconKind.TurnLeft:
                    Arc(p, 200f, 480f);
                    Line(p, 3f, 5f, 4.5f, 10.5f, 10f, 9f);
                    break;
                case IconKind.TurnRight:
                    Arc(p, 60f, 340f);
                    Line(p, 21f, 5f, 19.5f, 10.5f, 14f, 9f);
                    break;
                case IconKind.Plus:
                    Line(p, 5f, 12f, 19f, 12f);
                    Line(p, 12f, 5f, 12f, 19f);
                    break;
                case IconKind.Minus:
                    Line(p, 5f, 12f, 19f, 12f);
                    break;
                case IconKind.TopView:
                    Polygon(p, false, 4f, 4f, 20f, 4f, 20f, 20f, 4f, 20f);
                    Line(p, 4f, 12f, 20f, 12f);
                    Line(p, 12f, 4f, 12f, 20f);
                    break;
                case IconKind.Home:
                    Line(p, 3f, 12f, 12f, 4f, 21f, 12f);
                    Line(p, 6f, 11f, 6f, 20f, 18f, 20f, 18f, 11f);
                    break;
                case IconKind.Menu:
                    Line(p, 4f, 6f, 20f, 6f);
                    Line(p, 4f, 12f, 20f, 12f);
                    Line(p, 4f, 18f, 20f, 18f);
                    break;
                case IconKind.Play:
                    Polygon(p, true, 5f, 3f, 21f, 12f, 5f, 21f);
                    break;
                case IconKind.Folder:
                    Polygon(p, false, 3f, 19f, 3f, 5f, 9f, 5f, 11f, 8f, 19f, 8f, 19f, 11f);
                    Polygon(p, true, 3f, 20f, 7f, 11.5f, 23f, 11.5f, 19f, 20f);
                    break;
                case IconKind.Gear:
                    p.lineWidth = 4.6f * unit;
                    Circle(p, 12f, 12f, 5.6f, false);
                    p.lineCap = LineCap.Butt;
                    for (int i = 0; i < 8; i++)
                    {
                        float x = Mathf.Cos(i * Mathf.PI / 4f), y = Mathf.Sin(i * Mathf.PI / 4f);
                        Line(p, 12f + x * 7f, 12f + y * 7f, 12f + x * 11f, 12f + y * 11f);
                    }
                    break;
                case IconKind.Puzzle:
                    Polygon(p, true, 3f, 8f, 17f, 8f, 17f, 21f, 3f, 21f);
                    Circle(p, 10f, 5.5f, 3.2f, true);
                    Circle(p, 19.5f, 14.5f, 3.2f, true);
                    break;
                case IconKind.Info:
                    p.lineWidth = 2.6f * unit;
                    Circle(p, 12f, 12f, 9.5f, false);
                    Line(p, 12f, 11.5f, 12f, 17f);
                    Circle(p, 12f, 7.2f, 1.6f, true);
                    break;
                case IconKind.Power:
                    p.lineWidth = 2.6f * unit;
                    p.BeginPath();
                    p.Arc(Point(12f, 13f), 8.5f * unit, -50f, 230f);
                    p.Stroke();
                    Line(p, 12f, 2.5f, 12f, 12f);
                    break;
                case IconKind.Down:
                    Line(p, 5f, 9f, 12f, 16f, 19f, 9f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private Vector2 Point(float x, float y) => origin + new Vector2(x, y) * unit;

        private void Line(Painter2D p, params float[] points)
        {
            Trace(p, points);
            p.Stroke();
        }

        private void Polygon(Painter2D p, bool filled, params float[] points)
        {
            Trace(p, points);
            p.ClosePath();
            if (filled) p.Fill();
            else p.Stroke();
        }

        private void Trace(Painter2D p, float[] points)
        {
            p.BeginPath();
            p.MoveTo(Point(points[0], points[1]));
            for (int i = 2; i < points.Length; i += 2) p.LineTo(Point(points[i], points[i + 1]));
        }

        private void Circle(Painter2D p, float x, float y, float radius, bool filled)
        {
            p.BeginPath();
            p.Arc(Point(x, y), radius * unit, 0f, 360f);
            if (filled) p.Fill();
            else p.Stroke();
        }

        private void Arc(Painter2D p, float from, float to)
        {
            p.BeginPath();
            p.Arc(Point(12f, 12f), 8f * unit, from, to);
            p.Stroke();
        }
    }
}

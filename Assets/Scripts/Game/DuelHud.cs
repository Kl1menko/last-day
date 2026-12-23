using System.Collections.Generic;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>Plain prototype interface: orders on the left, the selected unit on the right, the log below it.</summary>
    public sealed class DuelHud : MonoBehaviour
    {
        private const float ScreenHeight = 900f;
        private const float PanelWidth = 290f;
        private const float Margin = 14f;

        private readonly List<Rect> covered = new List<Rect>();
        private DuelGame game;
        private BattleView view;
        private GUIStyle panel, text, warning, title, alarmTitle, button, activeButton, label;

        private static float Scale => Screen.height / ScreenHeight;
        private static float ScreenWidth => Screen.width / Scale;

        public bool Covers(Vector2 screen)
        {
            var point = new Vector2(screen.x / Scale, (Screen.height - screen.y) / Scale);
            return covered.Exists(rect => rect.Contains(point));
        }

        /// <summary>The project uses linear colour space, and IMGUI does not convert colours by itself.</summary>
        private static Color Ui(Color color) => color.linear;

        private void Awake()
        {
            game = GetComponent<DuelGame>();
            view = GetComponent<BattleView>();
        }

        private void OnGUI()
        {
            CreateStyles();
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            if (Event.current.type == EventType.Repaint) covered.Clear();

            switch (game.Phase)
            {
                case Phase.Handover:
                    DrawHandover();
                    break;
                case Phase.Planning:
                    DrawUnitLabels();
                    DrawHeader($"Хід {game.State.Turn} з {Rules.TurnLimit}   ·   {Timer()}   ·   Накази: {game.Plan.Orders.Count} з {Rules.OrdersPerTurn}",
                        game.SecondsLeft < 10f);
                    DrawOrders();
                    DrawSelected();
                    break;
                case Phase.Replay:
                    DrawUnitLabels();
                    DrawHeader(game.ReplayStep == null ? "Виконання" : Texts.Name(game.ReplayStep.Value), false);
                    DrawLog(Margin);
                    if (Button(new Rect(ScreenWidth - 200f - Margin, ScreenHeight - 60f, 200f, 46f), "Пропустити", false)) game.SkipReplay();
                    break;
                case Phase.GameOver:
                    DrawUnitLabels();
                    DrawLog(Margin);
                    DrawGameOver();
                    break;
            }
        }

        private string Timer()
        {
            int seconds = Mathf.CeilToInt(game.SecondsLeft);
            return $"{seconds / 60}:{seconds % 60:00}";
        }

        private void DrawHeader(string caption, bool alarm)
        {
            Rect rect = Panel(new Rect(ScreenWidth / 2f - 240f, Margin, 480f, 44f));
            GUI.Label(rect, caption, alarm ? alarmTitle : title);
        }

        private void DrawHandover()
        {
            GUI.color = Ui(Palette.Earth);
            GUI.DrawTexture(new Rect(0f, 0f, ScreenWidth, ScreenHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;

            Rect rect = Panel(new Rect(ScreenWidth / 2f - 260f, 280f, 520f, 300f));
            GUI.Label(new Rect(rect.x, rect.y + 24f, rect.width, 40f), $"Хід {game.State.Turn} · {Texts.Name(game.Player)}", title);
            GUI.Label(new Rect(rect.x + 30f, rect.y + 76f, rect.width - 60f, 60f),
                "Передайте компʼютер цьому гравцеві. Інший хай не дивиться на екран.", text);
            if (Button(new Rect(rect.x + 130f, rect.y + 150f, 260f, 52f), "Я на місці", false)) game.TakeSeat();
            if (Button(new Rect(rect.x + 130f, rect.y + 220f, 260f, 40f),
                game.OpenMap ? "Туман війни: вимкнено" : "Туман війни: увімкнено", false))
            {
                game.OpenMap = !game.OpenMap;
            }
        }

        private void DrawOrders()
        {
            List<Unit> units = game.State.Units.FindAll(u => u.Side == game.Player && u.IsAlive);
            float height = 60f + units.Count * 48f + (game.CanReplay ? 112f : 66f);
            Rect rect = Panel(new Rect(Margin, Margin, PanelWidth, height));
            GUI.Label(new Rect(rect.x, rect.y + 8f, rect.width, 36f), Texts.Name(game.Player), title);

            float y = rect.y + 52f;
            foreach (Unit unit in units)
            {
                if (Button(new Rect(rect.x + 12f, y, rect.width - 24f, 42f), $"{Texts.Name(unit.Type)} · {DescribeOrder(unit)}", unit == game.Selected))
                {
                    game.Select(unit == game.Selected ? null : unit);
                }
                y += 48f;
            }

            if (Button(new Rect(rect.x + 12f, y + 6f, rect.width - 24f, 48f), "Готово", false))
            {
                game.Ready();
                return;
            }
            if (game.CanReplay && Button(new Rect(rect.x + 12f, y + 62f, rect.width - 24f, 38f), "Показати хід ще раз", false))
            {
                game.StartReplay();
            }
        }

        private string DescribeOrder(Unit unit)
        {
            if (game.Plan.TryGet(unit.Id, out Order order))
            {
                string warning = game.Plan.EndangersAllies(order) ? " (зачепить своїх!)" : "";
                string name = order.Type == OrderType.Spot ? "підсвічує" : order.Type == OrderType.Fire ? "вогонь" : Texts.Name(order.Type, unit.Type).ToLower();
                return $"{name} {Texts.Name(order.Target)}{warning}";
            }
            if (unit.Ambush != null) return $"у засідці {Texts.Name(unit.Ambush.Value)}";
            return unit.PinnedOnTurn == game.State.Turn ? "притиснута" : "без наказу";
        }

        private void DrawSelected()
        {
            float x = ScreenWidth - PanelWidth - Margin;
            Unit unit = game.Selected;
            if (unit == null)
            {
                Rect help = Panel(new Rect(x, Margin, PanelWidth, 150f));
                GUI.Label(new Rect(help.x + 14f, help.y + 10f, help.width - 28f, 130f),
                    "Клацніть свій юніт, потім клітинку: порожня означає рух, ворог означає постріл.\nПравий клік скасовує наказ.", text);
                DrawLog(190f);
                return;
            }

            var types = new List<OrderType>();
            if (unit.Type == UnitType.Drone) types.Add(OrderType.Spot);
            else types.Add(OrderType.Move);
            if (Rules.HasDirectFire(unit.Type) || unit.Type == UnitType.Howitzer) types.Add(OrderType.Fire);
            if (Rules.HasDirectFire(unit.Type)) types.Add(OrderType.Ambush);
            bool hasOrder = game.Plan.TryGet(unit.Id, out _);

            float height = 150f + (types.Count + (hasOrder ? 1 : 0)) * 48f + (game.Message != null ? 60f : 0f);
            Rect rect = Panel(new Rect(x, Margin, PanelWidth, height));
            string state = unit.Health == Health.Damaged ? " · пошкоджено" : "";
            GUI.Label(new Rect(rect.x, rect.y + 8f, rect.width, 36f), Texts.Name(unit.Type) + state, title);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 48f, rect.width - 28f, 90f), Texts.Hint(unit.Type), text);

            float y = rect.y + 142f;
            foreach (OrderType type in types)
            {
                if (Button(new Rect(rect.x + 12f, y, rect.width - 24f, 42f), Texts.Name(type, unit.Type), game.Mode == type)) game.SetMode(type);
                y += 48f;
            }
            if (hasOrder)
            {
                if (Button(new Rect(rect.x + 12f, y, rect.width - 24f, 42f), "Скасувати наказ", false)) game.CancelOrder(unit);
                y += 48f;
            }
            if (game.Message != null)
            {
                GUI.Label(new Rect(rect.x + 14f, y, rect.width - 28f, 56f), game.Message, warning);
            }
        }

        private void DrawLog(float top)
        {
            if (game.Log.Count == 0) return;
            string lines = string.Join("\n", game.Log);
            float height = text.CalcHeight(new GUIContent(lines), PanelWidth - 28f) + 24f;
            Rect rect = Panel(new Rect(ScreenWidth - PanelWidth - Margin, top, PanelWidth, height));
            GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, rect.height - 24f), lines, text);
        }

        private void DrawGameOver()
        {
            Outcome outcome = game.State.Outcome;
            string result = outcome == Outcome.Draw ? "Нічия" : $"Перемога: {Texts.Name(outcome == Outcome.WinA ? Side.A : Side.B)}";
            Rect rect = Panel(new Rect(Margin, Margin, PanelWidth, 230f));
            GUI.Label(new Rect(rect.x, rect.y + 12f, rect.width, 40f), result, title);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 58f, rect.width - 28f, 50f),
                $"Втрати: {Texts.Name(Side.A)} {game.State.Losses(Side.A)}, {Texts.Name(Side.B)} {game.State.Losses(Side.B)}", text);
            if (Button(new Rect(rect.x + 12f, rect.y + 116f, rect.width - 24f, 46f), "Ще один матч", false)) game.StartMatch();
            else if (Button(new Rect(rect.x + 12f, rect.y + 170f, rect.width - 24f, 42f), "Показати хід ще раз", false)) game.StartReplay();
        }

        private void DrawUnitLabels()
        {
            foreach (Unit unit in view.Shown.Units)
            {
                if (!unit.IsAlive || !view.IsVisible(unit)) continue;
                string mark = unit.Side == Side.A ? "■ " : "◆ ";
                string health = unit.Health == Health.Damaged ? " !" : "";
                WorldLabel(unit.Position, mark + Texts.Name(unit.Type) + health, Palette.Of(unit.Side), unit.IsGround ? 0f : -20f);
            }

            if (game.Phase != Phase.Planning || view.Viewer == null) return;
            foreach (KeyValuePair<int, DuelGame.Memory> memory in game.Memories)
            {
                Unit unit = game.State.Find(memory.Key);
                if (view.IsVisible(unit)) continue;
                WorldLabel(memory.Value.Cell, $"{Texts.Name(unit.Type)}? хід {memory.Value.Turn}", Palette.Fog, 0f);
            }
        }

        private void WorldLabel(Cell cell, string caption, Color color, float offset)
        {
            Vector3 point = Camera.main.WorldToScreenPoint(BattleView.Center(cell));
            if (point.z < 0f) return;
            Vector2 size = label.CalcSize(new GUIContent(caption));
            var rect = new Rect(point.x / Scale - size.x / 2f, (Screen.height - point.y) / Scale + 10f + offset, size.x, size.y);
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.contentColor = Ui(Color.Lerp(color, Color.white, 0.45f));
            GUI.Label(rect, caption, label);
            GUI.contentColor = Color.white;
        }

        private Rect Panel(Rect rect)
        {
            if (Event.current.type == EventType.Repaint) covered.Add(rect);
            GUI.color = Ui(Palette.Paper);
            GUI.Box(rect, GUIContent.none, panel);
            GUI.color = Color.white;
            return rect;
        }

        private bool Button(Rect rect, string caption, bool active)
        {
            if (Event.current.type == EventType.Repaint) covered.Add(rect);
            GUI.backgroundColor = active ? Ui(Palette.Amber) : Ui(Palette.Swamp);
            bool clicked = GUI.Button(rect, caption, active ? activeButton : button);
            GUI.backgroundColor = Color.white;
            return clicked;
        }

        private void CreateStyles()
        {
            if (panel != null) return;
            Texture2D white = Texture2D.whiteTexture;
            panel = new GUIStyle { normal = { background = white } };
            text = new GUIStyle { fontSize = 16, wordWrap = true, normal = { textColor = Ui(Palette.Earth) } };
            title = new GUIStyle(text) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            Color red = Ui(Color.Lerp(Palette.Heat, Color.black, 0.3f));
            warning = new GUIStyle(text) { normal = { textColor = red } };
            alarmTitle = new GUIStyle(title) { normal = { textColor = red } };
            label = new GUIStyle { fontSize = 15, padding = new RectOffset(4, 4, 1, 1), normal = { textColor = Color.white } };
            button = new GUIStyle
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { background = white, textColor = Ui(Palette.Paper) },
                hover = { background = white, textColor = Color.white },
                active = { background = white, textColor = Ui(Palette.Amber) }
            };
            activeButton = new GUIStyle(button) { fontStyle = FontStyle.Bold, normal = { background = white, textColor = Ui(Palette.Earth) } };
        }
    }
}

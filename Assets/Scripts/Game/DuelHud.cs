using System;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Front.Game
{
    /// <summary>The interface. Panels are rebuilt when the game reports a change; looks live in Hud.uss.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class DuelHud : MonoBehaviour
    {
        private static readonly string[] OrderKeyNames = { "Z", "X", "C" };
        private static readonly Color Light = new Color(0.89f, 0.87f, 0.84f);

        [SerializeField] private StyleSheet styles;

        private DuelGame game;
        private BattleView view;
        private VisualElement root;
        private VisualElement screen;
        private VisualElement tooltip;
        private WorldLabels world;
        private Label timer;
        private VisualElement timerFill;
        private bool helpOpen;
        private bool helpSeen;

        /// <summary>The game waits while the player reads.</summary>
        public bool HelpOpen => helpOpen;

        public bool IsPointerOver()
        {
            if (root?.panel == null || Mouse.current == null) return false;
            Vector2 pointer = Mouse.current.position.ReadValue();
            pointer.y = Screen.height - pointer.y;
            return root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, pointer)) != null;
        }

        private void OnEnable()
        {
            game = GetComponent<DuelGame>();
            view = GetComponent<BattleView>();
            root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.styleSheets.Add(styles);
            root.AddToClassList("root");
            root.pickingMode = PickingMode.Ignore;

            world = new WorldLabels(game, view);
            root.Add(world);
            screen = Layer("screen");
            root.Add(screen);
            tooltip = Box("panel tooltip");
            tooltip.pickingMode = PickingMode.Ignore;
            root.Add(tooltip);

            game.Changed += Rebuild;
            view.Popup += world.ShowPopup;
        }

        private void OnDisable()
        {
            game.Changed -= Rebuild;
            view.Popup -= world.ShowPopup;
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null || game.Paused) return;
            if (keys.mKey.wasPressedThisFrame) ToggleSound();
            if (keys.hKey.wasPressedThisFrame) ToggleHelp();
            else if (helpOpen && keys.escapeKey.wasPressedThisFrame) ToggleHelp();
        }

        private void LateUpdate()
        {
            if (game.State == null) return;
            world.style.display = game.Phase == Phase.Handover ? DisplayStyle.None : DisplayStyle.Flex;
            world.Refresh();
            RefreshTimer();
            RefreshTooltip();
        }

        private void ToggleSound()
        {
            game.Sound.Muted = !game.Sound.Muted;
            Rebuild();
        }

        private void ToggleHelp()
        {
            helpOpen = !helpOpen;
            helpSeen = true;
            Rebuild();
        }

        private void Rebuild()
        {
            screen.Clear();
            timer = null;
            switch (game.Phase)
            {
                case Phase.Handover:
                    BuildHandover();
                    break;
                case Phase.Planning:
                    BuildTopBar();
                    BuildUnits();
                    BuildActions();
                    BuildReady();
                    BuildCameraButtons();
                    BuildLog("Що сталося минулого ходу");
                    break;
                case Phase.Replay:
                    BuildSteps();
                    BuildLog("Хід бою");
                    BuildCameraButtons();
                    screen.Add(Button("primary corner", "Пропустити", "Space", game.SkipReplay));
                    break;
                case Phase.GameOver:
                    BuildGameOver();
                    BuildLog("Останній хід");
                    BuildCameraButtons();
                    break;
            }
            if (helpOpen) BuildHelp();
        }

        // Screens

        private void BuildHandover()
        {
            VisualElement cover = Box("cover cover-art");
            cover.Add(Box("cover-shade"));
            cover.Add(Box("cover-logo"));
            VisualElement card = Box("panel card " + SideClass(game.Player));
            card.Add(new Icon(IconKind.CommandPost, Light, game.Player));
            card.Add(Text("card-title", Texts.Name(game.Player)));
            card.Add(Text("card-subtitle", $"Хід {game.State.Turn} з {Rules.TurnLimit}"));
            card.Add(Text("body", game.CanReplay
                ? "Передайте компʼютер цьому гравцеві. Спершу він побачить, як зіткнулися плани, а потім складе новий."
                : "Передайте компʼютер цьому гравцеві. Інший хай не дивиться на екран."));
            card.Add(Button("primary", "Я на місці", "Enter", game.TakeSeat));
            VisualElement row = Box("row");
            if (game.CanReturnToPlan) row.Add(Button("quiet", "Назад до плану", null, game.ReturnToPlan));
            row.Add(Button("quiet", game.OpenMap ? "Приховані вороги: видно" : "Приховані вороги: не видно", null, () => game.OpenMap = !game.OpenMap));
            row.Add(Button("quiet", "Як грати", "H", ToggleHelp));
            row.Add(Button("quiet", "Меню", "Esc", game.AskMenu));
            card.Add(row);
            cover.Add(card);
            screen.Add(cover);
        }

        private void BuildTopBar()
        {
            VisualElement column = Box("top");
            column.pickingMode = PickingMode.Ignore;
            VisualElement bar = Box("panel topbar");

            VisualElement turn = Box("stat");
            turn.Add(Text("caption", "Хід"));
            turn.Add(Text("value", $"{game.State.Turn} / {Rules.TurnLimit}"));
            bar.Add(turn);

            VisualElement time = Box("stat timer");
            timer = Text("value", "");
            time.Add(timer);
            VisualElement track = Box("timer-track");
            timerFill = Box("timer-fill");
            track.Add(timerFill);
            time.Add(track);
            bar.Add(time);

            VisualElement orders = Box("stat");
            orders.Add(Text("caption", "Накази"));
            VisualElement pips = Box("row");
            for (int i = 0; i < Rules.OrdersPerTurn; i++) pips.Add(Box(i < game.Plan.Spent ? "pip pip-used" : "pip"));
            orders.Add(pips);
            bar.Add(orders);
            column.Add(bar);

            Label hint = Text(game.Problem != null ? "hint hint-problem" : "hint", game.Problem ?? Hint());
            column.Add(hint);
            screen.Add(column);
            RefreshTimer();
        }

        private string Hint()
        {
            int left = Rules.OrdersPerTurn - game.Plan.Spent;
            Unit unit = game.Selected;
            if (unit == null)
            {
                if (left == 0) return "Усі накази віддано. Перевірте план і тисніть «Готово»";
                return game.Plan.Orders.Count == 0 ? "Оберіть юніт: на карті або зліва" : $"Залишилося наказів: {left}. Оберіть наступний юніт";
            }
            if (game.OrdersSpent(unit)) return Texts.Explain(OrderError.TooManyOrders);
            switch (game.Mode)
            {
                case OrderType.Fire: return unit.Type == UnitType.Howitzer ? "Вкажіть місце удару в межах червоної зони" : "Вкажіть ціль у межах червоної зони";
                case OrderType.Ambush: return "Вкажіть, де чекати ворога";
                case OrderType.Move: return "Вкажіть, куди їхати. Далі зеленої зони шлях забере кілька ходів";
            }
            switch (unit.Type)
            {
                case UnitType.Drone: return "Вкажіть місце в жовтій зоні: дрон прилетить і підсвітить його";
                case UnitType.Howitzer: return "Клацніть, куди їхати. Для удару натисніть «Удар»";
                case UnitType.CommandPost: return "Вкажіть, куди переїхати. Під час переїзду КП побачить ворог";
                default: return "Клацніть, куди йти, або ворога в червоному колі";
            }
        }

        private void BuildUnits()
        {
            VisualElement list = Box("panel units " + SideClass(game.Player));
            list.Add(Text("panel-title", Texts.Name(game.Player)));
            List<Unit> units = game.OwnUnits();
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                bool ordered = game.Plan.TryGet(unit.Id, out Order order);
                VisualElement card = Button("unit", null, null, () => game.Pick(unit));
                card.EnableInClassList("unit-selected", unit == game.Selected);
                card.EnableInClassList("unit-ordered", game.HasTask(unit));
                card.Add(new Icon(Icon.Of(unit.Type), Light, unit.Side));

                VisualElement lines = Box("unit-lines");
                lines.pickingMode = PickingMode.Ignore;
                VisualElement name = Box("row");
                name.pickingMode = PickingMode.Ignore;
                name.Add(Text("unit-name", game.NameOf(unit)));
                if (unit.Health == Health.Damaged) name.Add(Text("tag tag-bad", Condition(unit)));
                if (unit.PinnedOnTurn == game.State.Turn) name.Add(Text("tag tag-bad", "притиснута"));
                lines.Add(name);
                lines.Add(OrderLine(unit, ordered, order));
                card.Add(lines);

                if (game.HasTask(unit))
                {
                    VisualElement cancel = Button("cancel", null, null, () => game.CancelOrder(unit));
                    cancel.Add(new Icon(IconKind.Cancel, Light));
                    card.Add(cancel);
                }
                else if (i < 10)
                {
                    card.Add(Text("key", ((i + 1) % 10).ToString()));
                }
                list.Add(card);
            }
            screen.Add(list);
        }

        private static string Condition(Unit unit) => unit.Type == UnitType.CommandPost
            ? $"міцність {Rules.CommandPostStrength - unit.HitsTaken} з {Rules.CommandPostStrength}"
            : "пошкоджено";

        private Label OrderLine(Unit unit, bool ordered, Order order)
        {
            if (!ordered && unit.Destination != null) return MarchLine(unit, unit.Destination.Value, "unit-order order-old");
            if (ordered && order.Type == OrderType.Move) return MarchLine(unit, order.Target, "unit-order order-Move");
            if (ordered && order.Type == OrderType.Halt) return Text("unit-order", "марш зупинено");
            if (!ordered)
            {
                return unit.Ambush == null
                    ? Text("unit-order", "без наказу")
                    : Text("unit-order order-Ambush", $"у засідці на {Texts.Where(game.State, unit.Ambush.Value)}");
            }
            if (game.Plan.EndangersAllies(order)) return Text("unit-order order-danger", $"{Texts.Name(order.Type, unit.Type)} · зачепить своїх");
            return Text($"unit-order order-{order.Type}", $"{Texts.Name(order.Type, unit.Type)} → {Texts.Where(game.State, order.Target)}");
        }

        private Label MarchLine(Unit unit, Cell target, string classes)
        {
            March march = game.Plan.MarchOf(unit, target);
            return Text(classes, march == null ? "шлях закрито" : $"{Texts.Where(game.State, target)} · {Texts.Turns(march.Turns)}");
        }

        private void BuildActions()
        {
            Unit unit = game.Selected;
            if (unit == null) return;
            VisualElement bar = Box("panel actions");
            VisualElement about = Box("about");
            about.Add(Text("unit-name", game.NameOf(unit)));
            about.Add(Text("body", Texts.Hint(unit.Type)));
            bar.Add(about);

            List<OrderType> types = DuelGame.OrderTypes(unit.Type);
            for (int i = 0; i < types.Count; i++)
            {
                OrderType type = types[i];
                VisualElement action = Button($"action action-{type}", null, null, () => game.SetMode(type));
                action.EnableInClassList("action-active", game.Mode == type || types.Count == 1);
                action.SetEnabled(!game.OrdersSpent(unit) && !(type == OrderType.Move && unit.PinnedOnTurn == game.State.Turn));
                action.Add(new Icon(Icon.Of(type), Palette.Of(Palette.HighlightOf(type))));
                action.Add(Text("action-name", Texts.Name(type, unit.Type)));
                action.Add(Text("action-note", Texts.Explain(type, unit.Type)));
                action.Add(Text("key key-corner", OrderKeyNames[i]));
                bar.Add(action);
            }
            screen.Add(bar);
        }

        private void BuildReady()
        {
            int left = Rules.OrdersPerTurn - game.Plan.Spent;
            VisualElement ready = Button("primary corner ready", "Готово", "Enter", game.Ready);
            ready.EnableInClassList("ready-full", left == 0);
            ready.Add(Text("ready-note", left == 0 ? "план складено" : $"ще можна віддати: {left}"));
            screen.Add(ready);
        }

        private void BuildCameraButtons()
        {
            VisualElement tools = Box("panel tools");
            tools.Add(Tool(IconKind.Menu, "Меню (Esc)", game.AskMenu));
            tools.Add(Tool(IconKind.TurnLeft, "Повернути (Q)", () => game.Rig.Rotate(45f)));
            tools.Add(Tool(IconKind.TurnRight, "Повернути (E)", () => game.Rig.Rotate(-45f)));
            tools.Add(Tool(IconKind.Plus, "Ближче (коліщатко)", () => game.Rig.Zoom(0.8f)));
            tools.Add(Tool(IconKind.Minus, "Далі (коліщатко)", () => game.Rig.Zoom(1.25f)));
            tools.Add(Tool(IconKind.TopView, "Вид згори (T)", game.Rig.ToggleTopView));
            tools.Add(Tool(IconKind.Home, "Початковий вигляд (V)", game.Rig.ResetView));
            tools.Add(Tool(game.Sound.Muted ? IconKind.SoundOff : IconKind.SoundOn, game.Sound.Muted ? "Увімкнути звук (M)" : "Вимкнути звук (M)", ToggleSound));
            if (game.Phase == Phase.Planning && game.CanReplay) tools.Add(Button("tool-text", "Повтор ходу", null, game.StartReplay));
            tools.Add(Button("tool-text", helpSeen ? "?" : "Як грати", null, ToggleHelp));
            screen.Add(tools);
        }

        private void BuildSteps()
        {
            VisualElement column = Box("top");
            column.pickingMode = PickingMode.Ignore;
            VisualElement bar = Box("panel topbar");
            foreach (TurnStep step in Enum.GetValues(typeof(TurnStep)))
            {
                // Nothing in the prototype acts on this step yet.
                if (step == TurnStep.SmokeAndEw) continue;
                string state = step == game.ReplayStep ? "step step-now" : step < game.ReplayStep ? "step step-done" : "step";
                bar.Add(Text(state, Texts.Name(step)));
            }
            column.Add(bar);
            screen.Add(column);
        }

        private void BuildLog(string title)
        {
            if (game.Log.Count == 0) return;
            VisualElement panel = Box("panel log");
            panel.Add(Text("panel-title", title));
            foreach (DuelGame.LogLine line in game.Log) panel.Add(Text($"log-line log-{line.Tone}", line.Text));
            screen.Add(panel);
        }

        private void BuildGameOver()
        {
            Outcome outcome = game.State.Outcome;
            VisualElement card = Box("panel result");
            if (outcome != Outcome.Draw)
            {
                Side winner = outcome == Outcome.WinA ? Side.A : Side.B;
                card.AddToClassList(SideClass(winner));
                card.Add(new Icon(IconKind.CommandPost, Light, winner));
                card.Add(Text("card-title", $"Перемога: {Texts.Name(winner)}"));
            }
            else
            {
                card.Add(Text("card-title", "Нічия"));
            }
            bool postLost = game.State.Units.Exists(u => u.Type == UnitType.CommandPost && !u.IsAlive);
            card.Add(Text("card-subtitle", postLost ? "Знищено командний пункт" : "Ходи скінчилися, рахуємо втрати"));
            card.Add(Text("body", $"Втрачено юнітів: {Texts.Name(Side.A)} {game.State.Losses(Side.A)}, {Texts.Name(Side.B)} {game.State.Losses(Side.B)}"));
            card.Add(Button("primary", "Ще один матч", null, game.StartMatch));
            card.Add(Button("quiet", "Повтор останнього ходу", null, game.StartReplay));
            screen.Add(card);
        }

        private void BuildHelp()
        {
            VisualElement cover = Box("cover cover-clear");
            VisualElement card = Box("panel card help");
            card.Add(Text("card-title", "Як грати"));
            card.Add(Text("body", "Обидва гравці складають план наосліп, потім усе виконується одночасно. Мета: знищити ворожий командний пункт, він витримує кілька влучань."));
            HelpRow(card, "Клік", "обрати юніт, потім місце на карті");
            HelpRow(card, "Правий клік", "скасувати наказ, зупинити марш");
            HelpRow(card, "1–9, 0, Tab", "обрати юніт або наступний без наказу");
            HelpRow(card, "Z  X  C", "рух, постріл, засідка");
            HelpRow(card, "Backspace, Esc", "скасувати наказ, зняти вибір");
            HelpRow(card, "Тягнути правою, Q  E", "крутити й нахиляти карту");
            HelpRow(card, "Тягнути лівою, W A S D", "пересувати карту");
            HelpRow(card, "Коліщатко", "ближче або далі");
            HelpRow(card, "T,  V", "вид згори, початковий вигляд");
            HelpRow(card, "M", "увімкнути чи вимкнути звук");
            card.Add(Text("body help-end", "Юніт сам знаходить шлях: дорогами швидше, лісом, болотом і вгору повільніше. Далекий марш триває кілька ходів і не забирає нових наказів. Комбо: підсвітіть місце дроном і вдарте туди гаубицею. Снаряд упаде того ж ходу."));
            card.Add(Button("primary", "Зрозуміло", "Esc", ToggleHelp));
            cover.Add(card);
            screen.Add(cover);
        }

        private static void HelpRow(VisualElement parent, string keys, string action)
        {
            VisualElement row = Box("help-row");
            row.Add(Text("help-keys", keys));
            row.Add(Text("help-action", action));
            parent.Add(row);
        }

        // Live parts

        private void RefreshTimer()
        {
            if (timer == null) return;
            int seconds = Mathf.CeilToInt(game.SecondsLeft);
            string caption = $"{seconds / 60}:{seconds % 60:00}";
            if (timer.text != caption) timer.text = caption;
            timer.EnableInClassList("alarm", seconds <= 10);
            timerFill.EnableInClassList("timer-fill-alarm", seconds <= 10);
            timerFill.style.width = Length.Percent(100f * game.SecondsLeft / game.PlanningSeconds);
        }

        private Cell? tooltipCell;
        private Unit tooltipSelected;
        private OrderType? tooltipMode;

        private void RefreshTooltip()
        {
            bool shown = game.Phase == Phase.Planning && game.Hovered != null && !helpOpen;
            tooltip.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown)
            {
                tooltipCell = null;
                return;
            }

            Vector2 pointer = Mouse.current.position.ReadValue();
            pointer.y = Screen.height - pointer.y;
            Vector2 at = RuntimePanelUtils.ScreenToPanel(root.panel, pointer);
            float width = tooltip.layout.width, height = tooltip.layout.height;
            bool flipX = at.x + width + 30f > root.layout.width, flipY = at.y + height + 30f > root.layout.height;
            tooltip.style.left = flipX ? at.x - width - 16f : at.x + 22f;
            tooltip.style.top = flipY ? at.y - height - 16f : at.y + 18f;

            if (tooltipCell == game.Hovered && tooltipSelected == game.Selected && tooltipMode == game.Mode) return;
            tooltipCell = game.Hovered;
            tooltipSelected = game.Selected;
            tooltipMode = game.Mode;
            FillTooltip(game.Hovered.Value);
        }

        private void FillTooltip(Cell cell)
        {
            tooltip.Clear();
            Order? order = game.OrderAt(cell);
            if (order != null)
            {
                bool dangerous = game.Plan.EndangersAllies(order.Value);
                string name = Texts.Name(order.Value.Type, game.Selected.Type);
                tooltip.Add(Text(dangerous ? "tooltip-order order-danger" : $"tooltip-order order-{order.Value.Type}",
                    dangerous ? $"{name}: зачепить своїх!" : name));
                string note = Consequence(order.Value);
                if (note != null) tooltip.Add(Text("body", note));
            }

            Board board = game.State.Board;
            tooltip.Add(Text("tooltip-title", $"{Texts.Where(game.State, cell)} · {Texts.Name(board[cell])}{Texts.Level(board.LevelOf(cell))}"));
            tooltip.Add(Text("body", Texts.Explain(board[cell])));
            if (board.LevelOf(cell) > 0 && board[cell] != Front.Core.Terrain.Mountain) tooltip.Add(Text("body", Texts.ExplainLevel(board.LevelOf(cell))));
            foreach (Unit unit in game.State.Units)
            {
                if (unit.Position != cell || !unit.IsAlive || !view.IsVisible(unit)) continue;
                string side = unit.Side == game.Player ? "" : " ворога";
                string health = unit.Health == Health.Damaged ? $", {Condition(unit)}" : "";
                tooltip.Add(Text(unit.Side == game.Player ? "tooltip-unit" : "tooltip-unit order-Fire", $"{(unit.Side == game.Player ? game.NameOf(unit) : Texts.Name(unit.Type))}{side}{health}"));
            }
            if (!view.IsVisible(cell)) tooltip.Add(Text("body fog-note", "Ворога тут не видно"));
        }

        private string Consequence(Order order)
        {
            if (order.Type == OrderType.Ambush) return "Вистрілить у першого ворога, який зайде сюди або поруч, і зупинить його";
            if (order.Type == OrderType.Move)
            {
                March march = game.Plan.MarchOf(game.Selected, order.Target);
                return march == null ? null : Texts.Describe(march);
            }
            if (order.Type != OrderType.Fire) return null;
            if (game.Selected.Type != UnitType.Howitzer) return "Вистрілить після руху. Хто встигне відʼїхати, той уціліє";
            foreach (Order other in game.Plan.Orders)
            {
                if (other.Type == OrderType.Spot && other.Target == order.Target) return "Дрон підсвічує ціль: снаряд упаде цього ж ходу";
            }
            return "Снаряд упаде наступного ходу. Підсвітіть місце дроном, щоб упав одразу";
        }

        // Elements

        private static string SideClass(Side side) => side == Side.A ? "side-a" : "side-b";

        private static VisualElement Layer(string className)
        {
            VisualElement layer = Box(className);
            layer.pickingMode = PickingMode.Ignore;
            return layer;
        }

        private static VisualElement Box(string classes) => WithClasses(new VisualElement(), classes);

        private static Label Text(string classes, string text) =>
            WithClasses(new Label(text) { pickingMode = PickingMode.Ignore }, classes);

        private static T WithClasses<T>(T element, string classes) where T : VisualElement
        {
            foreach (string name in classes.Split(' ')) element.AddToClassList(name);
            return element;
        }

        private static VisualElement Tool(IconKind icon, string hint, Action action)
        {
            VisualElement tool = Button("tool", null, null, action);
            tool.Add(new Icon(icon, Light));
            Label label = Text("tool-hint", hint);
            tool.Add(label);
            return tool;
        }

        /// <summary>Buttons take no keyboard focus: Enter, Space and Tab belong to the game.</summary>
        private static VisualElement Button(string classes, string caption, string key, Action action)
        {
            var button = WithClasses(new VisualElement { focusable = false }, "button " + classes);
            if (caption != null) button.Add(Text("button-text", caption));
            if (key != null) button.Add(Text("key", key));
            button.AddManipulator(new Clickable(action));
            return button;
        }
    }
}

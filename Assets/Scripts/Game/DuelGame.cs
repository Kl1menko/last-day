using System;
using System.Collections;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Front.Game
{
    public enum Phase { Handover, Replay, Planning, GameOver }

    /// <summary>A duel for two players taking turns at one computer. Each sees only what their own side sees.</summary>
    [RequireComponent(typeof(BattleView), typeof(CameraRig), typeof(DuelHud))]
    public sealed class DuelGame : MonoBehaviour
    {
        public struct Memory
        {
            public Cell Cell;
            public int Turn;
        }

        public struct LogLine
        {
            public string Text;
            public Tone Tone;
        }

        private static readonly Key[] UnitKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7
        };

        private static readonly Key[] OrderKeys = { Key.Z, Key.X, Key.C };

        [SerializeField] private float planningSeconds = 120f;
        [SerializeField] private bool openMap;

        private readonly Dictionary<Side, PlanDraft> plans = new Dictionary<Side, PlanDraft>();
        private readonly Dictionary<Side, Dictionary<int, Memory>> memories = new Dictionary<Side, Dictionary<int, Memory>>();
        private readonly List<LogLine> log = new List<LogLine>();
        private readonly Dictionary<Cell, OrderType> options = new Dictionary<Cell, OrderType>();
        private BattleView view;
        private DuelHud hud;
        private GameState replayStart;
        private List<TurnEvent> replayEvents;
        private Coroutine replay;

        /// <summary>Raised when something the interface shows has changed. Time and the pointer are read every frame instead.</summary>
        public event Action Changed;

        public CameraRig Rig { get; private set; }
        public GameState State { get; private set; }
        public Phase Phase { get; private set; }
        public Side Player { get; private set; }
        public Unit Selected { get; private set; }
        /// <summary>Order type picked by a button. Null lets the clicked cell decide.</summary>
        public OrderType? Mode { get; private set; }
        public float SecondsLeft { get; private set; }
        public float PlanningSeconds => planningSeconds;
        /// <summary>Why the last click did nothing. Null when all is well.</summary>
        public string Problem { get; private set; }
        public TurnStep? ReplayStep { get; private set; }
        public Cell? Hovered { get; private set; }
        public IReadOnlyList<LogLine> Log => log;
        public PlanDraft Plan => plans[Player];
        public IReadOnlyDictionary<int, Memory> Memories => memories[Player];
        public bool CanReplay => replayEvents != null;
        public bool CanReturnToPlan => Phase == Phase.Handover && Player == Side.B;

        /// <summary>Shows both sides at all times, for learning the rules.</summary>
        public bool OpenMap
        {
            get => openMap;
            set
            {
                openMap = value;
                Changed?.Invoke();
            }
        }

        private Side? Eyes => openMap || State.Outcome != Outcome.InProgress ? (Side?)null : Player;

        private void Awake()
        {
            view = GetComponent<BattleView>();
            Rig = GetComponent<CameraRig>();
            hud = GetComponent<DuelHud>();
        }

        private void Start() => StartMatch();

        // Flow of the match

        public void StartMatch()
        {
            State = DuelSetup.Create();
            replayEvents = null;
            log.Clear();
            memories[Side.A] = new Dictionary<int, Memory>();
            memories[Side.B] = new Dictionary<int, Memory>();
            view.Build(State);
            view.Show(State, Eyes);
            Rig.SetBoard(State.Board);
            StartTurn();
        }

        private void StartTurn()
        {
            plans[Side.A] = new PlanDraft(State, Side.A);
            plans[Side.B] = new PlanDraft(State, Side.B);
            HandOver(Side.A);
        }

        private void HandOver(Side side)
        {
            Player = side;
            Enter(Phase.Handover);
        }

        private void Enter(Phase phase)
        {
            Phase = phase;
            Selected = null;
            Mode = null;
            Problem = null;
            Rig.Present(Player, phase == Phase.Replay || phase == Phase.GameOver);
            if (phase == Phase.Planning) view.Show(State, Eyes);
            RefreshPlan();
        }

        /// <summary>The player has taken the seat. The last turn is shown first, through their eyes.</summary>
        public void TakeSeat()
        {
            if (Phase != Phase.Handover) return;
            SecondsLeft = planningSeconds;
            if (CanReplay) StartReplay();
            else Enter(Phase.Planning);
        }

        /// <summary>The first player changed their mind before the second one sat down.</summary>
        public void ReturnToPlan()
        {
            if (!CanReturnToPlan) return;
            Player = Side.A;
            SecondsLeft = Mathf.Max(SecondsLeft, 10f);
            Enter(Phase.Planning);
        }

        public void StartReplay()
        {
            if (Phase == Phase.Replay || !CanReplay) return;
            log.Clear();
            ReplayStep = null;
            Enter(Phase.Replay);
            replay = StartCoroutine(RunReplay());
        }

        private IEnumerator RunReplay()
        {
            yield return view.Play(replayStart, replayEvents, Eyes, ShowStep, AddToLog);
            FinishReplay();
        }

        private void ShowStep(TurnStep step)
        {
            ReplayStep = step;
            Changed?.Invoke();
        }

        private void AddToLog(string text, Tone tone)
        {
            log.Add(new LogLine { Text = text, Tone = tone });
            Changed?.Invoke();
        }

        public void SkipReplay()
        {
            if (Phase != Phase.Replay) return;
            StopCoroutine(replay);
            log.Clear();
            view.PlayInstantly(replayStart, replayEvents, Eyes, AddToLog);
            FinishReplay();
        }

        private void FinishReplay()
        {
            ReplayStep = null;
            view.ClearEffects();
            view.Show(State, Eyes);
            Enter(State.Outcome == Outcome.InProgress ? Phase.Planning : Phase.GameOver);
        }

        /// <summary>Closes the current plan. When both are closed, the turn is played.</summary>
        public void Ready()
        {
            if (Phase != Phase.Planning) return;
            if (Player == Side.A)
            {
                HandOver(Side.B);
                return;
            }

            replayStart = State;
            TurnResult result = TurnResolver.Resolve(State, plans[Side.A].Orders, plans[Side.B].Orders);
            State = result.State;
            replayEvents = result.Events;
            Remember(Side.A);
            Remember(Side.B);
            if (State.Outcome == Outcome.InProgress) StartTurn();
            else StartReplay();
        }

        private void Remember(Side side)
        {
            Dictionary<int, Memory> memory = memories[side];
            foreach (Unit unit in State.Units)
            {
                if (unit.Side == side) continue;
                if (Vision.CanSee(State, side, unit))
                {
                    memory[unit.Id] = new Memory { Cell = unit.Position, Turn = State.Turn - 1 };
                    if (!unit.IsAlive) memory.Remove(unit.Id);
                }
                else if (memory.TryGetValue(unit.Id, out Memory last) && Vision.CanSee(State, side, last.Cell))
                {
                    memory.Remove(unit.Id);
                }
            }
        }

        // Orders

        public List<Unit> OwnUnits() => State.Units.FindAll(u => u.Side == Player && u.IsAlive);

        public static List<OrderType> OrderTypes(UnitType type)
        {
            if (type == UnitType.Drone) return new List<OrderType> { OrderType.Spot };
            var types = new List<OrderType> { OrderType.Move };
            if (type == UnitType.Howitzer || Rules.HasDirectFire(type)) types.Add(OrderType.Fire);
            if (Rules.HasDirectFire(type)) types.Add(OrderType.Ambush);
            return types;
        }

        public bool OrdersSpent(Unit unit) => Plan.Orders.Count >= Rules.OrdersPerTurn && !Plan.TryGet(unit.Id, out _);

        /// <summary>The order a click on this cell would give to the selected unit, or null.</summary>
        public Order? OrderAt(Cell cell)
        {
            if (Selected == null || !options.TryGetValue(cell, out OrderType type)) return null;
            return new Order(Selected.Id, type, cell);
        }

        public void Select(Unit unit)
        {
            if (Phase != Phase.Planning) return;
            Selected = unit;
            Mode = null;
            Problem = null;
            RefreshPlan();
        }

        public void SetMode(OrderType type)
        {
            if (Selected == null) return;
            Mode = Mode == type ? (OrderType?)null : type;
            Problem = null;
            RefreshPlan();
        }

        public void CancelOrder(Unit unit)
        {
            Plan.Cancel(unit.Id);
            Problem = null;
            RefreshPlan();
        }

        public void ClickCell(Cell cell)
        {
            if (Phase != Phase.Planning) return;
            List<Unit> own = OwnUnits().FindAll(u => u.Position == cell);
            if (Selected != null && (Mode != null || own.Count == 0))
            {
                OrderError error = Plan.TrySet(new Order(Selected.Id, Mode ?? GuessOrder(Selected, cell), cell));
                if (error == OrderError.None)
                {
                    Select(null);
                    return;
                }
                Problem = Texts.Explain(error);
                Changed?.Invoke();
                return;
            }
            // Clicking again reaches the unit under a drone.
            if (own.Count > 0) Select(own[(own.IndexOf(Selected) + 1) % own.Count]);
            else Select(null);
        }

        private OrderType GuessOrder(Unit unit, Cell cell)
        {
            if (unit.Type == UnitType.Drone) return OrderType.Spot;
            bool enemy = State.Units.Exists(u =>
                u.Side != Player && u.IsAlive && u.IsGround && u.Position == cell && view.IsVisible(u));
            bool canMove = OrderRules.CheckOrder(State, Player, new Order(unit.Id, OrderType.Move, cell)) == OrderError.None;
            bool canFire = OrderRules.CheckOrder(State, Player, new Order(unit.Id, OrderType.Fire, cell)) == OrderError.None;
            return canFire && (enemy || unit.Type == UnitType.Howitzer && !canMove) ? OrderType.Fire : OrderType.Move;
        }

        private void RefreshPlan()
        {
            options.Clear();
            view.Plan.Clear();
            if (Phase == Phase.Planning)
            {
                FindOptions();
                ShowOrders();
            }

            var highlights = new Dictionary<Cell, Highlight>();
            foreach (KeyValuePair<Cell, OrderType> option in options)
            {
                bool dangerous = Plan.EndangersAllies(new Order(Selected.Id, option.Value, option.Key));
                highlights[option.Key] = dangerous ? Highlight.Danger : Palette.HighlightOf(option.Value);
            }
            view.SetHighlights(highlights);
            ShowPreview();
            Changed?.Invoke();
        }

        private void FindOptions()
        {
            if (Selected == null || OrdersSpent(Selected)) return;
            if (Mode != null)
            {
                foreach (Cell cell in Plan.Targets(Selected, Mode.Value)) options[cell] = Mode.Value;
                return;
            }
            foreach (OrderType type in OrderTypes(Selected.Type))
            {
                if (type == OrderType.Ambush) continue;
                foreach (Cell cell in Plan.Targets(Selected, type))
                {
                    // A click on an own unit selects it, so such cells need the order picked by a button.
                    if (GuessOrder(Selected, cell) == type && !OwnUnits().Exists(u => u.Position == cell)) options[cell] = type;
                }
            }
        }

        private void ShowOrders()
        {
            foreach (Unit unit in OwnUnits())
            {
                if (Plan.TryGet(unit.Id, out Order order)) view.Plan.Order(State.Board, unit, order, Plan.EndangersAllies(order));
                else if (unit.Ambush != null) view.Plan.Order(State.Board, unit, new Order(unit.Id, OrderType.Ambush, unit.Ambush.Value), false);
            }
            foreach (Shell shell in State.Shells)
            {
                if (State.Find(shell.HowitzerId).Side == Player) view.Plan.Shell(State.Board, shell.Target);
            }
            if (Selected != null) view.Plan.Selection(State.Board, Selected.Position);
        }

        private void ShowPreview()
        {
            view.Preview.Clear();
            if (Phase != Phase.Planning || Hovered == null)
            {
                view.SetCursor(null, Highlight.Hover);
                return;
            }
            Cell cell = Hovered.Value;
            Order? order = OrderAt(cell);
            bool pickable = OwnUnits().Exists(u => u.Position == cell);
            view.SetCursor(cell, Selected != null && order == null && !pickable ? Highlight.Blocked : Highlight.Hover);
            if (order != null) view.Preview.Order(State.Board, Selected, order.Value, Plan.EndangersAllies(order.Value));
        }

        // Input

        private void Update()
        {
            if (hud.HelpOpen) return;
            bool overInterface = hud.IsPointerOver();
            if (Phase != Phase.Handover) Rig.ReadInput(overInterface);
            ReadKeys(Keyboard.current);
            if (Phase != Phase.Planning) return;

            SecondsLeft -= Time.deltaTime;
            if (SecondsLeft <= 0f)
            {
                Ready();
                return;
            }

            Cell? under = overInterface || Rig.Dragging || Mouse.current == null ? null : CellUnder(Mouse.current.position.ReadValue());
            if (under != Hovered)
            {
                Hovered = under;
                ShowPreview();
            }
            if (Rig.LeftClicked)
            {
                if (under != null) ClickCell(under.Value);
                else Select(null);
            }
            else if (Rig.RightClicked)
            {
                RightClick(under);
            }
        }

        private void ReadKeys(Keyboard keys)
        {
            if (keys == null) return;
            bool confirm = keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame;
            switch (Phase)
            {
                case Phase.Handover:
                    if (confirm) TakeSeat();
                    return;
                case Phase.Replay:
                    if (confirm || keys.spaceKey.wasPressedThisFrame) SkipReplay();
                    return;
                case Phase.GameOver:
                    return;
            }

            if (confirm)
            {
                Ready();
                return;
            }
            List<Unit> units = OwnUnits();
            for (int i = 0; i < units.Count; i++)
            {
                if (keys[UnitKeys[i]].wasPressedThisFrame) Select(units[i] == Selected ? null : units[i]);
            }
            if (keys.tabKey.wasPressedThisFrame) SelectNextIdle(units);
            if (keys.escapeKey.wasPressedThisFrame) Select(null);
            if (Selected == null) return;

            List<OrderType> types = OrderTypes(Selected.Type);
            for (int i = 0; i < types.Count; i++)
            {
                if (keys[OrderKeys[i]].wasPressedThisFrame) SetMode(types[i]);
            }
            if (keys.backspaceKey.wasPressedThisFrame || keys.deleteKey.wasPressedThisFrame) CancelOrder(Selected);
        }

        private void SelectNextIdle(List<Unit> units)
        {
            int start = units.IndexOf(Selected);
            for (int i = 1; i <= units.Count; i++)
            {
                Unit unit = units[(start + i + units.Count) % units.Count];
                if (Plan.TryGet(unit.Id, out _)) continue;
                Select(unit);
                return;
            }
        }

        private void RightClick(Cell? cell)
        {
            Unit unit = cell == null ? null : OwnUnits().Find(u => u.Position == cell && Plan.TryGet(u.Id, out _));
            unit = unit ?? Selected;
            if (unit != null && Plan.TryGet(unit.Id, out _)) CancelOrder(unit);
            else Select(null);
        }

        private Cell? CellUnder(Vector2 screen)
        {
            Ray ray = Camera.main.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return null;
            Vector3 point = ray.GetPoint(distance);
            var cell = new Cell(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
            return State.Board.Contains(cell) ? cell : (Cell?)null;
        }
    }
}

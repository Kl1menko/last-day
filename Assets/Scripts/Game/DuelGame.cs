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
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0
        };

        private static readonly Key[] OrderKeys = { Key.Z, Key.X, Key.C };

        [SerializeField] private float planningSeconds = 120f;
        [SerializeField] private bool openMap;
        [Tooltip("A file from Assets/Maps.")]
        [SerializeField] private TextAsset map;

        private readonly Dictionary<Side, PlanDraft> plans = new Dictionary<Side, PlanDraft>();
        private readonly Dictionary<Side, Dictionary<int, Memory>> memories = new Dictionary<Side, Dictionary<int, Memory>>();
        private readonly List<LogLine> log = new List<LogLine>();
        private BattleView view;
        private DuelHud hud;
        private int lastTick;
        private GameState replayStart;
        private List<TurnEvent> replayEvents;
        private Coroutine replay;

        /// <summary>Raised when something the interface shows has changed. Time and the pointer are read every frame instead.</summary>
        public event Action Changed;
        /// <summary>A new match has been set up.</summary>
        public event Action MatchStarted;
        /// <summary>The player wants to see the main menu.</summary>
        public event Action MenuAsked;

        public CameraRig Rig { get; private set; }
        public BattleSound Sound { get; private set; }
        public GameState State { get; private set; }
        public Phase Phase { get; private set; }
        public Side Player { get; private set; }
        public Unit Selected { get; private set; }
        /// <summary>Order type picked by a button. Null lets the clicked cell decide.</summary>
        public OrderType? Mode { get; private set; }
        public float SecondsLeft { get; private set; }
        public float PlanningSeconds
        {
            get => planningSeconds;
            set => planningSeconds = value;
        }

        /// <summary>The menu lies over the game: no input, no time.</summary>
        public bool Paused { get; set; }
        public bool IsOver => State == null || Phase == Phase.GameOver;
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
            Sound = GetComponent<BattleSound>();
            hud = GetComponent<DuelHud>();
        }

        private void Start()
        {
            // With a menu in the scene, the menu starts the match.
            if (MenuAsked == null) StartMatch();
        }

        public void AskMenu() => MenuAsked?.Invoke();

        // Flow of the match

        public void StartMatch()
        {
            if (replay != null) StopCoroutine(replay);
            State = MapFile.Load(map.text);
            replayEvents = null;
            log.Clear();
            memories[Side.A] = new Dictionary<int, Memory>();
            memories[Side.B] = new Dictionary<int, Memory>();
            view.Build(State);
            view.Show(State, Eyes);
            Rig.SetBoard(State);
            StartTurn();
            MatchStarted?.Invoke();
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
            Sound.Enter(phase);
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
            Sound.Play(Cue.Ready);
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

        public bool OrdersSpent(Unit unit) => Plan.Spent >= Rules.OrdersPerTurn && !Plan.TryGet(unit.Id, out _);

        /// <summary>The order a click on this place would give to the selected unit, or null.</summary>
        public Order? OrderAt(Cell cell)
        {
            if (Phase != Phase.Planning || Selected == null || OrdersSpent(Selected)) return null;
            // A click on an own unit selects it, so such a place needs the order picked by a button.
            if (Mode == null && OwnUnits().Exists(u => u.Position == cell)) return null;
            var order = new Order(Selected.Id, Mode ?? GuessOrder(Selected, cell), cell);
            return OrderRules.CheckOrder(State, Player, order) == OrderError.None ? order : (Order?)null;
        }

        public void Select(Unit unit)
        {
            if (Phase != Phase.Planning) return;
            if (unit != null && unit != Selected) Sound.Play(Cue.Select);
            Selected = unit;
            Mode = null;
            Problem = null;
            RefreshPlan();
        }

        /// <summary>Selects from the list or the keyboard. The unit may be out of the picture, so the camera goes to it.</summary>
        public void Pick(Unit unit)
        {
            Select(unit == Selected ? null : unit);
            if (Selected != null) Rig.Focus(BoardView.Surface(unit.Position));
        }

        public string NameOf(Unit unit) => Texts.Name(State, unit);

        public void SetMode(OrderType type)
        {
            if (Selected == null) return;
            Mode = Mode == type ? (OrderType?)null : type;
            Sound.Play(Cue.Click);
            Problem = null;
            RefreshPlan();
        }

        public void CancelOrder(Unit unit)
        {
            bool ordered = Plan.TryGet(unit.Id, out _);
            if (ordered) Plan.Cancel(unit.Id);
            // The march of an earlier turn is stopped by an order of its own, and cancelling that lets it go on.
            else if (unit.Destination != null) Plan.TrySet(new Order(unit.Id, OrderType.Halt, unit.Position));
            else return;
            Sound.Play(Cue.Cancel);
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
                Sound.Play(error == OrderError.None ? Cue.Order : Cue.Error);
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
            bool canFire = OrderRules.CheckOrder(State, Player, new Order(unit.Id, OrderType.Fire, cell)) == OrderError.None;
            return canFire && enemy ? OrderType.Fire : OrderType.Move;
        }

        private void RefreshPlan()
        {
            view.Plan.Clear();
            if (Phase == Phase.Planning)
            {
                ShowOrders();
            }
            ShowArea();
            ShowPreview();
            Changed?.Invoke();
        }

        /// <summary>The area the selected unit reaches with the picked order, or with a move.</summary>
        private void ShowArea()
        {
            var nothing = new List<Cell>();
            if (Phase != Phase.Planning || Selected == null || OrdersSpent(Selected))
            {
                view.SetArea(Highlight.Move, nothing, nothing);
                return;
            }
            OrderType type = Mode ?? OrderTypes(Selected.Type)[0];
            List<Cell> cells = OrderRules.LegalTargets(State, Selected, type);
            // The unit stands inside its own area, so there is no hole around it.
            if (type == OrderType.Move && cells.Count > 0) cells.Add(Selected.Position);
            List<Cell> dangerous = nothing;
            if (type == OrderType.Fire && Selected.Type == UnitType.Howitzer)
            {
                HashSet<Cell> own = Plan.OwnPlaces();
                dangerous = cells.FindAll(own.Contains);
            }
            view.SetArea(Palette.HighlightOf(type), cells, dangerous);
            if (Mode != null) return;
            foreach (Unit enemy in State.Units)
            {
                if (enemy.Side == Player || !enemy.IsAlive || !enemy.IsGround || !view.IsVisible(enemy)) continue;
                if (GuessOrder(Selected, enemy.Position) == OrderType.Fire) view.Plan.Target(enemy.Position);
            }
        }

        private void ShowOrders()
        {
            foreach (Unit unit in OwnUnits())
            {
                if (Plan.TryGet(unit.Id, out Order order)) Draw(view.Plan, unit, order, false);
                else if (unit.Destination != null) Draw(view.Plan, unit, new Order(unit.Id, OrderType.Move, unit.Destination.Value), true);
                else if (unit.Ambush != null) view.Plan.Order(unit, new Order(unit.Id, OrderType.Ambush, unit.Ambush.Value), false);
            }
            foreach (Shell shell in State.Shells)
            {
                if (State.Find(shell.HowitzerId).Side == Player) view.Plan.Shell(shell.Target);
            }
            if (Selected != null) view.Plan.Selection(BoardView.OnSurface(view.PositionOf(Selected)));
        }

        private void Draw(OrderMarkers markers, Unit unit, Order order, bool old)
        {
            if (order.Type == OrderType.Halt) return;
            if (order.Type != OrderType.Move)
            {
                markers.Order(unit, order, Plan.EndangersAllies(order));
                return;
            }
            March march = Plan.MarchOf(unit, order.Target);
            if (march != null) markers.March(unit, march, old);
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
            if (order != null) Draw(view.Preview, Selected, order.Value, false);
        }

        // Input

        private void Update()
        {
            if (Paused || State == null || hud.HelpOpen) return;
            bool overInterface = hud.IsPointerOver();
            if (Phase != Phase.Handover) Rig.ReadInput(overInterface);
            ReadKeys(Keyboard.current);
            if (Phase != Phase.Planning) return;

            SecondsLeft -= Time.deltaTime;
            int second = Mathf.CeilToInt(SecondsLeft);
            if (second != lastTick && second > 0 && second <= 10) Sound.Play(Cue.Tick);
            lastTick = second;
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
            if (keys.escapeKey.wasPressedThisFrame && Selected == null && MenuAsked != null)
            {
                AskMenu();
                return;
            }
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
            for (int i = 0; i < Mathf.Min(units.Count, UnitKeys.Length); i++)
            {
                if (keys[UnitKeys[i]].wasPressedThisFrame) Pick(units[i]);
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
                if (HasTask(unit)) continue;
                Pick(unit);
                return;
            }
        }

        /// <summary>The unit has an order in this plan, or goes on with an earlier march.</summary>
        public bool HasTask(Unit unit) => Plan.TryGet(unit.Id, out _) || unit.Destination != null;

        private void RightClick(Cell? cell)
        {
            Unit unit = cell == null ? null : OwnUnits().Find(u => u.Position == cell && HasTask(u));
            unit = unit ?? Selected;
            if (unit != null && HasTask(unit)) CancelOrder(unit);
            else Select(null);
        }

        private Cell? CellUnder(Vector2 screen)
        {
            if (!BoardView.Hit(Camera.main.ScreenPointToRay(screen), out Vector3 point)) return null;
            Cell cell = BoardView.CellAt(point);
            return State.Board.Contains(cell) ? cell : (Cell?)null;
        }
    }
}

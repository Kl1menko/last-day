using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Front.Game
{
    public enum Phase { Handover, Replay, Planning, GameOver }

    /// <summary>A duel for two players taking turns at one computer. Each sees only what their own side sees.</summary>
    [RequireComponent(typeof(BattleView), typeof(DuelHud))]
    public sealed class DuelGame : MonoBehaviour
    {
        public struct Memory
        {
            public Cell Cell;
            public int Turn;
        }

        [SerializeField] private float planningSeconds = 120f;
        [SerializeField] private bool openMap;

        private readonly Dictionary<Side, PlanDraft> plans = new Dictionary<Side, PlanDraft>();
        private readonly Dictionary<Side, Dictionary<int, Memory>> memories = new Dictionary<Side, Dictionary<int, Memory>>();
        private readonly List<string> log = new List<string>();
        private BattleView view;
        private DuelHud hud;
        private GameState replayStart;
        private List<TurnEvent> replayEvents;
        private Coroutine replay;
        private List<Cell> highlights = new List<Cell>();
        private Cell? hovered;

        public GameState State { get; private set; }
        public Phase Phase { get; private set; }
        public Side Player { get; private set; }
        public Unit Selected { get; private set; }
        /// <summary>Order type picked by a button. Null lets the clicked cell decide.</summary>
        public OrderType? Mode { get; private set; }
        public float SecondsLeft { get; private set; }
        public string Message { get; private set; }
        public TurnStep? ReplayStep { get; private set; }
        public IReadOnlyList<string> Log => log;
        public PlanDraft Plan => plans[Player];
        public IReadOnlyDictionary<int, Memory> Memories => memories[Player];
        public bool CanReplay => replayEvents != null;

        /// <summary>Shows both sides at all times, for learning the rules.</summary>
        public bool OpenMap
        {
            get => openMap;
            set => openMap = value;
        }

        private Side? Eyes => openMap || State.Outcome != Outcome.InProgress ? (Side?)null : Player;

        private void Awake()
        {
            view = GetComponent<BattleView>();
            hud = GetComponent<DuelHud>();
            StartMatch();
        }

        public void StartMatch()
        {
            State = DuelSetup.Create();
            replayEvents = null;
            memories[Side.A] = new Dictionary<int, Memory>();
            memories[Side.B] = new Dictionary<int, Memory>();
            view.Build(State);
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
            Phase = Phase.Handover;
            Select(null);
        }

        /// <summary>The player has taken the seat. The last turn is shown first, through their eyes.</summary>
        public void TakeSeat()
        {
            if (Phase != Phase.Handover) return;
            SecondsLeft = planningSeconds;
            if (CanReplay) StartReplay();
            else StartPlanning();
        }

        public void StartReplay()
        {
            Select(null);
            view.ClearMarkers();
            log.Clear();
            Phase = Phase.Replay;
            replay = StartCoroutine(RunReplay());
        }

        private System.Collections.IEnumerator RunReplay()
        {
            yield return view.Play(replayStart, replayEvents, Eyes, step => ReplayStep = step, log.Add);
            FinishReplay();
        }

        public void SkipReplay()
        {
            if (Phase != Phase.Replay) return;
            StopCoroutine(replay);
            view.StopAllCoroutines();
            FinishReplay();
        }

        private void FinishReplay()
        {
            ReplayStep = null;
            view.ClearEffects();
            if (State.Outcome == Outcome.InProgress)
            {
                StartPlanning();
                return;
            }
            Phase = Phase.GameOver;
            view.Show(State, null);
        }

        private void StartPlanning()
        {
            Phase = Phase.Planning;
            Refresh();
        }

        public void Select(Unit unit)
        {
            Selected = unit;
            Mode = null;
            Message = null;
            if (Phase == Phase.Planning) Refresh();
        }

        public void SetMode(OrderType type)
        {
            Mode = Mode == type ? (OrderType?)null : type;
            Message = null;
            Refresh();
        }

        public void CancelOrder(Unit unit)
        {
            Plan.Cancel(unit.Id);
            Message = null;
            Refresh();
        }

        public void ClickCell(Cell cell)
        {
            if (Phase != Phase.Planning) return;
            List<Unit> own = State.Units.FindAll(u => u.Side == Player && u.IsAlive && u.Position == cell);
            if (Selected != null && (Mode != null || own.Count == 0))
            {
                Unit unit = Selected;
                OrderError error = Plan.TrySet(new Order(unit.Id, Mode ?? GuessOrder(unit, cell), cell));
                if (error == OrderError.None) Select(null);
                else Message = Texts.Explain(error);
                return;
            }
            // Clicking again reaches the unit under a drone.
            if (own.Count > 0) Select(own[(own.IndexOf(Selected) + 1) % own.Count]);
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

        /// <summary>Closes the current plan. When both are closed, the turn is played.</summary>
        public void Ready()
        {
            if (Phase != Phase.Planning) return;
            Phase = Phase.Handover;
            view.ClearMarkers();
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

        private void Refresh()
        {
            highlights = new List<Cell>();
            if (Selected != null)
            {
                if (Mode != null) highlights = Plan.Targets(Selected, Mode.Value);
                else if (Selected.Type == UnitType.Drone) highlights = Plan.Targets(Selected, OrderType.Spot);
                else highlights = Plan.Targets(Selected, OrderType.Move);
            }
            view.Show(State, Eyes, highlights, hovered);

            view.ClearMarkers();
            foreach (Unit unit in State.Units)
            {
                if (unit.Side != Player || !unit.IsAlive) continue;
                if (Plan.TryGet(unit.Id, out Order order)) view.MarkOrder(unit, order, Plan.EndangersAllies(order));
                else if (unit.Ambush != null) view.MarkAmbush(unit, unit.Ambush.Value);
            }
            foreach (Shell shell in State.Shells)
            {
                if (State.Find(shell.HowitzerId).Side == Player) view.MarkShell(shell.Target);
            }
            if (Selected != null) view.MarkSelection(Selected);
        }

        private void Update()
        {
            MoveCamera();
            if (Phase != Phase.Planning) return;

            SecondsLeft -= Time.deltaTime;
            if (SecondsLeft <= 0f)
            {
                Ready();
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Cell? under = CellUnder(mouse.position.ReadValue());
            if (under != hovered)
            {
                hovered = under;
                view.PaintBoard(highlights, hovered);
            }
            if (under != null && mouse.leftButton.wasPressedThisFrame) ClickCell(under.Value);
            if (mouse.rightButton.wasPressedThisFrame) RightClick(under);
        }

        private void RightClick(Cell? cell)
        {
            Unit unit = cell == null ? null : State.Units.Find(u =>
                u.Side == Player && u.IsAlive && u.Position == cell && Plan.TryGet(u.Id, out _));
            unit = unit ?? Selected;
            if (unit != null && Plan.TryGet(unit.Id, out _)) CancelOrder(unit);
            else Select(null);
        }

        private Cell? CellUnder(Vector2 screen)
        {
            if (hud.Covers(screen)) return null;
            Ray ray = Camera.main.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return null;
            Vector3 point = ray.GetPoint(distance);
            var cell = new Cell(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
            return State.Board.Contains(cell) ? cell : (Cell?)null;
        }

        /// <summary>Straight down over the map while planning, at an angle while the turn plays.</summary>
        private void MoveCamera()
        {
            float pitch = Phase == Phase.Replay || Phase == Phase.GameOver ? 55f : 90f;
            float yaw = Player == Side.A ? 0f : 180f;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            var center = new Vector3(State.Board.Width / 2f, 0f, State.Board.Height / 2f);
            Transform eye = Camera.main.transform;
            float speed = 1f - Mathf.Exp(-5f * Time.deltaTime);
            // The view is covered between players, so the camera can jump to the other side.
            if (Phase == Phase.Handover) speed = 1f;
            Camera.main.fieldOfView = 40f;
            eye.rotation = Quaternion.Slerp(eye.rotation, rotation, speed);
            eye.position = center - eye.forward * 20f;
        }
    }
}

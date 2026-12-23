using System;
using System.Collections;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    /// <summary>Shows the board and units as plain shapes and plays back turn events. It never decides the battle.</summary>
    public sealed class BattleView : MonoBehaviour
    {
        private const float MoveTime = 0.35f;
        private const float ShotTime = 0.4f;
        private const float ExplosionTime = 0.5f;
        private const float StepPause = 0.25f;

        [SerializeField] private Material material;

        private sealed class UnitModel
        {
            public GameObject Root;
            public Renderer[] Renderers;
            public Health ShownHealth;
        }

        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private readonly Dictionary<int, UnitModel> models = new Dictionary<int, UnitModel>();
        private Renderer[,] tiles;
        private GameObject[,] decorations;
        private Terrain[,] shownTerrain;
        private Transform markers;
        private Transform effects;

        /// <summary>The state on screen: the current one, or the replayed one during playback.</summary>
        public GameState Shown { get; private set; }

        /// <summary>Whose eyes the board is shown through. Null shows everything.</summary>
        public Side? Viewer { get; private set; }

        public static Vector3 Center(Cell cell) => new Vector3(cell.X + 0.5f, 0f, cell.Y + 0.5f);

        public bool IsVisible(Unit unit) => Viewer == null || Vision.CanSee(Shown, Viewer.Value, unit);

        private bool IsVisible(Cell cell) => Viewer == null || Vision.CanSee(Shown, Viewer.Value, cell);

        public void Build(GameState state)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            models.Clear();
            markers = NewGroup("Markers");
            effects = NewGroup("Effects");

            Transform board = NewGroup("Board");
            tiles = new Renderer[state.Board.Width, state.Board.Height];
            decorations = new GameObject[state.Board.Width, state.Board.Height];
            shownTerrain = new Terrain[state.Board.Width, state.Board.Height];
            for (int y = 0; y < state.Board.Height; y++)
            {
                for (int x = 0; x < state.Board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    float height = GroundHeight(state.Board[cell]);
                    GameObject tile = Shape(PrimitiveType.Cube, board, Center(cell) + Vector3.up * (height - 0.25f),
                        new Vector3(0.96f, 0.5f, 0.96f), Color.white);
                    tile.name = Texts.Name(cell);
                    tiles[x, y] = tile.GetComponent<Renderer>();
                    tiles[x, y].material = new Material(material);
                    decorations[x, y] = Decorate(board, cell, state.Board[cell]);
                    shownTerrain[x, y] = state.Board[cell];
                }
            }

            Transform units = NewGroup("Units");
            foreach (Unit unit in state.Units) models[unit.Id] = BuildUnit(units, unit);
        }

        public void Show(GameState state, Side? viewer, ICollection<Cell> highlights = null, Cell? hovered = null)
        {
            Shown = state;
            Viewer = viewer;
            foreach (Unit unit in state.Units)
            {
                UnitModel model = models[unit.Id];
                model.Root.transform.position = StandingPoint(unit);
                model.Root.SetActive(IsVisible(unit));
                ShowHealth(model, unit);
            }
            PaintBoard(highlights, hovered);
        }

        public void PaintBoard(ICollection<Cell> highlights = null, Cell? hovered = null)
        {
            for (int y = 0; y < Shown.Board.Height; y++)
            {
                for (int x = 0; x < Shown.Board.Width; x++)
                {
                    var cell = new Cell(x, y);
                    Terrain terrain = Shown.Board[cell];
                    if (terrain != shownTerrain[x, y])
                    {
                        Destroy(decorations[x, y]);
                        decorations[x, y] = Decorate(tiles[x, y].transform.parent, cell, terrain);
                        shownTerrain[x, y] = terrain;
                    }

                    Color color = Palette.Of(terrain);
                    if (!IsVisible(cell)) color *= 0.55f;
                    if (highlights != null && highlights.Contains(cell)) color = Color.Lerp(color, Palette.Paper, 0.55f);
                    if (hovered == cell) color = Color.Lerp(color, Color.white, 0.35f);
                    color.a = 1f;
                    tiles[x, y].sharedMaterial.color = color;
                }
            }
        }

        // Plan markers

        public void ClearMarkers() => Clear(markers);

        public void MarkSelection(Unit unit) => Frame(markers, unit.Position, Color.white, 0.9f);

        public void MarkAmbush(Unit unit, Cell cell)
        {
            Line(markers, unit.Position, cell, Palette.Earth, true);
            Frame(markers, cell, Palette.Earth, 0.7f);
        }

        public void MarkShell(Cell cell) => Frame(markers, cell, Palette.Heat, 0.5f);

        public void MarkOrder(Unit unit, Order order, bool dangerous)
        {
            switch (order.Type)
            {
                case OrderType.Move:
                    Line(markers, unit.Position, order.Target, Palette.Of(unit.Side), false);
                    Frame(markers, order.Target, Palette.Of(unit.Side), 0.6f);
                    break;
                case OrderType.Fire:
                    Line(markers, unit.Position, order.Target, dangerous ? Color.magenta : Palette.Heat, true);
                    Frame(markers, order.Target, dangerous ? Color.magenta : Palette.Heat, 0.8f);
                    break;
                case OrderType.Ambush:
                    MarkAmbush(unit, order.Target);
                    break;
                case OrderType.Spot:
                    Line(markers, unit.Position, order.Target, Color.yellow, true);
                    Frame(markers, order.Target, Color.yellow, 0.7f);
                    break;
            }
        }

        // Playback

        public IEnumerator Play(GameState start, List<TurnEvent> events, Side? viewer, Action<TurnStep> onStep, Action<string> log)
        {
            GameState replay = start.Clone();
            // A command post that moves during this turn is visible while the turn plays.
            int playedTurn = replay.Turn;
            replay.Turn++;
            Show(replay, viewer);
            yield return new WaitForSeconds(StepPause);

            TurnStep? step = null;
            for (int from = 0; from < events.Count;)
            {
                int to = from;
                while (to < events.Count && SameMoment(events[from], events[to])) to++;
                List<TurnEvent> batch = events.GetRange(from, to - from);
                from = to;

                if (batch[0].Step != step)
                {
                    step = batch[0].Step;
                    onStep(step.Value);
                    yield return new WaitForSeconds(StepPause);
                }

                switch (batch[0].Type)
                {
                    case TurnEventType.Moved:
                    case TurnEventType.DroneFlew:
                        yield return PlayMoves(replay, batch, playedTurn);
                        break;
                    case TurnEventType.AmbushFired:
                    case TurnEventType.Fired:
                        yield return PlayShots(replay, batch);
                        break;
                    case TurnEventType.ShellLanded:
                        yield return PlayShells(replay, batch, viewer);
                        break;
                    default:
                        yield return PlayOutcomes(replay, batch, events, viewer, log);
                        break;
                }
            }
            yield return new WaitForSeconds(StepPause * 2);
        }

        public void ClearEffects() => Clear(effects);

        private static bool SameMoment(TurnEvent a, TurnEvent b)
        {
            if (a.Step != b.Step || a.Tick != b.Tick) return false;
            return a.Type == b.Type || IsOutcome(a.Type) && IsOutcome(b.Type);
        }

        private static bool IsOutcome(TurnEventType type)
        {
            switch (type)
            {
                case TurnEventType.Moved:
                case TurnEventType.DroneFlew:
                case TurnEventType.AmbushFired:
                case TurnEventType.Fired:
                case TurnEventType.ShellLanded:
                    return false;
                default:
                    return true;
            }
        }

        private IEnumerator PlayMoves(GameState replay, List<TurnEvent> batch, int playedTurn)
        {
            var moving = new List<(Transform model, Vector3 from, Vector3 to)>();
            var seenBefore = new HashSet<int>();
            foreach (TurnEvent e in batch)
            {
                if (IsVisible(replay.Find(e.UnitId))) seenBefore.Add(e.UnitId);
            }
            var starts = new Dictionary<int, Vector3>();
            foreach (TurnEvent e in batch)
            {
                Unit unit = replay.Find(e.UnitId);
                starts[unit.Id] = StandingPoint(unit);
                unit.Position = e.To;
                if (unit.Type == UnitType.CommandPost) unit.RevealedOnTurn = playedTurn;
            }
            foreach (TurnEvent e in batch)
            {
                Unit unit = replay.Find(e.UnitId);
                if (!seenBefore.Contains(unit.Id) && !IsVisible(unit)) continue;
                Transform model = models[unit.Id].Root.transform;
                model.gameObject.SetActive(true);
                moving.Add((model, starts[unit.Id], StandingPoint(unit)));
            }

            if (moving.Count > 0)
            {
                for (float t = 0f; t < 1f; t += Time.deltaTime / MoveTime)
                {
                    foreach ((Transform model, Vector3 from, Vector3 to) in moving) model.position = Vector3.Lerp(from, to, t);
                    yield return null;
                }
            }
            Show(replay, Viewer);
        }

        private IEnumerator PlayShots(GameState replay, List<TurnEvent> batch)
        {
            bool anything = false;
            foreach (TurnEvent e in batch)
            {
                bool shooterSeen = IsVisible(replay.Find(e.UnitId));
                bool targetSeen = e.OtherId != 0 && IsVisible(replay.Find(e.OtherId));
                if (shooterSeen) Line(effects, e.From, e.To, Palette.Heat, false);
                if (targetSeen) StartCoroutine(Explode(e.To, 0.7f));
                anything |= shooterSeen || targetSeen;
            }
            if (!anything) yield break;
            yield return new WaitForSeconds(ShotTime);
            Clear(effects);
        }

        private IEnumerator PlayShells(GameState replay, List<TurnEvent> batch, Side? viewer)
        {
            var falling = new List<(Transform shell, Vector3 to)>();
            foreach (TurnEvent e in batch)
            {
                if (!IsVisible(e.To) && replay.Find(e.UnitId).Side != viewer) continue;
                GameObject shell = Shape(PrimitiveType.Sphere, effects, Center(e.To) + Vector3.up * 8f, Vector3.one * 0.25f, Palette.Heat);
                falling.Add((shell.transform, Center(e.To)));
            }
            if (falling.Count == 0) yield break;

            for (float t = 0f; t < 1f; t += Time.deltaTime / ShotTime)
            {
                foreach ((Transform shell, Vector3 to) in falling) shell.position = to + Vector3.up * (8f * (1f - t));
                yield return null;
            }
            Clear(effects);
            foreach ((Transform _, Vector3 to) in falling) StartCoroutine(Explode(new Cell((int)to.x, (int)to.z), 1.5f));
            yield return new WaitForSeconds(ExplosionTime);
        }

        private IEnumerator PlayOutcomes(GameState replay, List<TurnEvent> batch, List<TurnEvent> all, Side? viewer, Action<string> log)
        {
            bool anything = false;
            foreach (TurnEvent e in batch)
            {
                Unit unit = replay.Find(e.UnitId);
                Unit other = replay.Find(e.OtherId);
                bool own = unit != null && unit.Side == viewer;
                bool known = unit != null && IsVisible(unit);
                switch (e.Type)
                {
                    case TurnEventType.CellSpotted:
                        if (known) Frame(effects, e.To, Color.yellow, 0.9f);
                        break;
                    case TurnEventType.ShellLaunched:
                        if (known) StartCoroutine(Explode(e.From, 0.6f));
                        break;
                    case TurnEventType.Collided:
                        known |= IsVisible(other);
                        if (known) StartCoroutine(Explode(e.To, 0.8f));
                        break;
                    case TurnEventType.MoveBlocked:
                        if (own || viewer == null) log($"{Describe(unit, viewer)}: шлях зайняв свій юніт");
                        break;
                    case TurnEventType.CoverAbsorbed:
                        if (known) log($"{Describe(unit, viewer)}: місто захистило від влучання");
                        break;
                    case TurnEventType.Pinned:
                        if (own || viewer == null) log($"{Describe(unit, viewer)}: притиснута, наступного ходу не рухається");
                        break;
                    case TurnEventType.Damaged:
                    case TurnEventType.Destroyed:
                        if (known)
                        {
                            string what = e.Type == TurnEventType.Damaged ? "пошкоджено" : "знищено";
                            string who = IsVisible(other) ? Describe(other, viewer) : "невідомий ворог";
                            log($"{Describe(unit, viewer)}: {what}. {Cause(e, all)}, {who}");
                        }
                        unit.Health = e.Type == TurnEventType.Damaged ? Health.Damaged : Health.Destroyed;
                        break;
                    case TurnEventType.CityRuined:
                        replay.Board[e.To] = Terrain.Ruins;
                        break;
                }
                anything |= known;
            }
            Show(replay, viewer);
            if (!anything) yield break;
            yield return new WaitForSeconds(ShotTime);
            Clear(effects);
        }

        private static string Cause(TurnEvent hit, List<TurnEvent> all)
        {
            if (hit.Step == TurnStep.Artillery) return "Артилерія";
            if (hit.Step == TurnStep.DirectFire) return "Постріл";
            bool ambush = all.Exists(e => e.Type == TurnEventType.AmbushFired && e.Tick == hit.Tick
                && e.UnitId == hit.OtherId && e.OtherId == hit.UnitId);
            return ambush ? "Засідка" : "Зіткнення";
        }

        private static string Describe(Unit unit, Side? viewer)
        {
            if (viewer == null) return $"{Texts.Name(unit.Type)} ({Texts.Name(unit.Side)})";
            return unit.Side == viewer ? Texts.Name(unit.Type) : $"{Texts.Name(unit.Type)} ворога";
        }

        private IEnumerator Explode(Cell cell, float size)
        {
            GameObject ball = Shape(PrimitiveType.Sphere, effects, Center(cell) + Vector3.up * 0.3f, Vector3.zero, Palette.Heat);
            for (float t = 0f; t < 1f && ball != null; t += Time.deltaTime / ExplosionTime)
            {
                ball.transform.localScale = Vector3.one * (size * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            if (ball != null) Destroy(ball);
        }

        // Shapes

        private UnitModel BuildUnit(Transform parent, Unit unit)
        {
            var root = new GameObject($"{unit.Side} {unit.Type} {unit.Id}");
            root.transform.SetParent(parent, false);
            Transform t = root.transform;
            Color main = Palette.Of(unit.Side);
            Color dark = Color.Lerp(main, Color.black, 0.35f);
            switch (unit.Type)
            {
                case UnitType.Infantry:
                    Shape(PrimitiveType.Capsule, t, new Vector3(-0.2f, 0.2f, -0.12f), new Vector3(0.18f, 0.2f, 0.18f), main);
                    Shape(PrimitiveType.Capsule, t, new Vector3(0.2f, 0.2f, -0.12f), new Vector3(0.18f, 0.2f, 0.18f), main);
                    Shape(PrimitiveType.Capsule, t, new Vector3(0f, 0.2f, 0.18f), new Vector3(0.18f, 0.2f, 0.18f), main);
                    break;
                case UnitType.Tank:
                    Shape(PrimitiveType.Cube, t, new Vector3(0f, 0.17f, 0f), new Vector3(0.55f, 0.3f, 0.75f), main);
                    Shape(PrimitiveType.Cube, t, new Vector3(0f, 0.42f, -0.05f), new Vector3(0.35f, 0.2f, 0.35f), dark);
                    Shape(PrimitiveType.Cube, t, new Vector3(0f, 0.42f, 0.3f), new Vector3(0.08f, 0.08f, 0.45f), dark);
                    break;
                case UnitType.Howitzer:
                    Shape(PrimitiveType.Cube, t, new Vector3(0f, 0.12f, -0.15f), new Vector3(0.6f, 0.2f, 0.35f), main);
                    GameObject barrel = Shape(PrimitiveType.Cube, t, new Vector3(0f, 0.4f, 0.1f), new Vector3(0.12f, 0.12f, 0.8f), dark);
                    barrel.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
                    break;
                case UnitType.Drone:
                    Shape(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.22f, 0.1f, 0.22f), main);
                    Shape(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.7f, 0.04f, 0.07f), dark).transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                    Shape(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.7f, 0.04f, 0.07f), dark).transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
                    break;
                case UnitType.CommandPost:
                    Shape(PrimitiveType.Cube, t, new Vector3(0f, 0.2f, 0f), new Vector3(0.7f, 0.4f, 0.7f), main);
                    Shape(PrimitiveType.Cube, t, new Vector3(0.25f, 0.7f, 0.25f), new Vector3(0.05f, 0.7f, 0.05f), dark);
                    Shape(PrimitiveType.Cube, t, new Vector3(0.05f, 0.95f, 0.25f), new Vector3(0.4f, 0.2f, 0.04f), main);
                    break;
            }
            if (unit.Side == Side.B) t.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return new UnitModel { Root = root, Renderers = root.GetComponentsInChildren<Renderer>() };
        }

        private void ShowHealth(UnitModel model, Unit unit)
        {
            if (model.ShownHealth == unit.Health) return;
            // Going back happens when a turn is replayed from its start.
            bool wreck = unit.Health == Health.Destroyed;
            Color color = Palette.Of(unit.Side);
            if (unit.Health == Health.Damaged) color = Color.Lerp(color, Palette.Earth, 0.55f);
            if (wreck) color = Color.black;
            foreach (Renderer part in model.Renderers) part.sharedMaterial = MaterialOf(color);
            model.Root.transform.localScale = wreck ? new Vector3(0.7f, 0.25f, 0.7f) : Vector3.one;
            model.ShownHealth = unit.Health;
        }

        private GameObject Decorate(Transform parent, Cell cell, Terrain terrain)
        {
            var root = new GameObject($"{terrain} {Texts.Name(cell)}");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Center(cell);
            Color color = Color.Lerp(Palette.Of(terrain), Color.black, 0.25f);
            // Details stay at the corners so that a unit fits in the middle.
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? -0.36f : 0.36f, 0f, i < 2 ? -0.36f : 0.36f);
                if (terrain == Terrain.Forest)
                {
                    Shape(PrimitiveType.Capsule, root.transform, corner + Vector3.up * 0.3f, new Vector3(0.2f, 0.32f, 0.2f), color);
                }
                else if (terrain == Terrain.City)
                {
                    float height = 0.35f + 0.15f * i;
                    Shape(PrimitiveType.Cube, root.transform, corner + Vector3.up * height / 2f, new Vector3(0.2f, height, 0.2f), color);
                }
                else if (terrain == Terrain.Ruins)
                {
                    Shape(PrimitiveType.Cube, root.transform, corner + Vector3.up * 0.06f, new Vector3(0.22f, 0.12f, 0.16f), color);
                }
            }
            return root;
        }

        private void Line(Transform parent, Cell from, Cell to, Color color, bool dashed)
        {
            if (from == to) return;
            Vector3 start = Center(from) + Vector3.up * 0.6f;
            Vector3 end = Center(to) + Vector3.up * 0.6f;
            float length = Vector3.Distance(start, end);
            int pieces = dashed ? Mathf.Max(2, Mathf.RoundToInt(length * 2.5f)) : 1;
            for (int i = 0; i < pieces; i++)
            {
                Vector3 position = Vector3.Lerp(start, end, (i + 0.5f) / pieces);
                float size = length / pieces * (dashed ? 0.55f : 1f);
                GameObject piece = Shape(PrimitiveType.Cube, parent, position, new Vector3(0.09f, 0.04f, size), color);
                piece.transform.rotation = Quaternion.LookRotation(end - start);
            }
        }

        private void Frame(Transform parent, Cell cell, Color color, float size)
        {
            Vector3 center = Center(cell) + Vector3.up * (GroundHeight(Shown.Board[cell]) + 0.05f);
            float half = size / 2f;
            Shape(PrimitiveType.Cube, parent, center + Vector3.right * half, new Vector3(0.07f, 0.06f, size), color);
            Shape(PrimitiveType.Cube, parent, center + Vector3.left * half, new Vector3(0.07f, 0.06f, size), color);
            Shape(PrimitiveType.Cube, parent, center + Vector3.forward * half, new Vector3(size, 0.06f, 0.07f), color);
            Shape(PrimitiveType.Cube, parent, center + Vector3.back * half, new Vector3(size, 0.06f, 0.07f), color);
        }

        private GameObject Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = MaterialOf(color);
            return shape;
        }

        private Material MaterialOf(Color color)
        {
            if (!materials.TryGetValue(color, out Material found))
            {
                found = new Material(material) { color = color };
                materials[color] = found;
            }
            return found;
        }

        private Transform NewGroup(string groupName)
        {
            var group = new GameObject(groupName).transform;
            group.SetParent(transform, false);
            return group;
        }

        private static void Clear(Transform group)
        {
            foreach (Transform child in group) Destroy(child.gameObject);
        }

        private Vector3 StandingPoint(Unit unit) =>
            Center(unit.Position) + Vector3.up * (unit.IsGround ? GroundHeight(Shown.Board[unit.Position]) : 1.1f);

        private static float GroundHeight(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Hill: return 0.3f;
                case Terrain.River: return -0.12f;
                default: return 0f;
            }
        }
    }
}

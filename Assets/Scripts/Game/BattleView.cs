using System;
using System.Collections;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Random = UnityEngine.Random;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    public enum Tone { Neutral, Good, Bad }

    /// <summary>Shows the board and units and plays back turn events. It never decides the battle.</summary>
    public sealed class BattleView : MonoBehaviour
    {
        /// <summary>Everybody on the ground crosses a cell in this time: men jog, machines drive at about 25 km/h.</summary>
        private const float MarchTime = 4.4f;
        private const float FlightSpeed = 2.3f;
        private const float ShotTime = 0.45f;
        private const float RiflesTime = 1.3f;
        private const float ExplosionTime = 0.55f;
        private const float StepPause = 0.3f;
        private const float LayTime = 0.55f;
        private const float HowitzerTime = 1.5f;
        private const string LandGroup = "Land";

        [SerializeField] private Material material;
        [SerializeField] private Material overlayMaterial;
        [SerializeField] private LandscapeMaterials landscapeMaterials;
        [SerializeField] private TankArt tankArt;
        [SerializeField] private HowitzerArt howitzerArt;
        [SerializeField] private SoldierArt soldierArt;

        private readonly Dictionary<int, UnitModel> models = new Dictionary<int, UnitModel>();
        private ModelKit kit;
        private Landscape landscape;
        private BoardView board;
        private OrderMarkers effects;
        private Transform effectsRoot;
        private UnitMeshes meshes;
        private Material[] unitLooks;
        private BattleEffects particles;
        private Craters craters;
        private CameraRig rig;
        private BattleSound sound;
        private readonly HashSet<(int, Cell, int)> landed = new HashSet<(int, Cell, int)>();
        private int? replayedTurn;
        private bool instant;

        /// <summary>A short text over the board during playback: "пошкоджено", "знищено".</summary>
        public event Action<Vector3, string, Tone> Popup;

        public OrderMarkers Plan { get; private set; }
        public OrderMarkers Preview { get; private set; }

        /// <summary>The state on screen: the current one, or the replayed one during playback.</summary>
        public GameState Shown { get; private set; }

        /// <summary>Whose eyes the board is shown through. Null shows everything.</summary>
        public Side? Viewer { get; private set; }

        public bool IsVisible(Unit unit) => Viewer == null || Vision.CanSee(Shown, Viewer.Value, unit);

        public bool IsVisible(Cell cell) => Viewer == null || Vision.CanSee(Shown, Viewer.Value, cell);

        public Vector3 PositionOf(Unit unit) => models[unit.Id].Root.position;

        public void Build(GameState state)
        {
            kit = kit ?? new ModelKit(material, overlayMaterial);
            foreach (Transform child in transform)
            {
                if (child.name != LandGroup) Destroy(child.gameObject);
            }
            models.Clear();
            // The land takes a moment to build, so a rematch on the same board keeps it.
            if (landscape == null || !landscape.Fits(state.Board))
            {
                landscape?.Destroy();
                landscape = new Landscape(NewGroup(LandGroup), landscapeMaterials, state.Board);
            }
            meshes = meshes ?? new UnitMeshes();
            unitLooks = unitLooks ?? new[] { UnitLook(0f), UnitLook(0.5f), UnitLook(0.95f) };
            rig = GetComponent<CameraRig>();
            sound = GetComponent<BattleSound>();
            particles = new BattleEffects(NewGroup("Particles"), landscapeMaterials.Smoke, landscapeMaterials.Fire, landscapeMaterials.Blast);
            craters?.Destroy();
            craters = new Craters(NewGroup("Craters"), landscapeMaterials.Props);
            board = new BoardView(kit, NewGroup("Board"), landscape, state.Board);
            Plan = new OrderMarkers(kit, NewGroup("Plan"));
            Preview = new OrderMarkers(kit, NewGroup("Preview"));
            effectsRoot = NewGroup("Effects");
            effects = new OrderMarkers(kit, effectsRoot);
            Transform units = NewGroup("Units");
            foreach (Unit unit in state.Units) models[unit.Id] = new UnitModel(meshes, unitLooks, tankArt, howitzerArt, soldierArt, particles, units, unit, unit.Side == state.South);
        }

        public void Show(GameState state, Side? viewer)
        {
            replayedTurn = null;
            Display(state, viewer);
        }

        private void Display(GameState state, Side? viewer)
        {
            bool newEyes = Viewer != viewer;
            Shown = state;
            Viewer = viewer;
            foreach (Unit unit in state.Units)
            {
                UnitModel model = models[unit.Id];
                model.Root.position = UnitModel.StandingPoint(unit);
                model.Root.gameObject.SetActive(IsVisible(unit));
                model.ShowHealth(unit.Health);
            }
            board.Refresh(state.Board, IsVisible);
            craters.Refresh(viewer, IsVisible, replayedTurn, landed);
            if (!newEyes) return;
            landscape.SettleFog();
            particles.Clear();
        }

        public void SetArea(Highlight kind, ICollection<Cell> cells, ICollection<Cell> dangerous) => board.SetArea(kind, cells, dangerous);

        public void SetCursor(Cell? cell, Highlight highlight) => board.SetCursor(cell, highlight);

        private void Update()
        {
            kit?.Pulse(Time.time);
            landscape?.Update(Time.deltaTime);
            foreach (UnitModel model in models.Values) model.Tick(Time.time, Time.deltaTime);
        }

        // Playback

        /// <summary>Runs the whole playback at once, so a skipped turn still leaves its full log.</summary>
        public void PlayInstantly(GameState start, List<TurnEvent> events, Side? viewer, Action<string, Tone> log)
        {
            StopAllCoroutines();
            instant = true;
            Drain(Play(start, events, viewer, _ => { }, log));
            instant = false;
            ClearEffects();
        }

        private static void Drain(IEnumerator steps)
        {
            while (steps.MoveNext())
            {
                if (steps.Current is IEnumerator inner) Drain(inner);
            }
        }

        public IEnumerator Play(GameState start, List<TurnEvent> events, Side? viewer, Action<TurnStep> onStep, Action<string, Tone> log)
        {
            GameState replay = start.Clone();
            // A command post that moves during this turn is visible while the turn plays.
            int playedTurn = replay.Turn;
            replay.Turn++;
            replayedTurn = playedTurn;
            landed.Clear();
            foreach (Unit unit in replay.Units) models[unit.Id].FaceEnemy();
            Display(replay, viewer);
            yield return new WaitForSeconds(StepPause * 2f);

            TurnStep? step = null;
            bool marching = false;
            for (int from = 0; from < events.Count;)
            {
                int to = from;
                while (to < events.Count && SameMoment(events[from], events[to])) to++;
                List<TurnEvent> batch = events.GetRange(from, to - from);
                from = to;

                if (batch[0].Step != step)
                {
                    step = batch[0].Step;
                    marching = false;
                    onStep(step.Value);
                    yield return new WaitForSeconds(StepPause);
                }

                switch (batch[0].Type)
                {
                    case TurnEventType.Moved:
                    case TurnEventType.DroneFlew:
                        yield return PlayMoves(replay, batch, events, playedTurn, marching);
                        marching = true;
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
            yield return new WaitForSeconds(StepPause * 2f);
        }

        public void ClearEffects() => effects.Clear();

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

        private IEnumerator PlayMoves(GameState replay, List<TurnEvent> batch, List<TurnEvent> all, int playedTurn, bool onTheWay)
        {
            List<Unit> units = batch.ConvertAll(e => replay.Find(e.UnitId));
            List<bool> seen = units.ConvertAll(IsVisible);
            List<Vector3> starts = units.ConvertAll(u => UnitModel.StandingPoint(u));
            for (int i = 0; i < units.Count; i++)
            {
                units[i].Position = batch[i].To;
                if (units[i].Type == UnitType.CommandPost) units[i].RevealedOnTurn = playedTurn;
            }

            bool anything = false;
            for (int i = 0; i < units.Count; i++)
            {
                seen[i] |= IsVisible(units[i]);
                if (!seen[i]) continue;
                anything = true;
                models[units[i].Id].Root.gameObject.SetActive(true);
                models[units[i].Id].Face(UnitModel.StandingPoint(units[i]));
            }
            var route = new List<Vector3>();
            for (int i = 0; i < units.Count; i++)
            {
                if (!seen[i]) continue;
                route.Add(starts[i]);
                route.Add(UnitModel.StandingPoint(units[i]));
            }
            // The next cell of the same march comes without a stop.
            if (onTheWay) FollowOnTheMove(route);
            else yield return Follow(route);
            bool flight = batch[0].Type == TurnEventType.DroneFlew;
            float longest = 0f;
            for (int i = 0; i < units.Count; i++) longest = Mathf.Max(longest, Vector3.Distance(starts[i], UnitModel.StandingPoint(units[i])));
            float duration = flight ? Mathf.Clamp(longest / FlightSpeed, 1.2f, 4.5f) : MarchTime;
            // Nobody starts or stops at once, but the cells in the middle of a march are passed evenly.
            List<bool> first = batch.ConvertAll(e => flight || !all.Exists(o => o.Type == e.Type && o.UnitId == e.UnitId && o.Tick == e.Tick - 1));
            List<bool> last = batch.ConvertAll(e => flight || !all.Exists(o => o.Type == e.Type && o.UnitId == e.UnitId && o.Tick == e.Tick + 1));
            // The cells before and after round off the turns of the way.
            List<Vector3> before = batch.ConvertAll(e => Neighbour(all, e, -1)), after = batch.ConvertAll(e => Neighbour(all, e, 1));
            for (float t = 0f; anything && !instant && t < 1f; t += Time.deltaTime / duration)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (!seen[i]) continue;
                    sound.Moving(units[i].Type);
                    float done = Eased(t, first[i], last[i]);
                    Vector3 goal = UnitModel.StandingPoint(units[i]);
                    Vector3 point = flight ? Vector3.Lerp(starts[i], goal, done) : March.Between(before[i], starts[i], goal, after[i], done);
                    if (!flight) models[units[i].Id].Face(models[units[i].Id].Root.position + (March.Between(before[i], starts[i], goal, after[i], done + 0.06f) - point) * 10f);
                    if (units[i].IsGround) point = BoardView.OnSurface(point);
                    models[units[i].Id].Root.position = point;
                    if (units[i].IsGround && units[i].Type != UnitType.Infantry && Random.value < Time.deltaTime * 26f) particles.Wheels(point);
                }
                yield return null;
            }
            Display(replay, Viewer);
        }

        /// <summary>Where the unit was before this step, or goes after it. Its own end of the step when it stands there.</summary>
        private static Vector3 Neighbour(List<TurnEvent> all, TurnEvent step, int ticks)
        {
            foreach (TurnEvent other in all)
            {
                if (other.Type != TurnEventType.Moved || other.UnitId != step.UnitId || other.Tick != step.Tick + ticks) continue;
                return BoardView.Surface(ticks < 0 ? other.From : other.To);
            }
            return BoardView.Surface(ticks < 0 ? step.From : step.To);
        }

        /// <summary>The way done by time t. The speed at an open end is one, so neighbouring cells join without a jerk.</summary>
        private static float Eased(float t, bool fromRest, bool toRest)
        {
            if (fromRest && toRest) return Mathf.SmoothStep(0f, 1f, t);
            if (fromRest) return t * t * (2f - t);
            return toRest ? 1f - (1f - t) * (1f - t) * (1f + t) : t;
        }

        /// <summary>Only points the viewer may see come here, so the camera gives nothing away.</summary>
        private IEnumerator Follow(List<Vector3> points)
        {
            if (instant || points.Count == 0) yield break;
            rig.Follow(points);
            yield return new WaitForSeconds(StepPause);
        }

        private void FollowOnTheMove(List<Vector3> points)
        {
            if (!instant && points.Count > 0) rig.Follow(points);
        }

        private IEnumerator PlayShots(GameState replay, List<TurnEvent> batch)
        {
            bool anything = false;
            var scene = new List<Vector3>();
            foreach (TurnEvent e in batch)
            {
                bool hit = e.OtherId != 0 && IsVisible(replay.Find(e.OtherId));
                if (IsVisible(replay.Find(e.UnitId))) scene.Add(BoardView.Surface(e.From));
                if (hit) scene.Add(BoardView.Surface(e.To));
            }
            yield return Follow(scene);
            foreach (TurnEvent e in batch)
            {
                Unit shooter = replay.Find(e.UnitId);
                bool shooterSeen = IsVisible(shooter);
                bool targetSeen = e.OtherId != 0 && IsVisible(replay.Find(e.OtherId));
                Vector3 to = BoardView.Surface(e.To);
                if (shooterSeen)
                {
                    models[shooter.Id].Aim(to);
                    FireWeapon(shooter);
                    effects.Tracer(BoardView.Surface(e.From), to, Palette.Of(Highlight.Spot));
                }
                if (targetSeen) Explode(e.To, 0.5f);
                anything |= shooterSeen || targetSeen;
            }
            if (!anything) yield break;
            yield return new WaitForSeconds(batch.Exists(e => replay.Find(e.UnitId).Type == UnitType.Infantry) ? RiflesTime : ShotTime);
            ClearEffects();
        }

        private IEnumerator PlayShells(GameState replay, List<TurnEvent> batch, Side? viewer)
        {
            List<TurnEvent> known = batch.FindAll(e => IsVisible(e.To) || replay.Find(e.UnitId).Side == viewer);
            foreach (TurnEvent e in batch)
            {
                bool own = replay.Find(e.UnitId).Side == viewer;
                craters.Add(replay.Board, e, replayedTurn.Value, own || IsVisible(e.To) ? viewer : null);
                landed.Add((replayedTurn.Value, e.To, e.UnitId));
            }
            if (known.Count == 0) yield break;
            yield return Follow(known.ConvertAll(e => BoardView.Surface(e.To)));

            List<Transform> shells = known.ConvertAll(e =>
                kit.Shape(PrimitiveType.Sphere, effectsRoot, Vector3.up * 60f, Vector3.one * 0.13f, Palette.Soot).transform);
            foreach (TurnEvent e in known)
            {
                effects.Ring(e.To, Highlight.Fire, 0.6f);
                if (!instant) sound.Play(Cue.ShellFall, BoardView.Surface(e.To));
            }
            for (float t = 0f; !instant && t < 1f; t += Time.deltaTime / ShotTime)
            {
                for (int i = 0; i < known.Count; i++)
                {
                    shells[i].position = BoardView.Surface(known[i].To) + Vector3.up * (14f * (1f - t));
                    particles.Trail(shells[i].position);
                }
                yield return null;
            }
            ClearEffects();
            foreach (TurnEvent e in known) Explode(e.To, 1f);
            craters.Refresh(viewer, IsVisible, replayedTurn, landed);
            yield return new WaitForSeconds(ExplosionTime);
        }

        /// <summary>The howitzers are laid on their targets and fire one after another.</summary>
        private IEnumerator PlayLaunches(GameState replay, List<TurnEvent> batch, Side? viewer)
        {
            List<TurnEvent> known = batch.FindAll(e => e.Type == TurnEventType.ShellLaunched && IsVisible(replay.Find(e.UnitId)));
            if (known.Count == 0 || instant) yield break;
            yield return Follow(known.ConvertAll(e => PositionOf(replay.Find(e.UnitId))));
            foreach (TurnEvent e in known)
            {
                // An enemy gun is not turned: that would tell where its shell goes.
                Unit gun = replay.Find(e.UnitId);
                if (viewer == null || gun.Side == viewer) models[gun.Id].Lay(BoardView.Surface(e.To));
            }
            yield return new WaitForSeconds(LayTime);
            foreach (TurnEvent e in known)
            {
                FireWeapon(replay.Find(e.UnitId));
                rig.Shake(0.09f);
                yield return new WaitForSeconds(0.3f);
            }
            yield return new WaitForSeconds(HowitzerTime);
        }

        private IEnumerator PlayOutcomes(GameState replay, List<TurnEvent> batch, List<TurnEvent> all, Side? viewer, Action<string, Tone> log)
        {
            yield return PlayLaunches(replay, batch, viewer);
            bool anything = false;
            foreach (TurnEvent e in batch)
            {
                Unit unit = replay.Find(e.UnitId);
                Unit other = replay.Find(e.OtherId);
                bool own = unit != null && (unit.Side == viewer || viewer == null);
                bool known = unit != null && IsVisible(unit);
                Tone hurt = viewer == null || unit == null ? Tone.Neutral : unit.Side == viewer ? Tone.Bad : Tone.Good;
                switch (e.Type)
                {
                    case TurnEventType.CellSpotted:
                        if (known) effects.Ring(e.To, Highlight.Spot, 0.7f);
                        break;
                    case TurnEventType.ShellLaunched:
                        // Already played by PlayLaunches.
                        known = false;
                        break;
                    case TurnEventType.Collided:
                        known |= IsVisible(other);
                        if (known) Explode(e.To, 0.6f);
                        break;
                    case TurnEventType.MoveBlocked:
                        if (own) log($"{Describe(unit, viewer)}: шлях зайняв свій юніт", Tone.Neutral);
                        break;
                    case TurnEventType.CoverAbsorbed:
                        if (!known) break;
                        log($"{Describe(unit, viewer)}: місто захистило від влучання", Tone.Neutral);
                        ShowPopup(unit, "Місто захистило", Tone.Neutral);
                        break;
                    case TurnEventType.Pinned:
                        if (own) log($"{Describe(unit, viewer)}: притиснута, наступного ходу не рухається", hurt);
                        break;
                    case TurnEventType.Damaged:
                    case TurnEventType.Destroyed:
                        bool destroyed = e.Type == TurnEventType.Destroyed;
                        if (known)
                        {
                            string who = IsVisible(other) ? Describe(other, viewer).ToLower().Replace("кп", "КП") : "невідомий ворог";
                            log($"{Describe(unit, viewer)}: {(destroyed ? "знищено" : "пошкоджено")}. {Cause(e, all)}, {who}", hurt);
                            ShowPopup(unit, destroyed ? "Знищено" : "Пошкоджено", hurt);
                        }
                        if (known && destroyed) Explode(unit.Position, unit.Type == UnitType.Infantry ? 0.4f : 0.75f);
                        unit.Health = destroyed ? Health.Destroyed : Health.Damaged;
                        break;
                    case TurnEventType.CityRuined:
                        replay.Board[e.To] = Terrain.Ruins;
                        if (!instant && IsVisible(e.To)) sound.Play(Cue.Rubble, BoardView.Surface(e.To));
                        break;
                }
                anything |= known;
            }
            Display(replay, viewer);
            if (!anything) yield break;
            yield return new WaitForSeconds(ShotTime);
            ClearEffects();
        }

        private void ShowPopup(Unit unit, string caption, Tone tone)
        {
            if (!instant) Popup?.Invoke(PositionOf(unit), caption, tone);
        }

        private static string Cause(TurnEvent hit, List<TurnEvent> all)
        {
            if (hit.Step == TurnStep.Artillery) return "Артилерія";
            if (hit.Step == TurnStep.DirectFire) return "Постріл";
            bool ambush = all.Exists(e => e.Type == TurnEventType.AmbushFired && e.Tick == hit.Tick
                && e.UnitId == hit.OtherId && e.OtherId == hit.UnitId);
            return ambush ? "Засідка" : "Зіткнення";
        }

        private string Describe(Unit unit, Side? viewer)
        {
            if (viewer == null) return $"{Texts.Name(Shown, unit)} ({Texts.Name(unit.Side)})";
            return unit.Side == viewer ? Texts.Name(Shown, unit) : $"{Texts.Name(unit.Type)} ворога";
        }

        private void Explode(Cell cell, float size)
        {
            if (instant) return;
            Terrain terrain = Shown.Board[cell];
            particles.Explosion(BoardView.Surface(cell), size, terrain == Terrain.River);
            rig.Shake(size * 0.17f);
            // Smaller explosions are quieter and higher.
            sound.Play(terrain == Terrain.River ? Cue.Splash : Cue.Explosion, BoardView.Surface(cell), Mathf.Clamp(size, 0.35f, 1f), Mathf.Lerp(1.35f, 0.85f, size));
        }

        private void FireWeapon(Unit shooter)
        {
            if (instant) return;
            models[shooter.Id].Fire();
            if (shooter.Type == UnitType.Howitzer) sound.PlayHowitzer(PositionOf(shooter));
            else sound.Play(shooter.Type == UnitType.Infantry ? Cue.Rifles : Cue.TankGun, PositionOf(shooter));
        }

        private Material UnitLook(float soot)
        {
            var look = new Material(landscapeMaterials.Props);
            look.SetFloat("_Soot", soot);
            look.SetFloat("_Gloss", 2.2f);
            return look;
        }

        private Transform NewGroup(string groupName)
        {
            var group = new GameObject(groupName).transform;
            group.SetParent(transform, false);
            return group;
        }
    }
}

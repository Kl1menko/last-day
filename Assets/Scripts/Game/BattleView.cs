using System;
using System.Collections;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    public enum Tone { Neutral, Good, Bad }

    /// <summary>Shows the board and units and plays back turn events. It never decides the battle.</summary>
    public sealed class BattleView : MonoBehaviour
    {
        private const float MoveTime = 0.35f;
        private const float ShotTime = 0.45f;
        private const float ExplosionTime = 0.55f;
        private const float StepPause = 0.3f;

        [SerializeField] private Material material;
        [SerializeField] private Material overlayMaterial;

        private readonly Dictionary<int, UnitModel> models = new Dictionary<int, UnitModel>();
        private ModelKit kit;
        private BoardView board;
        private OrderMarkers effects;
        private Transform effectsRoot;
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
            foreach (Transform child in transform) Destroy(child.gameObject);
            models.Clear();
            board = new BoardView(kit, NewGroup("Board"), state.Board);
            Plan = new OrderMarkers(kit, NewGroup("Plan"));
            Preview = new OrderMarkers(kit, NewGroup("Preview"));
            effectsRoot = NewGroup("Effects");
            effects = new OrderMarkers(kit, effectsRoot);
            Transform units = NewGroup("Units");
            foreach (Unit unit in state.Units) models[unit.Id] = new UnitModel(kit, units, unit);
        }

        public void Show(GameState state, Side? viewer)
        {
            Shown = state;
            Viewer = viewer;
            foreach (Unit unit in state.Units)
            {
                UnitModel model = models[unit.Id];
                model.Root.position = UnitModel.StandingPoint(state.Board, unit);
                model.Root.gameObject.SetActive(IsVisible(unit));
                model.ShowHealth(unit.Health);
            }
            board.Refresh(state.Board, IsVisible);
        }

        public void SetHighlights(IReadOnlyDictionary<Cell, Highlight> highlights) => board.SetHighlights(Shown.Board, highlights);

        public void SetCursor(Cell? cell, Highlight highlight) => board.SetCursor(Shown.Board, cell, highlight);

        private void Update() => kit?.Pulse(Time.time);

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
            foreach (Unit unit in replay.Units) models[unit.Id].FaceEnemy(unit.Side);
            Show(replay, viewer);
            yield return new WaitForSeconds(StepPause * 2f);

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

        private IEnumerator PlayMoves(GameState replay, List<TurnEvent> batch, int playedTurn)
        {
            List<Unit> units = batch.ConvertAll(e => replay.Find(e.UnitId));
            List<bool> seen = units.ConvertAll(IsVisible);
            List<Vector3> starts = units.ConvertAll(u => UnitModel.StandingPoint(replay.Board, u));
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
                models[units[i].Id].Face(UnitModel.StandingPoint(replay.Board, units[i]));
            }
            // Long flights take longer than one step on the ground.
            float duration = batch[0].Type == TurnEventType.DroneFlew ? MoveTime * 2f : MoveTime;
            for (float t = 0f; anything && !instant && t < 1f; t += Time.deltaTime / duration)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (!seen[i]) continue;
                    models[units[i].Id].Root.position = Vector3.Lerp(starts[i], UnitModel.StandingPoint(replay.Board, units[i]), t);
                }
                yield return null;
            }
            Show(replay, Viewer);
        }

        private IEnumerator PlayShots(GameState replay, List<TurnEvent> batch)
        {
            bool anything = false;
            foreach (TurnEvent e in batch)
            {
                Unit shooter = replay.Find(e.UnitId);
                bool shooterSeen = IsVisible(shooter);
                bool targetSeen = e.OtherId != 0 && IsVisible(replay.Find(e.OtherId));
                Vector3 to = BoardView.Surface(replay.Board, e.To);
                if (shooterSeen)
                {
                    models[shooter.Id].Face(to);
                    effects.Tracer(BoardView.Surface(replay.Board, e.From), to, Palette.Of(Highlight.Spot));
                }
                if (targetSeen) StartCoroutine(Explode(e.To, 0.7f));
                anything |= shooterSeen || targetSeen;
            }
            if (!anything) yield break;
            yield return new WaitForSeconds(ShotTime);
            ClearEffects();
        }

        private IEnumerator PlayShells(GameState replay, List<TurnEvent> batch, Side? viewer)
        {
            List<TurnEvent> known = batch.FindAll(e => IsVisible(e.To) || replay.Find(e.UnitId).Side == viewer);
            if (known.Count == 0) yield break;

            List<Transform> shells = known.ConvertAll(e =>
                kit.Shape(PrimitiveType.Sphere, effectsRoot, Vector3.up * 30f, Vector3.one * 0.22f, Palette.Soot).transform);
            foreach (TurnEvent e in known) effects.Frame(replay.Board, e.To, Highlight.Fire, 0.9f);
            for (float t = 0f; !instant && t < 1f; t += Time.deltaTime / ShotTime)
            {
                for (int i = 0; i < known.Count; i++) shells[i].position = BoardView.Center(known[i].To) + Vector3.up * (9f * (1f - t));
                yield return null;
            }
            ClearEffects();
            foreach (TurnEvent e in known) StartCoroutine(Explode(e.To, 1.7f));
            yield return new WaitForSeconds(ExplosionTime);
        }

        private IEnumerator PlayOutcomes(GameState replay, List<TurnEvent> batch, List<TurnEvent> all, Side? viewer, Action<string, Tone> log)
        {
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
                        if (known) effects.Frame(replay.Board, e.To, Highlight.Spot, 0.95f);
                        break;
                    case TurnEventType.ShellLaunched:
                        if (known) StartCoroutine(Explode(e.From, 0.6f));
                        break;
                    case TurnEventType.Collided:
                        known |= IsVisible(other);
                        if (known) StartCoroutine(Explode(e.To, 0.8f));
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
                        unit.Health = destroyed ? Health.Destroyed : Health.Damaged;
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

        private static string Describe(Unit unit, Side? viewer)
        {
            if (viewer == null) return $"{Texts.Name(unit.Type)} ({Texts.Name(unit.Side)})";
            return unit.Side == viewer ? Texts.Name(unit.Type) : $"{Texts.Name(unit.Type)} ворога";
        }

        private IEnumerator Explode(Cell cell, float size)
        {
            Vector3 center = BoardView.Surface(Shown.Board, cell) + Vector3.up * 0.3f;
            GameObject fire = kit.Shape(PrimitiveType.Sphere, effectsRoot, center, Vector3.zero, Palette.Heat);
            GameObject core = kit.Shape(PrimitiveType.Sphere, effectsRoot, center + Vector3.up * 0.15f, Vector3.zero, Palette.Of(Highlight.Spot));
            GameObject smoke = kit.Shape(PrimitiveType.Sphere, effectsRoot, center, Vector3.zero, Palette.Soot);
            for (float t = 0f; t < 1f && fire != null; t += Time.deltaTime / ExplosionTime)
            {
                float burst = Mathf.Sin(t * Mathf.PI);
                fire.transform.localScale = Vector3.one * (size * burst);
                core.transform.localScale = Vector3.one * (size * 0.85f * burst * (1f - t));
                smoke.transform.localScale = Vector3.one * (size * 0.6f * burst);
                smoke.transform.localPosition = center + Vector3.up * (size * t);
                yield return null;
            }
            if (fire == null) yield break;
            Destroy(fire);
            Destroy(core);
            Destroy(smoke);
        }

        private Transform NewGroup(string groupName)
        {
            var group = new GameObject(groupName).transform;
            group.SetParent(transform, false);
            return group;
        }
    }
}

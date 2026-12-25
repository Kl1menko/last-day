using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Front.Game
{
    /// <summary>Signs that float over the board: units, remembered enemies, names of places and battle results.</summary>
    public sealed class WorldLabels : VisualElement
    {
        private const float PopupSeconds = 1.3f;

        private sealed class Badge
        {
            public VisualElement Root;
            public VisualElement Health;
        }

        private sealed class Popup
        {
            public Label Label;
            public Vector3 Position;
            public float Born;
        }

        private readonly DuelGame game;
        private readonly BattleView view;
        private readonly Dictionary<int, Badge> badges = new Dictionary<int, Badge>();
        private readonly Dictionary<int, Label> ghosts = new Dictionary<int, Label>();
        private readonly List<Label> places = new List<Label>();
        private List<Place> map;
        private readonly List<Popup> popups = new List<Popup>();

        public WorldLabels(DuelGame game, BattleView view)
        {
            this.game = game;
            this.view = view;
            pickingMode = PickingMode.Ignore;
            AddToClassList("world");
        }

        /// <summary>Signs that belong to the map. Another match may be played on another one.</summary>
        private void NameMap(GameState state)
        {
            map = state.Places;
            foreach (Label label in places) label.RemoveFromHierarchy();
            places.Clear();
            foreach (Place place in map) places.Add(NewLabel("place", place.Name));
            foreach (Label label in places) label.SendToBack();
        }

        public void ShowPopup(Vector3 position, string caption, Tone tone)
        {
            Label label = NewLabel("popup", caption);
            label.AddToClassList("popup-" + tone);
            popups.Add(new Popup { Label = label, Position = position, Born = Time.time });
        }

        public void Refresh()
        {
            if (panel == null || view.Shown == null) return;
            if (map != view.Shown.Places) NameMap(view.Shown);
            for (int i = 0; i < places.Count; i++) Pin(places[i], BoardView.Surface(map[i].Cell) + Vector3.up * 1.5f);
            foreach (Unit unit in view.Shown.Units) RefreshBadge(unit);
            foreach (Unit unit in view.Shown.Units) RefreshGhost(unit);
            RefreshPopups();
        }

        private void RefreshBadge(Unit unit)
        {
            if (!badges.TryGetValue(unit.Id, out Badge badge))
            {
                badge = new Badge { Root = new VisualElement { pickingMode = PickingMode.Ignore }, Health = new VisualElement() };
                badge.Root.AddToClassList("badge");
                badge.Root.Add(new Icon(Icon.Of(unit.Type), Color.white, unit.Side));
                badge.Health.AddToClassList("badge-health");
                badge.Health.pickingMode = PickingMode.Ignore;
                badge.Root.Add(badge.Health);
                Add(badge.Root);
                badges[unit.Id] = badge;
            }
            bool shown = unit.IsAlive && view.IsVisible(unit);
            badge.Root.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            badge.Health.EnableInClassList("badge-damaged", unit.Health == Health.Damaged);
            bool planning = game.Phase == Phase.Planning && unit.Side == game.Player;
            badge.Root.EnableInClassList("badge-selected", planning && game.Selected?.Id == unit.Id);
            badge.Root.EnableInClassList("badge-ordered", planning && game.Plan.TryGet(unit.Id, out _));
            Pin(badge.Root, view.PositionOf(unit) + Vector3.up * (unit.IsGround ? 0.62f : 0.32f));
        }

        private void RefreshGhost(Unit unit)
        {
            bool remembered = game.Memories.TryGetValue(unit.Id, out DuelGame.Memory memory);
            bool shown = remembered && game.Phase == Phase.Planning && view.Viewer != null && !view.IsVisible(unit);
            if (!ghosts.TryGetValue(unit.Id, out Label ghost))
            {
                if (!shown) return;
                ghost = NewLabel("ghost", "");
                ghosts[unit.Id] = ghost;
            }
            ghost.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            string caption = $"{Texts.Name(unit.Type)}?\nхід {memory.Turn}";
            if (ghost.text != caption) ghost.text = caption;
            Pin(ghost, BoardView.Surface(memory.Cell));
        }

        private void RefreshPopups()
        {
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                Popup popup = popups[i];
                float age = (Time.time - popup.Born) / PopupSeconds;
                if (age >= 1f)
                {
                    popup.Label.RemoveFromHierarchy();
                    popups.RemoveAt(i);
                    continue;
                }
                popup.Label.style.opacity = Mathf.Clamp01(3f * (1f - age));
                Pin(popup.Label, popup.Position + Vector3.up * (1.3f + 0.8f * age));
            }
        }

        private Label NewLabel(string className, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            Add(label);
            return label;
        }

        /// <summary>Centres the element on a world point. The stylesheet shifts it by half of its own size.</summary>
        private void Pin(VisualElement element, Vector3 point)
        {
            Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, point, Camera.main);
            element.style.left = at.x;
            element.style.top = at.y;
        }
    }
}

using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Front.Game
{
    /// <summary>
    /// Turns, tilts, zooms and pans the view, and tells a click from a drag.
    /// Planning and battle keep separate views, so the view a player set comes back next time.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        private const float ClickSlop = 6f;
        private const float MinPitch = 5f;
        private const float MaxPitch = 89.9f;
        private const float MinDistance = 3f;
        private const float MaxDistance = 140f;
        private const float BarClearance = 0.05f;
        private const float EyeClearance = 1.5f;

        private sealed class View
        {
            public float Yaw, Pitch, Distance;
            public Vector3 Offset;
        }

        private readonly View[] planning = { PlanningPose(), PlanningPose() };
        private readonly View[] battle = { BattlePose(), BattlePose() };
        private readonly View shown = PlanningPose();
        private Vector3 center;
        private Vector2 leftStart, rightStart, lastPointer;
        private bool leftHeld, rightHeld, leftDragged, rightDragged;
        private float shake;
        private Side side, south;
        private readonly Vector3[] homes = new Vector3[2];
        private bool inBattle, steered;

        public bool LeftClicked { get; private set; }
        public bool RightClicked { get; private set; }
        public bool Dragging => leftDragged || rightDragged;

        private View Target => (inBattle ? battle : planning)[(int)side];

        /// <summary>Directions are kept relative to the player's own side, which is always at the bottom at first.</summary>
        private float SideYaw => side == south ? 0f : 180f;

        /// <summary>Planning starts over the player's own half: the whole board would make the cells too small.</summary>
        private static View PlanningPose() => new View { Pitch = 47f, Distance = 29f };
        private static View BattlePose() => new View { Pitch = 38f, Distance = 27f };

        /// <summary>Starts a match: every view goes back to its default.</summary>
        public void SetBoard(GameState state)
        {
            Board board = state.Board;
            Camera.main.farClipPlane = 340f;
            south = state.South;
            center = new Vector3(board.Width, 0f, board.Height) * (Relief.CellSize / 2f);
            for (int i = 0; i < planning.Length; i++)
            {
                homes[i] = Clamp(MiddleOf(state, (Side)i) - center);
                planning[i] = PlanningPose();
                planning[i].Offset = homes[i];
                battle[i] = BattlePose();
            }
        }

        /// <summary>The middle of the units of a side at the start.</summary>
        private static Vector3 MiddleOf(GameState state, Side side)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (Unit unit in state.Units)
            {
                if (unit.Side != side) continue;
                sum += new Vector3(unit.Position.X + 0.5f, 0f, unit.Position.Y + 0.5f) * Relief.CellSize;
                count++;
            }
            return count > 0 ? sum / count : Vector3.zero;
        }

        /// <summary>Jumps when the player changes, because the screen is covered then, and glides otherwise.</summary>
        public void Present(Side player, bool battleView)
        {
            bool jump = player != side;
            side = player;
            inBattle = battleView;
            steered = false;
            if (jump) Copy(Target, shown);
        }

        public void Rotate(float degrees) => Target.Yaw += degrees;

        /// <summary>Glides to a point unless it is already well inside the picture.</summary>
        public void Focus(Vector3 point)
        {
            Vector3 seen = Camera.main.WorldToViewportPoint(point);
            if (seen.z > 0f && seen.x > 0.25f && seen.x < 0.8f && seen.y > 0.25f && seen.y < 0.85f) return;
            Target.Offset = Clamp(new Vector3(point.x, 0f, point.z) - center);
        }

        /// <summary>Leads the eye to the battle during a replay, until the player takes the camera.</summary>
        public void Follow(IReadOnlyList<Vector3> points)
        {
            if (!inBattle || steered || points.Count == 0) return;
            var box = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 point in points) box.Encapsulate(point);
            Target.Distance = Mathf.Clamp(box.size.magnitude * 1.4f, 10f, 46f);
            Target.Offset = Clamp(new Vector3(box.center.x, 0f, box.center.z) - center);
        }

        public void Zoom(float factor) => Target.Distance = Mathf.Clamp(Target.Distance * factor, MinDistance, MaxDistance);

        /// <summary>A short tremor from a nearby explosion.</summary>
        public void Shake(float strength) => shake = Mathf.Max(shake, strength);

        public void ToggleTopView()
        {
            bool top = Target.Pitch > 85f;
            Target.Pitch = top ? PlanningPose().Pitch : MaxPitch;
        }

        public void ResetView()
        {
            Target.Yaw = Mathf.Round(Target.Yaw / 360f) * 360f;
            View fresh = inBattle ? BattlePose() : PlanningPose();
            Target.Pitch = fresh.Pitch;
            Target.Distance = fresh.Distance;
            Target.Offset = inBattle ? fresh.Offset : homes[(int)side];
        }

        public void ReadInput(bool pointerOverInterface)
        {
            LeftClicked = RightClicked = false;
            ReadKeys(Keyboard.current);
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 pointer = mouse.position.ReadValue();
            Vector2 delta = pointer - lastPointer;
            lastPointer = pointer;

            LeftClicked = Track(mouse.leftButton, pointer, pointerOverInterface, ref leftHeld, ref leftDragged, ref leftStart);
            RightClicked = Track(mouse.rightButton, pointer, pointerOverInterface, ref rightHeld, ref rightDragged, ref rightStart);

            steered |= Dragging;
            if (rightDragged)
            {
                Target.Yaw += delta.x * 0.3f;
                Target.Pitch = Mathf.Clamp(Target.Pitch - delta.y * 0.25f, MinPitch, MaxPitch);
            }
            else if (leftDragged)
            {
                float unitsPerPixel = 2f * shown.Distance * Mathf.Tan(Camera.main.fieldOfView * Mathf.Deg2Rad / 2f) / Screen.height;
                Pan(-delta.x * unitsPerPixel, -delta.y * unitsPerPixel / Mathf.Sin(shown.Pitch * Mathf.Deg2Rad));
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (!pointerOverInterface && scroll != 0f)
            {
                steered = true;
                Zoom(1f - Mathf.Clamp(scroll * 0.08f, -0.15f, 0.15f));
            }
        }

        private void ReadKeys(Keyboard keys)
        {
            if (keys == null) return;
            float step = Time.deltaTime;
            if (keys.qKey.isPressed) Rotate(100f * step);
            if (keys.eKey.isPressed) Rotate(-100f * step);
            float x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f);
            float y = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1f : 0f);
            if (x != 0f || y != 0f)
            {
                steered = true;
                // The farther the camera, the faster it goes, so the picture moves at one pace.
                float pace = Target.Distance * 0.5f * step;
                Pan(x * pace, y * pace);
            }
            if (keys.tKey.wasPressedThisFrame) ToggleTopView();
            if (keys.vKey.wasPressedThisFrame) ResetView();
        }

        /// <summary>Returns true on the frame when a press ends as a click.</summary>
        private static bool Track(UnityEngine.InputSystem.Controls.ButtonControl button, Vector2 pointer, bool blocked,
            ref bool held, ref bool dragged, ref Vector2 start)
        {
            if (button.wasPressedThisFrame && !blocked)
            {
                held = true;
                dragged = false;
                start = pointer;
            }
            if (!held) return false;
            if ((pointer - start).magnitude > ClickSlop) dragged = true;
            if (button.isPressed) return false;
            bool clicked = !dragged;
            held = dragged = false;
            return clicked;
        }

        private void Pan(float right, float forward)
        {
            Quaternion heading = Quaternion.Euler(0f, SideYaw + Target.Yaw, 0f);
            Vector3 offset = Target.Offset + heading * new Vector3(right, 0f, forward);
            Target.Offset = Clamp(offset);
        }

        private Vector3 Clamp(Vector3 offset) =>
            new Vector3(Mathf.Clamp(offset.x, -center.x, center.x), 0f, Mathf.Clamp(offset.z, -center.z, center.z));

        private void LateUpdate()
        {
            float speed = 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime);
            shown.Yaw = Mathf.Lerp(shown.Yaw, Target.Yaw, speed);
            shown.Pitch = Mathf.Lerp(shown.Pitch, Target.Pitch, speed);
            shown.Distance = Mathf.Lerp(shown.Distance, Target.Distance, speed);
            shown.Offset = Vector3.Lerp(shown.Offset, Target.Offset, speed);

            Transform eye = Camera.main.transform;
            eye.rotation = Quaternion.Euler(shown.Pitch, SideYaw + shown.Yaw, 0f);
            Vector3 lift = inBattle ? Vector3.zero : eye.up * (shown.Distance * BarClearance);
            Vector3 position = center + shown.Offset - eye.forward * shown.Distance - lift;
            if (Relief.Current != null) position.y = Mathf.Max(position.y, Relief.Current.Ground(position.x, position.z) + EyeClearance);
            shake = Mathf.MoveTowards(shake, 0f, shake * 7f * Time.deltaTime + 0.001f);
            float beat = Time.time * 31f;
            position += (eye.right * (Mathf.PerlinNoise(beat, 0f) - 0.5f) + eye.up * (Mathf.PerlinNoise(0f, beat) - 0.5f)) * shake;
            eye.position = position;
        }

        private static void Copy(View from, View to)
        {
            to.Yaw = from.Yaw;
            to.Pitch = from.Pitch;
            to.Distance = from.Distance;
            to.Offset = from.Offset;
        }
    }
}

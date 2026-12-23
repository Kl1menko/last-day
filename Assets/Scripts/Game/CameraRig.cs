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
        private const float MinPitch = 28f;
        private const float MaxPitch = 89.9f;
        private const float MinDistance = 7f;
        private const float MaxDistance = 30f;
        private const float BarClearance = 0.05f;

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
        private Side side;
        private bool inBattle;

        public bool LeftClicked { get; private set; }
        public bool RightClicked { get; private set; }
        public bool Dragging => leftDragged || rightDragged;

        private View Target => (inBattle ? battle : planning)[(int)side];

        /// <summary>Directions are kept relative to the player's own side, which is always at the bottom at first.</summary>
        private float SideYaw => side == Side.A ? 0f : 180f;

        /// <summary>The board sits a little above the middle, clear of the action bar.</summary>
        private static View PlanningPose() => new View { Pitch = 66f, Distance = 23f };
        private static View BattlePose() => new View { Pitch = 46f, Distance = 19f };

        /// <summary>Starts a match: every view goes back to its default.</summary>
        public void SetBoard(Board board)
        {
            center = new Vector3(board.Width / 2f, 0f, board.Height / 2f);
            for (int i = 0; i < planning.Length; i++)
            {
                planning[i] = PlanningPose();
                battle[i] = BattlePose();
            }
        }

        /// <summary>Jumps when the player changes, because the screen is covered then, and glides otherwise.</summary>
        public void Present(Side player, bool battleView)
        {
            bool jump = player != side;
            side = player;
            inBattle = battleView;
            if (jump) Copy(Target, shown);
        }

        public void Rotate(float degrees) => Target.Yaw += degrees;

        public void Zoom(float factor) => Target.Distance = Mathf.Clamp(Target.Distance * factor, MinDistance, MaxDistance);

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
            Target.Offset = Vector3.zero;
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
            if (!pointerOverInterface && scroll != 0f) Zoom(1f - Mathf.Clamp(scroll * 0.08f, -0.15f, 0.15f));
        }

        private void ReadKeys(Keyboard keys)
        {
            if (keys == null) return;
            float step = Time.deltaTime;
            if (keys.qKey.isPressed) Rotate(100f * step);
            if (keys.eKey.isPressed) Rotate(-100f * step);
            float x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f);
            float y = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1f : 0f);
            if (x != 0f || y != 0f) Pan(x * 9f * step, y * 9f * step);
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
            offset.x = Mathf.Clamp(offset.x, -center.x, center.x);
            offset.z = Mathf.Clamp(offset.z, -center.z, center.z);
            Target.Offset = offset;
        }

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
            eye.position = center + shown.Offset - eye.forward * shown.Distance - lift;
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

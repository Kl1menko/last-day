using System;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    public sealed class UnitModel
    {
        private const float DroneHeight = 1f;

        private readonly ModelKit kit;
        private readonly Renderer[] parts;
        private readonly Color[] colors;
        private Health shownHealth;

        public Transform Root { get; }

        public UnitModel(ModelKit kit, Transform parent, Unit unit)
        {
            this.kit = kit;
            Root = new GameObject($"{unit.Side} {unit.Type} {unit.Id}").transform;
            Root.SetParent(parent, false);
            Build(unit);
            FaceEnemy(unit.Side);
            parts = Root.GetComponentsInChildren<Renderer>();
            colors = Array.ConvertAll(parts, part => part.sharedMaterial.color);
        }

        public static Vector3 StandingPoint(Board board, Unit unit) =>
            unit.IsGround ? BoardView.Surface(board, unit.Position) : BoardView.Center(unit.Position) + Vector3.up * DroneHeight;

        public void FaceEnemy(Side side) => Root.localRotation = Quaternion.Euler(0f, side == Side.A ? 0f : 180f, 0f);

        public void Face(Vector3 point)
        {
            Vector3 direction = point - Root.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f) Root.rotation = Quaternion.LookRotation(direction);
        }

        public void ShowHealth(Health health)
        {
            if (shownHealth == health) return;
            shownHealth = health;
            for (int i = 0; i < parts.Length; i++)
            {
                float soot = health == Health.Intact ? 0f : health == Health.Damaged ? 0.45f : 0.92f;
                parts[i].sharedMaterial = kit.Solid(Color.Lerp(colors[i], Palette.Soot, soot));
            }
            Root.localScale = health == Health.Destroyed ? new Vector3(0.75f, 0.3f, 0.75f) : Vector3.one;
        }

        private void Build(Unit unit)
        {
            Color main = Palette.Of(unit.Side);
            Color dark = Color.Lerp(main, Palette.Soot, 0.55f);
            switch (unit.Type)
            {
                case UnitType.Infantry:
                    Soldier(-0.17f, -0.1f, main, dark);
                    Soldier(0.17f, -0.1f, main, dark);
                    Soldier(0f, 0.16f, main, dark);
                    break;
                case UnitType.Tank:
                    Box(-0.24f, 0.11f, 0f, 0.14f, 0.2f, 0.74f, Palette.Soot);
                    Box(0.24f, 0.11f, 0f, 0.14f, 0.2f, 0.74f, Palette.Soot);
                    Box(0f, 0.2f, 0f, 0.44f, 0.16f, 0.66f, main);
                    Box(0f, 0.36f, -0.06f, 0.34f, 0.16f, 0.34f, main);
                    Box(0f, 0.37f, 0.3f, 0.07f, 0.07f, 0.46f, dark);
                    break;
                case UnitType.Howitzer:
                    Wheel(-0.24f);
                    Wheel(0.24f);
                    Box(0f, 0.18f, -0.05f, 0.4f, 0.14f, 0.3f, main);
                    Box(0f, 0.32f, 0.1f, 0.44f, 0.24f, 0.05f, main);
                    Box(0f, 0.42f, 0.18f, 0.09f, 0.09f, 0.66f, dark).localRotation = Quaternion.Euler(-35f, 0f, 0f);
                    Box(0f, 0.07f, -0.3f, 0.07f, 0.06f, 0.36f, dark);
                    break;
                case UnitType.Drone:
                    Box(0f, 0f, 0f, 0.2f, 0.09f, 0.26f, main);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? -0.24f : 0.24f, z = i < 2 ? -0.24f : 0.24f;
                        Box(x / 2f, 0.02f, z / 2f, 0.05f, 0.03f, 0.34f, dark).localRotation = Quaternion.Euler(0f, x * z > 0f ? 45f : -45f, 0f);
                        kit.Shape(PrimitiveType.Cylinder, Root, new Vector3(x, 0.06f, z), new Vector3(0.24f, 0.008f, 0.24f), main);
                    }
                    break;
                case UnitType.CommandPost:
                    Box(0f, 0.15f, 0f, 0.62f, 0.3f, 0.52f, main);
                    kit.Cone(4, Root, new Vector3(0f, 0.3f, 0f), new Vector3(0.98f, 0.24f, 0.84f), dark);
                    Box(0.26f, 0.5f, 0.2f, 0.04f, 0.9f, 0.04f, Palette.Soot);
                    Box(0.1f, 0.83f, 0.2f, 0.3f, 0.2f, 0.03f, main);
                    break;
            }
        }

        private void Soldier(float x, float z, Color main, Color dark)
        {
            kit.Shape(PrimitiveType.Capsule, Root, new Vector3(x, 0.16f, z), new Vector3(0.15f, 0.16f, 0.15f), main);
            kit.Shape(PrimitiveType.Sphere, Root, new Vector3(x, 0.36f, z), Vector3.one * 0.14f, dark);
        }

        private void Wheel(float x)
        {
            GameObject wheel = kit.Shape(PrimitiveType.Cylinder, Root, new Vector3(x, 0.15f, 0f), new Vector3(0.3f, 0.03f, 0.3f), Palette.Soot);
            wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private Transform Box(float x, float y, float z, float width, float height, float length, Color color) =>
            kit.Shape(PrimitiveType.Cube, Root, new Vector3(x, y, z), new Vector3(width, height, length), color).transform;
    }
}

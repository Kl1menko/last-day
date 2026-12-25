using System;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    public enum UnitPart { Body, Turret, Rotor, Wreck }

    /// <summary>
    /// Models of units, facing +z with the ground at zero. The paint shows the side, everything else keeps its own colour.
    /// </summary>
    public sealed class UnitMeshes
    {
        public static readonly Vector3 TankTurret = new Vector3(0f, 0.235f, -0.04f);
        public static readonly Vector3 HowitzerBarrel = new Vector3(0f, 0.25f, 0.02f);
        public const float RotorArm = 0.2f;

        // Linear colours, as the shader takes them from vertices unchanged. Alpha is the gloss.
        private static readonly Color Amber = new Color(0.60f, 0.27f, 0.035f, 0.6f);
        private static readonly Color Blue = new Color(0.045f, 0.22f, 0.50f, 0.6f);
        private static readonly Color Rubber = new Color(0.028f, 0.027f, 0.026f, 0f);
        private static readonly Color Steel = new Color(0.15f, 0.155f, 0.16f, 1f);
        private static readonly Color Canvas = new Color(0.23f, 0.21f, 0.12f, 0f);
        private static readonly Color Uniform = new Color(0.10f, 0.115f, 0.055f, 0f);
        private static readonly Color Skin = new Color(0.52f, 0.31f, 0.20f, 0f);
        private static readonly Color Wood = new Color(0.26f, 0.17f, 0.09f, 0f);
        private static readonly Color Sand = new Color(0.40f, 0.33f, 0.21f, 0f);
        private static readonly Color Glass = new Color(0.03f, 0.05f, 0.07f, 2f);

        private readonly Dictionary<(UnitType, Side, UnitPart), Mesh> meshes = new Dictionary<(UnitType, Side, UnitPart), Mesh>();

        /// <summary>Null when this kind of unit has no such part.</summary>
        public Mesh Get(UnitType type, Side side, UnitPart part)
        {
            var key = (type, side, part);
            if (meshes.TryGetValue(key, out Mesh mesh)) return mesh;
            var builder = new MeshBuilder();
            Build(builder, type, part, side == Side.A ? Amber : Blue);
            return meshes[key] = builder.IsEmpty ? null : builder.ToMesh($"{type} {part}");
        }

        private static void Build(MeshBuilder mesh, UnitType type, UnitPart part, Color paint)
        {
            switch (type)
            {
                case UnitType.Infantry:
                    if (part == UnitPart.Body) Squad(mesh, paint);
                    if (part == UnitPart.Wreck) LostGear(mesh, paint);
                    break;
                case UnitType.Tank:
                    if (part == UnitPart.Body) TankHull(mesh, paint);
                    if (part == UnitPart.Turret) Turret(mesh, paint);
                    break;
                case UnitType.Howitzer:
                    if (part == UnitPart.Body) Carriage(mesh, paint);
                    if (part == UnitPart.Turret) Barrel(mesh, paint);
                    break;
                case UnitType.Drone:
                    if (part == UnitPart.Body) Drone(mesh, paint);
                    if (part == UnitPart.Rotor) Rotor(mesh, paint);
                    break;
                case UnitType.CommandPost:
                    if (part == UnitPart.Body) CommandPost(mesh, paint);
                    break;
            }
        }

        // Tank

        private static void TankHull(MeshBuilder mesh, Color paint)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = 0.215f * side;
                Track(mesh, x);
                mesh.Box(new Vector3(x, 0.178f, 0f), new Vector3(0.15f, 0.014f, 0.72f), Quaternion.identity, paint * 0.8f);
                // Side skirts in separate plates.
                for (int i = 0; i < 4; i++)
                {
                    mesh.Box(new Vector3(x + 0.073f * side, 0.145f, -0.25f + i * 0.165f), new Vector3(0.012f, 0.075f, 0.155f), Quaternion.identity, paint * (i % 2 == 0 ? 0.95f : 0.82f));
                }
                mesh.Box(new Vector3(0.15f * side, 0.2f, 0.33f), new Vector3(0.05f, 0.035f, 0.03f), Quaternion.identity, Steel);
                mesh.Tube(new Vector3(0.12f * side, 0.2f, -0.36f), new Vector3(0.12f * side, 0.2f, -0.24f), 0.038f, 0.038f, 8, Canvas);
            }
            mesh.Slab(new Vector3(0f, 0.06f, 0f), new Vector2(0.3f, 0.62f), new Vector2(0.3f, 0.7f), 0.07f, 0f, paint * 0.7f);
            mesh.Slab(new Vector3(0f, 0.13f, 0f), new Vector2(0.32f, 0.72f), new Vector2(0.32f, 0.5f), 0.1f, -0.05f, paint);
            for (int i = 0; i < 5; i++)
            {
                mesh.Box(new Vector3(0f, 0.234f, -0.2f - i * 0.022f), new Vector3(0.2f, 0.008f, 0.012f), Quaternion.identity, Rubber);
            }
            mesh.Box(new Vector3(0f, 0.19f, 0.29f), new Vector3(0.24f, 0.02f, 0.05f), Quaternion.Euler(35f, 0f, 0f), Steel);
        }

        private static void Track(MeshBuilder mesh, float x)
        {
            const float half = 0.062f;
            mesh.Box(new Vector3(x, 0.155f, 0f), new Vector3(half * 2f, 0.022f, 0.6f), Quaternion.identity, Rubber);
            mesh.Box(new Vector3(x, 0.012f, 0f), new Vector3(half * 2f, 0.024f, 0.5f), Quaternion.identity, Rubber);
            for (int i = 0; i < 14; i++)
            {
                mesh.Box(new Vector3(x, 0.004f, -0.24f + i * 0.037f), new Vector3(half * 2.15f, 0.012f, 0.016f), Quaternion.identity, Steel * 0.6f);
            }
            for (int end = -1; end <= 1; end += 2)
            {
                mesh.Tube(new Vector3(x - half, 0.098f, 0.295f * end), new Vector3(x + half, 0.098f, 0.295f * end), 0.068f, 0.068f, 10, Rubber);
                mesh.Box(new Vector3(x, 0.045f, 0.29f * end), new Vector3(half * 2f, 0.022f, 0.13f), Quaternion.Euler(-32f * end, 0f, 0f), Rubber);
            }
            for (int i = 0; i < 5; i++)
            {
                float z = -0.2f + i * 0.1f;
                mesh.Tube(new Vector3(x - half * 1.08f, 0.062f, z), new Vector3(x + half * 1.08f, 0.062f, z), 0.048f, 0.048f, 10, Steel * 0.8f);
            }
        }

        private static void Turret(MeshBuilder mesh, Color paint)
        {
            mesh.Tube(Vector3.zero, Vector3.up * 0.02f, 0.13f, 0.13f, 12, Steel * 0.6f);
            mesh.Slab(new Vector3(0f, 0.015f, 0f), new Vector2(0.3f, 0.34f), new Vector2(0.2f, 0.23f), 0.11f, -0.03f, paint * 1.1f);
            mesh.Slab(new Vector3(0f, 0.03f, -0.19f), new Vector2(0.22f, 0.1f), new Vector2(0.2f, 0.08f), 0.06f, 0f, Canvas);
            mesh.Box(new Vector3(0f, 0.07f, 0.15f), new Vector3(0.09f, 0.07f, 0.07f), Quaternion.identity, paint * 0.75f);
            mesh.Tube(new Vector3(0f, 0.07f, 0.16f), new Vector3(0f, 0.075f, 0.6f), 0.021f, 0.016f, 8, paint * 0.7f);
            mesh.Tube(new Vector3(0f, 0.072f, 0.36f), new Vector3(0f, 0.073f, 0.43f), 0.026f, 0.026f, 8, paint * 0.55f);
            mesh.Tube(new Vector3(0f, 0.075f, 0.58f), new Vector3(0f, 0.075f, 0.64f), 0.024f, 0.024f, 8, Steel * 0.5f);
            mesh.Tube(new Vector3(-0.045f, 0.12f, -0.05f), new Vector3(-0.045f, 0.14f, -0.05f), 0.042f, 0.036f, 10, paint * 0.8f);
            mesh.Tube(new Vector3(0.055f, 0.12f, -0.03f), new Vector3(0.055f, 0.145f, -0.03f), 0.03f, 0.026f, 8, Steel);
            mesh.Tube(new Vector3(0.055f, 0.165f, -0.06f), new Vector3(0.055f, 0.165f, 0.09f), 0.007f, 0.006f, 5, Steel * 0.5f);
            mesh.Tube(new Vector3(-0.09f, 0.1f, -0.12f), new Vector3(-0.1f, 0.42f, -0.17f), 0.004f, 0.002f, 4, Rubber);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 3; i++)
                {
                    var foot = new Vector3(0.125f * side, 0.075f, 0.09f - i * 0.03f);
                    mesh.Tube(foot, foot + new Vector3(0.025f * side, 0.02f, 0.02f), 0.01f, 0.01f, 6, Steel * 0.7f);
                }
            }
        }

        // Howitzer

        private static void Carriage(MeshBuilder mesh, Color paint)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var hub = new Vector3(0.2f * side, 0.12f, 0f);
                mesh.Tube(hub, hub + Vector3.right * 0.055f * side, 0.12f, 0.12f, 14, Rubber);
                mesh.Tube(hub, hub + Vector3.right * 0.062f * side, 0.065f, 0.055f, 10, paint * 0.7f);
                // Split trails with spades.
                var spade = new Vector3(0.2f * side, 0.03f, -0.44f);
                mesh.Beam(new Vector3(0.06f * side, 0.13f, -0.03f), spade, 0.042f, 0.045f, paint * 0.8f);
                mesh.Box(spade, new Vector3(0.1f, 0.08f, 0.02f), Quaternion.Euler(20f, 0f, 0f), Steel);
                mesh.Slab(new Vector3(0.115f * side, 0.12f, 0.1f), new Vector2(0.16f, 0.014f), new Vector2(0.13f, 0.014f), 0.2f, -0.05f, paint);
            }
            mesh.Tube(new Vector3(-0.2f, 0.12f, 0f), new Vector3(0.2f, 0.12f, 0f), 0.02f, 0.02f, 6, Steel);
            mesh.Box(new Vector3(0f, 0.16f, 0f), new Vector3(0.12f, 0.1f, 0.14f), Quaternion.identity, paint * 0.75f);
            mesh.Box(new Vector3(0.33f, 0.04f, -0.2f), new Vector3(0.12f, 0.08f, 0.18f), Quaternion.Euler(0f, 12f, 0f), Wood);
            for (int i = 0; i < 3; i++)
            {
                var foot = new Vector3(0.3f + i * 0.032f, 0f, -0.05f);
                mesh.Tube(foot, foot + Vector3.up * 0.09f, 0.013f, 0.013f, 6, Steel);
                mesh.Tube(foot + Vector3.up * 0.09f, foot + Vector3.up * 0.125f, 0.013f, 0.002f, 6, new Color(0.35f, 0.22f, 0.05f, 1.5f));
            }
            Soldier(mesh, new Vector3(-0.31f, 0f, -0.16f), 60f, paint, false, 0.85f);
        }

        private static void Barrel(MeshBuilder mesh, Color paint)
        {
            mesh.Box(new Vector3(0f, -0.015f, 0.05f), new Vector3(0.06f, 0.035f, 0.32f), Quaternion.identity, paint * 0.8f);
            mesh.Box(new Vector3(0f, 0.025f, -0.12f), new Vector3(0.075f, 0.075f, 0.09f), Quaternion.identity, Steel);
            mesh.Tube(new Vector3(0f, 0.025f, -0.1f), new Vector3(0f, 0.025f, 0.52f), 0.029f, 0.02f, 9, paint * 0.65f);
            mesh.Tube(new Vector3(0f, 0.06f, -0.05f), new Vector3(0f, 0.06f, 0.2f), 0.016f, 0.016f, 7, Steel);
            mesh.Tube(new Vector3(0f, 0.025f, 0.5f), new Vector3(0f, 0.025f, 0.53f), 0.034f, 0.034f, 8, Steel * 0.6f);
            mesh.Tube(new Vector3(0f, 0.025f, 0.55f), new Vector3(0f, 0.025f, 0.59f), 0.036f, 0.032f, 8, Steel * 0.6f);
            mesh.Tube(new Vector3(0f, 0.025f, 0.52f), new Vector3(0f, 0.025f, 0.56f), 0.02f, 0.02f, 8, Rubber);
        }

        // Infantry

        private static void Squad(MeshBuilder mesh, Color paint)
        {
            paint.a = 0.15f; // Cloth.
            Soldier(mesh, new Vector3(0f, 0f, 0.17f), 0f, paint, false, 1f);
            Soldier(mesh, new Vector3(-0.19f, 0f, 0.0f), -14f, paint, true, 1f);
            Soldier(mesh, new Vector3(0.19f, 0f, 0.02f), 18f, paint, false, 0.96f);
            Soldier(mesh, new Vector3(-0.03f, 0f, -0.18f), 6f, paint, false, 1.03f);
        }

        private static void Soldier(MeshBuilder mesh, Vector3 foot, float yaw, Color paint, bool kneeling, float scale)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 At(float x, float y, float z) => foot + turn * new Vector3(x, y, z) * scale;
            float hip = kneeling ? 0.085f : 0.15f;
            for (int side = -1; side <= 1; side += 2)
            {
                float step = side * 0.028f;
                if (kneeling)
                {
                    mesh.Tube(At(0.03f * side, hip, 0f), At(0.035f * side, side < 0 ? 0.09f : 0.02f, 0.06f), 0.024f * scale, 0.02f * scale, 6, Uniform);
                    mesh.Tube(At(0.035f * side, side < 0 ? 0.09f : 0.02f, 0.06f), At(0.035f * side, 0.01f, side < 0 ? 0.06f : -0.06f), 0.02f * scale, 0.018f * scale, 6, Uniform * 0.8f);
                }
                else
                {
                    mesh.Tube(At(0.026f * side, hip, 0f), At(0.032f * side, 0.03f, step), 0.025f * scale, 0.018f * scale, 6, Uniform);
                }
                mesh.Box(At(0.034f * side, 0.014f, (kneeling ? 0.06f * -side : step) + 0.01f), new Vector3(0.03f, 0.028f, 0.055f) * scale, turn, Rubber);
            }
            // The vest and the helmet carry the colour of the side.
            mesh.Tube(At(0f, hip - 0.01f, 0f), At(0f, hip + 0.045f, 0.004f), 0.04f * scale, 0.046f * scale, 8, Uniform);
            mesh.Tube(At(0f, hip + 0.03f, 0.004f), At(0f, hip + 0.125f, 0.01f), 0.05f * scale, 0.054f * scale, 8, paint);
            mesh.Box(At(0f, hip + 0.085f, -0.058f), new Vector3(0.075f, 0.085f, 0.04f) * scale, turn, Canvas);
            mesh.Ball(At(0f, hip + 0.165f, 0.012f), Vector3.one * 0.031f * scale, Skin);
            mesh.Ball(At(0f, hip + 0.182f, 0.008f), new Vector3(0.042f, 0.03f, 0.046f) * scale, paint * 0.85f);
            Vector3 grip = At(0.015f, hip + 0.075f, 0.075f), fore = At(-0.01f, hip + 0.09f, 0.125f);
            mesh.Tube(At(0.058f, hip + 0.115f, 0.005f), At(0.066f, hip + 0.055f, 0.03f), 0.018f * scale, 0.016f * scale, 6, Uniform);
            mesh.Tube(At(0.066f, hip + 0.055f, 0.03f), grip, 0.015f * scale, 0.012f * scale, 6, Uniform);
            mesh.Tube(At(-0.058f, hip + 0.115f, 0.005f), At(-0.055f, hip + 0.065f, 0.06f), 0.018f * scale, 0.015f * scale, 6, Uniform);
            mesh.Tube(At(-0.055f, hip + 0.065f, 0.06f), fore, 0.015f * scale, 0.012f * scale, 6, Uniform);
            mesh.Beam(At(0.045f, hip + 0.08f, 0.02f), At(-0.015f, hip + 0.1f, 0.15f), 0.014f * scale, 0.026f * scale, Rubber * 1.4f);
            mesh.Tube(At(-0.013f, hip + 0.1f, 0.145f), At(-0.035f, hip + 0.107f, 0.2f), 0.005f * scale, 0.005f * scale, 5, Steel * 0.5f);
        }

        /// <summary>What stays behind a lost squad: helmets, packs and a rifle stuck in the ground.</summary>
        private static void LostGear(MeshBuilder mesh, Color paint)
        {
            mesh.Tube(new Vector3(0f, 0f, 0.05f), new Vector3(0.02f, 0.2f, 0.04f), 0.008f, 0.012f, 5, Steel);
            mesh.Ball(new Vector3(0.02f, 0.21f, 0.04f), new Vector3(0.045f, 0.032f, 0.048f), paint);
            mesh.Ball(new Vector3(-0.2f, 0.02f, 0.02f), new Vector3(0.045f, 0.032f, 0.048f), paint);
            mesh.Box(new Vector3(0.17f, 0.035f, -0.06f), new Vector3(0.09f, 0.06f, 0.07f), Quaternion.Euler(0f, 30f, 12f), Canvas);
            mesh.Box(new Vector3(-0.08f, 0.03f, -0.17f), new Vector3(0.08f, 0.05f, 0.08f), Quaternion.Euler(8f, -20f, 0f), Canvas);
            mesh.Beam(new Vector3(0.05f, 0.012f, -0.2f), new Vector3(0.22f, 0.012f, -0.15f), 0.014f, 0.024f, Rubber);
        }

        // Drone and command post

        private static void Drone(MeshBuilder mesh, Color paint)
        {
            mesh.Slab(new Vector3(0f, -0.01f, 0f), new Vector2(0.13f, 0.22f), new Vector2(0.08f, 0.14f), 0.05f, 0f, paint);
            mesh.Slab(new Vector3(0f, -0.045f, 0f), new Vector2(0.08f, 0.15f), new Vector2(0.13f, 0.22f), 0.035f, 0f, paint * 0.7f);
            mesh.Box(new Vector3(0f, 0.05f, -0.03f), new Vector3(0.06f, 0.03f, 0.1f), Quaternion.identity, Steel);
            mesh.Ball(new Vector3(0f, -0.055f, 0.09f), Vector3.one * 0.035f, Steel * 0.6f);
            mesh.Tube(new Vector3(0f, -0.057f, 0.11f), new Vector3(0f, -0.06f, 0.135f), 0.017f, 0.02f, 8, Glass);
            for (int i = 0; i < 4; i++)
            {
                Vector3 motor = RotorPlace(i) - Vector3.up * 0.045f;
                mesh.Beam(new Vector3(motor.x * 0.2f, 0f, motor.z * 0.35f), motor, 0.022f, 0.018f, Rubber * 1.5f);
                mesh.Tube(motor - Vector3.up * 0.015f, motor + Vector3.up * 0.035f, 0.022f, 0.018f, 8, Steel);
                mesh.Tube(motor - Vector3.up * 0.01f, motor - Vector3.up * 0.1f + new Vector3(motor.x, 0f, motor.z) * 0.1f, 0.007f, 0.007f, 5, Rubber * 1.5f);
            }
        }

        public static Vector3 RotorPlace(int index) =>
            new Vector3(index % 2 == 0 ? -RotorArm : RotorArm, 0.055f, index < 2 ? -RotorArm : RotorArm);

        private static void Rotor(MeshBuilder mesh, Color paint)
        {
            for (int i = 0; i < 2; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 180f, 0f);
                mesh.Box(turn * new Vector3(0.065f, 0f, 0f), new Vector3(0.13f, 0.004f, 0.02f), turn * Quaternion.Euler(14f, 0f, 0f), Rubber * 1.6f);
                mesh.Box(turn * new Vector3(0.118f, 0f, 0f), new Vector3(0.026f, 0.005f, 0.021f), turn * Quaternion.Euler(14f, 0f, 0f), paint);
            }
            mesh.Tube(Vector3.down * 0.008f, Vector3.up * 0.012f, 0.014f, 0.01f, 6, Steel);
        }

        private static void CommandPost(MeshBuilder mesh, Color paint)
        {
            var size = new Vector3(0.44f, 0.16f, 0.5f);
            var foot = new Vector3(-0.04f, 0f, -0.02f);
            mesh.Box(foot + Vector3.up * 0.08f, size, Quaternion.identity, Canvas);
            mesh.Roof(foot + Vector3.up * 0.16f, new Vector3(size.x, 0.17f, size.z), Quaternion.identity, paint, Canvas);
            mesh.Box(foot + new Vector3(0f, 0.09f, 0.252f), new Vector3(0.13f, 0.18f, 0.008f), Quaternion.identity, Rubber);
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Box(foot + new Vector3(0.223f * side, 0.1f, 0.05f), new Vector3(0.006f, 0.06f, 0.1f), Quaternion.identity, Glass);
                for (int i = -1; i <= 1; i++)
                {
                    mesh.Tube(foot + new Vector3(0.25f * side, 0.165f, 0.22f * i), foot + new Vector3(0.36f * side, 0f, 0.25f * i), 0.003f, 0.003f, 4, Wood);
                }
            }
            // A low wall of sandbags in front with a gap for the entrance.
            for (int row = 0; row < 3; row++)
            {
                for (int i = 0; i < 9; i++)
                {
                    float x = -0.4f + i * 0.09f + (row % 2) * 0.045f;
                    if (Mathf.Abs(x + 0.04f) < 0.09f) continue;
                    float shade = 0.8f + 0.35f * Noise.Hash(i, row, 12);
                    mesh.Ball(new Vector3(x, 0.022f + row * 0.036f, 0.38f - Mathf.Abs(x) * 0.12f), new Vector3(0.05f, 0.023f, 0.034f), Sand * shade);
                }
            }
            var mast = new Vector3(0.3f, 0f, -0.2f);
            mesh.Tube(mast, mast + Vector3.up * 0.78f, 0.012f, 0.006f, 6, Steel);
            for (int i = 0; i < 3; i++)
            {
                mesh.Tube(mast + Vector3.up * (0.4f + i * 0.05f) - Vector3.right * 0.06f, mast + Vector3.up * (0.4f + i * 0.05f) + Vector3.right * 0.06f, 0.003f, 0.003f, 4, Steel);
            }
            mesh.Tube(mast + new Vector3(0f, 0.32f, 0.02f), mast + new Vector3(0f, 0.34f, 0.07f), 0.015f, 0.065f, 10, Steel * 1.6f);
            mesh.Flag(mast + Vector3.up * 0.76f, 0.24f, 0.14f, paint * 1.2f);
            mesh.Box(new Vector3(0.3f, 0.045f, 0.12f), new Vector3(0.12f, 0.09f, 0.16f), Quaternion.Euler(0f, 8f, 0f), Wood);
            mesh.Box(new Vector3(0.3f, 0.115f, 0.13f), new Vector3(0.09f, 0.05f, 0.1f), Quaternion.Euler(0f, -14f, 0f), paint * 0.6f);
        }
    }
}

using System;
using System.Threading.Tasks;
using UnityEngine;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    /// <summary>
    /// Heights of mountains and hills. A mountain is raised over all its cells at once, so it has ridges, spurs and foothills
    /// instead of a cone in every cell, and then rain washes gullies into it.
    /// </summary>
    public sealed class Highlands
    {
        /// <summary>How far past the board the heights go.</summary>
        public const float Margin = 22f;
        private const float Step = 0.2f, Highest = 6f;

        private readonly Relief relief;
        private readonly int columns, rows;
        private readonly float[] heights;

        public Highlands(Relief relief)
        {
            this.relief = relief;
            columns = Mathf.CeilToInt((relief.Width + 2f * Margin) / Step) + 1;
            rows = Mathf.CeilToInt((relief.Height + 2f * Margin) / Step) + 1;
            float[] mountain = Inside(IsMountain, 0.75f), quarry = Inside((x, z) => relief.Outside(x, z) <= 0f && relief.AtPoint(x, z) == Terrain.Quarry, 0.3f);
            var steps = new float[Front.Core.Rules.HighestLevel][];
            for (int i = 0; i < steps.Length; i++)
            {
                int level = i + 1;
                steps[i] = Inside((x, z) => relief.LevelAtPoint(x, z) >= level && relief.Outside(x, z) < 6f, 0.55f);
            }

            heights = new float[columns * rows];
            Each((index, x, z) => heights[index] = Mountain(mountain[index], x, z));
            Rain(130000);
            Settle(16, 0.95f);
            Each((index, x, z) =>
            {
                float swell = 0f;
                foreach (float[] step in steps) swell += Relief.Smooth(-1.7f, 1.5f, step[index]);
                swell *= 0.72f + 0.35f * Noise.Value(x * 0.31f, z * 0.31f, 36);
                // A road cuts through a mountain, but climbs a height together with the land.
                float cut = Relief.Smooth(0.45f, 1.4f, relief.RoadDistance(x, z, 1.5f));
                heights[index] = Mathf.Max(0f, Mathf.Max(heights[index] * cut, swell) + Mathf.Min(heights[index] * cut, swell) * 0.35f) - Terraces(quarry[index]);
            });
        }

        /// <summary>Depth of a quarry: benches with steep walls, a flat floor in the middle.</summary>
        private static float Terraces(float inside)
        {
            const float bench = 0.62f, drop = 0.42f;
            float depth = 0f;
            for (int i = 0; i < 4; i++) depth += drop * Relief.Smooth(0.05f, 0.22f, inside - 0.1f - i * bench);
            return depth;
        }

        public float At(float x, float z)
        {
            float gx = (x + Margin) / Step, gz = (z + Margin) / Step;
            if (gx < 0f || gz < 0f || gx >= columns - 1 || gz >= rows - 1) return 0f;
            int i = (int)gx, j = (int)gz, at = j * columns + i;
            gx -= i;
            gz -= j;
            return Mathf.Lerp(Mathf.Lerp(heights[at], heights[at + 1], gx), Mathf.Lerp(heights[at + columns], heights[at + columns + 1], gx), gz);
        }

        /// <param name="inside">How far the point is from the edge of the mountain; below zero outside.</param>
        private static float Mountain(float inside, float x, float z)
        {
            const float foot = 1.1f;
            float t = inside + foot;
            if (t <= 0f) return 0f;
            // The foot rises slowly, the slopes straight on.
            float rise = t * t / (t + 1.1f);
            float bentX = x + (Noise.Value(x * 0.3f, z * 0.3f, 41) - 0.5f) * 2.2f, bentZ = z + (Noise.Value(x * 0.3f, z * 0.3f, 42) - 0.5f) * 2.2f;
            float ridge = Noise.Ridges(bentX * 0.21f, bentZ * 0.21f, 5, 33), massif = Noise.Value(x * 0.17f, z * 0.17f, 34);
            float high = rise * (0.62f + 0.55f * massif + 0.75f * ridge * ridge);
            return Highest * (1f - Mathf.Exp(-high / Highest)) + Mathf.Clamp01(t - 0.5f) * (ridge - 0.35f) * 0.8f;
        }

        private void Each(Action<int, float, float> action) => Parallel.For(0, rows, j =>
        {
            for (int i = 0; i < columns; i++) action(j * columns + i, i * Step - Margin, j * Step - Margin);
        });

        /// <summary>Distance to the edge of an area, above zero inside. The edge is bent, so the squares do not show.</summary>
        private float[] Inside(Func<float, float, bool> belongs, float bend)
        {
            const float far = 1000f;
            float[] within = new float[columns * rows], beyond = new float[within.Length];
            Each((index, x, z) =>
            {
                float bx = x + (Noise.Value(x * 0.55f, z * 0.55f, 37) - 0.5f) * 2f * bend, bz = z + (Noise.Value(x * 0.55f, z * 0.55f, 38) - 0.5f) * 2f * bend;
                bool inside = belongs(bx, bz);
                within[index] = inside ? far : 0f;
                beyond[index] = inside ? 0f : far;
            });
            Spread(within);
            Spread(beyond);
            for (int i = 0; i < within.Length; i++) within[i] = (within[i] - beyond[i]) * Step;
            return within;
        }

        /// <summary>Past the board a mountain on its edge grows wider and wider, so the board cuts off only the foot of a range.</summary>
        private bool IsMountain(float x, float z)
        {
            float outside = relief.Outside(x, z);
            if (outside <= 0f) return relief.AtPoint(x, z) == Terrain.Mountain;
            if (outside > 7f) return false;
            float nearX = Mathf.Clamp(x, 0.01f, relief.Width - 0.01f), nearZ = Mathf.Clamp(z, 0.01f, relief.Height - 0.01f), wide = outside * 0.2f;
            bool alongZ = nearX != x;
            for (float aside = -wide; aside <= wide; aside += 0.5f)
            {
                float ax = alongZ ? nearX : Mathf.Clamp(nearX + aside, 0.01f, relief.Width - 0.01f), az = alongZ ? Mathf.Clamp(nearZ + aside, 0.01f, relief.Height - 0.01f) : nearZ;
                if (relief.AtPoint(ax, az) == Terrain.Mountain) return true;
            }
            return false;
        }

        private void Spread(float[] away)
        {
            const float across = 1.4142f;
            for (int j = 1; j < rows - 1; j++)
            {
                for (int i = 1; i < columns - 1; i++)
                {
                    int at = j * columns + i;
                    away[at] = Mathf.Min(away[at], Mathf.Min(Mathf.Min(away[at - 1], away[at - columns]) + 1f, Mathf.Min(away[at - columns - 1], away[at - columns + 1]) + across));
                }
            }
            for (int j = rows - 2; j > 0; j--)
            {
                for (int i = columns - 2; i > 0; i--)
                {
                    int at = j * columns + i;
                    away[at] = Mathf.Min(away[at], Mathf.Min(Mathf.Min(away[at + 1], away[at + columns]) + 1f, Mathf.Min(away[at + columns + 1], away[at + columns - 1]) + across));
                }
            }
        }

        /// <summary>Drops run downhill, take soil where they are fast and leave it where they slow down.</summary>
        private void Rain(int drops)
        {
            const float inertia = 0.08f, capacity = 3.2f, least = 0.01f, take = 0.28f, leave = 0.3f, dryUp = 0.03f;
            var dice = new System.Random(7);
            for (int drop = 0; drop < drops; drop++)
            {
                float x = 3f + (float)dice.NextDouble() * (columns - 7), z = 3f + (float)dice.NextDouble() * (rows - 7);
                if (heights[(int)z * columns + (int)x] < 0.25f) continue;
                float wayX = 0f, wayZ = 0f, speed = 1f, water = 1f, soil = 0f;
                for (int life = 0; life < 42; life++)
                {
                    int i = (int)x, j = (int)z, at = j * columns + i;
                    float u = x - i, v = z - j;
                    float a = heights[at], b = heights[at + 1], c = heights[at + columns], d = heights[at + columns + 1];
                    float slopeX = (b - a) * (1f - v) + (d - c) * v, slopeZ = (c - a) * (1f - u) + (d - b) * u, height = a * (1f - u) * (1f - v) + b * u * (1f - v) + c * (1f - u) * v + d * u * v;
                    wayX = wayX * inertia - slopeX * (1f - inertia);
                    wayZ = wayZ * inertia - slopeZ * (1f - inertia);
                    float length = Mathf.Sqrt(wayX * wayX + wayZ * wayZ);
                    if (length < 1e-6f) break;
                    x += wayX /= length;
                    z += wayZ /= length;
                    if (x < 3f || z < 3f || x >= columns - 4 || z >= rows - 4) break;
                    float fall = height - Sample(x, z);
                    float load = Mathf.Max(fall * speed * water * capacity, least * Step);
                    if (soil > load || fall < 0f)
                    {
                        float given = fall < 0f ? Mathf.Min(-fall, soil) : (soil - load) * leave;
                        soil -= given;
                        heights[at] += given * (1f - u) * (1f - v);
                        heights[at + 1] += given * u * (1f - v);
                        heights[at + columns] += given * (1f - u) * v;
                        heights[at + columns + 1] += given * u * v;
                    }
                    else
                    {
                        float taken = Mathf.Min((load - soil) * take, fall);
                        soil += taken;
                        // A wide bed: a narrow one would cut slits.
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            for (int dx = -2; dx <= 2; dx++) heights[at + dz * columns + dx] -= taken * Bed[(dz + 2) * 5 + dx + 2];
                        }
                    }
                    speed = Mathf.Sqrt(Mathf.Max(0f, speed * speed + fall * 25f));
                    water *= 1f - dryUp;
                }
            }

            float Sample(float px, float pz)
            {
                int i = (int)px, j = (int)pz, at = j * columns + i;
                return Mathf.Lerp(Mathf.Lerp(heights[at], heights[at + 1], px - i), Mathf.Lerp(heights[at + columns], heights[at + columns + 1], px - i), pz - j);
            }
        }

        // Shares of a round spot; together they make one.
        private static readonly float[] Bed =
        {
            0f, 0.02f, 0.04f, 0.02f, 0f, 0.02f, 0.07f, 0.09f, 0.07f, 0.02f, 0.04f, 0.09f, 0.04f, 0.09f, 0.04f, 0.02f, 0.07f, 0.09f, 0.07f, 0.02f, 0f, 0.02f, 0.04f, 0.02f, 0f,
        };

        /// <summary>Slopes steeper than rock can hold slide down.</summary>
        private void Settle(int times, float steepest)
        {
            float limit = steepest * Step;
            for (int time = 0; time < times; time++)
            {
                for (int j = 1; j < rows - 1; j++)
                {
                    for (int i = 1; i < columns - 1; i++)
                    {
                        int at = j * columns + i;
                        if (heights[at] < 0.2f) continue;
                        Slide(at, at + 1);
                        Slide(at, at - 1);
                        Slide(at, at + columns);
                        Slide(at, at - columns);
                    }
                }
            }

            void Slide(int from, int to)
            {
                float excess = heights[from] - heights[to] - limit;
                if (excess <= 0f) return;
                heights[from] -= excess * 0.25f;
                heights[to] += excess * 0.25f;
            }
        }
    }
}

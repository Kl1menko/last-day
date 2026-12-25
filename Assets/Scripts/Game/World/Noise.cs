using UnityEngine;

namespace Front.Game
{
    /// <summary>Repeatable value noise. Safe to call from worker threads.</summary>
    public static class Noise
    {
        public static float Hash(int x, int y, int seed = 0)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>One octave, 0..1. A period above zero makes it tile.</summary>
        public static float Value(float x, float y, int seed = 0, int period = 0)
        {
            int left = Mathf.FloorToInt(x), low = Mathf.FloorToInt(y);
            float u = x - left, v = y - low;
            u = u * u * (3f - 2f * u);
            v = v * v * (3f - 2f * v);
            float bottom = Mathf.Lerp(Corner(left, low, seed, period), Corner(left + 1, low, seed, period), u);
            float top = Mathf.Lerp(Corner(left, low + 1, seed, period), Corner(left + 1, low + 1, seed, period), u);
            return Mathf.Lerp(bottom, top, v);
        }

        public static float Fractal(float x, float y, int octaves, int seed = 0, int period = 0)
        {
            float sum = 0f, weight = 0f, amplitude = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(x, y, seed + i, period) * amplitude;
                weight += amplitude;
                amplitude *= 0.5f;
                x *= 2f;
                y *= 2f;
                period *= 2;
            }
            return sum / weight;
        }

        /// <summary>Sharp crests, 0..1.</summary>
        public static float Ridges(float x, float y, int octaves, int seed)
        {
            float sum = 0f, weight = 0f, amplitude = 1f;
            for (int i = 0; i < octaves; i++)
            {
                float crest = 1f - Mathf.Abs(Value(x, y, seed + i) * 2f - 1f);
                sum += crest * crest * amplitude;
                weight += amplitude;
                amplitude *= 0.5f;
                x = x * 2f + 3.7f;
                y = y * 2f + 1.9f;
            }
            return sum / weight;
        }

        private static float Corner(int x, int y, int seed, int period)
        {
            if (period > 0)
            {
                x = (x % period + period) % period;
                y = (y % period + period) % period;
            }
            return Hash(x, y, seed);
        }
    }
}

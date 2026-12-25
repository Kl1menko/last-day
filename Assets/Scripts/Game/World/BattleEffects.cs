using System;
using System.Collections.Generic;
using UnityEngine;

namespace Front.Game
{
    /// <summary>Smoke, fire, sparks and earth thrown up by the battle.</summary>
    public sealed class BattleEffects
    {
        private static readonly Color DarkSmoke = new Color(0.10f, 0.095f, 0.09f, 0.75f);
        private static readonly Color GreySmoke = new Color(0.42f, 0.41f, 0.40f, 0.5f);
        private static readonly Color Dust = new Color(0.52f, 0.44f, 0.33f, 0.35f);
        private static readonly Color Earth = new Color(0.20f, 0.15f, 0.10f, 1f);
        private static readonly Color Powder = new Color(0.47f, 0.40f, 0.32f, 0.85f);
        private static readonly Color Spray = new Color(0.50f, 0.57f, 0.60f, 0.4f);

        private readonly Material smokeMaterial;
        private readonly ParticleSystem smoke;
        private readonly ParticleSystem fire;
        private readonly ParticleSystem debris;
        private readonly ParticleSystem blast;
        private readonly ParticleSystem glow;

        public BattleEffects(Transform root, Material smokeMaterial, Material fireMaterial, Material blastMaterial)
        {
            this.smokeMaterial = smokeMaterial;
            smoke = Create("Smoke", root, smokeMaterial, 0.35f, 2.4f, -0.02f);
            fire = Create("Fire", root, fireMaterial, 0.5f, 1.5f, -0.05f);
            blast = Create("Blast", root, blastMaterial, 0.30f, 1.5f, -0.03f);
            var streams = blast.GetComponent<ParticleSystemRenderer>();
            streams.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
            });
            glow = Create("Glow", root, fireMaterial, 0.8f, 1.1f, 0f);
            glow.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            debris = Create("Debris", root, smokeMaterial, 1f, 0.7f, 0.55f);
        }

        /// <summary>Nothing may linger when another player takes the seat.</summary>
        public void Clear()
        {
            smoke.Clear();
            fire.Clear();
            debris.Clear();
            blast.Clear();
            glow.Clear();
        }

        public void Explosion(Vector3 at, float size, bool water)
        {
            if (water)
            {
                Burst(debris, 26, at, size * 0.15f, Vector3.up * 3.2f * size, 0.9f * size, 0.10f * size, 0.9f, Spray);
                Burst(smoke, 10, at, size * 0.25f, Vector3.up * 0.9f * size, 0.35f, 0.4f * size, 1.2f, Spray);
                return;
            }
            Burst(fire, 12, at + Vector3.up * 0.1f * size, size * 0.12f, Vector3.up * 0.9f * size, 0.7f * size, 0.36f * size, 0.4f, new Color(1f, 0.55f, 0.18f, 1f));
            Burst(fire, 1, at + Vector3.up * 0.15f * size, 0f, Vector3.zero, 0f, 0.9f * size, 0.14f, new Color(1f, 0.85f, 0.55f, 1f));
            Burst(smoke, 16, at + Vector3.up * 0.15f * size, size * 0.2f, Vector3.up * 0.8f * size, 0.3f * size, 0.42f * size, 2.4f, DarkSmoke);
            Burst(smoke, 14, at, size * 0.15f, Vector3.up * 0.12f, 0.9f * size, 0.3f * size, 1.6f, Dust);
            Burst(debris, 22, at, size * 0.08f, Vector3.up * 2.4f * size, 1.2f * size, 0.05f * size, 1f, Earth);
        }

        public void Muzzle(Vector3 at, Vector3 direction, float size)
        {
            Burst(fire, 5, at, 0.01f, direction * 1.6f * size, 0.15f, 0.16f * size, 0.13f, new Color(1f, 0.72f, 0.3f, 1f));
            Burst(smoke, 9, at, 0.02f, direction * 0.8f * size, 0.14f, 0.18f * size, 1.1f, GreySmoke);
        }

        /// <summary>A gun without a muzzle brake: one ball of fire in front of the barrel.</summary>
        public void TankShot(Vector3 at, Vector3 direction)
        {
            Burst(blast, 11, at + direction * 0.08f + Vector3.up * 0.03f, 0.03f, direction * 2.0f + Vector3.up * 0.25f, 0.35f, 0.30f, 0.65f, Powder);
            Burst(blast, 6, at + Vector3.up * 0.03f, 0.02f, direction * 0.7f + Vector3.up * 0.2f, 0.5f, 0.24f, 0.55f, Powder);
            Burst(smoke, 7, at + direction * 0.2f, 0.06f, direction * 0.9f, 0.2f, 0.24f, 1.5f, GreySmoke);
            Light(at + direction * 0.25f, 1.3f);
            GroundDust(at, direction, 0.6f);
        }

        /// <summary>
        /// A howitzer: the muzzle brake throws the fire to both sides and a little back, brown smoke hangs between the two balls,
        /// and the blast lifts the dust under the barrel.
        /// </summary>
        public void HowitzerShot(Vector3 at, Vector3 direction)
        {
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 jet = (side * sign - direction * 0.28f).normalized;
                Burst(blast, 13, at + jet * 0.10f, 0.05f, jet * 2.1f, 0.45f, 0.34f, 0.85f, Powder);
                Burst(blast, 6, at + jet * 0.04f, 0.03f, jet * 1.1f, 0.25f, 0.24f, 0.7f, Powder);
                Burst(smoke, 13, at + jet * 0.25f, 0.14f, jet * 0.9f + Vector3.up * 0.15f, 0.25f, 0.34f, 2.8f, new Color(0.40f, 0.35f, 0.29f, 0.62f));
                Light(at + jet * 0.35f, 1.7f);
            }
            Burst(blast, 6, at + direction * 0.04f, 0.02f, direction * 1.7f, 0.2f, 0.20f, 0.5f, Powder);
            Burst(smoke, 6, at, 0.05f, direction * 0.6f, 0.15f, 0.28f, 2.2f, GreySmoke);
            GroundDust(at, direction, 1f);
        }

        /// <summary>What still comes out of the barrel after a shot.</summary>
        public void Wisp(Vector3 at, Vector3 direction) => Burst(smoke, 1, at, 0.01f, direction * 0.22f + Vector3.up * 0.12f, 0.03f, 0.09f, 1.1f, GreySmoke);

        /// <summary>The fire lights the ground for a moment.</summary>
        private void Light(Vector3 at, float size) =>
            Burst(glow, 1, BoardView.OnSurface(at) + Vector3.up * 0.14f, 0f, Vector3.zero, 0f, size, 0.16f, new Color(0.35f, 0.17f, 0.05f, 0.10f));

        private void GroundDust(Vector3 at, Vector3 direction, float size)
        {
            Vector3 ground = BoardView.OnSurface(at) + Vector3.up * 0.05f;
            for (int i = 0; i < 18; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 20f, 0f) * Vector3.forward;
                Burst(smoke, 1, ground + way * 0.12f * size, 0.04f, way * 1.1f * size + Vector3.up * 0.06f, 0.05f, 0.26f * size, 1.7f, Dust);
            }
        }

        public void Trail(Vector3 at) => Burst(smoke, 1, at, 0.01f, Vector3.zero, 0.03f, 0.09f, 0.5f, GreySmoke);

        public void Wheels(Vector3 at) => Burst(smoke, 1, at + Vector3.up * 0.04f, 0.12f, Vector3.up * 0.12f, 0.1f, 0.17f, 0.9f, Dust);

        /// <summary>Smoke that keeps rising from a hit machine. It vanishes together with its owner.</summary>
        public ParticleSystem Column(Transform owner, bool heavy)
        {
            ParticleSystem column = Create(heavy ? "Fire smoke" : "Smoke", owner, smokeMaterial, 0.35f, 2.6f, 0f);
            ParticleSystem.MainModule main = column.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = heavy ? 3.4f : 2f;
            main.startSize = new ParticleSystem.MinMaxCurve(heavy ? 0.18f : 0.14f, heavy ? 0.27f : 0.21f);
            main.startColor = heavy ? new Color(0.07f, 0.065f, 0.06f, 0.62f) : new Color(0.13f, 0.125f, 0.12f, 0.6f);
            main.startSpeed = 0f;
            ParticleSystem.EmissionModule emission = column.emission;
            emission.enabled = true;
            emission.rateOverTime = heavy ? 8f : 6f;
            ParticleSystem.ShapeModule shape = column.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;
            ParticleSystem.VelocityOverLifetimeModule wind = column.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            wind.y = new ParticleSystem.MinMaxCurve(0.38f, 0.55f);
            wind.z = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
            column.Play();
            return column;
        }

        private static void Burst(ParticleSystem system, int count, Vector3 at, float spread, Vector3 speed, float scatter, float size, float life, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 random = UnityEngine.Random.insideUnitSphere;
                random.y = Mathf.Abs(random.y);
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = at + UnityEngine.Random.insideUnitSphere * spread,
                    velocity = speed * UnityEngine.Random.Range(0.35f, 1f) + random * scatter,
                    startSize = size * UnityEngine.Random.Range(0.7f, 1.25f),
                    startLifetime = life * UnityEngine.Random.Range(0.7f, 1.15f),
                    startColor = color,
                    rotation = UnityEngine.Random.Range(0f, 360f),
                }, 1);
            }
        }

        private static ParticleSystem Create(string name, Transform parent, Material material, float from, float to, float gravity)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            var system = item.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.gravityModifier = gravity;
            main.playOnAwake = true;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from, 0f, 3f), new Keyframe(1f, to, 0.4f, 0f)));
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            if (gravity < 0.1f)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.limit = 100f;
                drag.drag = 1.8f;
            }

            var renderer = item.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = 3f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }
    }
}

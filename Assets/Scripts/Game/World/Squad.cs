using UnityEngine;

namespace Front.Game
{
    /// <summary>Four soldiers of one infantry unit: they run, shoot and fall, each a little in his own way.</summary>
    public sealed class Squad
    {
        private const float Scale = 0.152f;
        /// <summary>Metres one turn of the running or walking movement covers.</summary>
        private const float RunStride = 2.15f;
        private const float RunSeconds = 17f / 24f;
        private const float MaxPace = 2.4f;
        private const float ShootingTime = 1.9f;
        private const float MuzzleHeight = 0.06f, MuzzleReach = 0.62f;

        private static readonly Vector2[] Places =
        {
            new Vector2(0f, 0.23f), new Vector2(-0.25f, 0.01f), new Vector2(0.24f, 0.03f), new Vector2(-0.03f, -0.25f),
        };
        // Seconds into the shooting movement when the rifle kicks, as in Tools/soldier_motion.py.
        private static readonly float[] Shots = { 10f / 24f, 13f / 24f, 16f / 24f, 34f / 24f, 37f / 24f, 40f / 24f, 43f / 24f };

        private sealed class Man
        {
            public Transform Body, Weapon;
            public Animation Moves;
            public string Current, Rest, Aim;
            public float Delay, Tempo;
            public int NextShot;
            public bool Down;
        }

        private readonly Man[] men = new Man[SoldierArt.SquadSize];
        private readonly BattleEffects effects;
        private float sinceShot = 100f, sinceStep = 100f, sinceHit = 100f;
        private Vector3 placedAt = Vector3.one * float.MaxValue;
        private Quaternion placedTo;
        private int fallen;

        public Squad(SoldierArt art, BattleEffects effects, Transform parent, int id)
        {
            this.effects = effects;
            var random = new System.Random(id * 7919);
            float Some(float from, float to) => from + (to - from) * (float)random.NextDouble();
            for (int i = 0; i < men.Length; i++)
            {
                GameObject body = art.Add(parent, id, i);
                var man = men[i] = new Man
                {
                    Body = body.transform,
                    Moves = body.GetComponent<Animation>(),
                    Weapon = Find(body.transform, "weapon"),
                    Delay = Some(0f, 0.22f),
                    Tempo = Some(0.92f, 1.08f),
                    NextShot = Shots.Length,
                };
                man.Body.localPosition = new Vector3(Places[i].x + Some(-0.02f, 0.02f), 0f, Places[i].y + Some(-0.02f, 0.02f));
                man.Body.localRotation = Quaternion.Euler(0f, Some(-14f, 14f), 0f);
                man.Body.localScale = Vector3.one * Scale * Some(0.97f, 1.04f);
                man.Rest = man.Moves["Idle"] != null ? "Idle" : "Pad";
                // Two stand while they shoot, one kneels, and a sniper lies down.
                man.Aim = man.Moves["Fire"] == null ? null : body.name.StartsWith("Sniper") ? "Prone" : i == 2 ? "Kneel" : "Fire";
                Play(man, man.Rest, 0f, Some(0f, 3f));
            }
        }

        /// <param name="lost">How many of the four lie on the ground.</param>
        /// <param name="atOnce">The board is only being shown, nobody falls right now.</param>
        public void Lose(int lost, bool atOnce)
        {
            fallen = lost;
            sinceHit = atOnce ? 100f : 0f;
            // The last in the row falls first, so the commander stays.
            for (int i = 0; i < men.Length; i++)
            {
                bool down = i >= men.Length - lost;
                if (men[i].Down && !down) Play(men[i], men[i].Rest, 0f, 0f);
                if (!down) men[i].Down = false;
            }
        }

        public void Fire()
        {
            sinceShot = 0f;
            foreach (Man man in men) man.NextShot = 0;
        }

        /// <param name="speed">How fast the squad goes over the board, in world units a second.</param>
        public void Tick(float speed, float deltaTime)
        {
            sinceShot += deltaTime;
            sinceHit += deltaTime;
            sinceStep = speed > 0.1f ? 0f : sinceStep + deltaTime;
            bool going = sinceStep < 0.1f;
            for (int i = 0; i < men.Length; i++)
            {
                Man man = men[i];
                if (i >= men.Length - fallen)
                {
                    if (!man.Down && sinceHit >= man.Delay)
                    {
                        man.Down = true;
                        Play(man, "Death", 0.12f, sinceHit > 50f ? 100f : 0f);
                    }
                    // After the unit was hidden the movement is gone, but he still lies there.
                    else if (man.Down && !man.Moves.isPlaying) Play(man, "Death", 0f, 100f);
                    continue;
                }
                bool shooting = man.Aim != null && sinceShot < ShootingTime && !going;
                string wanted = going ? "Run" : shooting ? man.Aim : man.Rest;
                if (man.Current != wanted || !man.Moves.isPlaying) Play(man, wanted, shooting ? 0.13f : 0.2f, man.Delay * 3f);
                if (going && speed > 0.1f) man.Moves["Run"].speed = Pace(man, speed);
                if (shooting) Flash(man);
            }
            Settle();
        }

        private static float Pace(Man man, float speed)
        {
            float metres = speed / Mathf.Max(man.Body.lossyScale.y, 0.001f);
            return Mathf.Clamp(metres / (RunStride / RunSeconds), 0.8f, MaxPace);
        }

        private void Flash(Man man)
        {
            if (man.NextShot >= Shots.Length || man.Weapon == null) return;
            // The movement starts at the first shot minus a moment to raise the rifle.
            if (sinceShot < Shots[man.NextShot] - 0.27f + man.Delay) return;
            man.NextShot++;
            Vector3 along = man.Body.forward;
            float metre = man.Body.lossyScale.y;
            effects.Muzzle(man.Weapon.position + (along * MuzzleReach + Vector3.up * MuzzleHeight) * metre, along, 0.16f);
        }

        /// <summary>Everyone stands on the land under his own feet.</summary>
        private void Settle()
        {
            Transform parent = men[0].Body.parent;
            if (parent.position == placedAt && parent.rotation == placedTo) return;
            placedAt = parent.position;
            placedTo = parent.rotation;
            foreach (Man man in men)
            {
                Vector3 at = man.Body.position;
                man.Body.position = BoardView.OnSurface(at);
            }
        }

        private static void Play(Man man, string clip, float fade, float time)
        {
            AnimationState state = man.Moves[clip];
            if (state == null) return;
            man.Current = clip;
            bool aiming = clip == man.Aim;
            state.speed = clip == "Death" ? 1.15f : aiming ? 1f : man.Tempo;
            state.time = aiming ? Mathf.Max(0f, 0.27f - man.Delay) : clip == "Death" ? Mathf.Min(time, state.length) : time % state.length;
            if (fade > 0f) man.Moves.CrossFade(clip, fade);
            else man.Moves.Play(clip);
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = Find(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}

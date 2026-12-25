using System;
using System.Collections.Generic;
using Front.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Front.Game
{
    public enum Cue
    {
        Click, Select, Order, Cancel, Error, Ready, Tick,
        Rifles, TankGun, Howitzer, Explosion, Splash, ShellFall, Rubble, Bird,
        HowitzerEcho, HowitzerBreech
    }

    /// <summary>
    /// All sounds of the game. Battle sounds are asked for only when the player sees their source,
    /// so that nothing hidden in the fog of war can be heard.
    /// </summary>
    public sealed class BattleSound : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public Cue Cue;
            public AudioClip[] Clips;
            [Range(0f, 1f)] public float Volume;
        }

        private const string MutedKey = "front.muted";
        private const float MasterVolume = 0.7f;
        private const int Voices = 14;
        private const float FarAway = 90f;
        /// <summary>Seconds per cell: the sound of a far shot comes a little later than its flash.</summary>
        private const float SoundLag = 0.011f;
        private const float MotionVolume = 0.42f;
        private const float WindVolume = 0.16f;
        private const float FinaleVolume = 0.35f;

        [SerializeField] private Entry[] entries;
        [SerializeField] private AudioClip tracks, steps, drone, wind, finale;

        private readonly Dictionary<Cue, Entry> cues = new Dictionary<Cue, Entry>();
        private readonly List<AudioSource> voices = new List<AudioSource>();
        private readonly List<WorldVoice> worldVoices = new List<WorldVoice>();
        private readonly Dictionary<UnitType, float> movedAt = new Dictionary<UnitType, float>();
        private AudioSource tracksLoop, stepsLoop, droneLoop, windLoop, music;
        private int nextVoice, nextWorldVoice;
        private float deafened, tuneVolume;
        private float nextBird;
        private Phase phase;
        private bool muted;

        private float loudness = 1f;

        /// <summary>How loud everything is, from 0 to 1. Chosen in the menu.</summary>
        public float Loudness
        {
            get => loudness;
            set
            {
                loudness = value;
                Muted = muted;
            }
        }

        /// <summary>How loud the music is, from 0 to 1. Chosen in the menu.</summary>
        public float MusicLevel { get; set; } = 1f;

        public bool Muted
        {
            get => muted;
            set
            {
                muted = value;
                AudioListener.volume = muted ? 0f : MasterVolume * loudness;
                PlayerPrefs.SetInt(MutedKey, muted ? 1 : 0);
            }
        }

        private void Awake()
        {
            foreach (Entry entry in entries) cues[entry.Cue] = entry;
            for (int i = 0; i < Voices; i++) voices.Add(NewSource(null, 1f));
            // Not under this object: the battle view clears its children for every new match.
            Transform space = new GameObject("Voices").transform;
            for (int i = 0; i < Voices; i++) worldVoices.Add(new WorldVoice(space));
            tracksLoop = NewSource(tracks, 0f);
            stepsLoop = NewSource(steps, 0f);
            droneLoop = NewSource(drone, 0f);
            windLoop = NewSource(wind, WindVolume);
            music = NewSource(null, 0f);
            Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            nextBird = Time.time + 6f;
        }

        public AudioClip ClipOf(Cue cue, out float volume)
        {
            bool known = cues.TryGetValue(cue, out Entry entry) && entry.Clips.Length > 0;
            volume = known ? entry.Volume : 0f;
            return known ? entry.Clips[0] : null;
        }

        /// <summary>Sounds of the interface.</summary>
        public void Play(Cue cue) => Play(cue, 1f, 1f, 0f);

        /// <summary>A sound in the space of the battlefield: heard from its side, quieter, duller and later from afar.</summary>
        public void Play(Cue cue, Vector3 at, float strength = 1f, float pitch = 1f) =>
            PlayInSpace(cue, at, strength, pitch * Random.Range(0.94f, 1.06f), 1f, 0f);

        /// <summary>The shot, the echo from all sides, and the barrel running back into place.</summary>
        public void PlayHowitzer(Vector3 at)
        {
            PlayInSpace(Cue.Howitzer, at, 1f, Random.Range(0.95f, 1.04f), 1f, 0f);
            PlayInSpace(Cue.HowitzerEcho, at, 1f, Random.Range(0.95f, 1.05f), 0.35f, 0.05f);
            PlayInSpace(Cue.HowitzerBreech, at, 1f, Random.Range(0.95f, 1.05f), 1f, 1.15f);
            deafened = 1f;
        }

        /// <summary>Called on every frame of a move. The sound fades by itself when the calls stop.</summary>
        public void Moving(UnitType type) => movedAt[type] = Time.time;

        public void Enter(Phase next)
        {
            if (next == phase) return;
            phase = next;
            // The battle itself goes without music, only its end has a short tune.
            if (phase == Phase.GameOver) StartMusic(finale);
        }

        private void Update()
        {
            Fade(tracksLoop, Moved(UnitType.Tank) || Moved(UnitType.Howitzer) || Moved(UnitType.CommandPost), MotionVolume);
            Fade(stepsLoop, Moved(UnitType.Infantry), MotionVolume);
            Fade(droneLoop, Moved(UnitType.Drone), MotionVolume * 0.5f);

            bool calm = phase == Phase.Planning || phase == Phase.Handover;
            float tune = phase == Phase.GameOver ? FinaleVolume : 0f;
            // After a heavy shot the ears need a moment to hear quiet things again.
            deafened = Mathf.MoveTowards(deafened, 0f, Time.deltaTime * 0.45f);
            float hearing = 1f - 0.75f * Mathf.SmoothStep(0f, 1f, deafened);
            tuneVolume = Mathf.MoveTowards(tuneVolume, tune, Time.unscaledDeltaTime * 0.5f);
            music.volume = tuneVolume * hearing * MusicLevel;
            windLoop.volume = WindVolume * hearing;

            if (calm && Time.time > nextBird)
            {
                nextBird = Time.time + Random.Range(9f, 24f);
                Play(Cue.Bird, Random.Range(0.4f, 1f), Random.Range(0.9f, 1.1f), Random.Range(-0.8f, 0.8f));
            }
        }

        private void StartMusic(AudioClip clip)
        {
            music.Stop();
            music.clip = clip;
            music.loop = false;
            tuneVolume = FinaleVolume;
            music.volume = tuneVolume * MusicLevel;
            music.Play();
        }

        private void Play(Cue cue, float strength, float pitch, float pan)
        {
            if (!cues.TryGetValue(cue, out Entry entry) || entry.Clips.Length == 0) return;
            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Count;
            voice.Stop();
            voice.clip = entry.Clips[Random.Range(0, entry.Clips.Length)];
            voice.volume = entry.Volume * strength;
            voice.pitch = pitch;
            voice.panStereo = pan;
            voice.Play();
        }

        /// <param name="direct">1 comes from one point, 0 from everywhere.</param>
        private void PlayInSpace(Cue cue, Vector3 at, float strength, float pitch, float direct, float delay)
        {
            if (!cues.TryGetValue(cue, out Entry entry) || entry.Clips.Length == 0) return;
            WorldVoice voice = worldVoices[nextWorldVoice];
            nextWorldVoice = (nextWorldVoice + 1) % worldVoices.Count;
            float distance = Vector3.Distance(Camera.main.transform.position, at);
            voice.Play(entry.Clips[Random.Range(0, entry.Clips.Length)], at, entry.Volume * strength, pitch, direct, distance, delay + distance * SoundLag);
        }

        private bool Moved(UnitType type) => movedAt.TryGetValue(type, out float when) && Time.time - when < 0.12f;

        private static void Fade(AudioSource source, bool on, float volume)
        {
            source.volume = Mathf.MoveTowards(source.volume, on ? volume : 0f, Time.deltaTime * (on ? 4f : 1.4f));
        }

        private AudioSource NewSource(AudioClip loop, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            if (loop == null) return source;
            source.clip = loop;
            source.loop = true;
            source.Play();
            return source;
        }

        /// <summary>One voice that stands on the board. Air takes the high tones of far sounds away.</summary>
        private sealed class WorldVoice
        {
            private readonly AudioSource source;
            private readonly AudioLowPassFilter air;

            public WorldVoice(Transform parent)
            {
                var item = new GameObject("Voice", typeof(AudioSource), typeof(AudioLowPassFilter));
                item.transform.SetParent(parent, false);
                source = item.GetComponent<AudioSource>();
                air = item.GetComponent<AudioLowPassFilter>();
                source.playOnAwake = false;
                source.dopplerLevel = 0f;
                source.spread = 12f;
                source.maxDistance = FarAway;
                source.rolloffMode = AudioRolloffMode.Custom;
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff,
                    new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(12f / FarAway, 1f), new Keyframe(38f / FarAway, 0.62f), new Keyframe(1f, 0.28f)));
            }

            public void Play(AudioClip clip, Vector3 at, float volume, float pitch, float direct, float distance, float delay)
            {
                source.Stop();
                source.transform.position = at;
                source.clip = clip;
                source.volume = volume;
                source.pitch = pitch;
                source.spatialBlend = direct;
                air.cutoffFrequency = Mathf.Lerp(20000f, 2600f, Mathf.Sqrt(Mathf.InverseLerp(14f, FarAway, distance)));
                source.PlayDelayed(delay);
            }
        }
    }
}

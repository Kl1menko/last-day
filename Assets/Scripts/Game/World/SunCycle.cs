using Front.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Front.Game
{
    /// <summary>
    /// Moves the sun from morning to evening over a match, so that shadows turn and change their length.
    /// Planning takes half of a turn's share of the day, the replay runs through the other half quickly.
    /// Also drives the lens flare of the sun.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SunCycle : MonoBehaviour
    {
        // The path is symmetric: at first the sun is ahead of one player, in the end ahead of the other.
        private const float FirstAzimuth = 35f;
        private const float LastAzimuth = 215f;
        private const float LowElevation = 15f;
        private const float HighElevation = 52f;
        private const float PlanningShare = 0.5f;
        private const float ReplaySeconds = 6f;

        private const float FlareDistance = 20f;
        private const float FrameEdge = 1.02f;
        private const float PlanningFlare = 0.55f;

        private static readonly Color LowSun = new Color(1f, 0.80f, 0.58f), HighSun = new Color(1f, 0.93f, 0.82f);
        private static readonly Color LowSky = new Color(0.56f, 0.57f, 0.66f), HighSky = new Color(0.43f, 0.51f, 0.63f);
        private static readonly Color LowSide = new Color(0.50f, 0.46f, 0.46f), HighSide = new Color(0.35f, 0.38f, 0.42f);
        private static readonly Color LowHaze = new Color(0.79f, 0.73f, 0.67f), HighHaze = new Color(0.70f, 0.75f, 0.79f);

        private static readonly Color LowTop = new Color(0.36f, 0.46f, 0.66f), HighTop = new Color(0.25f, 0.44f, 0.72f);
        private static readonly int SkyTop = Shader.PropertyToID("_FrontSkyTop"), SkyHaze = Shader.PropertyToID("_FrontSkyHaze");
        private const float FogDensity = 0.0030f;

        [SerializeField] private Light sun;
        [SerializeField] private LensFlareComponentSRP flare;

        private DuelGame game;
        private Phase phase;
        private float day;
        private float openSky;

        /// <summary>Zero in the morning of the first turn, one in the evening of the last.</summary>
        public float Day => day;

        private void Awake() => game = GetComponent<DuelGame>();

        private void LateUpdate()
        {
            if (game.State == null) return;
            float goal = Goal();
            if (game.Phase != phase)
            {
                phase = game.Phase;
                // Nobody sees the board while the seat changes hands, so the sun may jump there.
                if (phase == Phase.Handover) day = goal;
                if (phase == Phase.Replay) day = TurnStart(game.State.Turn - 1) + PlanningShare / Rules.TurnLimit;
            }
            day = Mathf.MoveTowards(day, goal, (1f - PlanningShare) / Rules.TurnLimit / ReplaySeconds * Time.deltaTime);
            Light(day);
            Flare();
        }

        private float Goal()
        {
            float start = TurnStart(game.State.Turn);
            if (game.Phase != Phase.Planning) return start;
            float spent = 1f - Mathf.Clamp01(game.SecondsLeft / game.PlanningSeconds);
            return Mathf.Min(1f, start + spent * PlanningShare / Rules.TurnLimit);
        }

        private static float TurnStart(int turn) => Mathf.Clamp01((turn - 1f) / Rules.TurnLimit);

        private void Light(float time)
        {
            float height = Mathf.Sin(time * Mathf.PI);
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(LowElevation, HighElevation, height), Mathf.Lerp(FirstAzimuth, LastAzimuth, time) + 180f, 0f);

            // Warm light only near the ends of the day.
            float high = Mathf.SmoothStep(0f, 1f, height * 1.4f);
            sun.color = Color.Lerp(LowSun, HighSun, high);
            RenderSettings.ambientSkyColor = Color.Lerp(LowSky, HighSky, high);
            RenderSettings.ambientEquatorColor = Color.Lerp(LowSide, HighSide, high);
            Color haze = Color.Lerp(LowHaze, HighHaze, high);
            RenderSettings.fogColor = haze;
            RenderSettings.fogDensity = FogDensity;
            Camera.main.backgroundColor = haze;
            Shader.SetGlobalColor(SkyTop, Color.Lerp(LowTop, HighTop, high).linear);
            Shader.SetGlobalColor(SkyHaze, haze.linear);
        }

        /// <summary>
        /// The camera looks down and seldom has the sun itself in the frame. Its light still falls on the lens from beyond
        /// the edge, so the flare then waits at the edge and fades as the camera turns away.
        /// </summary>
        private void Flare()
        {
            Camera camera = Camera.main;
            Transform eye = camera.transform;
            Vector3 toSun = -sun.transform.forward;
            Vector3 local = eye.InverseTransformDirection(toSun);
            float up = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f), right = up * camera.aspect;

            var frame = new Vector2(local.x / right, local.y / up);
            float reach = Mathf.Max(Mathf.Abs(frame.x), Mathf.Abs(frame.y));
            if (local.z * FrameEdge < reach) frame *= FrameEdge / Mathf.Max(reach, 0.001f);
            else frame /= local.z;
            flare.transform.position = eye.position + eye.rotation * new Vector3(frame.x * right, frame.y * up, 1f) * FlareDistance;

            openSky = Mathf.MoveTowards(openSky, OpenSky(eye.position, toSun), Time.unscaledDeltaTime * 3f);
            float facing = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, 115f, Vector3.Angle(eye.forward, toSun)));
            bool calm = game.Phase == Phase.Planning || game.Phase == Phase.Handover;
            flare.intensity = facing * openSky * (calm ? PlanningFlare : 1f);
        }

        /// <summary>Zero when a mountain hides the sun from the camera.</summary>
        private static float OpenSky(Vector3 from, Vector3 toSun)
        {
            if (Relief.Current == null) return 1f;
            float open = 1f;
            for (float distance = 1f; distance < 40f; distance += 1.5f)
            {
                Vector3 at = from + toSun * distance;
                open = Mathf.Min(open, (at.y - Relief.Current.Ground(at.x, at.z)) / (distance * 0.04f));
            }
            return Mathf.Clamp01(open);
        }
    }
}

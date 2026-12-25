using System;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>
    /// The tank made in Blender by Tools/make_tank.py: metres, facing +z, every part measured from the ground under the hull.
    /// Without it the game draws the simple tank from <see cref="UnitMeshes"/>.
    /// </summary>
    [Serializable]
    public sealed class TankArt : IUnitArt
    {
        /// <summary>Metres to cells. The tank is larger than life, so that it reads from above.</summary>
        public const float Scale = 0.105f;
        private static readonly Vector3 Ring = new Vector3(0f, 1.44f, -0.1f);
        private static readonly Vector3 MuzzleEnd = new Vector3(0f, 1.78f, 6.45f);

        [SerializeField] private Mesh hull, track, turret, gun;
        [SerializeField] private Material paint, trackMetal;

        private readonly Material[,,] looks = new Material[2, 2, 3];

        public bool IsReady => hull && track && turret && gun && paint && trackMetal;

        /// <summary>Where the turret turns, and the end of the gun seen from there.</summary>
        public static Vector3 Pivot => Ring * Scale;
        public static Vector3 Muzzle => (MuzzleEnd - Ring) * Scale;

        public Transform AddHull(Transform parent)
        {
            Transform body = ArtParts.Add("Body", hull, paint, parent, Vector3.zero, Scale);
            ArtParts.Add("Track", track, trackMetal, parent, Vector3.zero, Scale);
            return body;
        }

        public Transform AddTurret(Transform parent, out Transform barrel)
        {
            Transform pivot = ArtParts.Pivot("Turret", parent, Pivot);
            ArtParts.Add("Dome", turret, paint, pivot, -Pivot, Scale);
            barrel = ArtParts.Add("Gun", gun, paint, pivot, -Pivot, Scale);
            return pivot;
        }

        public Material Look(Renderer part, Side side, int wear)
        {
            int kind = part.name == "Track" ? 1 : 0;
            ref Material look = ref looks[kind, (int)side, wear];
            return look != null ? look : look = ArtParts.Look(kind == 1 ? trackMetal : paint, side, wear);
        }
    }
}

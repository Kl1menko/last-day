using System;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>
    /// The towed howitzer made in Blender by Tools/make_howitzer.py after the M777: metres, facing +z, every part measured from the ground.
    /// Without it the game draws the simple howitzer from <see cref="UnitMeshes"/>.
    /// </summary>
    [Serializable]
    public sealed class HowitzerArt : IUnitArt
    {
        private const float Scale = 0.1f;
        private static readonly Vector3 Trunnions = new Vector3(0f, 0.98f, -0.55f);
        private static readonly Vector3 MuzzleEnd = new Vector3(0f, 1.24f, 6.5f);

        [SerializeField] private Mesh carriage, cradle, barrel, ammo;
        [SerializeField] private Material paint;

        private readonly Material[,] looks = new Material[2, 3];

        public bool IsReady => carriage && cradle && barrel && ammo && paint;

        /// <summary>Where the gun is raised, and the end of the barrel seen from there.</summary>
        public static Vector3 Pivot => Trunnions * Scale;
        public static Vector3 Muzzle => (MuzzleEnd - Trunnions) * Scale;

        /// <param name="supplies">Shells and sandbags beside the gun: they are not there while it moves.</param>
        public Transform AddCarriage(Transform parent, out GameObject supplies)
        {
            supplies = ArtParts.Add("Ammo", ammo, paint, parent, Vector3.zero, Scale).gameObject;
            return ArtParts.Add("Body", carriage, paint, parent, Vector3.zero, Scale);
        }

        public Transform AddGun(Transform parent, out Transform tube)
        {
            Transform pivot = ArtParts.Pivot("Gun", parent, Pivot);
            ArtParts.Add("Cradle", cradle, paint, pivot, -Pivot, Scale);
            tube = ArtParts.Add("Barrel", barrel, paint, pivot, -Pivot, Scale);
            return pivot;
        }

        public Material Look(Renderer part, Side side, int wear)
        {
            ref Material look = ref looks[(int)side, wear];
            return look != null ? look : look = ArtParts.Look(paint, side, wear);
        }
    }
}

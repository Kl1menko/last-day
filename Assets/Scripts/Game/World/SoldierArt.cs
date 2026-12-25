using System;
using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>
    /// The eight soldiers made in Blender by Tools/make_soldiers.py: metres, facing +z, with their own movements.
    /// Without them the game draws the simple squad from <see cref="UnitMeshes"/>.
    /// </summary>
    [Serializable]
    public sealed class SoldierArt : IUnitArt
    {
        [Serializable]
        public sealed class Man
        {
            public GameObject model;
            public Material paint;
        }

        // In the order of the men: Rifleman, Commander, Gunner, Launcher, Sniper, Medic, DroneOperator, Stormtrooper.
        private static readonly int[][] Squads =
        {
            new[] { 1, 0, 2, 5 }, new[] { 7, 3, 0, 2 }, new[] { 1, 4, 0, 3 }, new[] { 7, 2, 5, 0 }, new[] { 1, 6, 0, 7 },
        };

        [SerializeField] private Man[] men;

        private Material[,,] looks;

        public bool IsReady => men != null && men.Length == 8 && Array.TrueForAll(men, m => m != null && m.model && m.paint);

        public static int SquadSize => Squads[0].Length;

        public GameObject Add(Transform parent, int squad, int place) =>
            UnityEngine.Object.Instantiate(men[Squads[squad % Squads.Length][place]].model, parent, false);

        public Material Look(Renderer part, Side side, int wear)
        {
            looks = looks ?? new Material[men.Length, 2, 3];
            Mesh mesh = ((SkinnedMeshRenderer)part).sharedMesh;
            int man = Array.FindIndex(men, m => mesh.name.StartsWith(m.model.name));
            ref Material look = ref looks[man, (int)side, wear];
            if (look != null) return look;
            look = ArtParts.Look(men[man].paint, side, wear);
            look.SetFloat("_Soot", wear == 2 ? 0.35f : 0f);
            return look;
        }
    }
}

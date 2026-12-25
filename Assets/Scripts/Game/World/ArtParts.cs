using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>A unit modelled in Blender, painted by the shader Front/Vehicle.</summary>
    public interface IUnitArt
    {
        /// <param name="wear">0 intact, 1 damaged, 2 destroyed.</param>
        Material Look(Renderer part, Side side, int wear);
    }

    /// <summary>What all units from Blender share.</summary>
    internal static class ArtParts
    {
        private static readonly Color Amber = new Color(0.90f, 0.52f, 0.06f);
        private static readonly Color Blue = new Color(0.10f, 0.42f, 0.90f);

        public static Transform Pivot(string name, Transform parent, Vector3 position)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = position;
            return pivot;
        }

        public static Transform Add(string name, Mesh mesh, Material material, Transform parent, Vector3 position, float scale)
        {
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = Vector3.one * scale;
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterial = material;
            return item.transform;
        }

        public static Material Look(Material paint, Side side, int wear)
        {
            var look = new Material(paint);
            look.SetColor("_TeamColor", side == Side.A ? Amber : Blue);
            look.SetFloat("_Soot", wear == 0 ? 0f : wear == 1 ? 0.45f : 0.95f);
            return look;
        }
    }
}

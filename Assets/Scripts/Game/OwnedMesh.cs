using UnityEngine;

namespace Front.Game
{
    /// <summary>Destroys the mesh together with its object. Marks come and go many times in a match.</summary>
    public sealed class OwnedMesh : MonoBehaviour
    {
        private void OnDestroy() => Destroy(GetComponent<MeshFilter>().sharedMesh);
    }
}

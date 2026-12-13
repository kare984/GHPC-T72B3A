using UnityEngine;

namespace B3AMod
{
    internal sealed class SkinPatchInstalled : MonoBehaviour
    {
        internal MeshCollider LowerFrontPlate;
        internal readonly System.Collections.Generic.List<MeshCollider> Turret = new System.Collections.Generic.List<MeshCollider>(5);
        internal bool HasTurret => Turret.Count == 5 && Turret.TrueForAll(c => c != null && c.enabled && c.sharedMesh != null);
    }

    internal sealed class ShellCensusHost : MonoBehaviour
    {
    }
}

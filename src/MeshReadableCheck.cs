using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Checks whether the meshes behind our colliders are CPU-readable. An AssetBundle mesh built with
    /// Read/Write disabled cannot produce CollisionMeshData, so Unity silently gives the piece no physical shape
    /// and every round passes through it. One line per broken mesh, plus a total.</summary>
    internal static class MeshReadableCheck
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            int total = 0, bad = 0;
            foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc == null || mc.sharedMesh == null)
                    continue;
                string n = mc.gameObject.name.ToLowerInvariant();
                if (!(n.Contains("ex_era") || n.Contains("composite_armor") || n.Contains("nbc_liner")))
                    continue;
                total++;
                if (!mc.sharedMesh.isReadable)
                {
                    bad++;
                    ModLog.Info("[MESHCHK] NOT READABLE " + mc.sharedMesh.name);
                }
            }

            ModLog.Info("[MESHCHK] pieces=" + total + " notReadable=" + bad + "  -> " + (bad == 0 ? "colliders can cook" : "colliders WILL be dropped by Unity"));
        }
    }
}

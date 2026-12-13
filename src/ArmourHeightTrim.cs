using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Applies a global height trim to our armour. Moving the holders is not enough: ArmorFollower rewrites
    /// transform.position every LateUpdate from posTarget + localOffset, so the offset has to go into that field.</summary>
    internal static class ArmourHeightTrim
    {
        internal const float DownY = -0.04f; // absolute trim, applied exactly once
        internal const float FwdZ = 0.01f; // forward shift, same rule
        static bool done; // Run() is called every frame: without this the trim accumulates
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            int holders = 0, followers = 0;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (!(t.name.StartsWith("B3A_ARMOUR") || t.name.StartsWith("B3A_ARMOR")))
                    continue;
                var p = t.localPosition;
                t.localPosition = new Vector3(p.x, p.y + DownY, p.z + FwdZ);
                holders++;
            }

            foreach (var f in vic.GetComponentsInChildren<ArmorFollower>(true))
            {
                if (f == null)
                    continue;
                f.localOffset = new Vector3(f.localOffset.x, f.localOffset.y + DownY, f.localOffset.z + FwdZ);
                followers++;
            }

            ModLog.Info("[TRIM] holders=" + holders + " followers=" + followers + " downY=" + DownY + " fwdZ=" + FwdZ);
        }
    }
}

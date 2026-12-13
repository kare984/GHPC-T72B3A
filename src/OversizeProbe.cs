using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Lists any of our armour colliders that are larger than the hull itself. A piece that was authored at
    /// 40 units/metre but built without the x2.5 compensation ends up 2.5x too big and stops rounds outside the tank.</summary>
    internal static class OversizeProbe
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            int flagged = 0, total = 0;
            foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc == null || mc.sharedMesh == null)
                    continue;
                string n = mc.gameObject.name.ToLowerInvariant();
                if (!(n.Contains("ex_era") || n.Contains("composite_armor") || n.Contains("nbc_liner") || n.StartsWith("b3a_")))
                    continue;
                total++;
                var s = mc.bounds.size;
                bool wide = s.x > 2.8f || s.z > 7.4f || s.y > 3.0f;
                if (!wide)
                    continue;
                flagged++;
                ModLog.Info("[WIDE] " + mc.gameObject.name + " center=" + Fmt(mc.bounds.center) + " size=" + Fmt(s));
            }

            ModLog.Info("[WIDE] total=" + total + " flagged=" + flagged);
        }

        static string Fmt(Vector3 v) => v.x.ToString("F2") + "/" + v.y.ToString("F2") + "/" + v.z.ToString("F2");
    }
}

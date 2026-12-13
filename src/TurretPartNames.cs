using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>One-shot dump of the meshes that carry the turret/gun/hatch geometry, so the armour matching can use their
    /// real runtime names instead of guessed ones.</summary>
    internal static class TurretPartNames
    {
        static bool done;
        static float start = -1f;
        static Vehicle pending;
        internal static void SetVehicle(Vehicle vic)
        {
            pending = vic;
            if (start < 0f)
                start = Time.time; // the mount pass runs many times: never reset the delay
        }

        internal static void Tick()
        {
            if (!DiagnosticsConfig.Enabled)
                return;
            if (done || pending == null)
                return;
            if (start < 0f)
                start = Time.time;
            if (Time.time - start < 8f)
                return;
            Dump(pending);
            done = true;
        }

        static void Dump(Vehicle vic)
        {
            int n = 0;
            foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null)
                    continue;
                string nm = mf.gameObject.name;
                string l = nm.ToLowerInvariant();
                if (!l.Contains("bone") && !l.Contains("hatch") && !l.Contains("gun"))
                    continue;
                ModLog.Info("[PNAME] MF " + nm + " parent=" + (mf.transform.parent != null ? mf.transform.parent.name : "-"));
                if (++n > 40)
                    break;
            }

            foreach (var smr in vic.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                    continue;
                string nm = smr.gameObject.name;
                string l = nm.ToLowerInvariant();
                if (!l.Contains("bone") && !l.Contains("hatch") && !l.Contains("gun"))
                    continue;
                ModLog.Info("[PNAME] SMR " + nm + " rootBone=" + (smr.rootBone != null ? smr.rootBone.name : "-"));
                if (++n > 60)
                    break;
            }

            ModLog.Info("[PNAME] total=" + n);
        }
    }
}

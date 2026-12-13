using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Prints the turret skin pieces in turret-local coordinates so their height can be compared with
    /// skin_turret_local_manifest.txt (up 0.08 … 1.49 m above the ring centre) instead of being judged by eye.
    ///
    /// [TSKIN] piece=<name> local=(x,y,z) upRange=<min..max so far>
    /// If local.y lands outside 0.08…1.49 the mount is wrong and the difference is the exact offset to apply.</summary>
    internal static class TurretSkinProbe
    {
        static bool done;
        static bool armed;
        static float next;
        internal static void Tick(Vehicle vic)
        {
            if (!armed)
            {
                armed = true;
                ModLog.Info("[PROBE] TurretSkinProbe armed vic=" + (vic != null));
            }

            if (done || vic == null || Time.time < next)
                return;
            next = Time.time + 3f;
            Transform holder = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name == "B3A_ARMOR_SKIN_TURRET")
                {
                    holder = t;
                    break;
                }
            }

            if (holder == null)
                return;
            Transform pivot = holder.parent;
            // SCRIPT 003 / B3A 506: the frozen pose is a VISUAL value, not a manifest value, so the log must say which one it is.
            // If somebody "aligns" it back to the authored position the source flips to ASSET and verify_hit reports FAIL.
            {
                Vector3 lp = holder.localPosition;
                bool visual = Mathf.Abs(lp.x + 2.27f) < 0.05f && Mathf.Abs(lp.y - 0.80f) < 0.05f && Mathf.Abs(lp.z - 8.754f) < 0.05f;
                ModLog.Info("[TSKIN] src=" + (visual ? "VISUAL" : "ASSET") + " holder.localPosition=" + lp.ToString("F3") + " frozen=(-2.270,0.800,8.754)");
            }

            int n = 0;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                Vector3 w = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
                Vector3 local = pivot != null ? pivot.InverseTransformPoint(w) : w;
                ModLog.Info("[TSKIN] " + mf.gameObject.name + " local=" + local.ToString("F2") + " worldMinusPivotY=" + (w.y - (pivot != null ? pivot.position.y : 0f)).ToString("F3") + " holderY=" + holder.position.y.ToString("F2") + " pivotY=" + (pivot != null ? pivot.position.y.ToString("F2") : "-"));
                lo = Mathf.Min(lo, local.y);
                hi = Mathf.Max(hi, local.y);
                if (++n >= 6)
                    break;
            }

            if (n > 0)
                ModLog.Info("[TSKIN] pieces=" + n + " upRange=" + lo.ToString("F2") + "…" + hi.ToString("F2") + " (manifest expects 0.08…1.49 above the ring centre)");
            done = true;
        }
    }
}

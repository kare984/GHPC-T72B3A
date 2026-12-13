using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>One-shot report that answers "is the ERA piece actually inside the holder we move?".
    ///
    /// For the holder created by EraArmourInstaller it prints the holder's world position, the first solid piece's world
    /// position, the piece expressed in holder space and in vehicle space, and the parent chain up to the holder. If the
    /// piece really is a child, moving the holder must move it; a holder-space offset that never changes proves otherwise.</summary>
    internal static class EraSlotCheck
    {
        static bool done;
        static bool armed;
        static float next;
        internal static void Tick(Vehicle vic)
        {
            if (done)
                return;
            if (!armed)
            {
                armed = true;
                ModLog.Info("[PROBE] EraSlotCheck armed vic=" + (vic != null));
            }

            if (vic == null || Time.time < next)
                return;
            next = Time.time + 3f;
            Transform holder = null;
            if (holder == null)
            {
                done = true;
                return;
            }

            MeshFilter first = null;
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                if (mf.gameObject.name.ToLowerInvariant().Contains("xray"))
                    continue;
                first = mf;
                break;
            }

            if (first == null)
            {
                ModLog.Info("[ERAPOS] holder has no solid piece yet");
                return;
            }

            Vector3 pieceWorld = first.transform.TransformPoint(first.sharedMesh.bounds.center);
            Vector3 inHolder = holder.InverseTransformPoint(pieceWorld);
            Vector3 inVic = vic.transform.InverseTransformPoint(pieceWorld);
            string chain = "";
            var t = first.transform;
            int guard = 0;
            while (t != null && guard++ < 12)
            {
                chain = t.name + (chain.Length == 0 ? "" : "/" + chain);
                if (t == holder)
                    break;
                t = t.parent;
            }

            ModLog.Info("[ERAPOS] holderWorld=" + holder.position.ToString("F2") + " holderScale=" + holder.lossyScale.x.ToString("F4") + " piece=" + first.gameObject.name);
            ModLog.Info("[ERAPOS] pieceWorld=" + pieceWorld.ToString("F2") + " inHolder=" + inHolder.ToString("F3") + " inVic=" + inVic.ToString("F3"));
            ModLog.Info("[ERAPOS] chain=" + chain + " reachesHolder=" + (t == holder));
            done = true;
        }
    }
}

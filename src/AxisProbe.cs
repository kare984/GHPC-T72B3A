using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class AxisProbe
    {
        static bool done;
        static bool armed;
        static float next;
        internal static void Tick(Vehicle vic)
        {
            if (!armed)
            {
                armed = true;
                ModLog.Info("[PROBE] AxisProbe armed vic=" + (vic != null));
            }

            if (done || vic == null || Time.time < next)
                return;
            next = Time.time + 3f;
            Transform glacis = FindHolder(vic.transform, "B3A_ARMOR_GLACIS");
            Transform rear = FindHolder(vic.transform, "B3A_ARMOR_REARBASE");
            if (glacis == null && rear == null)
                return;
            Vector3 fwd = vic.transform.forward;
            Vector3 right = vic.transform.right;
            Vector3 gc = glacis != null ? glacis.position : Vector3.zero;
            Vector3 rc = rear != null ? rear.position : Vector3.zero;
            Vector3 gd = gc - vic.transform.position;
            Vector3 rd = rc - vic.transform.position;
            ModLog.Info("[AXIS] forward=" + fwd.ToString("F2") + " right=" + right.ToString("F2") + " glacisWorld=" + gc.ToString("F2") + " rearWorld=" + rc.ToString("F2"));
            ModLog.Info("[AXIS] glacisDot=" + Vector3.Dot(gd, fwd).ToString("F2") + " rearDot=" + Vector3.Dot(rd, fwd).ToString("F2") + " (positive = that plate is toward the vehicle's own forward)");
            done = true;
        }

        static Transform FindHolder(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == name)
                    return t;
            return null;
        }
    }
}

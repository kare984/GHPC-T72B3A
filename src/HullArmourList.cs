using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>One-shot dump of every vanilla armour piece on the player vehicle: type, name, bone and
    /// world centre. Needed because the stock names differ from what we assumed in HullArmourShift.</summary>
    internal static class HullArmourList
    {
        static bool done;
        static string ArmourValue(Component c, string field)
        {
            var f = c.GetType().GetField(field);
            if (f == null)
                return "?";
            object v = f.GetValue(c);
            return v == null ? "?" : ((float)v).ToString("F0");
        }

        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            var list = new List<Component>();
            foreach (var a in Resources.FindObjectsOfTypeAll<UniformArmor>())
                if (a != null)
                    list.Add(a);
            foreach (var a in Resources.FindObjectsOfTypeAll<VariableArmor>())
                if (a != null)
                    list.Add(a);
            int n = 0;
            foreach (var a in list)
            {
                // the stock pieces are reparented to the scene root by LateFollow, so GetComponentInParent<Vehicle>() is null
                var lf = a.GetComponentInParent<GHPC.Utility.LateFollow>();
                if (lf == null || (lf.ParentUnit as Vehicle) != vic)
                    continue;
                var c = a.GetComponent<Collider>();
                var p = c != null ? c.bounds.center : a.transform.position;
                var lp = vic.transform.InverseTransformPoint(p);
                ModLog.Trace("[HULLLIST] " + a.GetType().Name + " name=" + a.gameObject.name + " ke=" + ArmourValue(a, "PrimarySabotRha") + " ce=" + ArmourValue(a, "PrimaryHeatRha") + " local=" + lp.x.ToString("F2") + "/" + lp.y.ToString("F2") + "/" + lp.z.ToString("F2"));
                n++;
            }

            ModLog.Trace("[HULLLIST] total=" + n);
        }
    }
}

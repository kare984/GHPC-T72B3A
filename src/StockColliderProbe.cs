using System.Reflection;
using HarmonyLib;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>The stock armour pieces are reparented to the scene root by LateFollow, so walking the vehicle's
    /// children never sees them. This walks every collider in the scene, keeps the ones owned by this vehicle and
    /// flags those that reach outside the hull envelope.</summary>
    internal static class StockColliderProbe
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            var lfType = AccessTools.TypeByName("GHPC.Utility.LateFollow");
            if (lfType == null)
            {
                ModLog.Info("[STOCK] LateFollow missing");
                return;
            }

            var parentProp = lfType.GetProperty("ParentUnit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var parentField = parentProp == null ? lfType.GetField("ParentUnit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (parentProp == null && parentField == null)
            {
                ModLog.Info("[STOCK] ParentUnit missing");
                return;
            }

            Vector3 c = vic.transform.position;
            const float halfW = 1.45f, halfL = 3.65f;
            int seen = 0, flagged = 0;
            foreach (var col in Resources.FindObjectsOfTypeAll<Collider>())
            {
                if (col == null)
                    continue;
                var lf = col.GetComponentInParent(lfType);
                if (lf == null)
                    continue;
                object unit = parentProp != null ? parentProp.GetValue(lf) : parentField.GetValue(lf);
                if (unit as Vehicle != vic)
                    continue;
                seen++;
                var b = col.bounds;
                float dx = Mathf.Abs(b.center.x - c.x) - halfW;
                float dz = Mathf.Abs(b.center.z - c.z) - halfL;
                if (dx < 0.30f && dz < 0.55f)
                    continue;
                flagged++;
                ModLog.Info("[STOCK] " + col.gameObject.name + " " + col.GetType().Name + " en=" + col.enabled + " center=" + Fmt(b.center) + " size=" + Fmt(b.size) + " beyondX=" + dx.ToString("F2") + " beyondZ=" + dz.ToString("F2") + " path=" + PathOf(col.transform, vic.transform));
            }

            ModLog.Info("[STOCK] seen=" + seen + " flagged=" + flagged);
        }

        static string PathOf(Transform t, Transform root)
        {
            string p = t.name;
            var cur = t.parent;
            int g = 0;
            while (cur != null && cur != root && g++ < 10)
            {
                p = cur.name + "/" + p;
                cur = cur.parent;
            }

            return p;
        }

        static string Fmt(Vector3 v) => v.x.ToString("F2") + "/" + v.y.ToString("F2") + "/" + v.z.ToString("F2");
    }
}

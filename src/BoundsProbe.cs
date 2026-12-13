using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Compares the group's bounding collider with the union bounds of our own pieces. If our pieces sit
    /// outside the bounding box the group never enters the Enabled state near them, so the fine raycast is skipped.</summary>
    internal static class BoundsProbe
    {
        static bool done;
        internal static void Run(GameObject root)
        {
            if (done || root == null)
                return;
            done = true;
            var t = AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            if (t == null)
            {
                ModLog.Info("[BOUNDS] group type missing");
                return;
            }

            Component group = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(t))
            {
                var c = o as Component;
                if (c == null || c.transform.root != root.transform.root)
                    continue;
                group = c;
                break;
            }

            if (group == null)
            {
                ModLog.Info("[BOUNDS] no group");
                return;
            }

            var f = t.GetField("boundingCollider", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var bc = f != null ? f.GetValue(group) as Collider : null;
            if (bc != null)
            {
                var b = bc.bounds;
                ModLog.Info("[BOUNDS] group bounding center=" + b.center.x.ToString("F2") + "/" + b.center.y.ToString("F2") + "/" + b.center.z.ToString("F2") + " size=" + b.size.x.ToString("F2") + "/" + b.size.y.ToString("F2") + "/" + b.size.z.ToString("F2") + " en=" + bc.enabled + " layer=" + bc.gameObject.layer);
            }
            else
                ModLog.Info("[BOUNDS] boundingCollider null");
            bool has = false;
            Bounds u = new Bounds();
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc == null)
                    continue;
                string n = mc.gameObject.name.ToLowerInvariant();
                if (!(n.Contains("ex_era") || n.Contains("composite_armor")))
                    continue;
                if (!has)
                {
                    u = mc.bounds;
                    has = true;
                }
                else
                    u.Encapsulate(mc.bounds);
            }

            if (has)
                ModLog.Info("[BOUNDS] ours center=" + u.center.x.ToString("F2") + "/" + u.center.y.ToString("F2") + "/" + u.center.z.ToString("F2") + " size=" + u.size.x.ToString("F2") + "/" + u.size.y.ToString("F2") + "/" + u.size.z.ToString("F2"));
        }
    }
}

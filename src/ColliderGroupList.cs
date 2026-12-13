using System.Reflection;
using HarmonyLib;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Prints every RaycastColliderGroup under the vehicle together with its full path, so our pieces
    /// can be parented into a group the round raycast actually queries.</summary>
    internal static class ColliderGroupList
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            var t = AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            if (t == null)
            {
                ModLog.Info("[CGROUPS] type not found");
                return;
            }

            int n = 0;
            foreach (var o in Resources.FindObjectsOfTypeAll(t))
            {
                var c = o as Component;
                if (c == null)
                    continue;
                if (c.GetComponentInParent<Vehicle>(true) != vic && c.transform.root != vic.transform)
                    continue;
                ModLog.Info("[CGROUPS] " + PathOf(c.transform, vic.transform) + " children=" + c.transform.childCount);
                n++;
            }

            ModLog.Info("[CGROUPS] total=" + n);
        }

        static string PathOf(Transform t, Transform root)
        {
            string p = t.name;
            var cur = t.parent;
            while (cur != null && cur != root)
            {
                p = cur.name + "/" + p;
                cur = cur.parent;
            }

            return p;
        }
    }
}

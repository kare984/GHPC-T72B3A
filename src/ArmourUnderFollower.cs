using System.Reflection;
using HarmonyLib;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Stock armour lives under a LateFollow follower (moved to the scene root), which is why its
    /// non-convex colliders are legal. Our holders were siblings of the vehicle root instead. This reparents
    /// them under the vehicle's existing follower so they inherit the same transform chain.</summary>
    internal static class ArmourUnderFollower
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
                ModLog.Info("[FOLLOW2] type missing");
                return;
            }

            var parentField = lfType.GetField("ParentUnit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Transform follower = null;
            foreach (var c in Resources.FindObjectsOfTypeAll(lfType))
            {
                var comp = c as Component;
                if (comp == null)
                    continue;
                if (parentField == null)
                    continue;
                var unit = parentField.GetValue(comp) as Vehicle;
                if (unit != vic)
                    continue;
                if (comp.transform.childCount == 0)
                    continue; // prefer one that already carries children
                follower = comp.transform;
                break;
            }

            if (follower == null)
            {
                ModLog.Info("[FOLLOW2] no follower for this vehicle");
                return;
            }

            int moved = 0;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.parent != vic.transform)
                    continue;
                if (!(t.name.StartsWith("B3A_ARMOR") || t.name.StartsWith("B3A_ARMOUR")))
                    continue;
                t.SetParent(follower, true);
                moved++;
            }

            ModLog.Info("[FOLLOW2] moved=" + moved + " under=" + follower.name);
        }
    }
}

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class ArmourRegister
    {
        static bool done;
        static float nextTry;
        static int registered;
        internal static void Tick(Vehicle vic)
        {
            if (vic == null)
                return;
            if (done && registered > 0)
                return;
            if (Time.time < nextTry)
                return;
            nextTry = Time.time + 2f;
            var grpType = AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            if (grpType == null)
            {
                ModLog.Info("[REG] group type missing");
                return;
            }

            var listField = grpType.GetField("childColliders", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (listField == null)
            {
                ModLog.Info("[REG] childColliders field missing");
                return;
            }

            // collect our colliders
            var ours = new List<Collider>();
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || t.gameObject == null)
                    continue;
                if (!t.name.StartsWith("B3A_ARMOR"))
                    continue;
                foreach (var c in t.GetComponentsInChildren<Collider>(true))
                    if (c != null && !ours.Contains(c))
                        ours.Add(c);
            }

            if (ours.Count == 0)
                return;
            // find the group that belongs to this vehicle
            int added = 0, groups = 0;
            foreach (var o in Resources.FindObjectsOfTypeAll(grpType))
            {
                var g = o as Component;
                if (g == null)
                    continue;
                bool mine = g.gameObject == vic.gameObject || g.transform.IsChildOf(vic.transform);
                if (!mine)
                    continue;
                groups++;
                var list = listField.GetValue(g) as List<Collider>;
                if (list == null)
                {
                    list = new List<Collider>();
                    listField.SetValue(g, list);
                }

                foreach (var c in ours)
                {
                    if (c == null || list.Contains(c))
                        continue;
                    list.Add(c);
                    added++;
                }

                ModLog.Info("[REG] group=" + g.gameObject.name + " listN=" + list.Count + " added=" + added);
            }

            if (groups == 0)
                ModLog.Info("[REG] no group found on vehicle, ours=" + ours.Count);
            else
            {
                registered = added;
                if (added > 0)
                    done = true;
            }
        }
    }
}

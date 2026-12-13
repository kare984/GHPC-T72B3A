using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Reads the real state of the vehicle's RaycastColliderGroup and of one of our colliders: the group
    /// state, whether the list contains the collider, and whether that collider is actually enabled. Stock pieces
    /// only work because the group enables its children for four frames after the broad phase hits.</summary>
    internal static class GroupStateProbe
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
                ModLog.Info("[GROUP] type missing");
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
                ModLog.Info("[GROUP] no group");
                return;
            }

            var stateProp = t.GetProperty("currentState", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var stateFld = t.GetField("currentState", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            object state = stateProp != null ? stateProp.GetValue(group) : (stateFld != null ? stateFld.GetValue(group) : null);
            var listFld = t.GetField("childColliders", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var list = listFld != null ? listFld.GetValue(group) as List<Collider> : null;
            MeshCollider ours = null;
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc == null)
                    continue;
                if (mc.gameObject.name.ToLowerInvariant().Contains("ex_era"))
                {
                    ours = mc;
                    break;
                }
            }

            ModLog.Info("[GROUP] state=" + (state != null ? state.ToString() : "?") + " n=" + (list != null ? list.Count : -1) + " contains=" + (list != null && ours != null && list.Contains(ours)) + " colEnabled=" + (ours != null && ours.enabled) + " goActive=" + (ours != null && ours.gameObject.activeInHierarchy) + " trigger=" + (ours != null && ours.isTrigger) + " name=" + (ours != null ? ours.gameObject.name : "none"));
        }
    }
}

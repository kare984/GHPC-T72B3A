using System;
using System.Collections.Generic;
using GHPC.Utility;
using UnityEngine;

namespace B3AMod
{
    // Like T90A/M ArmorRoot: follow the vehicle's explicit links to detached collider trees.
    internal static class VehicleArmourScope
    {
        internal static HashSet<Transform> Roots(GameObject vehicle)
        {
            var roots = new HashSet<Transform>();
            if (vehicle == null)
                return roots;
            roots.Add(vehicle.transform);
            foreach (var target in vehicle.GetComponentsInChildren<LateFollowTarget>(true))
                foreach (var follower in target.LateFollowers)
                    if (follower != null)
                        roots.Add(follower.transform);
            return roots;
        }

        internal static List<Component> Components(GameObject vehicle, Type type)
        {
            var result = new List<Component>();
            var seen = new HashSet<Component>();
            foreach (var root in Roots(vehicle))
                foreach (var c in root.GetComponentsInChildren(type, true))
                    if (c != null && seen.Add(c))
                        result.Add(c);
            return result;
        }

        internal static List<MeshCollider> Colliders(GameObject vehicle)
        {
            var result = new List<MeshCollider>();
            foreach (var c in Components(vehicle, typeof(MeshCollider)))
                result.Add((MeshCollider)c);
            return result;
        }
    }
}

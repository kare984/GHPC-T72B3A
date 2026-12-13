using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Registers our own armour colliders into the vehicle's RaycastColliderGroup, otherwise the round
    /// raycast never tests them (the group is built once in Awake and only lists its own children).</summary>
    internal static class GroupRegister
    {
        static readonly Dictionary<GameObject, float> nextScan = new Dictionary<GameObject, float>();
        static FieldInfo _childColliders;
        static System.Type _rcgType;
        static void Probe()
        {
            if (_rcgType != null && _childColliders != null)
                return;
            _rcgType = AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            if (_rcgType != null)
                _childColliders = _rcgType.GetField("childColliders", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        }

        internal static int CountInGroup(GameObject root)
        {
            if (root == null)
                return -1;
            Probe();
            if (_rcgType == null || _childColliders == null)
                return -1;
            object group = null;
            foreach (var o in VehicleArmourScope.Components(root, _rcgType))
            {
                var c = o as Component;
                if (c == null)
                    continue;
                group = c;
                break;
            }

            if (group == null)
                return -1;
            if (!(_childColliders.GetValue(group)is List<Collider> list))
                return -1;
            int n = 0;
            foreach (var mc in VehicleArmourScope.Colliders(root))
                if (mc != null && list.Contains(mc))
                    n++;
            return n;
        }

        // A completed kit swap changes membership even during the normal scan cooldown.
        internal static void Refresh(GameObject root)
        {
            nextScan.Remove(root);
            Run(root);
        }

        internal static void Run(GameObject root)
        {
            if (root == null)
                return;
            if (nextScan.TryGetValue(root, out var scanAt) && Time.time < scanAt)
                return;
            nextScan[root] = Time.time + 1f;
            Probe();
            if (_rcgType == null || _childColliders == null)
            {
                ModLog.Info("[GROUPREG] group type missing");
                return;
            }

            object group = null;
            foreach (var o in VehicleArmourScope.Components(root, _rcgType))
            {
                var c = o as Component;
                if (c == null)
                    continue;
                group = c;
                break;
            }

            if (group == null)
            {
                ModLog.Info("[GROUPREG] no group found");
                return;
            }

            if (!(_childColliders.GetValue(group)is List<Collider> list))
            {
                ModLog.Info("[GROUPREG] list missing");
                return;
            }

            int added = 0;
            var candidates = VehicleArmourScope.Colliders(root);
            // A group rebuild may repeat references already inserted during conversion.
            // Compare actual component identities, never shared meshes or display names.
            var registered = new HashSet<Collider>();
            list.RemoveAll(c => c != null && !registered.Add(c) && c.TryGetComponent<B3AArmourMarker>(out _));
            foreach (var mc in candidates)
            {
                if (mc == null || mc.TryGetComponent<RetiredStockArmor>(out _))
                    continue;
                string n = mc.gameObject.name.ToLowerInvariant();
                bool named = n.StartsWith("b3a_") || n.Contains("ex_era") || n.Contains("composite_armor") || n.Contains("nbc_liner");
                bool armoured = mc.GetComponent<GHPC.UniformArmor>() != null || mc.GetComponent<GHPC.VariableArmor>() != null;
                if (!named && !armoured)
                    continue;
                if (!registered.Add(mc))
                    continue;
                list.Add(mc);
                added++;
            }

            if (!ModLog.Verbose || added == 0)
                return;
            // Break down newly checked group membership for verbose diagnostics.
            var byHolder = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var c in candidates)
            {
                if (c == null || !registered.Contains(c))
                    continue;
                Transform t = c.transform;
                string holder = t.parent != null ? t.parent.name : t.name;
                if (!byHolder.ContainsKey(holder))
                    byHolder[holder] = 0;
                byHolder[holder]++;
            }

            var sb = new System.Text.StringBuilder();
            foreach (var kv in byHolder)
                sb.Append(kv.Key).Append("=").Append(kv.Value).Append(" ");
            if (added > 0)
                ModLog.Info("[GROUPREG] added=" + added + " total=" + list.Count + " group=" + ((Component)group).gameObject.name + " | " + sb.ToString());
        }
    }
}

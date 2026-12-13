using System.Reflection;
using HarmonyLib;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Unity refuses a non-convex MeshCollider anywhere below a non-kinematic Rigidbody, so our runtime
    /// pieces were rejected outright. The stock T-90A approach is to keep such pieces outside the rigidbody and let
    /// LateFollow move them: this detaches our holders to the scene root and drives them from the vehicle.</summary>
    internal static class ArmourFollow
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
                ModLog.Info("[FOLLOW] LateFollow type missing");
                return;
            }

            var parentField = lfType.GetField("ParentUnit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var posField = lfType.GetField("_localPosShift", BindingFlags.Instance | BindingFlags.NonPublic) ?? lfType.GetField("localPosShift", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var rotField = lfType.GetField("_localRotShift", BindingFlags.Instance | BindingFlags.NonPublic) ?? lfType.GetField("localRotShift", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            int moved = 0;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.parent != vic.transform)
                    continue;
                if (!(t.name.StartsWith("B3A_ARMOR") || t.name.StartsWith("B3A_ARMOUR")))
                    continue;
                Vector3 localPos = t.localPosition;
                Quaternion localRot = t.localRotation;
                t.SetParent(null, true); // leave the rigidbody hierarchy
                var lf = t.gameObject.AddComponent(lfType);
                if (parentField != null)
                    parentField.SetValue(lf, vic);
                if (posField != null)
                    posField.SetValue(lf, localPos);
                if (rotField != null)
                    rotField.SetValue(lf, localRot);
                moved++;
            }

            ModLog.Info("[FOLLOW] detached=" + moved);
            // after detaching, check whether our colliders survived in the group list
            var grpType = AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            if (grpType == null)
                return;
            var listField = grpType.GetField("childColliders", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var stateField = grpType.GetField("currentState", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            foreach (var o in Resources.FindObjectsOfTypeAll(grpType))
            {
                var g = o as Component;
                if (g == null)
                    continue;
                var list = listField != null ? listField.GetValue(g) as System.Collections.Generic.List<Collider> : null;
                int inList = 0, enabledCount = 0, named = 0, markedInList = 0;
                if (list != null)
                {
                    foreach (var c in list)
                    {
                        if (c == null)
                            continue;
                        string n = c.gameObject.name.ToLowerInvariant();
                        bool isMarked = c.GetComponent<B3AArmourMarker>() != null;
                        if (isMarked)
                        {
                            markedInList++;
                            inList++;
                            if (c.enabled)
                                enabledCount++;
                        }

                        if (n.Contains("ex_era") || n.Contains("composite_armor"))
                            named++;
                    }
                }

                int markedTotal = 0;
                foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
                    if (mc != null && mc.GetComponent<B3AArmourMarker>() != null)
                        markedTotal++;
                ModLog.Info("[FOLLOW] group state=" + (stateField != null ? stateField.GetValue(g) : "?") + " listN=" + (list != null ? list.Count : -1) + " markedTotal=" + markedTotal + " markedInList=" + markedInList + " markedEnabled=" + enabledCount + " (nameTally=" + named + ")");
                foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (mc == null || mc.GetComponent<B3AArmourMarker>() == null)
                        continue;
                    bool readable = mc.sharedMesh != null && mc.sharedMesh.isReadable;
                    bool inGroup = list != null && list.Contains(mc);
                    bool trigger = mc.isTrigger;
                    bool layerOk = mc.gameObject.layer == 8;
                    bool en = mc.enabled;
                    string verdict = !readable ? "NONREADABLE" : !inGroup ? "NOT_IN_GROUP" : trigger ? "TRIGGER" : !layerOk ? "WRONG_LAYER" : !en ? "DISABLED" : "VISIBLE";
                    Vector3 raw = mc.sharedMesh != null ? mc.sharedMesh.bounds.size : Vector3.zero;
                    Vector3 sc = Vector3.Scale(raw, mc.transform.lossyScale);
                    ModLog.Trace("[VIS] " + mc.gameObject.name + " readable=" + (readable ? 1 : 0) + " inGroup=" + (inGroup ? 1 : 0) + " trigger=" + (trigger ? 1 : 0) + " layer=" + mc.gameObject.layer + " enabled=" + (en ? 1 : 0) + " raw=" + raw.x.ToString("0.00") + "/" + raw.y.ToString("0.00") + "/" + raw.z.ToString("0.00") + " scaled=" + sc.x.ToString("0.000") + "/" + sc.y.ToString("0.000") + "/" + sc.z.ToString("0.000") + " lossy=" + mc.transform.lossyScale.x.ToString("0.000") + " -> " + verdict);
                }

                break;
            }
        }
    }
}

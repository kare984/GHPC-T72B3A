using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(300)]
    internal class HullCompositeNudge : MonoBehaviour
    {
        public Transform modelFrame;
        public Vector3 offsetMetres = new Vector3(0.352f, 0.046f, 0.102f);
        void LateUpdate()
        {
            var targets = new HashSet<Transform>();
            foreach (var entry in XrayAuditRegistry.ForVehicle(GetComponent<GHPC.Vehicle.Vehicle>()))
            {
                var t = entry.Renderer.transform;
                if (entry.Role != "composite" || t == null)
                    continue;
                if (!t.name.ToLowerInvariant().Contains("composite_armor_hull"))
                    continue;
                targets.Add(t);
            }

            if (modelFrame != null)
            {
                var holders = new HashSet<Transform>();
                foreach (var t in targets)
                {
                    var old = t.GetComponentInParent<ArmorFollower>();
                    if (old != null)
                        holders.Add(old.transform);
                }

                foreach (var holder in holders)
                {
                    holder.GetComponent<ArmorFollower>().enabled = false;
                    var follow = holder.GetComponent<HullCompositeFrameLock>() ?? holder.gameObject.AddComponent<HullCompositeFrameLock>();
                    follow.Frame = modelFrame;
                    follow.Apply();
                }

                ModLog.Info("[HULLBAKE] referenceHullFrame=1 legacyWorldOffsetSkipped=1 holders=" + holders.Count + " pieces=" + targets.Count);
                enabled = false;
                return;
            }

            foreach (var t in targets)
                if (t != null)
                    t.position += offsetMetres;
            ModLog.Info("[HULLBAKE] applied offset fwd=" + offsetMetres.x.ToString("0.000") + " up=" + offsetMetres.y.ToString("0.000") + " lat=" + offsetMetres.z.ToString("0.000") + " to " + targets.Count + " pieces");
            enabled = false; // no input, no per-frame work - the position is frozen
        }
    }
}

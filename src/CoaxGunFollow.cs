using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Coaxial MG: bolted to the breech (rides with the gun), with its own elevation limit so it cannot clip
    /// the turret roof.
    ///
    ///  1. the coax is re-parented under the gun trunnion, so it inherits the gun's motion;
    ///  2. the limit correction is applied on a SMALL PIVOT AT THE COAX'S OWN MOUNT (rear of its bounds),
    ///     never on the coax object origin - that origin is (0,0,0) in this rig, so rotating it directly
    ///     sent the gun orbiting the turret centre (the "sliding sideways" bug).
    /// </summary>
    public class CoaxGunFollow : MonoBehaviour
    {
        public Transform turret;
        public Transform gameGun;
        public string coaxBoneName = "bone_mg_gun_twin";
        public string trunnionName = "GunTrunnion";
        public float coaxMinDeg = -6f;
        public float coaxMaxDeg = 10f;
        private Transform coaxPivot;
        private Quaternion restLocalRot;
        private bool ready;
        private float lastWarn, lastLog;
        private void LateUpdate()
        {
            if (turret == null)
                return;
            if (!ready)
            {
                Transform trunnion = null, bone = null;
                foreach (var t in turret.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    if (trunnion == null && t.name == trunnionName)
                        trunnion = t;
                    if (bone == null && t.name.ToLowerInvariant() == coaxBoneName.ToLowerInvariant())
                        bone = t;
                }

                if (trunnion == null || bone == null)
                {
                    if (Time.time > lastWarn + 5f)
                    {
                        lastWarn = Time.time;
                        ModLog.Trace("[Coax] waiting trunnion=" + (trunnion != null) + " bone=" + (bone != null));
                    }

                    return;
                }

                bone.SetParent(trunnion, true); // ride with the gun first
                bool first = true;
                Bounds local = new Bounds();
                foreach (var r in bone.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    var wb = r.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 c = new Vector3((i & 1) == 0 ? wb.min.x : wb.max.x, (i & 2) == 0 ? wb.min.y : wb.max.y, (i & 4) == 0 ? wb.min.z : wb.max.z);
                        Vector3 lp = trunnion.InverseTransformPoint(c);
                        if (first)
                        {
                            local = new Bounds(lp, Vector3.zero);
                            first = false;
                        }
                        else
                            local.Encapsulate(lp);
                    }
                }

                Vector3 mountLocal = first ? Vector3.zero : new Vector3(local.center.x, local.center.y, local.min.z);
                var go = new GameObject("CoaxMount");
                coaxPivot = go.transform;
                coaxPivot.SetParent(trunnion, false);
                coaxPivot.localPosition = mountLocal;
                coaxPivot.localRotation = Quaternion.identity;
                bone.SetParent(coaxPivot, true);
                restLocalRot = coaxPivot.localRotation;
                ready = true;
                ModLog.Trace("[Coax] mount=" + mountLocal.ToString("F2") + " limits=[" + coaxMinDeg + "," + coaxMaxDeg + "]");
            }

            if (gameGun == null)
                return;
            Vector3 gf = gameGun.forward;
            float gunElev = Mathf.Asin(Mathf.Clamp(gf.y, -1f, 1f)) * Mathf.Rad2Deg;
            float allowed = Mathf.Clamp(gunElev, coaxMinDeg, coaxMaxDeg);
            float delta = allowed - gunElev;
            Vector3 axis = coaxPivot.parent != null ? coaxPivot.parent.InverseTransformDirection(turret.right) : Vector3.right;
            coaxPivot.localRotation = restLocalRot * Quaternion.AngleAxis(-delta, axis);
            if (Time.time > lastLog + 3f)
            {
                lastLog = Time.time;
            }
        }
    }
}

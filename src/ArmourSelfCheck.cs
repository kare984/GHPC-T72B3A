using GHPC.Vehicle;
using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    internal static class ArmourSelfCheck
    {
        static Vehicle vic;
        static bool done;
        static float start = -1f;
        internal static void Arm(Vehicle vehicle)
        {
            vic = vehicle;
            if (start < 0f)
                start = Time.time;
        }

        internal static void Tick()
        {
            if (!DiagnosticsConfig.Enabled)
                return;
            if (done || vic == null)
                return;
            if (start < 0f)
                start = Time.time;
            if (Time.time - start < 5f)
                return;
            done = true;
            Transform hull = null;
            // bounds of the VISIBLE turret meshes (bone_turret subtree) for a yaw-invariant reference
            Bounds? modelTurretBounds = null;
            string modelTurretName = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                string tn = t == null ? "" : t.name.ToLowerInvariant();
                bool isStockTurret = tn == "bone_turret";
                bool isSwapTurret = tn.Contains("b3a") && tn.Contains("turret") && tn.Contains("swap");
                if (!isStockTurret && !isSwapTurret)
                    continue;
                Bounds bb = new Bounds();
                bool hb = false;
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    var m = mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        Vector3 w = m.MultiplyPoint3x4(v);
                        if (!hb)
                        {
                            bb = new Bounds(w, Vector3.zero);
                            hb = true;
                        }
                        else
                            bb.Encapsulate(w);
                    }
                }

                // only accept a node with visible geometry; bone_turret has none (renderers hidden by FullSwap)
                if (hb)
                {
                    modelTurretBounds = bb;
                    modelTurretName = t.name;
                    break;
                }
            }

            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                if (t.name.ToLowerInvariant().Contains("b3a hull") && t.name.ToLowerInvariant().Contains("swap"))
                {
                    hull = t;
                    break;
                }

            foreach (var go in Object.FindObjectsOfType<GameObject>())
            {
                if (go == null)
                    continue;
                string n = go.name;
                if (!n.StartsWith("B3A_ARMOR_"))
                    continue;
                Bounds b = new Bounds();
                bool has = false;
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null)
                        continue;
                    if (!has)
                    {
                        b = c.bounds;
                        has = true;
                    }
                    else
                        b.Encapsulate(c.bounds);
                }

                if (!has)
                {
                    ModLog.Info("[SELF] " + n + " no colliders");
                    continue;
                }

                string local = "n/a";
                if (hull != null)
                {
                    Vector3 c2 = hull.InverseTransformPoint(b.center);
                    Vector3 hs = hull.lossyScale;
                    Vector3 s2 = b.size;
                    local = "fwd " + (c2.z * hs.z).ToString("F2") + "m lat " + (c2.x * hs.x).ToString("F2") + "m up " + (c2.y * hs.y).ToString("F2") + "m" + " size " + s2.x.ToString("F2") + "m/" + s2.y.ToString("F2") + "m/" + s2.z.ToString("F2") + "m";
                }

                int layer = 0, colliders = 0;
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null)
                        continue;
                    colliders++;
                    if (c.gameObject.layer == 8)
                        layer++;
                }

                string yaw = "-";
                if (hull != null)
                    yaw = Mathf.DeltaAngle(hull.eulerAngles.y, go.transform.eulerAngles.y).ToString("F0");
                // yaw-invariant comparison against the VISIBLE turret meshes: both rotate together, so this delta is the
                // real placement error and does not depend on where the turret happens to point
                string vs = "-";
                if (modelTurretBounds.HasValue)
                {
                    Vector3 d = b.center - modelTurretBounds.Value.center;
                    vs = "dCentre(lat,up,fwd)=" + d.x.ToString("F2") + "," + d.y.ToString("F2") + "," + d.z.ToString("F2") + " refName=" + (modelTurretName == null ? "?" : modelTurretName) + " refCentre=" + modelTurretBounds.Value.center.x.ToString("F3") + "," + modelTurretBounds.Value.center.y.ToString("F3") + "," + modelTurretBounds.Value.center.z.ToString("F3") + " refSize=" + modelTurretBounds.Value.size.x.ToString("F3") + "," + modelTurretBounds.Value.size.y.ToString("F3") + "," + modelTurretBounds.Value.size.z.ToString("F3") + " dSize=" + (b.size.x - modelTurretBounds.Value.size.x).ToString("F2") + "," + (b.size.y - modelTurretBounds.Value.size.y).ToString("F2") + "," + (b.size.z - modelTurretBounds.Value.size.z).ToString("F2");
                }

                Vector3 vf = vic.transform.forward, vr = vic.transform.right, vu = vic.transform.up;
                Vector3 c0 = b.center, e0 = b.extents;
                float ext(Vector3 axis)
                {
                    return 2f * (Mathf.Abs(axis.x) * e0.x + Mathf.Abs(axis.y) * e0.y + Mathf.Abs(axis.z) * e0.z);
                }

                ModLog.Info("[SBD] " + n + " fwd=" + ext(vf).ToString("F2") + " lat=" + ext(vr).ToString("F2") + " up=" + ext(vu).ToString("F2") + " centre(fwd,lat,up)=" + Vector3.Dot(c0 - vic.transform.position, vf).ToString("F2") + "," + Vector3.Dot(c0 - vic.transform.position, vr).ToString("F2") + "," + Vector3.Dot(c0 - vic.transform.position, vu).ToString("F2"));
                ModLog.Info("[SELF] " + n + " colliders=" + colliders + " onLayer8=" + layer + " yawRel=" + yaw + " | hullSpace " + local + (vs != "-" ? " | vsModel " + vs : ""));
            }
        }
    }
}

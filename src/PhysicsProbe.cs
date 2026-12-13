using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Vehicle;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// READ-ONLY physics probe. Two jobs, two triggers:
    ///
    ///   (1) AUTOMATIC, once, 1.5 s after the mount: does each of our pieces EXIST in PhysX?
    ///       A collider Unity refused to cook has bounds 0/0/0 and is returned by neither
    ///       Physics.OverlapSphere nor Physics.Raycast, while every property still reads fine.
    ///   (2) ON F9 (one press = one dump, never per frame): is the piece ON THE BALLISTIC PATH?
    ///       RaycastAll fan from 8 azimuths + the gun's own line of fire.
    ///
    /// It changes nothing: no component is added to or removed from a piece, no transform is touched,
    /// nothing is enabled or disabled. The only object it creates is its own empty host.
    ///
    /// Timing matters: Collider.bounds is 0/0/0 in the frame the collider is created, so the automatic
    /// pass waits 1.5 s + one fixed step. Measuring earlier already produced false negatives here.
    ///
    /// ratio = collider.bounds.magnitude / (mesh.bounds.magnitude * lossyScale). The naive form without
    /// the scale factor is wrong for us: our holders run at lossyScale 2.5 (0.025 holder x 100 piece),
    /// so a perfectly healthy piece would read 2.5 instead of 1.0.
    ///   ratio below 0.6      cooked hull much smaller than the mesh -> degenerate / partial hull
    ///   0.6 .. 1.8           normal (rotation alone pushes it above 1.0, up to about 1.7)
    ///   above 1.8            hull swelled over a concave shape -> wrong shape
    /// </summary>
    internal static class PhysicsProbe
    {
        static readonly HashSet<int> done = new HashSet<int>();
        internal static void Run(Vehicle vic)
        {
            if (!ModLog.Verbose)
                return;
            if (vic == null || !done.Add(vic.GetInstanceID()))
                return;
            var host = new GameObject("B3A_PHYS");
            host.transform.SetParent(vic.transform, false);
            var r = host.AddComponent<PhysicsProbeRunner>();
            r.vic = vic;
            ModLog.Info("[PHYS] armed: auto-dump in 1.5 s, press F9 for the ray fan (one press = one dump)");
        }

        internal static bool IsOurs(GameObject go)
        {
            if (go == null)
                return false;
            if (go.GetComponent<B3AArmourMarker>() != null)
                return true;
            return IsOurs(go.name);
        }

        internal static bool IsOurs(string n)
        {
            string l = n.ToLowerInvariant();
            // NOTE: a bare StartsWith("b3a_") also matches "pillar_1", and "arm_" matches "arm_idler_r" -
            // those are scenery, not armour, and they polluted the first run (8 of the 18 shape=NO rows).
            return l.StartsWith("b3a_armor") || l.StartsWith("b3a_armour") || l.StartsWith("col_") || l.StartsWith("spall liner") || l.Contains("ex_era") || l.Contains("composite_armor") || l.Contains("nbc_liner");
        }
    }

    internal class PhysicsProbeRunner : MonoBehaviour
    {
        internal Vehicle vic;
        static List<Collider> _listed; // live reference to OUR group's childColliders
        IEnumerator Start()
        {
            yield return new WaitForSeconds(1.5f);
            yield return new WaitForFixedUpdate();
            if (this == null)
                yield break;
            try
            {
                Measure();
            }
            catch (System.Exception e)
            {
                ModLog.Info("[PHYS] fail " + e.GetType().Name + " " + e.Message);
            }
        // stays alive: it owns the F9 trigger
        }

        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.F9))
                return;
            try
            {
                ModLog.Info("[RAY] ===== F9 trigger =====");
                Fan();
                MuzzleLine();
            }
            catch (System.Exception e)
            {
                ModLog.Info("[RAY] fail " + e.GetType().Name + " " + e.Message);
            }
        }

        /// <summary>OUR vehicle's group only. Taking the first RaycastColliderGroup in the scene is what makes
        /// some other tank's 33-entry group look like our own - filter by root.</summary>
        static List<Collider> GroupList(Transform vehicleRoot, out Component group)
        {
            group = null;
            var t = AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            if (t == null)
                return null;
            var f = t.GetField("childColliders", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null)
                return null;
            foreach (var o in Resources.FindObjectsOfTypeAll(t))
            {
                var c = o as Component;
                if (c == null)
                    continue;
                if (vehicleRoot != null && c.transform.root != vehicleRoot.root)
                    continue;
                group = c;
                return f.GetValue(c) as List<Collider>;
            }

            return null;
        }

        static float Scale(Transform t)
        {
            var s = t.lossyScale;
            float m = Mathf.Abs(s.x);
            if (Mathf.Abs(s.y) > m)
                m = Mathf.Abs(s.y);
            if (Mathf.Abs(s.z) > m)
                m = Mathf.Abs(s.z);
            return m < 1e-4f ? 1f : m;
        }

        static bool HasShape(MeshCollider mc)
        {
            if (mc == null || mc.sharedMesh == null)
                return false;
            if (!mc.enabled || !mc.gameObject.activeInHierarchy)
                return false;
            var mb = mc.sharedMesh.bounds;
            Vector3 c = mc.transform.TransformPoint(mb.center);
            float r = mb.extents.magnitude * Scale(mc.transform) * 0.9f;
            if (r < 0.02f)
                r = 0.02f;
            var hits = Physics.OverlapSphere(c, r, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
                if (hits[i] == mc)
                    return true;
            return false;
        }

        static bool RaySees(MeshCollider mc)
        {
            if (mc == null || mc.sharedMesh == null)
                return false;
            if (!mc.enabled || !mc.gameObject.activeInHierarchy)
                return false;
            var mb = mc.sharedMesh.bounds;
            Vector3 c = mc.transform.TransformPoint(mb.center);
            float r = mb.extents.magnitude * Scale(mc.transform);
            if (r < 0.05f)
                r = 0.05f;
            var dirs = new Vector3[]
            {
                Vector3.up,
                Vector3.right,
                Vector3.forward
            };
            for (int k = 0; k < dirs.Length; k++)
            {
                Vector3 o = c + dirs[k] * (r * 2f + 1f);
                var hits = Physics.RaycastAll(o, -dirs[k], r * 2f + 2f, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < hits.Length; i++)
                    if (hits[i].collider == mc)
                        return true;
            }

            return false;
        }

        void Measure()
        {
            if (vic == null)
                return;
            Component grp;
            _listed = GroupList(vic.transform, out grp);
            var ours = new List<MeshCollider>();
            foreach (var mc in Resources.FindObjectsOfTypeAll<MeshCollider>())
            {
                if (mc == null || mc.sharedMesh == null)
                    continue;
                if (!mc.gameObject.scene.IsValid())
                    continue; // skip prefab assets in the bundle
                if (!PhysicsProbe.IsOurs(mc.gameObject))
                    continue;
                ours.Add(mc);
            }

            int oursInGroup = 0;
            if (_listed != null)
                for (int i = 0; i < ours.Count; i++)
                    if (_listed.Contains(ours[i]))
                        oursInGroup++;
            ModLog.Info("[PHYS] ours=" + ours.Count + " group=" + (grp != null ? grp.gameObject.name : "MISSING") + " groupListed=" + (_listed != null ? _listed.Count : -1) + " oursInGroup=" + oursInGroup + " vic=" + (vic != null ? vic.name : "null"));
            int shapeOk = 0, shapeBad = 0, ratioBad = 0, en = 0, detached = 0;
            for (int i = 0; i < ours.Count; i++)
            {
                var mc = ours[i];
                var mesh = mc.sharedMesh;
                int tris = mesh.triangles.Length / 3;
                float s = Scale(mc.transform);
                float meshB = mesh.bounds.size.magnitude * s;
                float colB = mc.bounds.size.magnitude;
                float ratio = meshB > 1e-4f ? colB / meshB : 0f;
                bool has = HasShape(mc);
                bool ray = has || RaySees(mc);
                if (mc.enabled)
                    en++;
                if (has)
                    shapeOk++;
                else
                    shapeBad++;
                if (ratio > 0.001f && ratio < 0.6f)
                    ratioBad++;
                var rb = mc.GetComponentInParent<Rigidbody>();
                bool root = mc.transform.root == mc.transform;
                if (root)
                    detached++;
                ModLog.Info("[HULL] " + mc.gameObject.name + " tris=" + tris + " convex=" + mc.convex + " meshB=" + meshB.ToString("F2") + " colB=" + colB.ToString("F2") + " ratio=" + ratio.ToString("F2") + " en=" + mc.enabled + " act=" + mc.gameObject.activeInHierarchy + " read=" + mesh.isReadable + " shape=" + (has ? "YES" : "NO") + " ray=" + (ray ? "YES" : "NO") + " inGrp=" + (_listed != null && _listed.Contains(mc)) + " rb=" + (rb == null ? "none" : rb.name + "/kin=" + rb.isKinematic) + (root ? " ROOT" : ""));
            }

            ModLog.Info("[PHYS] SUMMARY ours=" + ours.Count + " enabled=" + en + " shapeOK=" + shapeOk + " shapeMISSING=" + shapeBad + " ratioBad=" + ratioBad + " atRoot=" + detached);
        }

        static string Mark(Collider c)
        {
            if (c == null)
                return "?";
            string s = c.gameObject.name + " L" + c.gameObject.layer;
            if (PhysicsProbe.IsOurs(c.gameObject))
                s += "*";
            if (_listed != null && _listed.Contains(c))
                s += "[G]";
            return s;
        }

        /// <summary>Incoming-round fan: 8 azimuths from 25 m out, aimed at the vehicle's centre height.</summary>
        void Fan()
        {
            if (vic == null)
            {
                ModLog.Info("[RAY] vic gone");
                return;
            }

            Vector3 centre = vic.transform.position + Vector3.up * 1.4f;
            for (int a = 0; a < 8; a++)
            {
                float yaw = a * 45f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 o = centre + dir * 25f;
                var hits = Physics.RaycastAll(o, -dir, 45f, ~0, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, delegate (RaycastHit x, RaycastHit y)
                {
                    return x.distance.CompareTo(y.distance);
                });
                string line = "";
                int shown = 0;
                for (int i = 0; i < hits.Length && shown < 4; i++)
                {
                    var c = hits[i].collider;
                    if (c == null)
                        continue;
                    bool ours = PhysicsProbe.IsOurs(c.gameObject);
                    if (!ours && shown >= 2)
                        continue;
                    line += " | " + Mark(c) + " d=" + hits[i].distance.ToString("F2");
                    shown++;
                }

                ModLog.Info("[RAY] az=" + yaw.ToString("F0") + " hits=" + hits.Length + line + (shown == 0 ? " | (nothing)" : ""));
            }
        }

        /// <summary>Outgoing: our own gun's line of fire.</summary>
        void MuzzleLine()
        {
            if (vic == null)
                return;
            Transform gun = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("muzzle") || n == "bone_gun" || n.Contains("2a46"))
                {
                    gun = t;
                    break;
                }
            }

            if (gun == null)
            {
                ModLog.Info("[RAY] muzzle not found");
                return;
            }

            var hits = Physics.RaycastAll(gun.position, gun.forward, 400f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, delegate (RaycastHit x, RaycastHit y)
            {
                return x.distance.CompareTo(y.distance);
            });
            string line = "";
            for (int i = 0; i < hits.Length && i < 6; i++)
                line += " | " + Mark(hits[i].collider) + " d=" + hits[i].distance.ToString("F1");
            ModLog.Info("[RAY] muzzle=" + gun.name + " pos=" + gun.position.ToString("F1") + line);
        }
    }
}

using GHPC;
using GHPC.Vehicle;
using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Mounts the turret's own meshes (shell, mantlet, cupola, hatches, stowage) as armour through a single holder
    /// that follows the turret's FULL rotation delta, not just yaw. Placing the collider straight on a bone put it in bone
    /// space while the mesh is authored in model space, which is why those pieces never covered anything.</summary>
    internal static class TurretMeshArmour
    {
        static bool done;
        static readonly Dictionary<string, (string label, float ke, float ce)> Names = new Dictionary<string, (string, float, float)>
        {
            {
                "bone_turret",
                ("Turret shell", 80f, 100f)
            },
            {
                "bone_gun",
                ("Gun mantlet", 250f, 300f)
            },
            {
                "bone_mg_aa_h_01",
                ("Turret commander cupola", 40f, 50f)
            },
            {
                "hatch_02",
                ("Turret commander hatch", 40f, 50f)
            },
            {
                "hatch_03",
                ("Turret loader hatch", 40f, 50f)
            },
        };
        internal static void Attach(Transform turretRoot, Transform hullNode, Transform vicRoot)
        {
            if (done || turretRoot == null || hullNode == null)
                return;
            done = true;
            // the holder stays OUTSIDE the vehicle hierarchy: a kinematic body inside the turret tree fought the vehicle
            // rigidbody and threw the tank into the air. It copies the swap root transform instead.
            var holder = new GameObject("B3A_ARMOR_TURRET_MESH");
            holder.transform.SetParent(vicRoot != null ? vicRoot : hullNode, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one * 0.025f;
            var rb = holder.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var tf = holder.AddComponent<TurretMeshFollower>();
            tf.vic = vicRoot;
            tf.hullNode = hullNode;
            tf.turretNode = turretRoot; // [YAWDIAG] the swap root is the transform that rotates
            int made = 0;
            var seen = new HashSet<string>();
            foreach (var t in turretRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                foreach (var kv in Names)
                {
                    if (!n.Contains(kv.Key))
                        continue;
                    if (!seen.Add(kv.Key))
                        break;
                    Mesh mesh = null;
                    var mf = t.GetComponent<MeshFilter>();
                    if (mf != null)
                        mesh = mf.sharedMesh;
                    if (mesh == null)
                    {
                        var smr = t.GetComponent<SkinnedMeshRenderer>();
                        if (smr == null)
                            smr = t.GetComponentInChildren<SkinnedMeshRenderer>(true);
                        if (smr != null)
                            mesh = smr.sharedMesh;
                    }

                    if (mesh == null)
                    {
                        ModLog.Info("[TARM] no mesh " + t.name);
                        break;
                    }

                    var child = new GameObject(kv.Value.label);
                    child.transform.SetParent(holder.transform, false);
                    child.transform.localPosition = Vector3.zero;
                    child.transform.localRotation = Quaternion.identity;
                    child.transform.localScale = Vector3.one * 100f;
                    var r0 = child.AddComponent<MeshRenderer>(); // stays disabled: collision only
                    if (r0 != null)
                        r0.enabled = false;
                    var mc = child.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    mc.convex = false;
                    var ua = child.AddComponent<UniformArmor>();
                    ua.PrimarySabotRha = kv.Value.ke;
                    ua.PrimaryHeatRha = kv.Value.ce;
                    ua.SecondarySabotRha = 0f;
                    ua.SecondaryHeatRha = 0f;
                    ua.AngleMatters = true;
                    var fi = typeof(UniformArmor).GetField("_name", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (fi != null)
                        fi.SetValue(ua, kv.Value.label);
                    var ui = child.AddComponent<UniformArmorInfo>();
                    try
                    {
                        ui.ArmorSectionName = kv.Value.label;
                    }
                    catch
                    {
                    }

                    child.layer = 8;
                    child.tag = "Penetrable";
                    made++;
                    ModLog.Info("[TARM] " + t.name + " -> " + kv.Value.label);
                    break;
                }
            }

            ModLog.Info("[TARM] pieces=" + made);
        }
    }
}

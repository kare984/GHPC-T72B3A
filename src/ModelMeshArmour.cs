using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Gives the model's own hull/turret/plow meshes a collider and armour. Because these meshes are part of
    /// the vehicle model they are already in exactly the right place, so no coordinate conversion is involved - that
    /// is what the separately-cut skin meshes kept getting wrong.</summary>
    internal static class ModelMeshArmour
    {
        static bool done;
        // mesh name fragment -> (label, ke, ce)
        static readonly (string key, string label, float ke, float ce)[] Items =
        {
            ("ex_armor_01", "Hull dozer blade", 20f, 20f),
            ("hul_body", "Hull shell array", 80f, 95f),
            ("bone_turret", "Turret shell array", 120f, 150f),
        };
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            int made = 0;
            foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                string n = mf.gameObject.name.ToLowerInvariant();
                (string key, string label, float ke, float ce) hit = default;
                bool found = false;
                foreach (var it in Items)
                {
                    if (!n.Contains(it.key))
                        continue;
                    hit = it;
                    found = true;
                    break;
                }

                if (!found)
                    continue;
                if (mf.GetComponent<UniformArmor>() != null)
                    continue;
                var go = mf.gameObject;
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                // the piece lives under the vehicle's rigidbody, so it needs its own kinematic body or Unity drops it
                var rb = go.GetComponent<Rigidbody>();
                if (rb == null)
                    rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                var ua = go.GetComponent<UniformArmor>();
                if (ua == null)
                    ua = go.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = hit.ke;
                ua.PrimaryHeatRha = hit.ce;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                try
                {
                    ua.SetName(hit.label);
                }
                catch
                {
                }

                var ui = go.GetComponent<UniformArmorInfo>();
                if (ui == null)
                    ui = go.AddComponent<UniformArmorInfo>();
                try
                {
                    ui.ArmorSectionName = hit.label;
                }
                catch
                {
                }

                // layer/tag left untouched: changing the layer hid the model mesh in the normal view
                made++;
                ModLog.Info("[MODELARM] " + go.name + " -> " + hit.label + " ke=" + hit.ke + " ce=" + hit.ce);
            }

            ModLog.Info("[MODELARM] made=" + made);
        }
    }
}

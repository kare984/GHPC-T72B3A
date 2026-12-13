using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>The log carried on the hull (ex_decor_01). It is part of the model, so it gets its collider straight on the
    /// model mesh - no extra geometry, no transform guessing.</summary>
    internal static class LogArmour
    {
        static bool done;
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
                bool isLog = n.Contains("ex_decor"); // timber log: 10/15
                bool isPlow = n.Contains("ex_armor_01"); // dozer blade: 20/20 steel
                if (!isLog && !isPlow)
                    continue;
                if (mf.GetComponent<UniformArmor>() != null)
                    continue;
                var go = mf.gameObject;
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                var rb = go.GetComponent<Rigidbody>();
                if (rb == null)
                    rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                var ua = go.GetComponent<UniformArmor>();
                if (ua == null)
                    ua = go.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = isPlow ? 20f : 10f; // dozer blade 20 mm steel / timber log 10 mm equivalent
                ua.PrimaryHeatRha = isPlow ? 20f : 15f;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                try
                {
                    ua.SetName(isPlow ? "Hull dozer blade" : "Hull log");
                }
                catch
                {
                }

                var ui = go.GetComponent<UniformArmorInfo>();
                if (ui == null)
                    ui = go.AddComponent<UniformArmorInfo>();
                try
                {
                    ui.ArmorSectionName = isPlow ? "Hull dozer blade" : "Hull log";
                }
                catch
                {
                }

                // layer/tag left untouched: changing the layer hid the model mesh in the normal view
                made++;
                ModLog.Info("[LOGARM] " + go.name + " -> " + (isPlow ? "Hull dozer blade 20/20" : "Hull log 10/15"));
            }

            ModLog.Info("[LOGARM] made=" + made);
        }
    }
}

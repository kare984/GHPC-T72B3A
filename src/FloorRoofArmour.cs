using System.IO;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Loads our own floor and turret-roof pieces from the dedicated bundle. They are authored in the same
    /// space as the vehicle model, so they are parented with local transforms kept and scaled to the vehicle.</summary>
    internal static class FloorRoofArmour
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            string dir = Path.Combine(Path.GetDirectoryName(typeof(FloorRoofArmour).Assembly.Location), "T72B3A");
            string path = Path.Combine(dir, "armor_floorroof");
            if (!File.Exists(path))
            {
                ModLog.Info("[FLOORROOF] bundle missing");
                return;
            }

            var bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
            {
                ModLog.Info("[FLOORROOF] load failed");
                return;
            }

            GameObject prefab = null;
            foreach (var n in bundle.GetAllAssetNames())
            {
                if (!n.EndsWith(".prefab"))
                    continue;
                prefab = bundle.LoadAsset<GameObject>(n);
                if (prefab != null)
                    break;
            }

            if (prefab == null)
            {
                ModLog.Info("[FLOORROOF] prefab missing");
                return;
            }

            var holder = new GameObject("B3A_ARMOR_FLOORROOF");
            holder.transform.SetParent(vic.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one; // these FBX are already authored in metres
            var rb = holder.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var fol = holder.AddComponent<ArmorFollower>();
            fol.posTarget = vic.transform;
            fol.rotTarget = vic.transform;
            fol.localOffset = Vector3.zero;
            var inst = Object.Instantiate(prefab, holder.transform, false);
            int made = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var go = mf.gameObject;
                go.transform.localScale = Vector3.one;
                go.layer = 8;
                go.tag = "Penetrable";
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                bool isRoof = go.name.ToLowerInvariant().Contains("roof");
                float ke = isRoof ? 30f : 20f;
                float ce = isRoof ? 40f : 25f;
                var ua = go.GetComponent<UniformArmor>();
                if (ua == null)
                    ua = go.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = ke;
                ua.PrimaryHeatRha = ce;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                try
                {
                    ua.SetName(isRoof ? "Turret roof plate" : "Hull floor plate");
                }
                catch
                {
                }

                var ui = go.GetComponent<UniformArmorInfo>();
                if (ui == null)
                    ui = go.AddComponent<UniformArmorInfo>();
                try
                {
                    ui.ArmorSectionName = isRoof ? "Turret roof plate" : "Hull floor plate";
                }
                catch
                {
                }

                made++;
            }

            ModLog.Info("[FLOORROOF] spawned=" + made + " under=B3A_ARMOR_FLOORROOF");
        }
    }
}

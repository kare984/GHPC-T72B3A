using System.IO;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Loads the self-built lower-front plate and gives it our values. The stock Lower Front Plate is sized
    /// for the old, longer hull, so it does not line up with this model.</summary>
    internal static class FrontLowerArmour
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            string dir = Path.Combine(Path.GetDirectoryName(typeof(FrontLowerArmour).Assembly.Location), "T72B3A");
            string path = Path.Combine(dir, "armor_frontlower");
            if (!File.Exists(path))
            {
                ModLog.Info("[FRONTLOW] bundle missing");
                return;
            }

            var bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
            {
                ModLog.Info("[FRONTLOW] load failed");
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
                ModLog.Info("[FRONTLOW] prefab missing");
                return;
            }

            var holder = new GameObject("B3A_ARMOR_FRONTLOW");
            holder.transform.SetParent(vic.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one; // these FBX are already authored in metres
            // Same chain as the composite array: a kinematic body makes the non-convex MeshCollider legal, and
            // ArmorFollower keeps the holder glued to the hull every frame.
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
                var ua = go.GetComponent<UniformArmor>();
                if (ua == null)
                    ua = go.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = 80f;
                ua.PrimaryHeatRha = 95f;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                try
                {
                    ua.SetName("Hull lower front array");
                }
                catch
                {
                }

                var ui = go.GetComponent<UniformArmorInfo>();
                if (ui == null)
                    ui = go.AddComponent<UniformArmorInfo>();
                try
                {
                    ui.ArmorSectionName = "Hull lower front array";
                }
                catch
                {
                }

                made++;
            }

            ModLog.Info("[FRONTLOW] spawned=" + made);
        }
    }
}

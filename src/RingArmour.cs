using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Loads the turret-ring skirt authored by BLENDER (kept in work\ and never packed until now) and mounts it as a
    /// hull-fixed armour ring around the turret base. Collision only: the renderer is switched off.</summary>
    internal static class RingArmour
    {
        static bool done;
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(RingArmour).Assembly.Location), "T72B3A");
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(dir, "armor_ring"));
            if (bundle == null)
            {
                ModLog.Info("[RING] bundle missing");
                return;
            }

            if (prefab == null)
            {
                foreach (var n in bundle.GetAllAssetNames())
                    if (n.EndsWith(".prefab"))
                    {
                        prefab = bundle.LoadAsset<GameObject>(n);
                        break;
                    }
            }

            if (prefab == null)
            {
                ModLog.Info("[RING] prefab missing");
                return;
            }

            Transform hullNode = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("b3a hull") && n.Contains("swap"))
                {
                    hullNode = t;
                    break;
                }
            }

            if (hullNode == null)
            {
                ModLog.Info("[RING] hull node missing");
                return;
            }

            var holder = new GameObject("B3A_ARMOR_RING");
            holder.transform.SetParent(vic.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one * 0.025f;
            var rb = holder.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var fol = holder.AddComponent<ArmorFollower>();
            fol.posTarget = hullNode;
            fol.rotTarget = hullNode;
            fol.eulerOffset = new Vector3(0f, 90f, 0f); // same convention as the other skin pieces
            var inst = Object.Instantiate(prefab, holder.transform, false);
            int made = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var go = mf.gameObject;
                go.transform.SetParent(holder.transform, false);
                go.transform.localScale = Vector3.one * 100f;
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                var ua = go.GetComponent<UniformArmor>();
                if (ua == null)
                    ua = go.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = 40f;
                ua.PrimaryHeatRha = 50f;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                var fi = typeof(UniformArmor).GetField("_name", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (fi != null)
                    fi.SetValue(ua, "Turret ring skirt");
                go.name = "Turret ring skirt";
                go.layer = 8;
                go.tag = "Penetrable";
                made++;
            }

            Object.Destroy(inst);
            ModLog.Info("[RING] pieces=" + made);
        }
    }
}

using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class TurretFillArmour
    {
        const bool ShowPieces = true;
        const float KeRha = 20f, CeRha = 25f;
        static readonly Color DebugColor = new Color(0.82f, 0.82f, 0.82f);
        static bool done;
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(TurretFillArmour).Assembly.Location), "T72B3A");
            string path = System.IO.Path.Combine(dir, "armor_turretfill");
            if (bundle == null)
            {
                if (!System.IO.File.Exists(path))
                {
                    ModLog.Info("[TURFILL] bundle not found: " + path);
                    return;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    ModLog.Info("[TURFILL] bundle load failed");
                    return;
                }
            }

            if (prefab == null)
                foreach (var n in bundle.GetAllAssetNames())
                    if (n.EndsWith(".prefab"))
                    {
                        prefab = bundle.LoadAsset<GameObject>(n);
                        break;
                    }

            if (prefab == null)
            {
                ModLog.Info("[TURFILL] prefab missing");
                return;
            }

            Transform hullNode = null, turretNode = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string tn = t.name.ToLowerInvariant();
                if (hullNode == null && tn.Contains("b3a hull") && tn.Contains("swap"))
                    hullNode = t;
                if (turretNode == null && tn.Contains("b3a turret") && tn.Contains("swap"))
                    turretNode = t;
            }

            var holder = new GameObject("B3A_ARMOR_TURRETFILL");
            holder.transform.SetParent(vic.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one * 0.025f;
            var rb = holder.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            if (hullNode != null)
            {
                var fol = holder.AddComponent<ArmorFollower>();
                fol.posTarget = hullNode;
                fol.rotTarget = turretNode != null ? turretNode : hullNode;
                fol.eulerOffset = Vector3.zero;
                fol.localOffset = new Vector3(0.20f, 0f, 0.40f); // correction = target - measured: (0.05-(-0.15), 0.34-(-0.06))
            }

            var inst = Object.Instantiate(prefab, holder.transform, false);
            int made = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var go = mf.gameObject;
                go.transform.SetParent(holder.transform, false);
                go.transform.localScale = Vector3.one * 100f;
                DebugMaterial.Apply(go.GetComponent<Renderer>(), DebugColor, ShowPieces);
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                mc.isTrigger = false;
                if (go.GetComponent<B3AArmourMarker>() == null)
                    go.AddComponent<B3AArmourMarker>();
                var ua = go.GetComponent<UniformArmor>();
                if (ua == null)
                    ua = go.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = KeRha;
                ua.PrimaryHeatRha = CeRha;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                var fi = typeof(UniformArmor).GetField("_name", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (fi != null)
                    fi.SetValue(ua, "Turret shell fill");
                go.name = "Turret shell fill";
                go.layer = 8;
                go.tag = "Penetrable";
                made++;
            }

            if (made > 0)
            {
                GroupRegister.Run(vic.gameObject);
                done = true;
                ModLog.Info("[TURFILL] pieces=" + made + " ke=" + KeRha + " ce=" + CeRha + " inGroup=" + GroupRegister.CountInGroup(vic.gameObject));
            }
            else
                ModLog.Info("[TURFILL] pieces=0");
        }
    }
}

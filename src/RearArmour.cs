using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class RearArmour
    {
        const bool ShowPieces = true;
        const float KeRha = 80f, CeRha = 100f;
        static readonly Color DebugColor = new Color(0.82f, 0.82f, 0.82f);
        static bool done;
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(RearArmour).Assembly.Location), "T72B3A");
            string path = System.IO.Path.Combine(dir, "armor_rear");
            if (bundle == null)
            {
                if (!System.IO.File.Exists(path))
                {
                    ModLog.Info("[REAR] bundle not found: " + path);
                    return;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    ModLog.Info("[REAR] bundle load failed: " + path);
                    return;
                }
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
                ModLog.Info("[REAR] prefab missing");
                return;
            }

            Transform hullNode = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string tn = t.name.ToLowerInvariant();
                if (tn.Contains("b3a hull") && tn.Contains("swap"))
                {
                    hullNode = t;
                    break;
                }
            }

            var holder = new GameObject("B3A_ARMOR_REAR");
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
                fol.rotTarget = hullNode;
                fol.eulerOffset = Vector3.zero;
                fol.localOffset = Vector3.zero;
                ModLog.Info("[REAR] follower -> " + hullNode.name);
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
                    fi.SetValue(ua, "Hull rear base");
                go.name = "Hull rear base";
                go.layer = 8;
                go.tag = "Penetrable";
                made++;
            }

            if (made > 0)
            {
                GroupRegister.Run(vic.gameObject);
                done = true;
                var b = new Bounds(holder.transform.position, Vector3.zero);
                bool first = true;
                foreach (var c in holder.GetComponentsInChildren<Renderer>(true))
                {
                    if (c == null)
                        continue;
                    if (first)
                    {
                        b = c.bounds;
                        first = false;
                    }
                    else
                        b.Encapsulate(c.bounds);
                }

                ModLog.Info("[REAR] worldBounds center=" + b.center.ToString("F2") + " size=" + b.size.ToString("F2"));
            }

            ModLog.Info("[REAR] pieces=" + made + " ke=" + KeRha + " ce=" + CeRha);
        }
    }
}

using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class HullSideArmour
    {
        const bool ShowPieces = true;
        const float KeRha = 80f, CeRha = 100f;
        const float FwdOffsetM = 0f;
        static readonly Color DebugColor = new Color(0.82f, 0.82f, 0.82f);
        static bool done;
        static readonly AssetLoadRetry retry = new AssetLoadRetry();
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null || !retry.Begin(Time.unscaledTime))
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(HullSideArmour).Assembly.Location), "T72B3A");
            string path = System.IO.Path.Combine(dir, "armor_sidebase");
            if (bundle == null)
            {
                if (!System.IO.File.Exists(path))
                {
                    retry.Failed("[HULLSIDE] bundle not found: " + path);
                    return;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    retry.Failed("[HULLSIDE] bundle load failed: " + path);
                    return;
                }

                ModLog.Info("[HULLSIDE] bundle loaded: " + path);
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
                retry.Failed("[HULLSIDE] prefab missing");
                return;
            }

            retry.Loaded();
            var holder = new GameObject("B3A_ARMOR_SIDEBASE");
            holder.transform.SetParent(vic.transform, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one * 0.025f;
            var rb = holder.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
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

            if (hullNode != null)
            {
                var fol = holder.AddComponent<ArmorFollower>();
                fol.posTarget = hullNode;
                fol.rotTarget = hullNode;
                fol.eulerOffset = new Vector3(0f, 90f, 0f); // both families rendered a quarter turn to the left
                fol.localOffset = Vector3.zero;
                ModLog.Info("[HULLSIDE] follower -> " + hullNode.name);
            }

            var offset = new GameObject("offset");
            offset.transform.SetParent(holder.transform, false);
            offset.transform.localPosition = new Vector3(0f, 0f, FwdOffsetM / 0.025f);
            offset.transform.localRotation = Quaternion.identity;
            offset.transform.localScale = Vector3.one;
            var inst = Object.Instantiate(prefab, offset.transform, false);
            int made = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var go = mf.gameObject;
                go.transform.SetParent(offset.transform, false);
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
                    fi.SetValue(ua, "Hull side base");
                go.name = "Hull side base";
                go.layer = 8;
                go.tag = "Penetrable";
                made++;
            }

            if (made > 0)
            {
                GroupRegister.Run(vic.gameObject);
                done = true;
            }

            // log the mounted world bounds so the next report can be checked against the model instead of by eye
            if (made > 0)
            {
                var b = new Bounds(holder.transform.position, Vector3.zero);
                bool first = true;
                foreach (var c in holder.GetComponentsInChildren<MeshRenderer>(true))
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

                ModLog.Info("[HULLSIDE] worldBounds center=" + b.center.ToString("F2") + " size=" + b.size.ToString("F2"));
            }

            ModLog.Info("[HULLSIDE] pieces=" + made + " ke=" + KeRha + " ce=" + CeRha + " src=hardcoded(user decision: vanilla Hull Side 80/100) fwd=" + FwdOffsetM + " mount=modelRoot");
        }
    }
}

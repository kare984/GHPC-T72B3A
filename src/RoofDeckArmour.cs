using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class RoofDeckArmour
    {
        const bool ShowPieces = true;
        const float KeRha = 20f, CeRha = 25f;
        const float FwdOffsetM = 0f;
        static readonly Color DebugColor = new Color(0.82f, 0.82f, 0.82f);
        static bool done;
        static bool saidMissing;
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(RoofDeckArmour).Assembly.Location), "T72B3A");
            string path = System.IO.Path.Combine(dir, "armor_roof");
            if (bundle == null)
            {
                if (!System.IO.File.Exists(path))
                {
                    if (!saidMissing)
                    {
                        saidMissing = true;
                        ModLog.Info("[ROOF] bundle not found: " + path);
                    }

                    return;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    ModLog.Info("[ROOF] bundle load failed: " + path);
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
                ModLog.Info("[ROOF] prefab missing");
                return;
            }

            var holder = new GameObject("B3A_ARMOR_ROOF");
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
                fol.localOffset = new Vector3(0f, 0f, FwdOffsetM); // hull-frame forward compensation; the child offset moved it sideways
                ModLog.Info("[ROOF] follower -> " + hullNode.name);
            }

            var offset = new GameObject("offset");
            offset.transform.SetParent(holder.transform, false);
            offset.transform.localPosition = Vector3.zero; // compensation now lives on the follower, in hull axes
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
                    fi.SetValue(ua, "Hull roof deck");
                go.name = "Hull roof deck";
                go.layer = 8;
                go.tag = "Penetrable";
                made++;
            }

            if (made > 0)
            {
                GroupRegister.Run(vic.gameObject);
                done = true;
            }

            if (made > 0)
            {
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

                ModLog.Info("[ROOF] worldBounds center=" + b.center.ToString("F2") + " size=" + b.size.ToString("F2"));
            }

            ModLog.Info("[ROOF] pieces=" + made + " ke=" + KeRha + " ce=" + CeRha + " mount=modelRoot");
        }
    }
}

using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class GlacisArmour
    {
        const bool ShowPieces = true;
        const float KeRha = 30f, CeRha = 40f;
        static readonly Color DebugColor = new Color(0.82f, 0.82f, 0.82f);
        static bool done;
        static readonly AssetLoadRetry retry = new AssetLoadRetry();
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null || !retry.Begin(Time.unscaledTime))
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(GlacisArmour).Assembly.Location), "T72B3A");
            string path = System.IO.Path.Combine(dir, "armor_glacis");
            if (bundle == null)
            {
                if (!System.IO.File.Exists(path))
                {
                    retry.Failed("[GLACIS] bundle not found: " + path);
                    return;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    retry.Failed("[GLACIS] bundle load failed: " + path);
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
                retry.Failed("[GLACIS] prefab missing");
                return;
            }

            retry.Loaded();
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

            var holder = new GameObject("B3A_ARMOR_GLACIS");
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
                fol.eulerOffset = new Vector3(0f, 90f, 0f); // reverted: at 90 the measured centre was 2.75 == table, so the yaw was right and the flip would move it to the rear
                fol.localOffset = Vector3.zero;
            }

            AutoFit.Register(holder.transform, new Vector3(2.75f, 0.91f, 0.00f)); // model-space centre from CONTAINER_EXPECT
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
                    fi.SetValue(ua, "Hull glacis shell");
                go.name = "Hull glacis shell";
                go.layer = 8;
                go.tag = "Penetrable";
                made++;
            }

            if (made > 0)
            {
                GroupRegister.Run(vic.gameObject);
                done = true;
                ModLog.Info("[GLACIS] pieces=" + made + " ke=" + KeRha + " ce=" + CeRha + " children=" + holder.transform.childCount + " inGroup=" + GroupRegister.CountInGroup(vic.gameObject));
            }
            else
                ModLog.Info("[GLACIS] pieces=0");
        }
    }
}

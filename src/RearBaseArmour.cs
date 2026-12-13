using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class RearBaseArmour
    {
        const bool ShowPieces = true;
        const float KeRha = 80f, CeRha = 100f; // manifest: same class as the side plate
        static readonly Color DebugColor = new Color(0.82f, 0.82f, 0.82f);
        static bool done;
        internal static Transform Holder;
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true; // set BEFORE doing anything: a second call (two spawns) must not leave an empty holder behind, which is exactly what made [GROUPS] read got=0
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(RearBaseArmour).Assembly.Location), "T72B3A");
            string path = System.IO.Path.Combine(dir, "armor_rearbase");
            if (bundle == null)
            {
                if (!System.IO.File.Exists(path))
                {
                    ModLog.Info("[REARBASE] bundle not found: " + path);
                    return;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    ModLog.Info("[REARBASE] bundle load failed: " + path);
                    return;
                }

                ModLog.Info("[REARBASE] bundle loaded: " + path);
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
                ModLog.Info("[REARBASE] prefab missing");
                return;
            }

            var holder = new GameObject("B3A_ARMOR_REARBASE");
            Holder = holder.transform;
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

            if (hullNode == null)
            {
                ModLog.Info("[REARBASE] hull node missing");
                return;
            }

            var fol = holder.AddComponent<ArmorFollower>();
            fol.posTarget = hullNode;
            fol.rotTarget = hullNode;
            fol.eulerOffset = new Vector3(0f, 90f, 0f);
            fol.localOffset = Vector3.zero;
            ModLog.Info("[REARBASE] follower -> " + hullNode.name);
            AutoFit.Register(holder.transform, new Vector3(-2.91f, 0.94f, 0.00f)); // model-space centre from CONTAINER_EXPECT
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
                try
                {
                    ua.SetName("Hull rear base");
                }
                catch
                {
                }

                var ui = go.GetComponent<UniformArmorInfo>();
                if (ui == null)
                    ui = go.AddComponent<UniformArmorInfo>();
                ui.ArmorSectionName = "Hull rear base";
                ui.PrimarySabotRha = KeRha;
                ui.PrimaryHeatRha = CeRha;
                go.layer = 8;
                go.tag = "Penetrable";
                go.name = "Hull rear base";
                var bb = mc.bounds;
                Vector3 vf = vic.transform.forward, vr = vic.transform.right, vu = vic.transform.up;
                float F = 0f, L = 0f, U = 0f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p8 = bb.center + Vector3.Scale(bb.extents, new Vector3(((i & 1) == 0 ? -1f : 1f), ((i & 2) == 0 ? -1f : 1f), ((i & 4) == 0 ? -1f : 1f)));
                    Vector3 d = p8 - bb.center;
                    F = Mathf.Max(F, Mathf.Abs(Vector3.Dot(d, vf)) * 2f);
                    L = Mathf.Max(L, Mathf.Abs(Vector3.Dot(d, vr)) * 2f);
                    U = Mathf.Max(U, Mathf.Abs(Vector3.Dot(d, vu)) * 2f);
                }

                ModLog.Info("[REARBASE-PIECE] " + go.name + " fwd=" + F.ToString("F2") + " lat=" + L.ToString("F2") + " up=" + U.ToString("F2") + " tris=" + mf.sharedMesh.triangles.Length / 3 + " yawRel=" + Mathf.DeltaAngle(vic.transform.eulerAngles.y, go.transform.eulerAngles.y).ToString("F0") + " rot=(" + go.transform.eulerAngles.x.ToString("F0") + "," + go.transform.eulerAngles.y.ToString("F0") + "," + go.transform.eulerAngles.z.ToString("F0") + ") lossy=" + go.transform.lossyScale.x.ToString("F3") + " colliders=" + go.GetComponents<Collider>().Length + " en=" + (mc.enabled ? 1 : 0) + " mesh=" + (mc.sharedMesh != null ? 1 : 0) + " centre(fwd,lat,up)=" + Vector3.Dot(bb.center - vic.transform.position, vf).ToString("F2") + "," + Vector3.Dot(bb.center - vic.transform.position, vr).ToString("F2") + "," + Vector3.Dot(bb.center - vic.transform.position, vu).ToString("F2") + " world=" + bb.center.x.ToString("F2") + "/" + bb.center.y.ToString("F2") + "/" + bb.center.z.ToString("F2"));
                made++;
            }

            if (made > 0)
            {
                GroupRegister.Run(vic.gameObject);
                ModLog.Info("[REARBASE] children=" + holder.transform.childCount + " inGroup=" + GroupRegister.CountInGroup(vic.gameObject) + " pieceParent=" + (holder.transform.childCount > 0 ? holder.transform.GetChild(0).name : "none"));
            }

            if (inst != null && inst.GetComponentsInChildren<MeshCollider>(true).Length == 0)
                Object.Destroy(inst);
            if (made > 0)
                done = true;
            ModLog.Info("[REARBASE] holderColliders=" + holder.GetComponentsInChildren<Collider>(true).Length);
            ModLog.Info("[REARBASE] pieces=" + made + " ke=" + KeRha + " ce=" + CeRha + " mount=modelRoot");
        }
    }
}

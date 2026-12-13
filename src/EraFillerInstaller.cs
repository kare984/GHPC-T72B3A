using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class EraFillerInstaller
    {
        static bool done;
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(EraFillerInstaller).Assembly.Location) ?? "", "T72B3A");
            if (bundle == null)
            {
                bundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(dir, "armor_era"));
                if (bundle != null)
                    prefab = bundle.LoadAsset<GameObject>("assets/armorinternals/armor_era.prefab");
            }

            if (prefab == null)
            {
                ModLog.Info("[ERAFILL] bundle missing");
                return;
            }

            // stock shells (visible blocks the game shows)
            var shells = new System.Collections.Generic.List<Transform>();
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.gameObject.name.ToLowerInvariant();
                if (!n.Contains("ex_era") || n.Contains("xray"))
                    continue;
                if (t.GetComponent<MeshFilter>() == null)
                    continue;
                shells.Add(t);
            }

            if (shells.Count == 0)
            {
                ModLog.Info("[ERAFILL] no stock shells to pair with");
                return;
            }

            Transform spin = TurretPivot.Find(vic);
            if (spin == null)
                spin = vic.transform;
            var holderGo = new GameObject("B3A_ARMOUR_ERA_FILLER");
            var holder = holderGo.transform;
            holder.SetParent(spin, false);
            holder.localPosition = Vector3.zero;
            holder.localRotation = Quaternion.identity;
            float ps = Mathf.Max(Mathf.Abs(spin.lossyScale.x), 1e-6f);
            holder.localScale = Vector3.one * (0.025f / ps);
            var inst = Object.Instantiate(prefab, holder, false);
            int made = 0, missed = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                if (!mf.gameObject.name.ToLowerInvariant().Contains("xray"))
                    continue;
                var go = mf.gameObject;
                go.transform.SetParent(holder, false);
                go.transform.localScale = Vector3.one * 100f;
                // snap onto the nearest stock shell (twins come from the same surface)
                Vector3 c = mf.transform.position;
                Transform best = null;
                float bestD = float.MaxValue;
                foreach (var s in shells)
                {
                    float d = (s.position - c).sqrMagnitude;
                    if (d < bestD)
                    {
                        bestD = d;
                        best = s;
                    }
                }

                if (best != null)
                {
                    go.transform.rotation = best.rotation;
                    go.transform.position = best.position;
                }
                else
                    missed++;
                var mc = go.GetComponent<Collider>();
                if (mc != null)
                    Object.Destroy(mc);
                var r = go.GetComponent<Renderer>();
                if (r != null)
                {
                    r.enabled = false;
                    if (go.GetComponent<XrayVisible>() == null)
                        go.AddComponent<XrayVisible>();
                }

                made++;
            }

            ModLog.Info("[ERAFILL] fillerPieces=" + made + " unmatched=" + missed + " shells=" + shells.Count);
            done = made > 0;
        }
    }
}

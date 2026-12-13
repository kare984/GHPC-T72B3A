using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    public class ArmorSolidLoader : MonoBehaviour
    {
        public Transform turret;
        public Transform hull;
        // Damage-manifest centre for the hull composite block (HULL frame: x lateral, y up, z forward).
        static readonly Vector3 HullCompositeCentre = new Vector3(0f, 1.1308f, 2.3774f);
        private bool loaded;
        private float nextTry;
        private static float ThicknessOf(string n)
        {
            if (n.Contains("turret_01"))
                return 300f;
            if (n.Contains("turret_02"))
                return 250f;
            if (n.Contains("turret_03"))
                return 200f;
            if (n.Contains("hull_01"))
                return 200f;
            return 0f; // 0 = not armour (liner)
        }

        private void Update()
        {
            if (loaded)
                return;
            if (Time.time < nextTry)
            {
                nextTry = Time.time + 1f;
                return;
            }

            nextTry = Time.time + 2f;
            Load();
        }

        private void Load()
        {
            try
            {
                string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(ArmorSolidLoader).Assembly.Location) ?? "", "T72B3A");
                string path = System.IO.Path.Combine(dir, "armor_internals");
                if (!System.IO.File.Exists(path))
                {
                    ModLog.Info("[ArmorSolid] bundle missing");
                    loaded = true;
                    return;
                }

                var bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    ModLog.Info("[ArmorSolid] load failed");
                    loaded = true;
                    return;
                }

                Place(bundle, "assets/armorinternals/armor_turret.prefab", turret, "turret");
                Place(bundle, "assets/armorinternals/armor_hull.prefab", hull, "hull");
                loaded = true;
            }
            catch (System.Exception e)
            {
                ModLog.Info("[ArmorSolid] failed: " + e.Message);
                loaded = true;
            }
        }

        private void Place(AssetBundle bundle, string asset, Transform parent, string key)
        {
            if (parent == null)
            {
                ModLog.Info("[ArmorSolid] no parent for " + key);
                return;
            }

            var prefab = bundle.LoadAsset<GameObject>(asset);
            if (prefab == null)
            {
                ModLog.Info("[ArmorSolid] asset missing " + asset);
                return;
            }

            var inst = Instantiate(prefab);
            inst.name = "B3A_ARMOR_" + key.ToUpperInvariant();
            foreach (Transform c in inst.transform)
                if (c.name.ToLowerInvariant().Contains(key))
                    c.gameObject.SetActive(true);
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            Physics.SyncTransforms();
            if (key == "hull")
            {
                // Shift the whole group so its bounds centre matches the manifest. Guarded: a failure here must not
                // stop the armour from being created.
                try
                {
                    Transform hullNode = null;
                    foreach (var t in parent.GetComponentsInChildren<Transform>(true))
                        if (t != null && t.name.ToLowerInvariant().Contains("b3a hull"))
                        {
                            hullNode = t;
                            break;
                        }

                    var reference = hullNode != null ? hullNode : parent;
                    Vector3 target = reference.TransformPoint(HullCompositeCentre);
                    Bounds b = new Bounds(inst.transform.position, Vector3.zero);
                    bool first = true;
                    foreach (var rr in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        if (rr == null)
                            continue;
                        if (first)
                        {
                            b = rr.bounds;
                            first = false;
                        }
                        else
                            b.Encapsulate(rr.bounds);
                    }

                    if (!first)
                    {
                        Vector3 delta = target - b.center;
                        inst.transform.position += delta;
                        ModLog.Info("[ArmorSolid] hull centre " + b.center.ToString("F2") + " -> " + target.ToString("F2") + " delta=" + delta.ToString("F2"));
                    }
                }
                catch (System.Exception e)
                {
                    ModLog.Info("[ArmorSolid] centre skipped: " + e.Message);
                }
            }

            int armour = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                string n = mf.name.ToLowerInvariant();
                float mm = ThicknessOf(n);
                var go = mf.gameObject;
                var r = go.GetComponent<Renderer>();
                if (r != null)
                    r.enabled = true;
                Vector3 worldSize = r != null ? r.bounds.size : mf.sharedMesh.bounds.size;
                var ls = go.transform.lossyScale;
                Vector3 local = new Vector3(worldSize.x / Mathf.Max(Mathf.Abs(ls.x), 1e-4f), worldSize.y / Mathf.Max(Mathf.Abs(ls.y), 1e-4f), worldSize.z / Mathf.Max(Mathf.Abs(ls.z), 1e-4f));
                var box = go.AddComponent<BoxCollider>();
                box.size = local;
                box.center = Vector3.zero;
                go.tag = "Penetrable";
                go.layer = 8;
                var armor = go.AddComponent<UniformArmor>();
                armor.PrimarySabotRha = mm;
                armor.PrimaryHeatRha = mm;
                armor.AngleMatters = true;
                armour++;
            }

            ModLog.Info("[ArmorSolid] " + key + " armour=" + armour + " parent=" + parent.name);
        }
    }

    internal static class ArmorSolidInstaller
    {
        private static readonly System.Collections.Generic.HashSet<int> done = new System.Collections.Generic.HashSet<int>();
        internal static void Run(Vehicle vic, bool enabled, Transform turret, Transform hull)
        {
            if (!enabled || vic == null || !done.Add(vic.GetInstanceID()))
                return;
            var host = vic.GetComponent<ArmorSolidLoader>();
            if (host == null)
                host = vic.gameObject.AddComponent<ArmorSolidLoader>();
            host.turret = turret;
            host.hull = hull;
            ModLog.Info("[ArmorSolid] loader installed");
        }
    }
}

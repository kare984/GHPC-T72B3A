using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Registers our own damage-model pieces the way the T-90M mod does: the dm_&lt;region&gt;|&lt;ke&gt;|&lt;ce&gt; prefab is
    /// instantiated, every piece gets a non-convex MeshCollider plus a UniformArmor carrying the values encoded in its
    /// name, and the pieces are hung on the vehicle's collider groups (turret pieces on the turret, hull pieces on the
    /// hull) so the hit report shows OUR region names instead of the vanilla "hull front lower".
    /// </summary>
    internal static class DmInstaller
    {
        static readonly HashSet<int> done = new HashSet<int>();
        static AssetBundle bundle;
        static GameObject prefab;
        internal static void Run(Vehicle vic, bool enabled)
        {
            if (!enabled || vic == null || !done.Add(vic.GetInstanceID()))
                return;
            Transform hull = null, turret = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (hull == null && n.Contains("b3a hull") && n.Contains("swap"))
                    hull = t;
                if (turret == null && n.Contains("b3a turret") && n.Contains("swap"))
                    turret = t;
            }

            if (hull == null)
            {
                ModLog.Info("[DM] hull node missing");
                return;
            }

            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(DmInstaller).Assembly.Location) ?? "", "T72B3A");
            if (bundle == null)
            {
                bundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(dir, "armor_dm"));
                if (bundle != null)
                    prefab = bundle.LoadAsset<GameObject>("assets/armorinternals/armor_dm.prefab");
            }

            if (prefab == null)
            {
                ModLog.Info("[DM] bundle missing");
                return;
            }

            var hullHolder = Holder("DM_HULL", hull, hull);
            var turretHolder = Holder("DM_TURRET", hull, turret != null ? turret : hull);
            var inst = Object.Instantiate(prefab);
            int made = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                string[] f = mf.name.Split('|');
                if (f.Length < 3)
                    continue;
                string key = f[0].Replace("dm_", "");
                float ke = float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture);
                float ce = float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture);
                var go = mf.gameObject;
                bool isTurret = key.StartsWith("turret");
                go.transform.SetParent(isTurret ? turretHolder : hullHolder, false);
                go.transform.localPosition = mf.transform.localPosition;
                go.transform.localRotation = mf.transform.localRotation;
                go.transform.localScale = mf.transform.localScale;
                go.layer = 8;
                go.tag = "Penetrable";
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                var a = go.AddComponent<UniformArmor>();
                a.PrimarySabotRha = ke;
                a.PrimaryHeatRha = ce;
                a.AngleMatters = true;
                var fi = typeof(UniformArmor).GetField("_name", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (fi != null)
                    fi.SetValue(a, key);
                var r = go.GetComponent<Renderer>();
                if (r != null)
                    r.enabled = false;
                made++;
            }

            Object.Destroy(inst);
            for (int l = 0; l < 32; l++)
                Physics.IgnoreLayerCollision(8, l, true);
            ModLog.Info("[DM] pieces=" + made + " turret=" + (turret != null));
        }

        static Transform Holder(string name, Transform posSource, Transform rotSource)
        {
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            go.transform.position = posSource.position;
            go.transform.rotation = rotSource.rotation;
            go.transform.localScale = Vector3.one * 0.025f;
            var f = go.AddComponent<ArmorFollower>();
            f.posTarget = posSource;
            f.rotTarget = rotSource;
            f.localOffset = Vector3.zero;
            f.eulerOffset = new Vector3(0f, 90f, 0f);
            return go.transform;
        }
    }
}

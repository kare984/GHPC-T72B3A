using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Aligns the armour internals to the turret/hull purely from MEASURED geometry - no tuned constants.
    ///
    /// At runtime the vehicle has a real turret node (it is assembled from bones), so the scale and offset can be
    /// solved: the armour is scaled until its bounding box equals the model box and then its centre is moved onto the
    /// model centre. Both numbers come from the scene on the frame the pieces are created.
    /// </summary>
    public class ArmorFit : MonoBehaviour
    {
        public Transform model; // turret or hull node of the vehicle
        public GameObject armourRoot; // instantiated armour group
        public bool followTurret;
        private Vector3 localPos;
        private Quaternion localRot;
        private Vector3 localScale;
        private void Start()
        {
            if (model == null || armourRoot == null)
                return;
            Align();
        }

        private void Align()
        {
            Physics.SyncTransforms();
            Bounds mb = ModelBounds();
            Bounds ab = ArmourBounds();
            if (mb.size.x < 1e-4f || ab.size.x < 1e-4f)
            {
                ModLog.Info("[Fit] bounds unusable");
                return;
            }

            float s = (mb.size.x / ab.size.x + mb.size.y / ab.size.y + mb.size.z / ab.size.z) / 3f;
            armourRoot.transform.localScale = armourRoot.transform.localScale * s;
            Physics.SyncTransforms();
            ab = ArmourBounds();
            Vector3 delta = mb.center - ab.center;
            armourRoot.transform.position += delta;
            Physics.SyncTransforms();
            ModLog.Info("[Fit] " + model.name + " scale=" + s.ToString("0.####") + " delta=" + delta.ToString("0.000") + " model=" + mb.size.ToString("0.00") + " armour=" + ab.size.ToString("0.00"));
        }

        private Bounds ModelBounds()
        {
            Bounds b = default(Bounds);
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (r.transform.IsChildOf(armourRoot.transform))
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("gun") || n.Contains("barrel") || n.Contains("antenna"))
                    continue;
                if (any)
                    b.Encapsulate(r.bounds);
                else
                {
                    b = r.bounds;
                    any = true;
                }
            }

            return b;
        }

        private Bounds ArmourBounds()
        {
            Bounds b = default(Bounds);
            bool any = false;
            foreach (var r in armourRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (any)
                    b.Encapsulate(r.bounds);
                else
                {
                    b = r.bounds;
                    any = true;
                }
            }

            return b;
        }
    }

    internal static class ArmorFitInstaller
    {
        private static readonly System.Collections.Generic.HashSet<int> done = new System.Collections.Generic.HashSet<int>();
        internal static void Run(Vehicle vic, bool enabled)
        {
            if (!enabled || vic == null || !done.Add(vic.GetInstanceID()))
                return;
            Transform turret = null, hull = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (turret == null && n.Contains("b3a") && n.Contains("turret"))
                    turret = t;
                if (hull == null && n.Contains("b3a") && n.Contains("hull"))
                    hull = t;
            }

            if (turret == null || hull == null)
            {
                ModLog.Info("[Fit] turret/hull node missing");
                return;
            }

            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(ArmorFitInstaller).Assembly.Location) ?? "", "T72B3A");
            var bundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(dir, "armor_internals"));
            if (bundle == null)
            {
                ModLog.Info("[Fit] bundle missing");
                return;
            }

            var host = new GameObject("B3A_ArmorFit");
            host.transform.SetParent(turret.root != null ? turret.root : turret, false);
            foreach (var(key, asset, parent)in new[]
            {
                ("turret", "assets/armorinternals/armor_turret.prefab", turret),
                ("hull", "assets/armorinternals/armor_hull.prefab", hull),
            }

            )
            {
                var prefab = bundle.LoadAsset<GameObject>(asset);
                if (prefab == null)
                {
                    ModLog.Info("[Fit] asset missing " + asset);
                    continue;
                }

                var inst = Object.Instantiate(prefab);
                inst.name = "B3A_ARMOR_" + key.ToUpperInvariant();
                int pieces = 0;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    var go = mf.gameObject;
                    go.layer = 8;
                    go.tag = "Penetrable";
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    var r = go.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.enabled = true;
                        var aar = go.GetComponent<AarVisual>();
                        if (aar == null)
                            aar = go.AddComponent<AarVisual>();
                        var m = BorrowXrayMaterial();
                    }

                    pieces++;
                }

                ModLog.Info("[Fit] " + key + " pieces=" + pieces);
                var fit = host.AddComponent<ArmorFit>();
                fit.model = parent;
                fit.armourRoot = inst;
                fit.followTurret = key == "turret";
            }
        }

        private static Material BorrowXrayMaterial()
        {
            foreach (var v in Resources.FindObjectsOfTypeAll<AarVisual>())
                if (v != null && v.AarMaterial != null)
                    return v.AarMaterial;
            return null;
        }
    }
}

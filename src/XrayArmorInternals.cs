using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// X-ray view of the composite-armour internals (the O key), with the transform DERIVED, not guessed.
    ///
    /// The two groups were measured in Blender in the model's own units (40 per metre):
    ///     turret group  101.67 x 107.50 x 31.20 units -> 2.54 x 2.69 x 0.78 m
    ///     hull group    182.83 x  86.84 x 28.84 units -> 4.57 x 2.17 x 0.72 m
    /// so the scale is whatever makes the imported mesh reach those metre sizes - measured at runtime from the
    /// actual bounds. Orientation is Blender(+Y forward) -> Unity(+Z forward); the position is the centre of the
    /// host part it belongs to.
    ///
    /// Visibility only: nothing here takes part in penetration or damage.
    /// </summary>
    public class XrayArmorInternals : MonoBehaviour
    {
        public Transform turret;
        public Transform hull;
        private static readonly Vector3 TurretGroupMetres = new Vector3(2.54f, 2.69f, 0.78f);
        private static readonly Vector3 HullGroupMetres = new Vector3(4.57f, 2.17f, 0.72f);
        private static readonly Quaternion Axis = Quaternion.Euler(0f, 90f, 0f);
        private GameObject turretRoot, hullRoot;
        private Renderer[] rends;
        private bool loaded;
        private float nextTry, nextCheck;
        private bool visible;
        private void Update()
        {
            if (!loaded)
            {
                if (Time.time < nextTry || !SceneGate.Ready || turret == null)
                {
                    nextTry = Time.time + 1f;
                    return;
                }

                nextTry = Time.time + 2f;
                Load();
                return;
            }

            if (Time.time < nextCheck)
                return;
            nextCheck = Time.time + 0.2f;
            bool want = false;
            try
            {
                want = GHPC.AarController.ShowXray && B3AXrayDisplay.Full;
            }
            catch
            {
            }

            if (want == visible)
                return;
            visible = want;
            if (rends == null)
                return;
            for (int i = 0; i < rends.Length; i++)
                if (rends[i] != null)
                    rends[i].enabled = visible;
        }

        private void Load()
        {
            try
            {
                string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(XrayArmorInternals).Assembly.Location) ?? "", "T72B3A");
                string path = System.IO.Path.Combine(dir, "armor_internals");
                if (!System.IO.File.Exists(path))
                {
                    ModLog.Trace("[XArmor] bundle missing");
                    loaded = true;
                    return;
                }

                var bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    ModLog.Trace("[XArmor] load failed");
                    loaded = true;
                    return;
                }

                var tPrefab = bundle.LoadAsset<GameObject>("assets/armorinternals/armor_turret.prefab");
                var hPrefab = bundle.LoadAsset<GameObject>("assets/armorinternals/armor_hull.prefab");
                if (tPrefab != null && turret != null)
                {
                    turretRoot = Instantiate(tPrefab, turret, false);
                    turretRoot.name = "B3A_ARMOR_TURRET";
                    Fit(turretRoot, TurretGroupMetres, turret, "bone_turret");
                }

                if (hPrefab != null && hull != null)
                {
                    hullRoot = Instantiate(hPrefab, hull, false);
                    hullRoot.name = "B3A_ARMOR_HULL";
                    Fit(hullRoot, HullGroupMetres, hull, null);
                }

                var list = new System.Collections.Generic.List<Renderer>();
                if (turretRoot != null)
                    list.AddRange(turretRoot.GetComponentsInChildren<Renderer>(true));
                if (hullRoot != null)
                    list.AddRange(hullRoot.GetComponentsInChildren<Renderer>(true));
                rends = list.ToArray();
                foreach (var r in rends)
                {
                    if (r == null)
                        continue;
                    r.gameObject.layer = 21;
                    r.enabled = false;
                }

                loaded = true;
                ModLog.Trace("[XArmor] ready turret=" + (turretRoot != null) + " hull=" + (hullRoot != null) + " renderers=" + rends.Length);
            }
            catch (System.Exception e)
            {
                loaded = true;
                ModLog.Trace("[XArmor] failed: " + e.GetType().Name + " " + e.Message);
            }
        }

        private void Fit(GameObject group, Vector3 metres, Transform host, string hostNameFilter)
        {
            group.transform.localPosition = Vector3.zero;
            group.transform.localRotation = Axis;
            group.transform.localScale = Vector3.one;
            Bounds g0 = Bounds(group);
            if (g0.size.sqrMagnitude < 1e-6f)
            {
                ModLog.Trace("[XArmor] empty group");
                return;
            }

            float k = metres.magnitude / g0.size.magnitude;
            group.transform.localScale = Vector3.one * k;
            Bounds hostB = HostBounds(host, hostNameFilter);
            Bounds g1 = Bounds(group);
            if (hostB.size.sqrMagnitude > 1e-6f)
                group.transform.position += hostB.center - g1.center;
            // B3A 498/500: the group is centred on a HEURISTIC host bound (largest single renderer). If that renderer is
            // not the hull skin, the whole group lands off-centre and pokes out of the skin. Log both centres and the
            // per-piece host-local offset so the shift is a number instead of a picture.
            {
                Bounds gNow = Bounds(group);
                ModLog.Trace("[XARMORFIT] " + group.name + " hostCentre=" + hostB.center.ToString("F3") + " groupCentre=" + gNow.center.ToString("F3") + " hostSize=" + hostB.size.ToString("F2") + " groupSize=" + gNow.size.ToString("F2"));
                foreach (var rr in group.GetComponentsInChildren<Renderer>(true))
                {
                    if (rr == null)
                        continue;
                    Vector3 wc = rr.bounds.center;
                    Vector3 lc = host.InverseTransformPoint(wc);
                    ModLog.Trace("[HULLFILL] " + rr.name + " world=" + wc.ToString("F3") + " hostLocal=" + lc.ToString("F3") + " group=" + group.name);
                }
            }

            ModLog.Trace("[XArmor] fit " + group.name + " k=" + k.ToString("F4") + " before=" + g0.size.ToString("F2") + " target=" + metres.ToString("F2") + " after=" + Bounds(group).size.ToString("F2") + " host=" + hostB.size.ToString("F2"));
        }

        private static Bounds HostBounds(Transform root, string nameFilter)
        {
            bool any = false;
            float best = 0f;
            Bounds pick = new Bounds();
            Bounds all = new Bounds();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string rn = r.name.ToLowerInvariant();
                if (nameFilter != null)
                {
                    if (!rn.Contains(nameFilter))
                        continue;
                    if (any)
                        all.Encapsulate(r.bounds);
                    else
                    {
                        all = r.bounds;
                        any = true;
                    }
                }
                else
                {
                    if (rn.Contains("gun") || rn.Contains("barrel") || rn.Contains("track") || rn.Contains("wheel") || rn.Contains("mg") || rn.Contains("decor"))
                        continue;
                    float v = r.bounds.size.x * r.bounds.size.y * r.bounds.size.z;
                    if (v > best)
                    {
                        best = v;
                        pick = r.bounds;
                        any = true;
                    }
                }
            }

            return nameFilter != null ? all : pick;
        }

        private static Bounds Bounds(GameObject go)
        {
            bool any = false;
            Bounds b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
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
}

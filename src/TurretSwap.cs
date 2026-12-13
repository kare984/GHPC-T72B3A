using System;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Self contained turret swap. It owns one job only: put the finished T-72B3A turret on the
    /// vehicle in place of the stock one and hide the stock turret so nothing clips.
    ///
    /// Everything is computed at runtime from measured geometry:
    ///   * rotation  - the model's own gun tube is rotated until it is parallel to the stock gun
    ///   * lateral   - slid sideways until its turret body centre sits on the stock turret centre
    ///   * height    - its turret base plane is put on the stock turret base plane
    ///   * scale     - 1 / parent lossy scale, so the model renders at its authored metre size
    ///
    /// No stored offsets, no tuned angles, no per-vehicle constants.
    /// </summary>
    public static class TurretSwap
    {
        public const string BundleFile = "t72b3a_turret";
        public const string PrefabPath = "assets/t72b3turret/t72b3a kit pivot.prefab";
        private static AssetBundle bundle;
        public static bool Ready { get; private set; }

        /// <summary>Loads the bundle once and keeps it alive.</summary>
        private static bool EnsureBundle()
        {
            if (bundle != null)
                return true;
            try
            {
                string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(TurretSwap).Assembly.Location) ?? "", "T72B3A");
                string path = System.IO.Path.Combine(dir, BundleFile);
                if (!System.IO.File.Exists(path))
                {
                    MelonLogger.Warning("[TurretSwap] bundle missing: " + path);
                    return false;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    MelonLogger.Warning("[TurretSwap] bundle failed to load");
                    return false;
                }

                MelonLogger.Msg("[TurretSwap] bundle loaded");
                return true;
            }
            catch (Exception e)
            {
                MelonLogger.Warning("[TurretSwap] bundle error: " + e.Message);
                return false;
            }
        }

        public static GameObject CreateInstance()
        {
            if (!EnsureBundle())
                return null;
            var prefab = bundle.LoadAsset<GameObject>(PrefabPath);
            if (prefab == null)
            {
                MelonLogger.Warning("[TurretSwap] prefab not found in bundle");
                return null;
            }

            var go = UnityEngine.Object.Instantiate(prefab);
            go.name = "T72B3A TURRET (swap)";
            Ready = false;
            return go;
        }

        /// <summary>
        /// Places the instance under a game node (the turret transform when there is one) and
        /// fits it by measurement. Binding straight to the turret node means the model inherits
        /// the game's own turret rotation, so the corrections below should come out near zero.
        /// Returns true when every step succeeded.
        /// </summary>
        public static bool Fit(GameObject go, Transform node, Renderer stockTurret, Transform vehicle)
        {
            if (go == null || node == null)
                return false;
            go.transform.SetParent(node, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            Vector3 ps = node.lossyScale;
            go.transform.localScale = new Vector3(Mathf.Abs(ps.x) > 1e-4f ? 1f / ps.x : 1f, Mathf.Abs(ps.y) > 1e-4f ? 1f / ps.y : 1f, Mathf.Abs(ps.z) > 1e-4f ? 1f / ps.z : 1f);
            Physics.SyncTransforms();
            Renderer body = Find(go, "bone_turret");
            Renderer tube = Find(go, "gun_barrel");
            if (body == null)
            {
                MelonLogger.Warning("[TurretSwap] model has no turret body");
                return false;
            }

            // 1. rotation: our tube versus the stock gun axis
            Vector3 refDir = StockGunDirection(node, vehicle);
            if (tube != null)
            {
                Vector3 dir = tube.bounds.center - body.bounds.center;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f && refDir.sqrMagnitude > 0.01f)
                {
                    float yaw = Vector3.SignedAngle(dir.normalized, refDir.normalized, Vector3.up);
                    go.transform.RotateAround(body.bounds.center, Vector3.up, yaw);
                    Physics.SyncTransforms();
                    Vector3 after = tube.bounds.center - body.bounds.center;
                    after.y = 0f;
                    MelonLogger.Msg("[TurretSwap] yaw " + yaw.ToString("0.0") + " deg, residual " + Vector3.Angle(after.normalized, refDir.normalized).ToString("0.0") + " deg");
                }
            }

            // 2. lateral: centre the body on the stock turret, across the gun axis
            if (stockTurret != null)
            {
                Vector3 lateral = Vector3.Cross(Vector3.up, refDir.normalized).normalized;
                float shift = Vector3.Dot(stockTurret.bounds.center - body.bounds.center, lateral);
                if (Mathf.Abs(shift) > 0.02f && Mathf.Abs(shift) < 3f)
                {
                    go.transform.position += lateral * shift;
                    Physics.SyncTransforms();
                    MelonLogger.Msg("[TurretSwap] lateral " + shift.ToString("0.000") + " m");
                }

                // 3. height: put our base plane on the stock turret base plane
                float dy = stockTurret.bounds.min.y - body.bounds.min.y;
                if (Mathf.Abs(dy) > 0.02f && Mathf.Abs(dy) < 3f)
                {
                    go.transform.position += Vector3.up * dy;
                    Physics.SyncTransforms();
                    MelonLogger.Msg("[TurretSwap] height " + dy.ToString("0.000") + " m");
                }
            }

            // 4. forward: put the tube base over the stock trunnion, along the gun axis
            if (stockTurret != null && tube != null)
            {
                Vector3 along = refDir.normalized;
                float dz = Vector3.Dot(stockTurret.bounds.center - body.bounds.center, along);
                if (Mathf.Abs(dz) > 0.02f && Mathf.Abs(dz) < 3f)
                {
                    go.transform.position += along * dz;
                    Physics.SyncTransforms();
                    MelonLogger.Msg("[TurretSwap] forward " + dz.ToString("0.000") + " m");
                }
            }

            MelonLogger.Msg("[TurretSwap] fitted: size " + body.bounds.size.ToString("0.000") + " centreOffset " + (body.bounds.center - node.position).ToString("0.000"));
            Ready = true;
            return true;
        }

        /// <summary>Reference direction: stock gun bone when there is one, else the vehicle.</summary>
        private static Vector3 StockGunDirection(Transform node, Transform vehicle)
        {
            foreach (var t in node.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "gun" || n == "bone_gun" || n == "gun_root" || n == "gun_pivot")
                {
                    Vector3 d = t.forward;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.01f)
                        return d;
                }
            }

            if (vehicle != null)
            {
                Vector3 v = vehicle.forward;
                v.y = 0f;
                if (v.sqrMagnitude > 0.01f)
                    return v;
            }

            Vector3 s = node.forward;
            s.y = 0f;
            return s;
        }

        private static Renderer Find(GameObject go, string name)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (r != null && r.name.ToLowerInvariant() == name)
                    return r;
            return null;
        }

        /// <summary>
        /// Switches the whole stock turret off: the shell, its ERA, and the stock gun tube, so
        /// only the new model is visible. Anything below the replacement model is skipped.
        /// </summary>
        public static int HideStockTurret(Transform turretRoot, Renderer stockTurret, GameObject replacement)
        {
            int hidden = 0;
            var root = turretRoot != null ? turretRoot : (stockTurret != null ? stockTurret.transform : null);
            if (root == null)
                return 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                if (replacement != null && r.transform.IsChildOf(replacement.transform))
                    continue;
                r.enabled = false;
                hidden++;
            }

            // legacy keeps the visual turret in a separate hierarchy (<vehicle>_visual/turret) while
            // the rig turret lives in <vehicle>_rig/HULL/TURRET, so every transform called
            // "turret" in the vehicle is switched off too, not only the rig subtree.
            var vehicleRoot = turretRoot != null ? turretRoot.root : null;
            if (vehicleRoot != null)
            {
                foreach (var t in vehicleRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    if (t.name.ToLowerInvariant() != "turret")
                        continue;
                    if (replacement != null && t.IsChildOf(replacement.transform))
                        continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || !r.enabled)
                            continue;
                        if (replacement != null && r.transform.IsChildOf(replacement.transform))
                            continue;
                        r.enabled = false;
                        hidden++;
                    }
                }

                // the gun tube and the conversion kit are matched by name too, because they can
                // live outside the turret groups; anything belonging to the replacement is kept
                Vector3 centre = turretRoot != null ? turretRoot.position : vehicleRoot.position;
                foreach (var r in vehicleRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled)
                        continue;
                    if (replacement != null && r.transform.IsChildOf(replacement.transform))
                        continue;
                    string n = r.name.ToLowerInvariant();
                    bool gunPart = n.Contains("barrel") || n.Contains("gun");
                    bool kitPart = n.Contains("relikt") || n.Contains("slat") || n.Contains("kontakt") || n.Contains("k5") || n.Contains("ubh") || n.Contains("era");
                    // kit pieces are only removed around the turret, so hull side armour survives
                    if (kitPart && Vector3.Distance(r.bounds.center, centre) > 4f)
                        kitPart = false;
                    if (!gunPart && !kitPart)
                        continue;
                    r.enabled = false;
                    hidden++;
                }
            }

            MelonLogger.Msg("[TurretSwap] hid " + hidden + " stock turret/gun renderers");
            return hidden;
        }
    }
}

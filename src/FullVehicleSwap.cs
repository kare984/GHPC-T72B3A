using System;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Replaces a whole legacy converted T-72 with the finished T-72B3A model: hull, turret and the
    /// twelve Arena interceptors come from one asset, while the game's own rig keeps driving the
    /// vehicle (turret rotation, gun elevation, stabiliser, everything).
    ///
    /// The model is authored in vehicle space with its origin at the hull origin, so it is simply
    /// parented to the vehicle root. Only the turret group is re-parented, to the game turret node,
    /// so it turns with the real turret.
    /// </summary>
    public static class FullVehicleSwap
    {
        // switch: true = OBJ-derived hull (per-part MTL materials), false = original parts hull
        public static readonly bool UseObjHull = false; // use the original parts hull, only repainted
        public static readonly string BundleFile = UseObjHull ? "t72b3a_parts_obj" : "t72b3a_parts";
        public static readonly string HullPrefab = UseObjHull ? "assets/t72b3turret/b3a_hull_obj.prefab" : "assets/t72b3turret/b3a_hull2.prefab";
        // the prefab that ALREADY worked with the measured Fit() placement (48 turret parts)
        /// turret work is shelved: no turret prefab is spawned at all, so the tracks can be fixed alone
        public const bool SpawnTurret = true;
        public const string TurretPrefab = "assets/t72b3turret/t72b3a_turret_new.prefab";
        // The separate turret rig supplies the moving upper assembly.
        public const bool HullIsWholeVehicle = false;
        // Vehicle-local datum for b3a_hull2. Both supported stock pivots are
        // at +1.057136 m. The verified 0.2.9 level pose put the model origin
        // at +0.041856 m and its rest tread at -0.008144 m before suspension.
        private const float HullOriginY = .041856f;
        public const string TracksPrefab = "assets/t72b3turret/b3a_tracks.prefab";
        private static AssetBundle bundle;
        /// <summary>NOT used: an AssetBundle cannot be loaded twice from the same file. The bundle object survives
        /// scene changes, so the static reference is kept on purpose (clearing it made every later load fail).</summary>
        public static void ResetStatics()
        {
        }

        // Never sweep the scene for a model name: every converted vehicle uses
        // this same name. A global sweep made mission vehicles delete each
        // other's hulls, then rebuild them again on the next mount pass.
        internal static int RetireOwnedHullDuplicates(Vehicle owner, GameObject keep)
        {
            if (owner == null)
                return 0;
            int retired = 0;
            foreach (var t in owner.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.gameObject == keep || !t.name.StartsWith("B3A HULL (swap)"))
                    continue;
                if (t.GetComponentInParent<Vehicle>(true) != owner)
                    continue;
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(t.gameObject);
                else
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                retired++;
            }

            return retired;
        }

        /// <summary>True when the vehicle already carries the replacement model.</summary>
        public static bool IsDone(Vehicle vic)
        {
            if (vic == null)
                return true;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                if (t != null && (t.name == "B3A HULL (swap)" || t.name == "T72B3A FULL" || t.name == "T72B3A_HULL"))
                    return true;
            return false;
        }

        /// <summary>Slash separated path of a transform, used to tell rig nodes from visuals.</summary>
        private static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            var p = t.parent;
            while (p != null)
            {
                sb.Insert(0, p.name + "/");
                p = p.parent;
            }

            return sb.ToString();
        }

        /// <summary>
        /// Mirrors GHPC-T90A: hide the named stock visuals, keep the skinned hull that carries the
        /// running gear, then parent the model hull / turret to the game mesh bones with identity
        /// local transforms. No bounds maths, no offsets, no track surgery.
        /// </summary>
        private static bool LegacyT90Swap(Vehicle vic)
        {
            ModLog.Trace("[Swap] stage 2: loading prefabs");
            var hullPrefab = bundle.LoadAsset<GameObject>(HullPrefab);
            var turretPrefab = bundle.LoadAsset<GameObject>(TurretPrefab);
            if (hullPrefab == null || turretPrefab == null)
                return false;
            var root = vic.transform;
            var meshHull = root.Find("---MESH---/HULL");
            var meshTurret = root.Find("---MESH---/HULL/TURRET");
            if (meshHull == null || meshTurret == null)
            {
                MelonLogger.Warning("[FullSwap] MESH bones missing, falling back");
                return false;
            }

            int hidden = 0;
            string[] stockNames =
            {
                "t72m1_hull",
                "t72m1_turret",
                "t72m1_skin_turret",
                "lp_turret_cables001",
                "equipment",
                "t72m hull net",
                "t72m turret net",
                "t72m gun net",
                "roundels_72m",
                "roundels_72m1",
                "bustle_number_3digit",
                "bustle_number_4digit",
                "nsv_mount",
                "lp_r123",
            };
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("skin_hull"))
                    continue; // stock tracks are hidden too: they cannot follow our rig
                if (System.Array.IndexOf(stockNames, n) < 0)
                    continue;
                r.enabled = false;
                hidden++;
            }

            int zeroed = 0;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                    continue;
                if (!smr.name.ToLowerInvariant().Contains("skin_hull"))
                    continue;
                foreach (var bone in smr.bones)
                {
                    if (bone == null)
                        continue;
                    string bn = bone.name.ToLowerInvariant();
                    if (!(bn == "fender_l" || bn == "fender_r" || bn == "flaps" || bn.StartsWith("gill_") || bn.StartsWith("skirt_")))
                        continue;
                    bone.localScale = Vector3.zero;
                    zeroed++;
                }
            }

            var hull = UnityEngine.Object.Instantiate(hullPrefab);
            hull.name = "T72B3A_HULL";
            hull.transform.SetParent(meshHull, false);
            hull.transform.localPosition = Vector3.zero;
            hull.transform.localRotation = hullPrefab.transform.localRotation;
            ModLog.Trace("[HULLROT] prefab=" + hullPrefab.transform.localRotation.eulerAngles.ToString("0.0") + " applied=" + hull.transform.localRotation.eulerAngles.ToString("0.0") + " world=" + hull.transform.rotation.eulerAngles.ToString("0.0") + " parentWorld=" + (hull.transform.parent == null ? "-" : hull.transform.parent.rotation.eulerAngles.ToString("0.0")) + " hullFwd=" + hull.transform.forward.ToString("0.00") + " vicFwd=" + vic.transform.forward.ToString("0.00"));
            // keep the prefab scale: the whole-vehicle rig is authored at 0.025 and forcing 1 made it giant
            hull.transform.localScale = hullPrefab.transform.localScale;
            Physics.SyncTransforms();
            // model wheels become followers of the game suspension bones first, so the chain
            // binder has something real to attach the track loop to
            // model wheels are left visible for alignment; Num0 hides them once the stock gear fits
            // take the chain bones over so the skinned track loop wraps the model wheels
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
            // keep TrackedWheelNodeConfig alive: the game's track solver depends on it
            }

            var binder = hull.AddComponent<TrackBinder>();
            binder.vic = vic;
            binder.hull = hull;
            NormaliseWheelOffsets(vic);
            ModLog.Trace("[FullSwap] T90A-style swap done: hidden=" + hidden + " bones=" + zeroed + " hullUnder=" + meshHull.name + " turretUnder=" + meshTurret.name);
            return true;
        }

        /// <summary>
        /// The stock wheel visuals place themselves using Wheel.rimOffset (and the per-hit lateral
        /// offset), so a wheel authored with a different rim offset sits inboard of the others.
        /// The median value is applied to every wheel so the running gear lines up.
        /// </summary>
        private static void NormaliseWheelOffsets(Vehicle vic)
        {
            var rims = new System.Collections.Generic.List<float>();
            var comps = new System.Collections.Generic.List<MonoBehaviour>();
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                var type = mb.GetType();
                if (type.Name != "WheelController")
                    continue;
                var wf = type.GetField("wheel");
                if (wf == null)
                    continue;
                object boxed = wf.GetValue(mb);
                if (boxed == null)
                    continue;
                var rf = boxed.GetType().GetField("rimOffset");
                if (rf == null)
                    continue;
                rims.Add((float)rf.GetValue(boxed));
                comps.Add(mb);
            }

            if (rims.Count < 3)
                return;
            rims.Sort();
            float median = rims[rims.Count / 2];
            ModLog.Trace("[FullSwap] rim offsets min=" + rims[0].ToString("0.000") + " max=" + rims[rims.Count - 1].ToString("0.000") + " median=" + median.ToString("0.000"));
            int applied = 0;
            foreach (var mb in comps)
            {
                var type = mb.GetType();
                var wf = type.GetField("wheel");
                object boxed = wf.GetValue(mb);
                var rf = boxed.GetType().GetField("rimOffset");
                rf.SetValue(boxed, median);
                wf.SetValue(mb, boxed);
                applied++;
            }

            ModLog.Trace("[FullSwap] rim offsets normalised on " + applied + " wheels");
        }

        /// <summary>
        /// Route 1: the chain follows whatever transforms are in _followedWheelNodes. Those were
        /// built from the stock wheel nodes at Awake, so they describe the old layout. This creates
        /// driver transforms that sit on the model wheels (plus the suspension delta each frame) and
        /// points the follow list at them, then forces the batch handler to rebuild its arrays.
        /// </summary>
        private static void RebuildTrackFollow(Vehicle vic, GameObject hull)
        {
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                var type = mb.GetType();
                if (type.Name != "TrackedWheelNodeConfig")
                    continue;
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
                var followed = type.GetField("_followedWheelNodes", F);
                if (followed == null)
                    continue;
                var arr = followed.GetValue(mb) as Transform[];
                if (arr == null || arr.Length == 0)
                    continue;
                // drivers live under the model so they travel with it
                var drivers = new Transform[arr.Length];
                for (int i = 0; i < arr.Length; i++)
                {
                    var go = new GameObject("B3A_CHAIN_DRIVER_" + i);
                    go.transform.SetParent(hull.transform, true);
                    if (arr[i] != null)
                        go.transform.position = arr[i].position;
                    drivers[i] = go.transform;
                }

                followed.SetValue(mb, drivers);
                var driver = hull.AddComponent<ChainFollowDriver>();
                driver.build(vic, hull, drivers);
                ModLog.Trace("[FullSwap] chain drivers=" + drivers.Length);
            }
        }

        private static bool EnsureBundle()
        {
            if (bundle != null)
                return true;
            try
            {
                string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(FullVehicleSwap).Assembly.Location) ?? "", "T72B3A");
                string path = System.IO.Path.Combine(dir, BundleFile);
                if (!System.IO.File.Exists(path))
                {
                    MelonLogger.Warning("[FullSwap] bundle missing: " + path);
                    return false;
                }

                bundle = AssetBundle.LoadFromFile(path);
                ModLog.Trace("[FullSwap] bundle " + (bundle != null ? "loaded" : "failed"));
                return bundle != null;
            }
            catch (Exception e)
            {
                MelonLogger.Warning("[FullSwap] bundle error: " + e.Message);
                return false;
            }
        }

        private static readonly bool UseRigged = false; // use the parts hull that already sits and moves correctly    // dm skeleton route: 207 skinned meshes, 115 wheel bones
        /// <summary>
        /// Spawns the rigged model (armature + skinned wheels/tracks) and hides every stock visual.
        /// The armature gives the runtime individual bones for arms, wheels and track links.
        /// </summary>
        private static bool SwapRigged(Vehicle vic)
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(FullVehicleSwap).Assembly.Location) ?? "", "T72B3A");
            string path = System.IO.Path.Combine(dir, "t72b3a_dmrig");
            if (!System.IO.File.Exists(path))
                return false;
            var ab = AssetBundle.LoadFromFile(path);
            if (ab == null)
                return false;
            var prefab = ab.LoadAsset<GameObject>("assets/t72b3turret/b3a_dmrig.prefab");
            if (prefab == null)
            {
                MelonLogger.Warning("[FullSwap] rigged prefab missing");
                return false;
            }

            // one stock material is remembered: it is known to render with the game shaders
            int stockLayer = -1;
            Material stockMat = null;
            bool Probed = false;
            MaterialPropertyBlock stockBlock = null;
            foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (stockLayer < 0)
                    stockLayer = r.gameObject.layer;
                if (stockMat == null && r.sharedMaterial != null)
                {
                    stockMat = r.sharedMaterial;
                    stockBlock = new MaterialPropertyBlock();
                    r.GetPropertyBlock(stockBlock);
                }

                r.enabled = false;
            }

            // parent to the same visual node the stock hull used, then push it onto the vehicle
            Transform host = null;
            foreach (var t2 in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t2 != null && t2.name == "HULL" && t2.parent != null && t2.parent.name == "---MESH---")
                {
                    host = t2;
                    break;
                }
            }

            var go = UnityEngine.Object.Instantiate(prefab);
            go.name = "B3A RIGGED (swap)";
            // the vehicle root is the transform the game keeps in sync with physics; the visual
            // nodes under ---MESH--- are only re-positioned for some vehicles
            go.transform.SetParent(vic.transform, false);
            go.transform.localPosition = Vector3.zero;
            // the FBX now exports with -Z forward / Y up, matching Unity, so no extra rotation
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Physics.SyncTransforms();
            // chain bones live inside the rigged model, so the track driver is attached to it
            // GHPC merges every vehicle renderer at Start and drops the originals, which throws away
            // the prefab materials. MeshMergeModifier marks an object to be handled separately, so it
            // is added to the model root before the merger runs.
            var mergeMod = System.Type.GetType("GHPC.MeshMerger.MeshMergeModifier, Assembly-CSharp");
            if (mergeMod != null && go.GetComponent(mergeMod) == null)
            {
                go.AddComponent(mergeMod);
                ModLog.Trace("[FullSwap] MeshMergeModifier added to the model root");
            }
            else
            {
                MelonLogger.Warning("[FullSwap] MeshMergeModifier not found");
            }

            // materials are pulled straight out of the bundle and applied at runtime: assigning them
            // inside the prefab does not survive the bake, so the prefab ships with no material at all
            var bundled = ab.LoadAllAssets<Material>();
            if (bundled != null && bundled.Length > 0)
            {
                Material bodyMat = null, turretMat = null, gunMat = null, known = null;
                foreach (var m in bundled)
                {
                    if (m == null)
                        continue;
                    string mn = m.name.ToLowerInvariant();
                    if (known == null && mn.Contains("arenaaps"))
                        known = m;
                    if (bodyMat == null && mn.Contains("1989_body"))
                        bodyMat = m;
                    else if (turretMat == null && mn.Contains("2011"))
                        turretMat = m;
                    else if (gunMat == null && mn.Contains("barrel"))
                        gunMat = m;
                }

                int set = 0;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    string rn = r.name.ToLowerInvariant();
                    // prefer our own textured materials; the APS one is only a fallback
                    Material pick = bodyMat != null ? bodyMat : known;
                    if (rn.Contains("turret_"))
                        pick = turretMat != null ? turretMat : bodyMat;
                    else if (rn.Contains("barrel") || rn.Contains("gun"))
                        pick = gunMat != null ? gunMat : bodyMat;
                    if (pick == null)
                        continue;
                    int slots = r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length;
                    var arr = new Material[slots];
                    for (int i = 0; i < slots; i++)
                        arr[i] = pick;
                    r.sharedMaterials = arr;
                    set++;
                }

                ModLog.Trace("[FullSwap] bundle materials=" + bundled.Length + " applied=" + set);
            }

            if (false && stockMat != null)
            {
                int repainted = 0;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    var mats = new Material[r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = stockMat;
                    r.sharedMaterials = mats;
                    if (stockBlock != null)
                        r.SetPropertyBlock(stockBlock); // camo parameters live here
                    repainted++;
                }

                ModLog.Trace("[FullSwap] stock material applied to " + repainted + " renderers");
                ModLog.Trace("[FullSwap] stock shader=" + (stockMat.shader != null ? stockMat.shader.name : "null"));
                var stockTexture = B3ANativeMaterial.BaseMap(stockMat);
                ModLog.Trace("[FullSwap] stock tex=" + (stockTexture != null ? stockTexture.name : "null"));
            }

            // the model tracks never worked: drop them, the wheels are what we use
            int tracksOff = 0;
            foreach (var tr in go.GetComponentsInChildren<Renderer>(true))
            {
                if (tr == null)
                    continue;
                if (!tr.name.ToLowerInvariant().Contains("track"))
                    continue;
                tr.enabled = false;
                tracksOff++;
            }

            ModLog.Trace("[FullSwap] model tracks removed: " + tracksOff);
            // disabled: it groups the wheels under its own holders; BoneMirror drives them now
            // var spinRig = go.AddComponent<WheelLocalDriver>();
            // spinRig disabled
            // back to the configuration that visibly worked: whole-model seating + spin only
            var alignBack = go.AddComponent<AlignSelf>();
            alignBack.vehicle = vic.transform;
            // FollowLegacyHull overrode the seat every frame; the seat now owns placement
            // seat exactly like the stock hull: same parent, same local transform
            Transform stockHull = null;
            foreach (var st in vic.GetComponentsInChildren<Transform>(true))
            {
                if (st == null)
                    continue;
                string sn = st.name.ToLowerInvariant();
                if (sn.Contains("skin_hull") || sn == "hull")
                {
                    stockHull = st;
                    break;
                }
            }

            if (stockHull != null)
            {
                go.transform.SetParent(stockHull.parent, false);
                go.transform.localPosition = stockHull.localPosition;
                go.transform.localRotation = stockHull.localRotation;
                go.transform.localScale = Vector3.one;
                ModLog.Trace("[FullSwap] model seated on stock hull node: " + stockHull.name + " local=" + stockHull.localPosition.ToString("0.00"));
            }
            else
            {
                var alignSelf = go.AddComponent<AlignSelf>();
                alignSelf.vehicle = vic.transform;
            }

            var chainDrive = go.AddComponent<TrackChainDriver>();
            chainDrive.vehicle = vic.transform;
            chainDrive.hull = go;
            // the vehicle cameras render the stock tank on its own layer; a layer-0 model is culled
            if (stockLayer >= 0)
            {
                foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                    if (tr != null)
                        tr.gameObject.layer = stockLayer;
                ModLog.Trace("[FullSwap] model layer set to " + stockLayer);
            }

            // assign the textured materials from the bundle (the prefab ships with FBX defaults)
            {
                var mats = ab.LoadAllAssets<Material>();
                Material body = null, turret = null, gun = null;
                foreach (var m in mats)
                {
                    if (m == null)
                        continue;
                    string mn = m.name.ToLowerInvariant();
                    if (body == null && mn.Contains("1989_body"))
                        body = m;
                    else if (turret == null && mn.Contains("2011_2017"))
                        turret = m;
                    else if (gun == null && mn.Contains("barrel"))
                        gun = m;
                }

                int painted = 0;
                if (body != null)
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null)
                            continue;
                        string rn = r.name.ToLowerInvariant();
                        Material pick = rn.Contains("turret") && turret != null ? turret : (rn.Contains("barrel") && gun != null ? gun : body);
                        int n = r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length;
                        var arr = new Material[n];
                        for (int i = 0; i < n; i++)
                            arr[i] = pick;
                        r.sharedMaterials = arr;
                        painted++;
                    }
                }

                ModLog.Trace("[FullSwap] materials=" + mats.Length + " painted=" + painted);
            }

            // hide only the legacy hull (white, no materials) so the rigged model is what we see
            int legacyHidden = 0;
            foreach (var t2 in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t2 == null || !t2.name.StartsWith("B3A HULL"))
                    continue;
                foreach (var r2 in t2.GetComponentsInChildren<Renderer>(true))
                {
                    if (r2 != null && r2.enabled)
                    {
                        r2.enabled = false;
                        legacyHidden++;
                    }
                }
            }

            ModLog.Trace("[FullSwap] legacy hull renderers hidden: " + legacyHidden);
            // seating offset measured when the legacy hull was aligned to the rig (0.524, 0, 0.168)
            go.transform.position += vic.transform.TransformVector(new Vector3(0.52f, 0f, 0.17f));
            ModLog.Trace("[FullSwap] model seated with legacy offset");
            // everything that still carries a non-model material is leftover stock geometry: hide it
            {
                int hidden = 0;
                foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled)
                        continue;
                    var m = r.sharedMaterial;
                    bool ours = m != null && m.name.StartsWith("M_");
                    if (ours)
                        continue;
                    r.enabled = false;
                    hidden++;
                }

                ModLog.Trace("[FullSwap] unpainted leftovers hidden: " + hidden);
            }

            // var moveProbe = go.AddComponent<MoveProbe>();
            // removed probe: moveProbe.vehicle = vic.transform;
            var hideLegacy = go.AddComponent<HideLegacyHull>();
            hideLegacy.vehicle = vic.transform;
            // FollowLegacyParent retired: parenting straight to the vehicle root is enough
            // var who = go.AddComponent<WhoProbe>();
            // who.vehicle = vic.transform;
            // var residue = go.AddComponent<ResidueProbe>();
            // residue.vehicle = vic.transform;
            // var probe = go.AddComponent<MaterialProbe>();
            go.AddComponent<ModelVisibility>();
            // ScaleFix removed: the export has unit scale baked in
            var align = go.AddComponent<AlignToVehicle>();
            align.vehicle = vic.transform;
            ModLog.Trace("[FullSwap] rigged model spawned, skins=" + go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length);
            return true;
        }

        private static Transform FindHullRig(Transform vehicle)
        {
            // Pick the outer rig, never a similarly named interior or LOD bone.
            var rig = vehicle.Find("T72M_skirts_rig/HULL") ?? vehicle.Find("---MESH---/HULL");
            if (rig == null)
            {
                foreach (Transform child in vehicle)
                {
                    if (!child.name.EndsWith("_rig", StringComparison.OrdinalIgnoreCase))
                        continue;
                    rig = child.Find("HULL");
                    if (rig != null)
                        break;
                }
            }

            return rig != null ? rig : vehicle;
        }

        internal static Transform MountHull(Transform vehicle, GameObject hull, GameObject prefab)
        {
            var rig = FindHullRig(vehicle);
            // Keep the rig's lateral and longitudinal registration. Only the visual
            // child moves, along the vehicle's own up axis. Hidden skinned meshes
            // can have stale or expanded bounds while the mission is loading.
            var model = hull.transform;
            model.SetParent(rig, false);
            model.localRotation = prefab.transform.localRotation;
            model.localScale = prefab.transform.localScale;
            float pivotY = vehicle.InverseTransformPoint(rig.position).y;
            model.localPosition = rig.InverseTransformVector(vehicle.TransformVector(Vector3.up * (HullOriginY - pivotY)));
            var driver = hull.GetComponent<WheelLocalDriver>() ?? hull.AddComponent<WheelLocalDriver>();
            driver.vehicle = vehicle;
            driver.hull = hull;
            driver.terrain = true;
            driver.useGameNodes = false;
            foreach (var part in hull.GetComponentsInChildren<Renderer>(true))
            {
                string name = part.name.ToLowerInvariant();
                if (name.Contains("wheel") || name.Contains("sprocket") || name.Contains("roll"))
                    part.enabled = true;
            }

            ModLog.Trace("[FullSwap] mount owner=" + vehicle.name + " rig=" + rig.parent?.name + " pivotY=" + pivotY.ToString("F4") + " modelY=" + vehicle.InverseTransformPoint(model.position).y.ToString("F4"));
            return rig;
        }

        public static bool TrySwap(Vehicle vic)
        {
            // a managed exception inside the swap is logged instead of tearing down the loader
            try
            {
                return TrySwapInner(vic);
            }
            catch (System.Exception e)
            {
                MelonLoader.MelonLogger.Error("[FullSwap] swap threw: " + e.GetType().Name + " " + e.Message + " | STACK: " + e.StackTrace);
                ModLog.Trace("[Swap] EXCEPTION " + e);
                return false;
            }
        }

        private static bool TrySwapInner(Vehicle vic)
        {
            if (vic == null || IsDone(vic))
                return false;
            ModLog.Trace("[Swap] stage 1: entry");
            if (!EnsureBundle())
            {
                ModLog.Trace("[Swap] stage 1: bundle missing");
                return false;
            }

            if (UseRigged && SwapRigged(vic))
                return true;
            // T90A path stays OFF: our model origin does not match ---MESH---/HULL, so attaching
            // with identity locals lifted the hull off the running gear. The previous arrangement
            // (hull aligned on the rig, model wheels bound, chain binder) is used instead.
            // T-90A derived code removed from the active path
            ModLog.Trace("[Swap] stage 2: loading prefabs");
            var hullPrefab = bundle.LoadAsset<GameObject>(HullPrefab);
            var turretPrefab = bundle.LoadAsset<GameObject>(TurretPrefab);
            if (hullPrefab == null || turretPrefab == null)
            {
                MelonLogger.Warning("[FullSwap] prefabs not found (hull=" + (hullPrefab != null) + ", turret=" + (turretPrefab != null) + ")");
                return false;
            }

            ModLog.Trace("[Swap] stage 3: locating rig nodes");
            var nativeTurret = FindNativeTurret(vic);
            var rigTurret = ResolveTurretRig(vic, nativeTurret);
            if (rigTurret == null)
            {
                MelonLogger.Warning("[FullSwap] no rig TURRET node, skipping");
                return false;
            }

            int hidden = 0;
            foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                // never hide the rigged replacement model (the legacy path runs after the swap)
                bool rigged = false;
                for (var t2 = r.transform; t2 != null; t2 = t2.parent)
                    if (t2.name.StartsWith("B3A RIGGED"))
                    {
                        rigged = true;
                        break;
                    }

                if (rigged)
                    continue;
                // the vanilla running gear is SHORTER than our model, so it is hidden again and our own
                // wheels (WheelLocalDriver terrain follow) provide the running gear
                string rn0 = r.gameObject.name.ToLowerInvariant();
                // keep the stock tracks (manual architecture): the model's own tracks are a rigid loop
                if (rn0.Contains("track"))
                    continue;
                r.enabled = false;
                hidden++;
            }

            // hard-hide anything track related, regardless of the stock name list
            int trackHidden = 0;
            foreach (var tr in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (tr == null || !tr.enabled)
                    continue;
                if (!tr.gameObject.name.ToLowerInvariant().Contains("track"))
                    continue;
                tr.enabled = false;
                trackHidden++;
            }

            ModLog.Trace("[FullSwap] hid " + hidden + " stock renderers (whole vehicle), tracks hidden=" + trackHidden);
            ModLog.Trace("[Swap] stage 4: stock visuals hidden");
            {
                // which stock visuals belong to the game running-gear skin (must stay visible) vs shells
                int n = 0;
                foreach (var smr in vic.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr == null)
                        continue;
                    if (n++ < 10)
                        ModLog.Trace("[StockRenderDump] SMR " + PathOf(smr.transform) + " enabled=" + smr.enabled + " bones=" + smr.bones.Length);
                }

                int m = 0;
                foreach (var mr in vic.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null)
                        continue;
                    if (m++ < 24)
                        ModLog.Trace("[StockRenderDump] MR  " + PathOf(mr.transform));
                }

                ModLog.Trace("[StockRenderDump] skinnedMeshes=" + n + " meshRenderers=" + m);
            }

            // stock tracks stay hidden: showing them made the vehicle sink into the ground
            ModLog.Trace("[Swap] stage 4b: before hull spawn");
            // 3. spawn the chassis and put it where the stock hull sits
            var hull = UnityEngine.Object.Instantiate(hullPrefab);
            hull.name = "B3A HULL (swap)";
            // a second, unpositioned copy of the swap model was left at the scene origin (logged as
            // centreY闂? / hits=0 alongside the real wheels). Remove every stray copy.
            {
                int strays = 0;
                strays = RetireOwnedHullDuplicates(vic, hull);
                ModLog.Trace("[FullSwap] stray hull copies removed=" + strays);
                ModLog.Trace("[Swap] stage 5: hull instantiated");
            }

            var rigHull = MountHull(vic.transform, hull, hullPrefab);
            Physics.SyncTransforms();
            // 4. spawn the turret in the same authored space, then bind it under the rig turret
            // with worldPositionStays so it keeps its pose but inherits the game turret rotation
            GameObject turret;
            if (HullIsWholeVehicle)
            {
                turret = new GameObject("B3A TURRET (placeholder)");
            }
            else
            {
                turret = UnityEngine.Object.Instantiate(turretPrefab);
            }

            turret.name = "B3A TURRET (swap)";
            // TurretMeshArmour disabled: it disturbed the confirmed composite mounting; will be redone separately
            // SHIELD ORIENTATION: the shield (ex_decor_12) was stored with identity rotation while every other
            ModLog.Info("[Stage] turret created");
            // part of the turret (e.g. roll_02) uses rot=(270,90,0) at the same position and scale. Copy that
            // convention so the canvas sits on the gun root instead of sticking out.
            {
                Transform reference = null, shield = null;
                foreach (var t in turret.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (n.Contains("roll_02") && reference == null)
                        reference = t;
                    if (n.Contains("ex_decor_12") && shield == null)
                        shield = t;
                }

                if (shield != null)
                {
                    if (reference != null)
                    {
                        shield.localPosition = reference.localPosition;
                        shield.localRotation = reference.localRotation;
                        shield.localScale = reference.localScale;
                        ModLog.Trace("[Shield] aligned to " + reference.name + " rot=" + shield.localRotation.eulerAngles.ToString("0.0"));
                    }
                    else
                        ModLog.Trace("[Shield] reference roll_02 not found");
                }
                else
                    ModLog.Trace("[Shield] ex_decor_12 not found in turret prefab");
            }

            // The turret prefab ships with many renderers disabled.
            {
                // the stock vehicle shader is "Standard (FLIR)": take any stock material as the fallback
                Material stockTurretMat = null;
                foreach (var sr in vic.GetComponentsInChildren<Renderer>(true))
                    if (sr != null && sr.sharedMaterial != null && sr.sharedMaterial.shader != null)
                    {
                        stockTurretMat = sr.sharedMaterial;
                        break;
                    }

                // the turret prefab is a full copy of the rig: only TUR_* and GUN_* belong on the turret,
                // everything else (HUL_*, ringseg_*) must stay hidden or a second whole vehicle appears
                int trOn = 0, matFix = 0, layerFix = 0, othersOff = 0;
                int stockLayer = 0;
                foreach (var sr in vic.GetComponentsInChildren<Renderer>(true))
                    if (sr != null && sr.gameObject.name.ToLowerInvariant().Contains("hull"))
                    {
                        stockLayer = sr.gameObject.layer;
                        break;
                    }

                // the prefab is a whole-model copy: keep its AUTHORED on/off state (that is the validated
                // 48-part turret) and only make sure no track/hull leftovers are visible
                foreach (var r in turret.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r is ParticleSystemRenderer)
                        continue;
                    string rn2 = r.name.ToLowerInvariant();
                    if (rn2.Contains("track") || rn2.StartsWith("hul_") || rn2.Contains("suspension") || rn2.Contains("wheel"))
                    {
                        if (r.enabled)
                        {
                            r.enabled = false;
                            othersOff++;
                        }

                        continue;
                    }

                    if (r.enabled)
                        trOn++;
                    if (r.gameObject.layer != stockLayer)
                    {
                        r.gameObject.layer = stockLayer;
                        layerFix++;
                    }
                }

                ModLog.Trace("[FullSwap] turret parts keptOn=" + trOn + " leftoversOff=" + othersOff + " layerFix=" + layerFix);
            }

            // CLEAN BASELINE: no custom track deformation. Remove every artifact from the earlier attempts
            // and leave the authored loops exactly as the artist placed them.
            {
                int cleaned = 0;
                var doomed = new System.Collections.Generic.List<GameObject>();
                foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    string tn = t.name.ToLowerInvariant();
                    if (tn.StartsWith("b3a_belt_") || tn.EndsWith("_belt") || tn == "track_probe")
                        doomed.Add(t.gameObject);
                }

                foreach (var g in doomed)
                {
                    UnityEngine.Object.Destroy(g);
                    cleaned++;
                }

                int shown = 0;
                foreach (var smrC in hull.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smrC == null)
                        continue;
                    string mnC = (smrC.gameObject.name + "|" + (smrC.sharedMesh != null ? smrC.sharedMesh.name : "")).ToLowerInvariant();
                    if (!mnC.Contains("track"))
                        continue;
                    foreach (var c in smrC.GetComponents<TrackBoneRoll>())
                    {
                        c.enabled = false;
                        UnityEngine.Object.Destroy(c);
                    }

                    foreach (var c in smrC.GetComponents<TrackSkinGameNodes>())
                    {
                        c.enabled = false;
                        UnityEngine.Object.Destroy(c);
                    }

                    foreach (var c in smrC.GetComponents<TrackScroll>())
                    {
                        c.enabled = false;
                        UnityEngine.Object.Destroy(c);
                    }

                    foreach (var c in smrC.GetComponents<ProceduralTrack>())
                    {
                        c.enabled = false;
                        UnityEngine.Object.Destroy(c);
                    }

                    smrC.gameObject.transform.localPosition = Vector3.zero;
                    smrC.gameObject.transform.localRotation = Quaternion.identity;
                    smrC.gameObject.transform.localScale = Vector3.one;
                    smrC.enabled = true;
                    {
                        string wn = "";
                        int wc2 = 0;
                        if (smrC.bones != null)
                            foreach (var bb in smrC.bones)
                            {
                                if (bb == null)
                                    continue;
                                string ln = bb.name.ToLowerInvariant();
                                if (ln.Contains("wheel"))
                                {
                                    if (wc2 < 8)
                                        wn += bb.name + " ";
                                    wc2++;
                                }
                            }

                        ModLog.Trace("[Tracks] smrWheelBones=" + wc2 + " sample: " + wn);
                    }

                    {
                        string bn3 = "";
                        int bi3 = 0;
                        if (smrC.bones != null)
                            foreach (var bb in smrC.bones)
                            {
                                if (bb == null)
                                    continue;
                                if (bi3++ < 14)
                                    bn3 += bb.name + " ";
                            }

                        ModLog.Trace("[Tracks] smrBones(" + (smrC.bones != null ? smrC.bones.Length : 0) + "): " + bn3);
                    }

                    // drive the model own track bones from the idler / sprocket / road wheels
                    // baked animation clip drives the ring bones (no runtime bone math)
                    TrackScroll ts = null;
                    // belt follows the wheels: parent-space delta added to each ring bone rest pose
                    var emd2 = hull.AddComponent<EmtrTrackDriver>();
                    emd2.vehicle = vic.transform;
                    emd2.isLeft = mnC.Contains("track_l") || mnC.Contains("_l_");
                    if (smrC.name == "track_l" || smrC.name == "track_r")
                        emd2.Track = smrC;
                    ts = smrC.gameObject.AddComponent<TrackScroll>();
                    ts.vehicle = vic.transform;
                    ts.followWheels = false; // EmtrTrackDriver owns deformation; do not translate the entire loop too.
                    ts.isLeft = mnC.Contains("track_l") || mnC.Contains("_l_");
                    shown++;
                }

                ModLog.Trace("[Tracks] clean baseline: destroyed=" + cleaned + " tracks=" + shown);
            }

            // whole-vehicle mode: reveal the turret and gun parts that live inside the hull model
            if (HullIsWholeVehicle)
            {
                int turOn = 0, ghostsOff = 0;
                Vector3 vicPos = vic.transform.position;
                foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    string rn = r.name.ToLowerInvariant();
                    if (!(rn.StartsWith("tur_") || rn.StartsWith("gun_")))
                        continue;
                    // the model carries duplicate copies parked far from the vehicle: never show those
                    if (Vector3.Distance(r.bounds.center, vicPos) > 8f)
                    {
                        r.enabled = false;
                        ghostsOff++;
                        continue;
                    }

                    r.enabled = true;
                    turOn++;
                }

                ModLog.Trace("[FullSwap] whole-vehicle turret parts enabled: " + turOn + " ghostsOff=" + ghostsOff);
                {
                    Vector3 tc = Vector3.zero;
                    int tn2 = 0;
                    foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || !r.enabled)
                            continue;
                        if (!r.name.ToLowerInvariant().StartsWith("tur_"))
                            continue;
                        tc += r.bounds.center;
                        tn2++;
                    }

                    if (tn2 > 0)
                        tc /= tn2;
                    int shown2 = 0;
                    foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null)
                            continue;
                        if (!r.name.ToLowerInvariant().StartsWith("gun_"))
                            continue;
                        ModLog.Trace("[GunParts] " + r.name + " enabled=" + r.enabled + " pos=" + r.bounds.center.ToString("F1") + " distTurret=" + Vector3.Distance(r.bounds.center, tc).ToString("F1"));
                        if (++shown2 >= 10)
                            break;
                    }

                    ModLog.Trace("[GunParts] turretCentre=" + tc.ToString("F1") + " listed=" + shown2);
                    // which bones sit far from the vehicle? those drag their skinned vertices away
                    int far = 0;
                    foreach (var smr in hull.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (smr == null || smr.bones == null)
                            continue;
                        foreach (var b in smr.bones)
                        {
                            if (b == null)
                                continue;
                            float d3 = Vector3.Distance(b.position, tc);
                            if (d3 <= 4f)
                                continue;
                            ModLog.Trace("[FarBone] " + b.name + " pos=" + b.position.ToString("F1") + " dist=" + d3.ToString("F1") + " inSMR=" + smr.name);
                            if (++far >= 12)
                                break;
                        }

                        if (far >= 12)
                            break;
                    }

                    ModLog.Trace("[FarBone] total=" + far);
                }
            }

            // hide every STOCK renderer still under the game turret/gun nodes
            {
                int stockOff = 0;
                foreach (var r in rigTurret.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled)
                        continue;
                    if (hull != null && r.transform.IsChildOf(hull.transform))
                        continue;
                    r.enabled = false;
                    stockOff++;
                }

                ModLog.Trace("[FullSwap] stock turret/gun renderers hidden: " + stockOff);
            }

            var spin = hull.AddComponent<SpinMaster>();
            spin.vehicle = vic.transform;
            // bone-driven prefab: keep its own transform untouched, otherwise the bone chain
            // (which carries every part offset) collapses and the turret scatters
            // the prefab root is authored at the Blender origin: worldPositionStays=true parked it at the
            // world origin far from the hull, so place it at the hull local origin in the hull scale
            // the hull prefab still embeds its own turret/gun parts: hide them, the separate turret prefab
            // provides the visual turret now
            {
                int hullTurOff = 0;
                foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    string rn = r.name.ToLowerInvariant();
                    if (!(rn.StartsWith("tur_") || rn.StartsWith("gun_")))
                        continue;
                    r.enabled = false;
                    hullTurOff++;
                }

                ModLog.Trace("[FullSwap] hull embedded turret parts hidden: " + hullTurOff);
            }

            // All visual followers must use the same owner and animated hierarchy.
            {
                // Seat on the measured bearing centre; TurretYaw separates the
                // authored rest inclination from the native traverse rotation.
                turret.transform.SetParent(hull.transform, true);
                turret.transform.localScale = Vector3.one;
                MeshPieceArmour.AttachTurretRoot(turret.transform);
                Physics.SyncTransforms();
                Transform ringB = null;
                foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name == "bone_turret")
                    {
                        ringB = t;
                        break;
                    }

                var ty2 = turret.AddComponent<TurretYaw>();
                ty2.gameTurret = rigTurret;
                if (nativeTurret != null && nativeTurret.Turret.transform == rigTurret)
                    ty2.nativeTurret = nativeTurret;
                ty2.ringBone = ringB;
                ty2.hull = hull.transform;
                var trsT = turret.GetComponentsInChildren<Renderer>(true);
                int onT = 0;
                foreach (var rT in trsT)
                    if (rT != null && rT.enabled)
                        onT++;
                // our own gun driver (14:58 baseline restored); the mount-follow experiment is retired
                var gbf = turret.AddComponent<GunBarrelFollow>();
                gbf.turret = turret.transform;
                var gameGunNode2 = rigTurret.Find("GUN");
                if (gameGunNode2 == null && ty2.nativeTurret != null)
                    gameGunNode2 = ty2.nativeTurret.Gun.transform;
                gbf.gameGun = gameGunNode2;
                var coax = turret.AddComponent<CoaxGunFollow>();
                coax.turret = turret.transform;
                ModLog.Info("[Stage] before muzzle/armor");
                coax.gameGun = gameGunNode2;
                // coax has no elevation of its own: it is bolted to the breech and follows the gun
                var mb = turret.AddComponent<MuzzleBinder>();
                mb.vehicleRoot = vic.transform;
                mb.turret = turret.transform;
                // HomogeneousArmor REMOVED: it created plates named "hull front lower" that intercepted shots
                // (our real armour is built by ArmorFullInstaller / EraArmourInstaller instead)
                var ant = turret.AddComponent<AntennaInertia>();
                ant.Hull = hull.transform;
                ant.Owner = vic;
                // ALIGN: measure with MeshFilter corners (hidden renderers report zero bounds)
                try
                {
                    var newHull = vic.transform.Find("---MESH---/HULL");
                    if (newHull != null && hull != null)
                    {
                        var a = MeshBounds.World(hull.transform);
                        var b = MeshBounds.World(newHull);
                        var d = a.center - b.center;
                        var anchor = vic.transform.InverseTransformPoint(MeshBounds.World(hull.transform).center);
                        ModLog.Info("[ANCHOR] placed_center = " + anchor.x.ToString("F3") + "/" + anchor.y.ToString("F3") + "/" + anchor.z.ToString("F3"));
                        ModLog.Info("[ALIGN] d=" + d.x.ToString("F3") + "/" + d.y.ToString("F3") + "/" + d.z.ToString("F3") + " sizeNew=" + a.size.x.ToString("F2") + "/" + a.size.y.ToString("F2") + "/" + a.size.z.ToString("F2") + " sizeVanilla=" + b.size.x.ToString("F2") + "/" + b.size.y.ToString("F2") + "/" + b.size.z.ToString("F2"));
                    }
                }
                catch
                {
                }

                ModLog.Info("[Stage] after muzzle/armor");
                ModLog.Trace("[Turret] gunMount attached=" + (gameGunNode2 != null) + " seated ringBone=" + (ringB != null) + " renderersOn=" + onT + " scale=" + turret.transform.lossyScale.ToString("F3"));
            }

            // keep the turret as a child of the chassis so it shares the authored space, and let
            // a follower copy the rig turret yaw (re-parenting into the rig node lost it)
            // TurretFollow retired: TurretYaw drives the turret
            Physics.SyncTransforms();
            float len = 0f;
            var hullRs = hull.GetComponentsInChildren<Renderer>(true);
            if (hullRs.Length > 0)
            {
                Bounds b = hullRs[0].bounds;
                for (int i = 1; i < hullRs.Length; i++)
                    b.Encapsulate(hullRs[i].bounds);
                len = b.size.z;
            }

            // the model is kept exactly as authored: splitting it per wheel tore the running gear
            // apart, so nothing is re-parented here. The stock track meshes stay and get live
            // tuning keys so they can be lined up with the model wheels in game.
            // skipped for the whole-vehicle rig: its part names differ, so the stray-kit heuristics
            // were deleting real hull pieces (visible as holes on the upper front plate)
            if (!HullIsWholeVehicle)
                ClearStrayKit(vic, hull, turret);
            MakeOpaque(hull);
            // anything another mod attaches to this vehicle (legacy optics block, smoke launchers) is
            // not part of the model, so it gets switched off as it appears
            // spin-only driver (bone parenting collapsed the gear); tracks of the model are hidden
            // proven success case for this rig: DmBoneDriver maps our wheel bones to the game wheels
            // success case found in the sources: BoneParentGear attaches every gear part to the game
            // bone of the same name, so the game drives suspension + spin and its track chain keeps working
            // disabled: it attached 24 nodes (12 wheels x2 - our hull carries two nodes per wheel);
            // needs the duplicate identified before re-enabling
            if (hull.GetComponent<EmtrTrackDriver>() == null)
                AttachVanillaTrackMeshes(vic, rigHull, hull.transform);
            // mirror the whole game skeleton onto our rig (no axis guessing)
            // per-wheel suspension travel (each wheel uses ONLY its own game wheel delta)
            // one-shot diagnostic: dump the real paths of our wheels and of the game wheels
            {
                int ours = 0, theirs = 0;
                foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    string n = t.name.ToLowerInvariant();
                    if (!n.Contains("wheel"))
                        continue;
                    if (ours++ < 14)
                        ModLog.Trace("[WheelPathDump] OURS " + PathOf(t) + " renderer=" + (t.GetComponent<Renderer>() != null));
                }

                foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    if (t.IsChildOf(hull.transform))
                        continue;
                    string n = t.name.ToLowerInvariant();
                    if (!System.Text.RegularExpressions.Regex.IsMatch(n, @"^wheel_[lr]_\\d+$"))
                        continue;
                    if (theirs++ < 14)
                        ModLog.Trace("[WheelPathDump] GAME " + PathOf(t));
                }

                ModLog.Trace("[WheelPathDump] ours=" + ours + " game=" + theirs);
                // authoritative source: the game components that actually drive the running gear
                var seen = new System.Collections.Generic.HashSet<string>();
                foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null)
                        continue;
                    string tn = mb.GetType().Name;
                    string tl = tn.ToLowerInvariant();
                    if (!(tl.Contains("wheel") || tl.Contains("track") || tl.Contains("suspension")))
                        continue;
                    if (!seen.Add(tn))
                        continue;
                    ModLog.Trace("[WheelCfgDump] component " + tn + " on " + PathOf(mb.transform));
                    foreach (var fld in mb.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        object val = null;
                        try
                        {
                            val = fld.GetValue(mb);
                        }
                        catch
                        {
                            continue;
                        }

                        if (val == null)
                            continue;
                        var tr = val as Transform;
                        if (tr != null)
                        {
                            ModLog.Trace("[WheelCfgDump]   " + fld.Name + " -> " + PathOf(tr));
                            continue;
                        }

                        var arr = val as System.Array;
                        if (arr != null && arr.Length > 0 && arr.GetValue(0) is Transform)
                        {
                            string s = "";
                            for (int i = 0; i < arr.Length && i < 6; i++)
                                s += PathOf((Transform)arr.GetValue(i)) + " ; ";
                            ModLog.Trace("[WheelCfgDump]   " + fld.Name + "[" + arr.Length + "] -> " + s);
                        }
                    }
                }
            }

            // var gearBind = hull.AddComponent<BoneParentGear>();
            // gearBind.vehicle = vic.transform;
            // gearBind.hull = hull;
            // WheelLocalDriver moved earlier: a later section threw and the driver never got attached
            // re-enabled: the proven path drives plain wheel MESHES, which is how the old model worked
            // the model tracks are skinned to the chain bones now, so they stay visible
            // HideForeignVisuals would disable the rigged model as well, so it is not attached
            // strip helper meshes that the OBJ carries (x-ray / section shells)
            int xrayOff = 0;
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string rn = r.name.ToLowerInvariant();
                if (!(rn.Contains("xray") || rn.Contains("x_ray") || rn.Contains("section")))
                    continue;
                r.enabled = false;
                xrayOff++;
            }

            ModLog.Trace("[FullSwap] helper meshes hidden: " + xrayOff);
            // paint the working hull with our textured materials (they live in the dmrig bundle)
            {
                string dir2 = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(FullVehicleSwap).Assembly.Location) ?? "", "T72B3A");
                string matBundle = System.IO.Path.Combine(dir2, "t72b3a_dmrig");
                if (false && System.IO.File.Exists(matBundle)) // prefab is already painted per part
                {
                    var mab = AssetBundle.LoadFromFile(matBundle);
                    if (mab != null)
                    {
                        var mats = mab.LoadAllAssets<Material>();
                        Material body = null, turretM = null, gun = null;
                        foreach (var m in mats)
                        {
                            if (m == null)
                                continue;
                            string mn = m.name.ToLowerInvariant();
                            if (body == null && mn.Contains("1989_body"))
                                body = m;
                            else if (turretM == null && mn.Contains("2011_2017"))
                                turretM = m;
                            else if (gun == null && mn.Contains("barrel"))
                                gun = m;
                        }

                        int painted = 0;
                        if (body != null)
                        {
                            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r == null)
                                    continue;
                                if (!r.enabled)
                                    continue;
                                int n = r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length;
                                var arr = new Material[n];
                                for (int i = 0; i < n; i++)
                                    arr[i] = body;
                                r.sharedMaterials = arr;
                                painted++;
                            }

                            foreach (var r in turret.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r == null)
                                    continue;
                                var pick = turretM != null ? turretM : body;
                                int n = r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length;
                                var arr = new Material[n];
                                for (int i = 0; i < n; i++)
                                    arr[i] = pick;
                                r.sharedMaterials = arr;
                                painted++;
                            }
                        }

                        ModLog.Trace("[FullSwap] parts hull painted=" + painted + " mats=" + mats.Length);
                    }
                }
            }

            // TurretGunFollow retired: it scanned for "PIVOT" nodes and fought TurretYaw over the pivot
            if (false)
            {
                var gt = hull.AddComponent<TurretGunFollow>();
            }

            // use the game vehicle shader so weather (rain, wetness, reflections) behaves like stock
            Material stockMat = null;
            bool Probed = false;
            foreach (var sr in vic.GetComponentsInChildren<Renderer>(true))
                if (sr != null && sr.sharedMaterial != null)
                {
                    stockMat = sr.sharedMaterial;
                    break;
                }

            if (stockMat != null && stockMat.shader != null && !Probed)
            {
                Probed = true;
                var sh = stockMat.shader;
                ModLog.Trace("[MatProbe] shader=" + sh.name + " props=" + sh.GetPropertyCount());
                for (int i = 0; i < sh.GetPropertyCount(); i++)
                {
                    string pn = sh.GetPropertyName(i);
                    var pt = sh.GetPropertyType(i);
                    string val = "";
                    if (pt == UnityEngine.Rendering.ShaderPropertyType.Texture)
                    {
                        var t = stockMat.GetTexture(pn);
                        val = t == null ? "null" : t.name;
                    }
                    else if (pt == UnityEngine.Rendering.ShaderPropertyType.Color)
                        val = stockMat.GetColor(pn).ToString("0.00");
                    else if (pt == UnityEngine.Rendering.ShaderPropertyType.Float || pt == UnityEngine.Rendering.ShaderPropertyType.Range)
                        val = stockMat.GetFloat(pn).ToString("0.00");
                    ModLog.Trace("[MatProbe]   " + pn + " [" + pt + "] = " + val);
                }
            }

            if (false && stockMat != null && stockMat.shader != null) // reverted: stock shader needs parameters we cannot supply
            {
                var cache = new System.Collections.Generic.Dictionary<Material, Material>();
                int converted = 0;
                foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    var cur = r.sharedMaterial;
                    if (cur == null)
                        continue;
                    Material made;
                    if (!cache.TryGetValue(cur, out made))
                    {
                        made = new Material(stockMat.shader);
                        made.name = "GS_" + cur.name;
                        // take every parameter the game shader expects (camo, lighting, wetness ...)
                        made.CopyPropertiesFromMaterial(stockMat);
                        // then put our own artwork on top
                        var baseMap = B3ANativeMaterial.BaseMap(cur);
                        if (baseMap != null && made.HasProperty("_MainTex"))
                            made.SetTexture("_MainTex", baseMap);
                        if (cur.HasProperty("_BumpMap") && made.HasProperty("_BumpMap"))
                            made.SetTexture("_BumpMap", cur.GetTexture("_BumpMap"));
                        cache[cur] = made;
                    }

                    int slots = r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length;
                    var arr = new Material[slots];
                    for (int i = 0; i < slots; i++)
                        arr[i] = made;
                    r.sharedMaterials = arr;
                    converted++;
                }

                ModLog.Trace("[FullSwap] game shader applied=" + converted + " uniq=" + cache.Count + " shader=" + stockMat.shader.name);
                // carry the stock renderer parameters (wetness / rain / camo globals) so the weather
                // effects look identical to the vehicles the game itself draws
                var stockBlock = new MaterialPropertyBlock();
                foreach (var sr2 in vic.GetComponentsInChildren<Renderer>(true))
                {
                    if (sr2 == null)
                        continue;
                    sr2.GetPropertyBlock(stockBlock);
                    if (stockBlock.isEmpty)
                        continue;
                    foreach (var r2 in hull.GetComponentsInChildren<Renderer>(true))
                        if (r2 != null)
                            r2.SetPropertyBlock(stockBlock);
                    ModLog.Trace("[FullSwap] stock property block copied to model renderers");
                    break;
                }
            }

            ModLog.Trace("[FullSwap] T-72B3A bound: hull under vehicle, turret under '" + rigTurret.name + "', hullLength=" + len.ToString("0.00") + " m");
            return true;
        }

        private static Transform ResolveTurretRig(Vehicle vehicle, SlewableTurret legacy)
        {
            // T72M and T72M1 also have interior and LOD nodes named TURRET.
            // The animated outer rig lives under T72M_skirts_rig or ---MESH---.
            var scripts = vehicle.transform.Find("---TURRET SCRIPTS---");
            var platform = scripts != null ? scripts.GetComponent<GHPC.AimablePlatform>() : null;
            var animated = platform != null ? platform.Transform : null;
            if (animated != null && animated.GetComponentInParent<Vehicle>(true) == vehicle && animated.Find("GUN") != null)
                return animated;
            var outer = FindHullRig(vehicle.transform).Find("TURRET");
            if (outer != null && outer.Find("GUN") != null && outer.GetComponentInParent<Vehicle>(true) == vehicle)
                return outer;
            return legacy != null ? legacy.Turret.transform : null;
        }

        internal static SlewableTurret FindNativeTurret(Vehicle vehicle)
        {
            foreach (var candidate in vehicle.GetComponentsInChildren<SlewableTurret>(true))
                if (candidate.Turret != null && candidate.Gun != null && candidate.GetComponentInParent<Vehicle>(true) == vehicle && candidate.Turret.GetComponentInParent<Vehicle>(true) == vehicle && candidate.Gun.GetComponentInParent<Vehicle>(true) == vehicle)
                    return candidate;
            return null;
        }

        /// <summary>
        /// Binds every running gear part of the model to the matching game node, by name:
        ///   wheel_l_01..06  -> wheel_l_1..6      (road wheels, ride on the suspension arms)
        ///   wheel_l_front   -> idler_l           (front idler)
        ///   wheel_l_drive   -> sprocket_l        (drive sprocket)
        ///   wheel_l_top_N   -> roller_l_N        (return rollers)
        ///   suspension_l_N  -> arm_l_N           (suspension arms)
        /// The parts stay in the model hierarchy and copy the node pose, because re-parenting into
        /// the scaled game nodes made them disappear.
        /// </summary>
        private static void BindWheels(Vehicle vic, GameObject hull)
        {
            var nodes = new System.Collections.Generic.Dictionary<string, Transform>();
            var spinNodes = new System.Collections.Generic.Dictionary<string, Transform>();
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (hull != null && t.IsChildOf(hull.transform))
                    continue;
                string n = t.name.ToLowerInvariant();
                if (!nodes.ContainsKey(n))
                    nodes[n] = t;
                var mw = System.Text.RegularExpressions.Regex.Match(n, @"^wheel_([lr])_(\d)$");
                if (mw.Success)
                    spinNodes["wheel_" + mw.Groups[1].Value + "_" + mw.Groups[2].Value] = t;
                // the moving suspension lives under ---WHEEL CONTROLLERS---/Wheel L1 ...
                // MESH wheel nodes are visual bones that never move, so the controllers win
                if (t.parent != null && t.parent.name.Contains("WHEEL CONTROLLERS"))
                {
                    var mm = System.Text.RegularExpressions.Regex.Match(n, @"wheel ([lr])(\d)");
                    if (mm.Success)
                        nodes["wheel_" + mm.Groups[1].Value + "_" + mm.Groups[2].Value] = t;
                }
            }

            int bound = 0, roads = 0;
            float diaSum = 0f;
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                string key = null;
                var mRw = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_(\d{2})_");
                var mTop = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_top_(\d{2})");
                if (mRw.Success)
                {
                    key = "wheel_" + mRw.Groups[1].Value + "_" + int.Parse(mRw.Groups[2].Value);
                    roads++;
                    var s = r.bounds.size;
                    diaSum += Mathf.Max(s.x, Mathf.Max(s.y, s.z));
                }
                else if (mTop.Success)
                {
                    key = "roller_" + mTop.Groups[1].Value + "_" + int.Parse(mTop.Groups[2].Value);
                }
                else if (System.Text.RegularExpressions.Regex.IsMatch(n, @"wheel_([lr])_front"))
                {
                    key = "idler_" + System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_front").Groups[1].Value;
                }
                else if (System.Text.RegularExpressions.Regex.IsMatch(n, @"wheel_([lr])_drive"))
                {
                    key = "sprocket_" + System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_drive").Groups[1].Value;
                }
                else
                {
                    var mArm = System.Text.RegularExpressions.Regex.Match(n, @"suspension_([lr])_(\d{2})");
                    if (mArm.Success)
                        key = "arm_" + mArm.Groups[1].Value + "_" + int.Parse(mArm.Groups[2].Value);
                }

                if (key == null)
                    continue;
                Transform target;
                if (!nodes.TryGetValue(key, out target) || target == null)
                    continue;
                // wheels must ride on their suspension arm: if an arm pivot for the same station
                // already exists, the wheel becomes its child instead of getting its own pivot
                if (n.Contains("wheel_"))
                {
                    string side = n.Contains("_l_") ? "l" : "r";
                    string station = null;
                    var mw = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_(\d{2})");
                    if (mw.Success)
                        station = mw.Groups[1].Value + "_" + int.Parse(mw.Groups[2].Value);
                    if (station != null)
                    {
                        var arm = hull.transform.Find("suspension_" + station + "_pivot");
                        if (arm != null)
                        {
                            r.transform.SetParent(arm, true);
                            continue;
                        }
                    }
                }

                // own pivot, because all model parts share one transform
                var pivot = new GameObject(r.name + "_pivot");
                pivot.transform.SetParent(hull.transform, true); // must live with the model
                pivot.transform.position = r.bounds.center;
                pivot.transform.rotation = r.transform.rotation;
                r.transform.SetParent(pivot.transform, true);
                var follow = pivot.AddComponent<WheelFollow>();
                follow.noSpin = n.Contains("suspension") || n.Contains("_arm");
                follow.target = target;
                follow.frame = hull.transform;
                follow.baseLocalPos = hull.transform.InverseTransformPoint(pivot.transform.position);
                follow.baseLocalRot = Quaternion.Inverse(hull.transform.rotation) * pivot.transform.rotation;
                follow.basePos = pivot.transform.position;
                follow.baseRot = pivot.transform.rotation;
                follow.restPos = target.position;
                follow.restRot = target.rotation;
                // the controller drives the suspension height, the mesh bone carries the wheel spin
                Transform spin;
                if (spinNodes.TryGetValue(key, out spin) && spin != null && spin != target)
                {
                    follow.spinTarget = spin;
                    follow.spinRest = spin.rotation;
                    follow.spinRestPos = spin.position;
                }

                bound++;
            }

            ModLog.Trace("[FullSwap] gear bound=" + bound + " roadwheels=" + roads);
            // match the model wheel diameter to the stock spacing so the stock track wraps it
            float spacing = 0f;
            Transform w1, w2;
            if (nodes.TryGetValue("wheel_l_1", out w1) && nodes.TryGetValue("wheel_l_2", out w2) && w1 != null && w2 != null)
                spacing = Vector3.Distance(w1.position, w2.position);
            float dia = roads > 0 ? diaSum / roads : 0f;
            ModLog.Trace("[FullSwap] wheel fit: spacing=" + spacing.ToString("0.000") + " modelDia=" + dia.ToString("0.000"));
            // track gauge and length: the stock running gear sits narrower and shorter than the
            // new hull, so the wheels are pushed outboard and the idler / sprocket nodes are moved
            // to the model ends. The game track then follows the new loop.
            Vector3 right = hull.transform.right;
            Vector3 fwd = hull.transform.forward;
            float stockGauge = 0f;
            Transform l1, r1;
            if (nodes.TryGetValue("wheel_l_1", out l1) && nodes.TryGetValue("wheel_r_1", out r1) && l1 != null && r1 != null)
                stockGauge = Mathf.Abs(Vector3.Dot(l1.position - r1.position, right));
            // model gauge from the wheel meshes themselves: min/max across the running gear
            float modelGauge = 0f, modelFront = 0f, modelRear = 0f;
            {
                float minR = float.MaxValue, maxR = float.MinValue;
                float minF = float.MaxValue, maxF = float.MinValue;
                int cnt = 0;
                foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
                {
                    string tn = pv.target != null ? pv.target.name.ToLowerInvariant() : "";
                    if (!tn.Contains("wheel"))
                        continue;
                    var c = pv.transform.position;
                    float pr = Vector3.Dot(c, right);
                    float pf = Vector3.Dot(c, fwd);
                    minR = Mathf.Min(minR, pr);
                    maxR = Mathf.Max(maxR, pr);
                    minF = Mathf.Min(minF, pf);
                    maxF = Mathf.Max(maxF, pf);
                    cnt++;
                }

                if (cnt > 0)
                {
                    modelGauge = maxR - minR;
                    modelFront = maxF;
                    modelRear = minF;
                }
            }

            float lateral = Mathf.Max(0f, (modelGauge - stockGauge) * 0.5f);
            ModLog.Trace("[FullSwap] gauge stock=" + stockGauge.ToString("0.000") + " model=" + modelGauge.ToString("0.000") + " lateral=" + lateral.ToString("0.000"));
            if (lateral > 0.01f)
            {
                foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
                {
                    string tn = pv.target != null ? pv.target.name.ToLowerInvariant() : "";
                    if (!tn.Contains("wheel") && !tn.Contains("idler") && !tn.Contains("sprocket"))
                        continue;
                    bool left = tn.Contains("_l") || tn.Contains("idler_l") || tn.Contains("sprocket_l");
                    pv.offset = right * (left ? -lateral : lateral);
                }

                // widen the stock track loop by moving its idler and sprocket nodes outboard too
                foreach (var kv in nodes)
                {
                    if (!(kv.Key.StartsWith("idler_") || kv.Key.StartsWith("sprocket_")))
                        continue;
                    bool left = kv.Key.EndsWith("_l");
                    kv.Value.position += right * (left ? -lateral : lateral);
                }
            }

            // move the game idler / sprocket onto the model ones: the parts follow those nodes,
            // so they stay put visually while the stock track loop grows to the model length
            // put the game gear nodes where the model parts are, so the stock track loop is
            // drawn around the new wheels instead of the old ones
            int moved = 0;
            foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
            {
                if (pv.target == null)
                    continue;
                Vector3 delta = pv.basePos - pv.target.position;
                delta.y = 0f; // keep the game ride height untouched
                if (delta.magnitude < 0.001f)
                    continue;
                pv.target.position += delta;
                pv.restPos = pv.target.position; // the part must not jump after the move
                moved++;
            }

            if (moved > 0)
                ModLog.Trace("[FullSwap] gear nodes moved onto the model: " + moved);
            // the track chain runs through its own nodes (track_l_1..6 / track_r_1..6); they must
            // sit on the new wheels, otherwise the chain stays on the old loop
            int trackNodes = 0;
            for (int i = 1; i <= 6; i++)
            {
                trackNodes += MoveTrackNode(nodes, hull, "track_l_" + i, "wheel_l_" + i);
                trackNodes += MoveTrackNode(nodes, hull, "track_r_" + i, "wheel_r_" + i);
            }

            if (trackNodes > 0)
                ModLog.Trace("[FullSwap] track chain nodes moved: " + trackNodes);
            // the game drives the track chain with GHPC.Vehicle.TrackedWheelNodeConfig: each chain
            // node follows a wheel node. Point those followers at OUR wheels instead of the stock
            // ones, which is the real binding the chain needs.
            // the stock running gear is kept, so the model's own wheels / tracks / suspension are
            // hidden and the game skin does the work
            // model running gear stays visible: the stock wheel bones are zeroed instead
            MoveSuspensionToModel(vic, hull);
            HideSkinDetailBones(vic);
            int visualBound = 0;
            ModLog.Trace("[FullSwap] wheel visuals bound: " + visualBound);
            int retargeted = RetargetTrackFollowers(vic, hull);
            ModLog.Trace("[FullSwap] track followers retargeted: " + retargeted);
            RetargetTrackBones(vic, hull);
            if (spacing > 0.1f && dia > 0.01f)
            {
                float factor = (spacing * 0.95f) / dia;
                if (factor > 0.5f && factor < 2f)
                {
                    foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
                        pv.transform.localScale *= factor;
                    ModLog.Trace("[FullSwap] wheel scale x" + factor.ToString("0.000"));
                }
            }
        }

        /// <summary>
        /// Finds how the tracks are actually rendered: logs the track related components and, when
        /// the chain is a skinned mesh, re-points its bones from the stock wheel nodes to ours.
        /// </summary>
        private static void RetargetTrackBones(Vehicle vic, GameObject hull)
        {
            var map = new System.Collections.Generic.Dictionary<Transform, Transform>();
            foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
            {
                if (pv.target != null)
                    map[pv.target] = pv.transform;
                if (pv.spinTarget != null)
                    map[pv.spinTarget] = pv.transform;
            }

            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                string tn = mb.GetType().Name;
                if (!(tn.ToLowerInvariant().Contains("track") || tn.ToLowerInvariant().Contains("wheel")))
                    continue;
                if (seen.Add(tn))
                    ModLog.Trace("[FullSwap] component " + tn + " at " + PathOf(mb.transform));
            }

            foreach (var smr in vic.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                    continue;
                string n = smr.name.ToLowerInvariant();
                if (!(n.Contains("track") || n.Contains("tread")))
                    continue;
                var bones = smr.bones;
                int swapped = 0;
                for (int i = 0; i < bones.Length; i++)
                {
                    Transform ours;
                    if (bones[i] != null && map.TryGetValue(bones[i], out ours))
                    {
                        bones[i] = ours;
                        swapped++;
                    }
                }

                if (swapped > 0)
                {
                    smr.bones = bones;
                    ModLog.Trace("[FullSwap] track skin bones swapped on " + smr.name + ": " + swapped);
                }
                else
                {
                    ModLog.Trace("[FullSwap] track skin " + smr.name + " bones=" + bones.Length + " (no stock wheel bones matched)");
                }
            }
        }

        /// <summary>
        /// Hands the model wheels to the game suspension: WheelController drives its visual wheel
        /// through Wheel.visual, so pointing that at our pivot makes the game move and spin our
        /// wheel with its own raycast suspension (terrain reaction included).
        /// </summary>
        /// <summary>
        /// Takes the track chain over completely: the game component that normally glues the chain
        /// bones to the wheels is switched off, and a driver of our own keeps every track bone on
        /// the contact point of its wheel. The skinned track mesh follows the bones, so the chain
        /// wraps the new running gear and rides with the suspension.
        /// </summary>
        private static void DriveChainBones(Vehicle vic, GameObject hull)
        {
            // The game component stays enabled: it is what keeps the chain on the wheels and makes
            // it follow the ground. We only hand it our transforms and rebuild its arrays, so the
            // motion and the terrain reaction remain the game's own.
            int rebuilt = RetargetTrackFollowers(vic, hull);
            ModLog.Trace("[FullSwap] track tracking rebuilt: " + rebuilt);
        }

        /// <summary>
        /// Moves every game WheelController (the suspension raycast origin) to the matching model
        /// wheel centre, horizontally only so the ride height and physics stay untouched. The stock
        /// skinned running gear and its tracks follow their bones, so they end up on the model
        /// layout while still being driven by the game.
        /// </summary>
        private static void MoveSuspensionToModel(Vehicle vic, GameObject hull)
        {
            var modelWheels = new System.Collections.Generic.List<Renderer>();
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (!(n.Contains("wheel_") && !n.Contains("top") && !n.Contains("drive") && !n.Contains("front")))
                    continue;
                modelWheels.Add(r);
            }

            int moved = 0;
            float worst = 0f;
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                if (mb.GetType().Name != "WheelController")
                    continue;
                Vector3 pos = mb.transform.position;
                Renderer best = null;
                float bestD = float.MaxValue;
                foreach (var r in modelWheels)
                {
                    if (!r.enabled)
                        continue;
                    float d = Vector3.Distance(r.bounds.center, pos);
                    if (d < bestD)
                    {
                        bestD = d;
                        best = r;
                    }
                }

                if (best == null || bestD > 2.5f)
                    continue;
                Vector3 target = best.bounds.center;
                mb.transform.position = new Vector3(target.x, pos.y, target.z);
                float err = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(target.x, target.z));
                worst = Mathf.Max(worst, err);
                moved++;
            }

            ModLog.Trace("[FullSwap] suspension moved: " + moved + " worst=" + worst.ToString("0.000") + " m");
        }

        /// <summary>Hides the model side skirts so the stock running gear and tracks stay visible
        /// from the side.</summary>
        private static void HideModelSkirts(GameObject hull)
        {
            var rs = hull.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0)
                return;
            Bounds all = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                all.Encapsulate(rs[i].bounds);
            float lowBand = all.min.y + all.size.y * 0.42f;
            float outboard = all.extents.x * 0.45f;
            int hidden = 0;
            foreach (var r in rs)
            {
                if (r == null || !r.enabled)
                    continue;
                string n = r.name.ToLowerInvariant();
                bool named = n.Contains("skirt") || n.Contains("fender") || n.Contains("flap") || n.Contains("mudguard");
                var c = r.bounds.center;
                bool lowSide = c.y < lowBand && Mathf.Abs(c.x - all.center.x) > outboard;
                if (!named && !lowSide)
                    continue;
                r.enabled = false;
                hidden++;
            }

            ModLog.Trace("[FullSwap] model skirts hidden: " + hidden);
        }

        /// <summary>
        /// Moves the game wheel nodes (the WheelController transforms and the skin wheel bones)
        /// onto the model wheels. The track chain follows those nodes, so the stock track finds
        /// its place on the new running gear by itself.
        /// </summary>
        private static void AlignGameWheelsToModel(Vehicle vic, GameObject hull)
        {
            int moved = 0;
            float worst = 0f;
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                var m = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_(\d{2})_");
                if (!m.Success)
                    continue;
                string key = "wheel_" + m.Groups[1].Value + "_" + int.Parse(m.Groups[2].Value);
                Vector3 want = r.bounds.center;
                // the WheelController is the physics origin; the skin bones are written from it
                // every frame, so moving the bone directly would be overwritten
                foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null)
                        continue;
                    if (mb.GetType().Name != "WheelController")
                        continue;
                    float d = Vector2.Distance(new Vector2(mb.transform.position.x, mb.transform.position.z), new Vector2(want.x, want.z));
                    if (d > 1.6f)
                        continue;
                    mb.transform.position = new Vector3(want.x, mb.transform.position.y, want.z);
                    worst = Mathf.Max(worst, d);
                    moved++;
                }
            }

            ModLog.Trace("[FullSwap] game wheels aligned to model: " + moved + " worst=" + worst.ToString("0.000"));
        }

        /// <summary>
        /// Scales the stock wheel / suspension / idler / sprocket bones to zero so only the model
        /// wheels are visible, while the track bones are left untouched and keep being driven by
        /// the game component.
        /// </summary>
        private static void HideStockWheelBones(Vehicle vic)
        {
            int zeroed = 0;
            foreach (var smr in vic.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                    continue;
                string n = smr.name.ToLowerInvariant();
                if (!n.Contains("skin_hull"))
                    continue;
                foreach (var bone in smr.bones)
                {
                    if (bone == null)
                        continue;
                    string bn = bone.name.ToLowerInvariant();
                    if (bn.Contains("track"))
                        continue; // keep the chain bones
                    if (!(bn.Contains("wheel") || bn.Contains("suspension") || bn.Contains("idler") || bn.Contains("sprocket")))
                        continue;
                    bone.localScale = Vector3.zero;
                    zeroed++;
                }
            }

            ModLog.Trace("[FullSwap] stock wheel bones hidden: " + zeroed);
        }

        /// <summary>Hides the running gear that ships inside the model, because the game skin
        /// already provides wheels and tracks that react to the ground.</summary>
        private static void HideModelRunningGear(GameObject hull)
        {
            int hidden = 0;
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (!(n.Contains("wheel_") || n.Contains("suspension_") || n.Contains("track_")))
                    continue;
                r.enabled = false;
                hidden++;
            }

            ModLog.Trace("[FullSwap] model running gear hidden: " + hidden);
        }

        /// <summary>Zero-scales the hull detail bones (fenders, skirts, gills) so the kept stock
        /// skin does not poke through the new hull.</summary>
        private static void HideSkinDetailBones(Vehicle vic)
        {
            int zeroed = 0;
            foreach (var smr in vic.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                    continue;
                string n = smr.name.ToLowerInvariant();
                if (!n.Contains("skin_hull"))
                    continue;
                foreach (var bone in smr.bones)
                {
                    if (bone == null)
                        continue;
                    string bn = bone.name.ToLowerInvariant();
                    if (!(bn == "fender_l" || bn == "fender_r" || bn == "flaps" || bn.StartsWith("gill_") || bn.StartsWith("skirt_")))
                        continue;
                    bone.localScale = Vector3.zero;
                    zeroed++;
                }
            }

            ModLog.Trace("[FullSwap] detail bones hidden: " + zeroed);
        }

        public static int BindWheelVisualsPublic(Vehicle vic, GameObject hull)
        {
            return BindWheelVisuals(vic, hull);
        }

        public static int RetargetTracksPublic(Vehicle vic, GameObject hull)
        {
            return RetargetTrackFollowers(vic, hull);
        }

        private static int BindWheelVisuals(Vehicle vic, GameObject hull)
        {
            var pivots = new System.Collections.Generic.List<WheelFollow>();
            foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
                pivots.Add(pv);
            int bound = 0;
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                var type = mb.GetType();
                if (type.Name != "WheelController")
                    continue;
                var wheelField = type.GetField("wheel");
                if (wheelField == null)
                    continue;
                object boxed = wheelField.GetValue(mb);
                if (boxed == null)
                    continue;
                var visualField = boxed.GetType().GetField("visual");
                if (visualField == null)
                    continue;
                Vector3 pos = mb.transform.position;
                WheelFollow best = null;
                float bestD = float.MaxValue;
                foreach (var pv in pivots)
                {
                    if (pv.noSpin)
                        continue; // wheels only, not suspension arms
                    float d = Vector3.Distance(pv.basePos, pos);
                    if (d < bestD)
                    {
                        bestD = d;
                        best = pv;
                    }
                }

                if (best == null || bestD > 1.5f)
                    continue;
                // the game writes the visual transform every frame, so it gets a dedicated object;
                // our wheel hangs under it at a fixed local offset. One writer means no jitter and
                // the model keeps its own track gauge and wheel position.
                var driven = new GameObject("B3A_WHEEL_DRIVEN");
                driven.transform.SetParent(hull.transform, true);
                driven.transform.position = mb.transform.position;
                driven.transform.rotation = mb.transform.rotation;
                Transform pivot = best.transform;
                Vector3 localOffset = pivot.position - driven.transform.position;
                pivot.SetParent(driven.transform, true);
                pivot.localPosition = localOffset;
                visualField.SetValue(boxed, driven);
                wheelField.SetValue(mb, boxed);
                best.drivenByGame = true; // stop our follower fighting the game
                bound++;
            }

            return bound;
        }

        /// <summary>
        /// Redirects every TrackedWheelNodeConfig on the vehicle so its followed node is the model
        /// wheel that replaced the stock one. This is the component the game uses to keep the track
        /// chain glued to the wheels, so the chain wraps the new running gear exactly.
        /// </summary>
        private static int RetargetTrackFollowers(Vehicle vic, GameObject hull)
        {
            var ours = new System.Collections.Generic.List<Transform>();
            foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
                if (pv.target != null)
                    ours.Add(pv.transform);
            if (ours.Count == 0)
                return 0;
            int done = 0;
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                var type = mb.GetType();
                if (type.Name != "TrackedWheelNodeConfig")
                    continue;
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
                var followed = type.GetField("_followedWheelNodes", F);
                if (followed == null)
                    continue;
                var arr = followed.GetValue(mb) as Transform[];
                if (arr == null || arr.Length == 0)
                    continue;
                // each followed node is replaced by the nearest model wheel, so the chain runs on
                // the new running gear instead of the stock one
                var repl = new Transform[arr.Length];
                for (int i = 0; i < arr.Length; i++)
                {
                    Vector3 p = arr[i] != null ? arr[i].position : Vector3.zero;
                    Transform best = null;
                    float bestD = float.MaxValue;
                    foreach (var c in ours)
                    {
                        float d = Vector3.Distance(c.position, p);
                        if (d < bestD)
                        {
                            bestD = d;
                            best = c;
                        }
                    }

                    repl[i] = bestD < 4f ? best : arr[i];
                }

                followed.SetValue(mb, repl);
                done++;
                // ask the batch handler to rebuild its transform arrays from the new list
                var handlerType = type.Assembly.GetType("GHPC.Vehicle.TrackedWheelNodeConfigBatchHandler");
                if (handlerType != null)
                {
                    var getter = handlerType.GetProperty("GetOrCreateInstance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (getter != null)
                    {
                        object handler = getter.GetValue(null, null);
                        if (handler != null)
                        {
                            var needs = handlerType.GetField("_needsRebuild", F);
                            if (needs != null)
                                needs.SetValue(handler, true);
                        }
                    }
                }
            }

            return done;
        }

        /// <summary>
        /// Moves a track chain node onto the contact point of its wheel.
        /// </summary>
        private static int MoveTrackNode(System.Collections.Generic.Dictionary<string, Transform> nodes, GameObject hull, string trackKey, string wheelKey)
        {
            Transform chain, wheel;
            if (!nodes.TryGetValue(trackKey, out chain) || chain == null)
                return 0;
            if (!nodes.TryGetValue(wheelKey, out wheel) || wheel == null)
                return 0;
            foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
            {
                if (pv.target != wheel)
                    continue;
                Vector3 want = pv.basePos;
                want.y = pv.basePos.y - 0.38f;
                chain.position = want;
                return 1;
            }

            return 0;
        }

        /// <summary>
        /// legacy spawns parts of its kit as separate scene objects, so anything near the tank whose
        /// name points at the kit is switched off once the B3A model is in place.
        /// </summary>
         // Blender does not backface-cull, Unity does, and GHPC's shaders expose no cull property
        // (probed: Standard (FLIR), 28 props, none of them controls culling). So render both sides by
        // adding a reversed-triangle copy of every mesh - shader agnostic, works on any material.
        // materials import as Cutout (_Mode=1) and alpha-clip the surface away in patches. The model is
        // authored opaque, so force opaque blending and disable alpha clipping.
        /// <summary>Instantiates the local copies of the vanilla track meshes and re-binds their bones to
        /// the game bones of the same name, so the game drives them.</summary>
        /// <summary>Attaches OUR OWN track meshes (exported from the model's 灞ュ甫.blend) from the dedicated
        /// t72b3a_tracks bundle. They are plain meshes authored in the model's own space, so they are parented to
        /// the game HULL node with the same local transform as the hull prefab: no bone rebinding, no vanilla pose.</summary>
        /// <summary>Attaches the model's own SKINNED tracks (own bones + own bind pose, so the belt hugs the
        /// wheels) and adds TrackFollow, which moves those bones with each road wheel's vertical travel.</summary>
        private static void AttachVanillaTrackMeshes(Vehicle vic, Transform rigHull, Transform hullRoot)
        {
            try
            {
                AssetBundle bundle = null;
                GameObject probeAsset = null;
                // REUSE FIRST. t72b3a_parts and t72b3a_track_src are byte-identical copies of one bundle, and
                // Unity refuses to load the same bundle twice - the second LoadFromFile fails with "another
                // AssetBundle with the same files is already loaded" and spams Player.log. So if any loaded
                // bundle already carries the track prefab, use it instead of opening the second copy.
                foreach (var lb in AssetBundle.GetAllLoadedAssetBundles())
                {
                    if (lb == null)
                        continue;
                    var p0 = lb.LoadAsset<GameObject>("assets/t72b3turret/b3a_track_l.prefab");
                    if (p0 == null)
                        continue;
                    bundle = lb;
                    probeAsset = p0;
                    ModLog.Trace("[TrackMesh] reuse loaded bundle " + lb.name);
                    break;
                }

                // dedicated copy of the bundle that still carries our working track prefabs
                string dirT = System.IO.Path.GetDirectoryName(typeof(FullVehicleSwap).Assembly.Location) ?? "";
                if (bundle == null)
                    foreach (var cand in new[]
                    {
                        System.IO.Path.Combine(dirT, "t72b3a_track_src"),
                        System.IO.Path.Combine(dirT, "T72B3A", "t72b3a_track_src")
                    }

                    )
                    {
                        if (!System.IO.File.Exists(cand))
                            continue;
                        // RESEARCH 083: say out loud whether we reuse or open the file, so the duplicate-bundle
                        // warning in Player.log can be attributed (ours or another plugin's).
                        ModLog.Trace("[AB] track load " + cand + " -> open (reuse loop found nothing)");
                        var abT = AssetBundle.LoadFromFile(cand);
                        if (abT == null)
                            continue;
                        var pf = abT.LoadAsset<GameObject>("assets/t72b3turret/b3a_track_l.prefab");
                        if (pf == null)
                            continue;
                        bundle = abT;
                        probeAsset = pf;
                        ModLog.Trace("[TrackMesh] source bundle=" + cand);
                        break;
                    }

                if (bundle == null)
                {
                    foreach (var lb in AssetBundle.GetAllLoadedAssetBundles())
                    {
                        if (lb == null)
                            continue;
                        var p = lb.LoadAsset<GameObject>("assets/t72b3turret/b3a_track_l.prefab");
                        if (p == null)
                            continue;
                        bundle = lb;
                        probeAsset = p;
                        break;
                    }
                }

                if (bundle == null)
                    return;
                Vector3 scale = hullRoot != null ? hullRoot.localScale : Vector3.one * 0.025f;
                var roots = new System.Collections.Generic.List<Transform>();
                foreach (var side in new[]
                {
                    "l",
                    "r"
                }

                )
                {
                    var prefab = bundle.LoadAsset<GameObject>("assets/t72b3turret/b3a_track_" + side + ".prefab");
                    if (prefab == null)
                    {
                        MelonLogger.Warning("[TrackMesh] prefab missing " + side);
                        continue;
                    }

                    var inst = UnityEngine.Object.Instantiate(prefab);
                    inst.name = "B3A_TRACK_" + side.ToUpperInvariant();
                    inst.transform.SetParent(rigHull != null ? rigHull : vic.transform, false);
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.identity;
                    inst.transform.localScale = scale;
                    int smr = 0, bones = 0;
                    foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (s == null)
                            continue;
                        s.enabled = true;
                        smr++;
                        if (s.bones != null)
                            bones += s.bones.Length;
                    }

                    roots.Add(inst.transform);
                    ModLog.Trace("[TrackMesh] " + side + " skinned=" + smr + " bones=" + bones + " scale=" + scale.ToString("0.###"));
                }

                if (roots.Count > 0)
                {
                    var tf = hullRoot != null ? hullRoot.GetComponent<TrackFollow>() : null;
                    if (tf == null && hullRoot != null)
                        tf = hullRoot.gameObject.AddComponent<TrackFollow>();
                    if (tf != null)
                    {
                        tf.vehicle = vic.transform;
                        tf.hull = hullRoot != null ? hullRoot.gameObject : null;
                        tf.trackRoots = roots;
                    }
                }

                Physics.SyncTransforms();
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("[TrackMesh] failed: " + e.Message);
            }
        }

        /// <summary>Loads the vanilla T-72 prefab from the game bundle and adopts its track subtree, so
        /// the tracks are the real segmented ones bound to the game bones - no procedural guessing.</summary>
        private static void RipVanillaTracks(Vehicle vic, Transform rigHull)
        {
            try
            {
                string dir = System.IO.Path.Combine(Application.dataPath, "StreamingAssets/aa/StandaloneWindows64");
                if (!System.IO.Directory.Exists(dir))
                {
                    ModLog.Trace("[Tracks] bundle dir missing");
                    return;
                }

                string file = null;
                foreach (var f in System.IO.Directory.GetFiles(dir, "*.bundle"))
                    if (f.Contains("vehicles_assets_all"))
                    {
                        file = f;
                        break;
                    }

                if (file == null)
                {
                    ModLog.Trace("[Tracks] vehicles bundle not found");
                    return;
                }

                // the game already has this bundle loaded: reopen is refused, so borrow the loaded one
                // try every loaded bundle: the game may have loaded it under a hashed name
                AssetBundle ab = null;
                GameObject prefab0 = null;
                const string want = "Assets/Units/1 - Tank - T-72/T72M1.prefab";
                foreach (var loaded in AssetBundle.GetAllLoadedAssetBundles())
                {
                    if (loaded == null)
                        continue;
                    var cand = loaded.LoadAsset<GameObject>(want);
                    if (cand == null)
                        continue;
                    ab = loaded;
                    prefab0 = cand;
                    ModLog.Trace("[Tracks] found prefab in loaded bundle " + loaded.name);
                    break;
                }

                if (prefab0 == null)
                {
                    var fromFile = AssetBundle.LoadFromFile(file);
                    if (fromFile != null)
                    {
                        prefab0 = fromFile.LoadAsset<GameObject>(want);
                        ab = fromFile;
                    }
                }

                if (prefab0 == null)
                {
                    ModLog.Trace("[Tracks] T72M1 prefab unavailable");
                    return;
                }

                GameObject prefab = prefab0;
                foreach (var n in new string[0])
                {
                    string low = n.ToLowerInvariant();
                    if (!low.EndsWith(".prefab"))
                        continue;
                    if (!low.Contains("t-72"))
                        continue;
                    if (!System.IO.Path.GetFileNameWithoutExtension(n).ToLowerInvariant().Contains("t72m1"))
                        continue;
                    prefab = ab.LoadAsset<GameObject>(n);
                    if (prefab != null)
                    {
                        ModLog.Trace("[Tracks] using " + n);
                        break;
                    }
                }

                if (prefab == null)
                {
                    ModLog.Trace("[Tracks] T72M1 prefab not found");
                    ab.Unload(false);
                    return;
                }

                var inst = UnityEngine.Object.Instantiate(prefab);
                Transform srcHull = null;
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    if (t.name == "HULL")
                    {
                        srcHull = t;
                        break;
                    }

                int moved = 0;
                if (srcHull == null)
                    ModLog.Trace("[Tracks] vanilla HULL not found");
                else
                {
                    string kids = "";
                    int cn = 0;
                    foreach (Transform c in srcHull)
                    {
                        if (cn++ < 14)
                            kids += c.name + " | ";
                    }

                    ModLog.Trace("[Tracks] vanilla HULL children(" + cn + "): " + kids);
                }

                if (srcHull != null)
                {
                    var kids = new System.Collections.Generic.List<Transform>();
                    foreach (Transform c in srcHull)
                        if (c.name.ToLowerInvariant().Contains("track"))
                            kids.Add(c);
                    foreach (var c in kids)
                    {
                        c.SetParent(rigHull != null ? rigHull : vic.transform, true);
                        moved++;
                    }
                }

                UnityEngine.Object.Destroy(inst);
                ModLog.Trace("[Tracks] vanilla track roots adopted=" + moved);
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("[Tracks] rip failed: " + e.Message);
            }
        }

        private static void MakeOpaque(GameObject root)
        {
            int n = 0;
            var seen = new System.Collections.Generic.HashSet<Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer)
                    continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || seen.Contains(m))
                        continue;
                    seen.Add(m);
                    if (m.HasProperty("_Mode"))
                        m.SetFloat("_Mode", 0f);
                    if (m.HasProperty("_SrcBlend"))
                        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    if (m.HasProperty("_DstBlend"))
                        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                    if (m.HasProperty("_ZWrite"))
                        m.SetFloat("_ZWrite", 1f);
                    if (m.HasProperty("_Cutoff"))
                        m.SetFloat("_Cutoff", 0f);
                    m.DisableKeyword("_ALPHATEST_ON");
                    m.DisableKeyword("_ALPHABLEND_ON");
                    m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.renderQueue = 2000;
                    n++;
                }
            }

            ModLog.Trace("[FullSwap] forced opaque materials: " + n);
        }

        private static void MakeDoubleSided(GameObject root)
        {
            int made = 0;
            var sources = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in sources)
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null)
                    continue;
                string n = mf.gameObject.name.ToLowerInvariant();
                if (n.Contains("track_l") || n.Contains("track_r") || n.Contains("_ds"))
                    continue;
                Mesh copy = UnityEngine.Object.Instantiate(mf.sharedMesh);
                copy.name = mf.sharedMesh.name + "_ds";
                var tris = copy.triangles;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int t = tris[i];
                    tris[i] = tris[i + 2];
                    tris[i + 2] = t;
                }

                copy.triangles = tris;
                copy.RecalculateNormals();
                // push the copy out along its normals so it cannot z-fight with the original surface
                {
                    var vts = copy.vertices;
                    var nms = copy.normals;
                    for (int vi = 0; vi < vts.Length; vi++)
                        vts[vi] += nms[vi] * 0.0006f;
                    copy.vertices = vts;
                }

                var go = new GameObject(mf.gameObject.name + "_ds");
                go.transform.SetParent(mf.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                go.AddComponent<MeshFilter>().sharedMesh = copy;
                var r2 = go.AddComponent<MeshRenderer>();
                r2.sharedMaterials = mr.sharedMaterials;
                r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                made++;
            }

            ModLog.Trace("[FullSwap] backface copies: " + made);
        }

        private static void ClearStrayKit(Vehicle vic, GameObject hull, GameObject turret)
        {
            if (vic == null)
                return;
            Vector3 centre = vic.transform.position;
            int cleared = 0;
            foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                if (r.GetComponentInParent<Vehicle>(true) != vic)
                    continue;
                if (hull != null && r.transform.IsChildOf(hull.transform))
                    continue;
                if (turret != null && r.transform.IsChildOf(turret.transform))
                    continue;
                string n = r.name.ToLowerInvariant();
                bool kit = n.Contains("relikt") || n.Contains("slat") || n.Contains("kontakt") || n.Contains("k5") || n.Contains("ubh") || n.Contains("era") || n.Contains("turret stuff");
                if (!kit)
                    continue;
                if (Vector3.Distance(r.bounds.center, centre) > 15f)
                    continue;
                r.enabled = false;
                cleared++;
            }

            if (cleared > 0)
                ModLog.Info("[FullSwap] cleared " + cleared + " owned legacy kit renderers");
        }
    }

    /// <summary>
    /// Keeps the track chain bones on the wheel contact points, replacing the game component.
    /// </summary>
    public class ChainDriver : MonoBehaviour
    {
        public Vehicle vic;
        public GameObject hull;
        private Transform[, ] bones;
        private Transform[, ] wheels;
        private float radius = 0.38f;
        private void Start()
        {
            bones = new Transform[2, 6];
            wheels = new Transform[2, 6];
            if (vic == null || hull == null)
                return;
            for (int side = 0; side < 2; side++)
            {
                string s = side == 0 ? "l" : "r";
                for (int i = 1; i <= 6; i++)
                {
                    foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == null)
                            continue;
                        string n = t.name.ToLowerInvariant();
                        if (n == "track_" + s + "_" + i)
                            bones[side, i - 1] = t;
                    }

                    foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
                    {
                        if (pv.noSpin)
                            continue;
                        string tn = pv.target != null ? pv.target.name.ToLowerInvariant() : "";
                        if (tn == "wheel_" + s + "_" + i)
                            wheels[side, i - 1] = pv.transform;
                    }
                }
            }

            int found = 0;
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < 6; i++)
                    if (bones[side, i] != null && wheels[side, i] != null)
                        found++;
            ModLog.Trace("[FullSwap] chain driver ready, pairs=" + found);
        }

        private void LateUpdate()
        {
            if (bones == null || wheels == null)
                return;
            // the two end bones set the loop length, so they go on the model idler / sprocket
            // first; the road wheel bones then make the chain hug the wheels
            for (int side = 0; side < 2; side++)
            {
                string s = side == 0 ? "l" : "r";
                DriveEnd("idler_" + s);
                DriveEnd("sprocket_" + s);
                for (int i = 0; i < 6; i++)
                {
                    var b = bones[side, i];
                    var w = wheels[side, i];
                    if (b == null || w == null)
                        continue;
                    b.position = w.position + Vector3.down * radius;
                    b.rotation = w.rotation;
                }
            }
        }

        private void DriveEnd(string boneName)
        {
            if (vic == null || hull == null)
                return;
            Transform bone = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (t.name.ToLowerInvariant() == boneName)
                {
                    bone = t;
                    break;
                }
            }

            if (bone == null)
                return;
            foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
            {
                if (pv.target == null)
                    continue;
                if (pv.target.name.ToLowerInvariant() != boneName)
                    continue;
                bone.position = pv.transform.position;
                bone.rotation = pv.transform.rotation;
                return;
            }
        }
    }

    /// <summary>
    /// Publishes the vehicle ground speed, which the wheels use to roll.
    /// </summary>
    public class SpinMaster : MonoBehaviour
    {
        public Transform vehicle;
        public static float Speed;
        private Vector3 last;
        private void LateUpdate()
        {
            if (vehicle == null)
                return;
            Vector3 now = vehicle.position;
            if (last != Vector3.zero && Time.deltaTime > 0.0001f)
                Speed = Vector3.Dot((now - last) / Time.deltaTime, vehicle.forward);
            last = now;
        }
    }

    /// <summary>
    /// Copies a game wheel transform onto a model part every frame.
    /// </summary>
    public class WheelFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset; // world space shift, used to widen the model track gauge
        public Vector3 basePos; // where the model part sits at rest
        public Quaternion baseRot;
        public Transform frame; // the hull the wheel belongs to
        public Vector3 baseLocalPos; // rest pose in hull space
        public Quaternion baseLocalRot;
        public Vector3 restPos; // where the game node sat at bind time
        public Quaternion restRot;
        public Transform spinTarget; // optional: node whose rotation is the wheel spin
        public Quaternion spinRest;
        public Vector3 spinRestPos;
        public float radius = 0.38f;
        public bool noSpin;
        public bool drivenByGame;
        private float angle;
        private void LateUpdate()
        {
            if (target == null)
                return;
            // the part keeps its authored place and only follows the *motion* of the game node
            // (suspension travel, wheel spin), instead of being snapped onto the node
            // pick whichever source actually moves: some rigs drive the visual bone, others the
            // controller, and only one of them carries the suspension travel
            Vector3 deltaA = target.position - restPos;
            Vector3 deltaB = spinTarget != null ? spinTarget.position - spinRestPos : Vector3.zero;
            Vector3 travel = deltaB.sqrMagnitude > deltaA.sqrMagnitude ? deltaB : deltaA;
            // the wheel must travel with the hull: its rest pose is stored in hull space, so a
            // turning hull does not leave the wheels behind
            Vector3 anchor = frame != null ? frame.TransformPoint(baseLocalPos) : basePos;
            transform.position = anchor + travel + offset;
            Quaternion restWorld = frame != null ? frame.rotation * baseLocalRot : baseRot;
            Quaternion basis = spinTarget != null ? spinTarget.rotation * Quaternion.Inverse(spinRest) * restWorld : target.rotation * Quaternion.Inverse(restRot) * restWorld;
            // wheels must roll even when the game node does not spin, so the travel is integrated
            // from the vehicle speed and applied about the axle; suspension arms never roll
            if (!noSpin)
                angle += SpinMaster.Speed * Time.deltaTime / Mathf.Max(0.1f, radius) * Mathf.Rad2Deg;
            transform.rotation = noSpin ? basis : basis * Quaternion.AngleAxis(angle, Vector3.right);
        }
    }

    /// <summary>
    /// Applies the rig turret yaw to the model turret group without re-parenting it.
    /// </summary>
    public class TurretFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 baseEuler = Vector3.zero;
        private void LateUpdate()
        {
            if (target == null)
                return;
            // stay attached to the parent: only the local yaw is offset by the rig turret angle
            transform.localRotation = Quaternion.Euler(baseEuler.x, baseEuler.y + target.localEulerAngles.y, baseEuler.z);
        }
    }
}

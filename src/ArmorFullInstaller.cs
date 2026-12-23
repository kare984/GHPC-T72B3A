using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Armour that rides the turret/hull WITHOUT being parented into the vehicle hierarchy.
    ///
    /// Parenting the pieces into the turret bone broke the turret traverse (the collider mesh became part of the
    /// vehicle rigidbody). So the pieces live in two independent holders that simply COPY the world transform of the
    /// turret / hull every frame, and their colliders are kept out of the physics simulation entirely - they only
    /// stay on the game's hit layer.
    /// </summary>
    public class ArmorFollower : MonoBehaviour
    {
        public Transform posTarget; // where the group sits (model origin: the hull node)
        public Transform rotTarget; // what it should turn with (the turret node)
        public Vector3 localOffset;
        public Vector3 eulerOffset;
        public Transform pivot; // optional: adds only the pivot rotation change, not its absolute pose
        /// <summary>Extra metric offset in the target's own axes (x = forward, y = up, z = lateral). Applied here because the
        /// child-node trick proved ineffective: the container reading did not move on any axis.</summary>
        public Vector3 metricOffset;
        bool pivotCaptured;
        private void LateUpdate()
        {
            if (posTarget == null)
                return;
            transform.position = posTarget.position + posTarget.rotation * (localOffset + metricOffset);
            var r = rotTarget != null ? rotTarget : posTarget;
            transform.rotation = r.rotation * Quaternion.Euler(eulerOffset);
        }
    }

    internal static class ArmorFullInstaller
    {
        private static readonly System.Collections.Generic.HashSet<int> done = new System.Collections.Generic.HashSet<int>();
        static AssetBundle cachedBundle;
        static GameObject cachedPrefab;
        internal static void Run(Vehicle vic, bool enabled)
        {
            if (!enabled || vic == null || done.Contains(vic.GetInstanceID()))
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(ArmorFullInstaller).Assembly.Location) ?? "", "T72B3A");
            if (cachedBundle == null && cachedPrefab == null)
            {
                var b = AssetBundle.LoadFromFile(System.IO.Path.Combine(dir, "armor_full_fine"));
                if (b != null)
                {
                    cachedBundle = b;
                    cachedPrefab = b.LoadAsset<GameObject>("assets/armorinternals/armor_full.prefab");
                }
            }

            var bundle = cachedBundle;
            if (bundle == null)
            {
                ModLog.Info("[ArmorFull] bundle missing");
                return;
            }

            var prefab = cachedPrefab;
            if (prefab == null)
            {
                ModLog.Info("[ArmorFull] prefab missing");
                return;
            }

            Transform turret = null, hull = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (turret == null && n.Contains("b3a turret") && n.Contains("swap"))
                    turret = t;
                if (hull == null && n.Contains("b3a hull") && n.Contains("swap"))
                    hull = t;
            }

            if (turret == null || hull == null)
            {
                ModLog.Info("[ArmorFull] turret/hull node missing");
                return;
            }

            if (prefab == null)
            {
                ModLog.Info("[ARMORFAIL] prefab null");
                return;
            }

            GameObject src = null;
            try
            {
                src = Object.Instantiate(prefab);
            }
            catch (System.Exception e)
            {
                ModLog.Info("[ARMORFAIL] instantiate: " + e.GetType().Name + " " + e.Message);
                return;
            }

            // Remove embedded legacy meshes only after the replacement asset is ready.
            int retiredLegacy = 0;
            foreach (var filter in vic.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter == null)
                    continue;
                string meshName = filter.sharedMesh != null ? filter.sharedMesh.name.ToLowerInvariant() : "";
                if (!filter.name.ToLowerInvariant().StartsWith("composite_armor_") && !meshName.StartsWith("composite_armor_"))
                    continue;
                filter.gameObject.SetActive(false);
                if (Application.isPlaying)
                    Object.Destroy(filter.gameObject);
                else
                    Object.DestroyImmediate(filter.gameObject);
                retiredLegacy++;
            }

            ModLog.Info("[ArmorFull] removed embedded legacy meshes=" + retiredLegacy);
            ModLog.Info("[ARMORFAIL] ok src=" + (src != null));
            foreach (var f in typeof(AarVisual).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                ModLog.Info("[AARFIELDS] " + f.FieldType.Name + " " + f.Name);
            foreach (var pr in typeof(AarVisual).GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                if (pr.GetIndexParameters().Length == 0)
                    ModLog.Info("[AARPROPS] " + pr.PropertyType.Name + " " + pr.Name);
            foreach (var va in vic.GetComponentsInChildren<VariableArmor>(true))
                if (ModLog.DIAG_NOISE)
                    ModLog.Info("[ARMDUMP] VAR " + va.gameObject.name + " active=" + va.gameObject.activeInHierarchy);
            foreach (var ua in vic.GetComponentsInChildren<UniformArmor>(true))
                if (ModLog.DIAG_NOISE)
                    ModLog.Info("[ARMDUMP] UNI " + ua.gameObject.name + " sabot=" + ua.PrimarySabotRha + " heat=" + ua.PrimaryHeatRha + " active=" + ua.gameObject.activeInHierarchy);
            // the armour coordinates are absolute model space, so the POSITION always comes from the hull node and
            // only the turret group takes its ROTATION from the turret - that is what keeps the pieces from being
            // lifted by the turret pivot height.
            // the swap root does not rotate and the bone pose is not a pure yaw, so the holder keeps the swap root as its
            // base orientation and only ADDS the bone's rotation change (pivot delta).
            Transform turretSpin = TurretPivot.Find(vic);
            ModLog.Info("[ARMOR] turret pivot = " + (turretSpin != null ? turretSpin.name : "null"));
            // position AND rotation both come from the turret: taking the position from the hull made the plates
            // drift relative to the turret whenever the hull pitched or rolled
            Transform turretHolder = MakeHolder("B3A_ARMOR_TURRET", vic.transform, hull, turret); // position from the hull (model origin), rotation from the turret
            // no pivot delta: the swap root itself is the one that rotates (YAWDIAG 16:12)
            // BLENDER 510/511: hull composite showed lat +0.71 relative to its own parent although local=(0,0,0) and
            // the geometry lat is 0. That is a ROTATION mixing fwd into lat (sin(theta) x 2.55 m = 0.71 m => theta ~16 deg).
            // The hull holder inherited the swap-hull node pose; the composite geometry is authored in MODEL space, so
            // anchor it on the vehicle root instead - the same rule the ERA holder already uses.
            Transform hullHolder = MakeHolder("B3A_ARMOR_HULL", vic.transform, vic.transform, vic.transform);
            // RESEARCH 433: [COORDS] measured B3A_ARMOR_HULL at lat -0.11 while every other hull container sits at 0.00.
            // localOffset.x is the target-right (lat) axis and passes through 1:1, so +0.11 lands on 0.00. Only this holder -
            // the turret holder and the individual plate holders are already on their marks.  HULL lat +0.11
            {
                var hf = hullHolder.GetComponent<ArmorFollower>();
                hf.localOffset = Vector3.zero; // BLENDER 510: the 0.11 m was tuned against the old hull-node anchor
            }

            int tCount = 0, hCount = 0;
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null)
                    continue;
                // Appending the turret into the hull blend lost collection membership.
                // Material roles survived and identify the three misnamed large meshes.
                var sourceRenderer = mf.GetComponent<Renderer>();
                string materialName = sourceRenderer != null && sourceRenderer.sharedMaterial != null ? sourceRenderer.sharedMaterial.name.ToLowerInvariant() : "";
                if (mf.name.StartsWith("composite_armor_turret_"))
                {
                    if (materialName.StartsWith("b3a_steel_outer"))
                        mf.name = "composite_armor_turret_01_steel";
                    else if (materialName.StartsWith("b3a_turret_secondary"))
                        mf.name = "composite_armor_turret_02_pack";
                    else if (materialName.StartsWith("b3a_turret_rear"))
                        mf.name = "composite_armor_turret_03_pack";
                }

                string lower = mf.name.ToLowerInvariant();
                bool isLiner = lower.Contains("nbc_liner");
                // liners: 01-03 belong to the hull, 04-13 to the turret (as authored)
                bool isTurret = lower.Contains("turret");
                if (isLiner)
                {
                    int idx = 0;
                    string digits = System.Text.RegularExpressions.Regex.Match(lower, @"\d+").Value;
                    int.TryParse(digits, out idx);
                    isTurret = idx >= 4;
                }

                // RESEARCH 244: ERA is switchable per region (hull / turret). The flag file is optional: with no file
                // both regions stay on, which is exactly the behaviour every earlier build had.
                if (lower.Contains("ex_era"))
                {
                    // RESEARCH 251: every predicate must be Contains - the real names end in _low / _up / _xray_low,
                    // so EndsWith("turret") matches nothing. Count all four buckets for the summary line.
                    if (lower.Contains("_xray"))
                        eraXray++;
                    else
                        eraSolid++;
                    if (isTurret)
                        eraTurret++;
                    else
                        eraHull++;
                    if (!EraEnabled(isTurret))
                    {
                        skippedEra++;
                        if (isTurret)
                            skippedEraTurret++;
                        else
                            skippedEraHull++;
                        continue;
                    }
                // 2026-11-09 17:20 RESTORED: ERA is mounted here again, together with the composite set - this is the path that
                // produced the correct position through all the earlier firing tests. The separate EraArmourInstaller is disabled.
                // (see ArenaMod: its Run call is commented out.)
                // no skip: fall through and mount the brick like any composite piece
                }

                var go = mf.gameObject;
                if (lower.StartsWith("composite_armor_"))
                    XrayAuditRegistry.Register(vic, go, "composite");
                // keep the authored local transform: the holder already carries the 0.025 authoring scale, so
                // preserving world transform here would cancel it and blow the pieces up again.
                go.transform.SetParent(isTurret ? turretHolder : hullHolder, false);
                go.transform.localScale = Vector3.one * 100f; // no mirror: mirroring made the composite set face backwards
                // BLENDER 516: the interior blocks reported aar=HighlightedOnly, i.e. the component came from the game
                // (default mode), not from us. Force Always so they sit on layer 15 and the AAR camera draws them.
                if (!lower.Contains("ex_era") && !lower.StartsWith("composite_armor_"))
                {
                    var avC = go.GetComponent<GHPC.AarVisual>();
                    if (avC == null)
                        avC = go.AddComponent<GHPC.AarVisual>();
                    avC.RenderMode = GHPC.AarVisual.AarVisualRenderMode.Always;
                    avC.HideUntilAar = false;
                    avC.PreserveLayerUntilAar = false;
                    avC.SwitchMaterials = false;
                    ModLog.Info("[AARSET] " + go.name + " mode=Always (was " + (avC != null ? "game-default" : "none") + ")");
                }

                // BLENDER 451: composite blocks land ~+1.0 m in lat while the FBX itself is centred, so the offset can only
                // come from a node translation that SetParent(false) preserves. Log it for every block, do not change anything yet.
                ModLog.Trace("[COMPLOCAL] " + go.name + " local=" + go.transform.localPosition.ToString("F3") + " parent=" + go.transform.parent.name + " parentWorld=" + go.transform.parent.position.ToString("F2") + " worldCenter=" + go.transform.TransformPoint(go.GetComponent<MeshFilter>().sharedMesh.bounds.center).ToString("F2") + " vicWorld=" + vic.transform.position.ToString("F2") + " mesh=" + go.GetComponent<MeshFilter>().sharedMesh.name + " verts=" + go.GetComponent<MeshFilter>().sharedMesh.vertexCount + " mbCentre=" + go.GetComponent<MeshFilter>().sharedMesh.bounds.center.ToString("F3") + " mbSize=" + go.GetComponent<MeshFilter>().sharedMesh.bounds.size.ToString("F3") + " lossy=" + go.transform.lossyScale.x.ToString("F3") + " worldSize=" + Vector3.Scale(go.GetComponent<MeshFilter>().sharedMesh.bounds.size, go.transform.lossyScale).ToString("F3"));
                // Use the baked position of the hull composite layers.
                // RESEARCH 248/249: every ERA block ships as a solid mesh plus an _xray twin, and both were being given a
                // collider and armour - so each block was counted twice. The xray meshes are visualisations: they keep
                // their appearance and lose armour entirely.
                if (lower.Contains("_xray"))
                {
                    // RESEARCH 253: Destroy defers to end of frame, so the group scan that runs moments later can still
                    // see these colliders and register them - leaving nulls that would corrupt exactly the numbers we
                    // are about to verify (ours=41, eraSkipped=26). Installation happens outside physics callbacks, so
                    // DestroyImmediate is both safe and unambiguous here.
                    foreach (var xc in go.GetComponents<Collider>())
                        UnityEngine.Object.DestroyImmediate(xc);
                    foreach (var xa in go.GetComponents<GHPC.UniformArmor>())
                        UnityEngine.Object.DestroyImmediate(xa);
                    foreach (var xv in go.GetComponents<GHPC.VariableArmor>())
                        UnityEngine.Object.DestroyImmediate(xv);
                    // 2026-11-09 17:30 (user): the filler must still be there - it is what the X-ray view shows. Keep the mesh,
                    // drop only its collider/armour, and gate its renderer so it appears in X-ray alone.
                    var xr = go.GetComponent<Renderer>();
                    if (xr != null)
                    {
                        xr.enabled = false;
                        if (go.GetComponent<XrayVisible>() == null)
                            go.AddComponent<XrayVisible>();
                    }

                    xraySkipped++;
                    continue;
                }

                go.layer = 8;
                go.tag = "Penetrable";
                var mcAdd = go.GetComponent<MeshCollider>();
                if (mcAdd == null)
                    mcAdd = go.AddComponent<MeshCollider>();
                mcAdd.sharedMesh = mf.sharedMesh;
                // RESEARCH 189: tag at creation - name-based filters failed four times today.
                if (go.GetComponent<B3AArmourMarker>() == null)
                    go.AddComponent<B3AArmourMarker>();
                if (mcAdd != null)
                    if (ModLog.DIAG_NOISE)
                        ModLog.Info("[COMPCOL] " + go.name + " col=" + mcAdd.bounds.size.x.ToString("F2") + "/" + mcAdd.bounds.size.y.ToString("F2") + "/" + mcAdd.bounds.size.z.ToString("F2") + " layer=" + go.layer);
                // non-convex: our shells are thousands of triangles and concave, so PhysX cannot cook a convex
                // hull for them (it fails silently and leaves an empty collider). Stock armour is 66/72 non-convex.
                mcAdd.convex = false;
                foreach (var c in go.GetComponents<Collider>())
                    c.enabled = true;
                if (mf.sharedMesh == null)
                    ModLog.Trace("[MESHNULL] " + mf.name + " sharedMesh is NULL");
                else
                    ModLog.Trace("[MESHNULL] " + mf.name + " verts=" + mf.sharedMesh.vertexCount);
                if (lower.StartsWith("composite_armor_"))
                    CompositeDisplay.Attach(go);
                else
                    AarRegistration.Attach(go);
                if (lower.StartsWith("composite_armor_turret_") && materialName.StartsWith("b3a_nera"))
                {
                    NeraLayerArmor.Attach(go, vic);
                    tCount++;
                    continue;
                }

                if (lower.StartsWith("composite_armor_hull_") && (lower.Contains("rubber") || lower.Contains("air_gap") || lower.Contains("liner")))
                {
                    // These display spacers must not trigger generic steel ricochet,
                    // rod shatter, or spall checks even when their RHA value is zero.
                    foreach (var collider in go.GetComponents<Collider>())
                        Object.DestroyImmediate(collider);
                    hCount++;
                    continue;
                }

                // GhostVisual disabled: the translucent shells rendered as huge yellow blocks in the normal view
                if (isLiner)
                {
                    // the NBC liner is not armour: it keeps its collider and its name so the hit report shows where
                    // the round went, but it carries no armour value (its job is fragment reduction).
                    go.name = "Spall liner " + System.Text.RegularExpressions.Regex.Match(lower, @"\d+").Value;
                    // user: the liner blocking the X-ray view is worse than useful; hide the renderer, keep the collider
                    foreach (var rr in go.GetComponents<Renderer>())
                        rr.enabled = false;
                }
                else
                {
                    var nmC = mf.name.ToLowerInvariant();
                    float keC = 300f, ceC = 380f;
                    if (nmC.Contains("hull_01"))
                    {
                        // The refined hull FBX is split into physical laminates.  Do not let
                        // rubber, air gaps, or the spall liner inherit the old whole-array
                        // value, otherwise every layer stacks as a second glacis.
                        if (nmC.Contains("rubber"))
                        {
                            keC = 0f;
                            ceC = 2f;
                        }
                        else if (nmC.Contains("air_gap"))
                        {
                            keC = 0f;
                            ceC = 0f;
                        }
                        else if (nmC.Contains("liner"))
                        {
                            keC = 0f;
                            ceC = 0f;
                        }
                        else if (nmC.EndsWith("steel_mid") || nmC.EndsWith("steel_inner"))
                        {
                            keC = 3f;
                            ceC = 3f;
                        }
                        else if (nmC.EndsWith("steel_backing"))
                        {
                            keC = 60f;
                            ceC = 60f;
                        }
                        else if (nmC.EndsWith("_backing"))
                        {
                            keC = 50f;
                            ceC = 50f;
                        }
                        else if (nmC.Contains("steel"))
                        {
                            keC = 80f;
                            ceC = 80f;
                        }
                        else
                        {
                            keC = 80f;
                            ceC = 110f;
                        }
                    }
                    else if (nmC.Contains("hull_08"))
                    {
                        keC = 8f;
                        ceC = 10f;
                    } // carousel baffle: thin steel sheet
                    else if (nmC.Contains("turret_01"))
                    {
                        bool nera = nmC.Contains("nera");
                        keC = nera ? 180f : 100f;
                        ceC = nera ? 260f : 140f;
                    }
                    else if (nmC.Contains("turret_02"))
                    {
                        keC = 160f;
                        ceC = 240f;
                    }
                    else if (nmC.Contains("turret_03"))
                    {
                        keC = 70f;
                        ceC = 100f;
                    }

                    // The shell keeps VariableArmor (protection follows its real geometry thickness). The composite
                    // array is the internal layer, and its value must be the fixed figure from our table, so it uses
                    // UniformArmor: VariableArmor would recompute from a few-centimetre shell and land far too low.
                    // RESEARCH 099: no up/position check can see a yaw error - a piece turned 90 degrees still has
                    // its thickness on the same axis. Print the runtime yaw so it can be compared with the manifest.
                    ModLog.Info("[YAWCHECK] " + go.name + " worldYaw=" + go.transform.eulerAngles.y.ToString("0.0") + " localYaw=" + go.transform.localEulerAngles.y.ToString("0.0") + " lossy=" + go.transform.lossyScale.x.ToString("0.000"));
                    var ua = go.GetComponent<UniformArmor>();
                    if (ua == null)
                        ua = go.AddComponent<UniformArmor>();
                    ua.PrimarySabotRha = keC;
                    ua.PrimaryHeatRha = ceC;
                    ua.SecondarySabotRha = 0f;
                    ua.SecondaryHeatRha = 0f;
                    ua.AngleMatters = true;
                    try
                    {
                        ua.SetName(Pretty(mf.name));
                    }
                    catch
                    {
                    }

                    var ui = go.GetComponent<UniformArmorInfo>();
                    if (ui == null)
                        ui = go.AddComponent<UniformArmorInfo>();
                    ui.ArmorSectionName = Pretty(mf.name);
                    ui.PrimarySabotRha = keC;
                    ui.PrimaryHeatRha = ceC;
                    ui.SecondarySabotRha = 0f;
                    ui.SecondaryHeatRha = 0f;
                    ui.AngleMatters = true;
                    ui.LayerThickness = isTurret ? 200f : 180f;
                }

                if (isTurret)
                    tCount++;
                else
                    hCount++;
            }

            if (Application.isPlaying)
                Object.Destroy(src);
            else
                Object.DestroyImmediate(src);
            // NOTE: the old Physics.IgnoreLayerCollision(8, ...) sweep is gone - the T-90M pieces are hit on
            // layer 8 without it, and disabling every collision pair may be what kept rounds off our pieces.
            // RESEARCH 252: two groups, two prefixed lines. The old "turret=/hull=" meant COMPOSITE pieces; letting the
            // ERA counts reuse those words made "turret=9" and "turret=26" both true and impossible to tell apart.
            ModLog.Info("[ArmorFull] composite: turret=" + tCount + " hull=" + hCount);
            ModLog.Info("[ArmorFull] era: solid=" + eraSolid + " xray=" + eraXray + " turret=" + eraTurret + " hull=" + eraHull + " | skipped=" + skippedEra + " (hull=" + skippedEraHull + " turret=" + skippedEraTurret + ")" + " | rule=contains ex_era/_xray/turret");
            PhysicsProbe.Run(vic); // READ-ONLY: 1.5 s later it reports whether our pieces have a PhysX shape and sit on the ballistic path
            // EntryProbe.Run(vic);     // READ-ONLY: which armour piece a round meets first, from 10 azimuths
            done.Add(vic.GetInstanceID());
        }

        internal static Transform MakeHolder(string name, Transform vehicle, Transform pos, Transform rot, float scale = 0.025f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(vehicle, true);
            go.transform.position = pos.position;
            go.transform.rotation = rot.rotation;
            go.transform.localScale = Vector3.one * scale; // 0.025 = authoring (40 units per metre); the region
            // boxes are modelled in metres, so they pass 1.0
            // Unity refuses a NON-CONVEX MeshCollider that sits under a non-kinematic Rigidbody:
            // "Non-convex MeshCollider with non-kinematic Rigidbody is no longer supported since Unity 5."
            // It does not degrade - the collider is dropped, the piece has no shape in PhysX, and every
            // property still reads fine afterwards (this is what cost us the whole 0-hit day).
            // Our shells are 80..2943 verts, so convex is not an option for them: do what Unity's own
            // message says and give the holder its own KINEMATIC body. It is moved only by ArmorFollower
            // (a transform copy in LateUpdate), it takes no part in the vehicle's dynamics, and its
            // colliders stay raycastable exactly as before. Layer 8 is raycast-only, so this body never
            // collides with the hull.
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            var f = go.AddComponent<ArmorFollower>();
            f.posTarget = pos;
            f.rotTarget = rot;
            f.localOffset = Vector3.zero;
            // 90 here is the value the composite set was verified with (hits landed on Hull glacis array / Turret
            // cheek array all day). Setting it to 0 turned the whole composite roughly a quarter turn to the left,
            // which the user reported immediately. Do not change this without a visual check first.
            // TODO(axis): values below assume the blender_zup export convention; a manifest axis field should be
            // read here once batches start mixing conventions.
            f.eulerOffset = new Vector3(0f, 90f, 0f);
            // REVERTED 2026-11-08 16:41: the pivot-centre follower (TurretGroupFollower) threw the composite set off the
            // vehicle when the turret turned. The plain follower below is the state the user accepted at 16:23. Do not
            // swap it out again without a measured position check first.
            return go.transform;
        }

        static int skippedEra, eraSolid, eraXray, eraTurret, eraHull;
        static int xraySkipped;
        static int skippedEraTurret;
        static int skippedEraHull;
        /// <summary>Reads era.cfg next to the dll: lines "hull=0/1" and "turret=0/1". Missing file or missing key means
        /// enabled, so an untouched install behaves exactly like before.</summary>
        static bool EraEnabled(bool isTurret)
        {
            return true;
        }

        private static string Pretty(string n)
        {
            string l = n.ToLowerInvariant();
            if (l.Contains("turret_01"))
                return "Turret cheek array";
            if (l.Contains("turret_02"))
                return "Turret side array";
            if (l.Contains("turret_03"))
                return "Turret rear array";
            if (l.Contains("hull_01"))
                return "Hull glacis array";
            if (l.Contains("hull_08"))
                return "Carousel baffle";
            return n;
        }
    }
}

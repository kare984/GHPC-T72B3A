using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Binds the whole turret to the game turret node and the gun cluster to the game gun node.</summary>
    public class TurretGunFollow : MonoBehaviour
    {
        public Transform vehicle;
        private Transform gameTurret, gameGun, ourTurret;
        private readonly System.Collections.Generic.List<Transform> barrels = new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.List<Transform> canvas = new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.List<Transform> canvasBones = new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.Dictionary<Transform, Quaternion> canvasRest = new System.Collections.Generic.Dictionary<Transform, Quaternion>();
        private readonly System.Collections.Generic.Dictionary<Transform, Vector3> canvasScale = new System.Collections.Generic.Dictionary<Transform, Vector3>();
        private float lastPitch;
        private float trunnionOffset = 0.35f;
        private Transform trunnionBone;
        private Quaternion trunnionRest = Quaternion.identity;
        private bool gunBound;
        private bool slewDumped;
        public bool wholeVehicleMode = true; // gun already lives inside the whole-vehicle prefab
        private Transform ourBone;
        private Transform breechMesh;
        private Transform breechBone;
        private Transform pivotTurret;
        private Transform pivotGun;
        private Quaternion turRest = Quaternion.identity, gunRest = Quaternion.identity;
        private Vector3 yawAxis = Vector3.up, pitchAxis = Vector3.right;
        private bool axisReady;
        private float gameYaw0 = float.NaN;
        private float restYawFix = float.NaN;
        private Quaternion turRestWorld = Quaternion.identity;
        private Transform ringBone;
        private bool nodeBound;
        private readonly System.Collections.Generic.Dictionary<string, Transform> gunSmrByBone = new System.Collections.Generic.Dictionary<string, Transform>();
        private float prevBoneYaw;
        private bool boneSearched;
        public bool useParenting = false; // rolled back: rotation copy works, pivot experiments did not
        public float turretSeatY = 0f; // must stay 0: model appearance/position must not be altered
        private bool turretParented;
        private Transform pivot;
        private int slewAttempts;
        private Transform turretPivot;
        private float prevYaw;
        private bool gunWarned;
        private Vector3 trunnionPoint;
        private bool trunnionReady;
        private bool logged;
        private void Start()
        {
            if (vehicle == null)
                return;
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (gameTurret == null && n == "turret")
                    gameTurret = t;
                if (gameGun == null && n == "gun")
                    gameGun = t;
            }

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (ourTurret == null && n.Contains("bone_turret"))
                    ourTurret = RootUnderMe(r.transform);
                // main gun = everything under the gun_barrel hierarchy + bone_gun parts, never the MG
                // names taken straight from the Blender outliner
                bool mgPart = n.Contains("gun_barrel_02") // AA MG barrel (child of gun_barrel)
 || n.Contains("bone_mg") // bone_mg_aa_h / bone_mg_aa_v / bone_mg_gun_twin
 || n.Contains("mg_gun") || n.Contains("twin") || n.Contains("kord") || n.Contains("nsvt") || n.Contains("pkt");
                for (var p = r.transform.parent; p != null && !mgPart; p = p.parent)
                    if (p.name.ToLowerInvariant().Contains("mg_"))
                        mgPart = true;
                bool underGunRoot = false;
                for (var p = r.transform; p != null; p = p.parent)
                {
                    string pn = p.name.ToLowerInvariant();
                    if (pn.Contains("gun_barrel"))
                    {
                        underGunRoot = true;
                        break;
                    }

                    if (pn.Contains("mg_"))
                        break;
                }

                if (!mgPart && (underGunRoot || n.Contains("bone_gun")))
                {
                    // the AA barrel is short (~1.5 m); main gun segments are long
                    Vector3 bs2 = r.bounds.size;
                    float longest2 = Mathf.Max(bs2.x, Mathf.Max(bs2.y, bs2.z));
                    if (longest2 > 2.0f || n.Contains("bone_gun"))
                    {
                        if (!barrels.Contains(r.transform))
                            barrels.Add(r.transform);
                        if (ourTurret == null)
                            ourTurret = RootUnderMe(r.transform);
                    }
                }

                if (n.Contains("ex_decor_12") && !canvas.Contains(r.transform))
                {
                    canvas.Add(r.transform);
                    canvasScale[r.transform] = r.transform.localScale;
                }

                if (!mgPart && (n.Contains("gun_barrel") || n.Contains("bone_gun")))
                {
                    Vector3 bs = r.bounds.size;
                    float longest = Mathf.Max(bs.x, Mathf.Max(bs.y, bs.z));
                    if (longest > 3.0f) // main gun only, the AA barrel is ~1.5 m
                    {
                        if (!barrels.Contains(r.transform))
                            barrels.Add(r.transform);
                        if (ourTurret == null)
                            ourTurret = RootUnderMe(r.transform);
                    }
                }
            }

            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                    continue;
                foreach (var b in smr.bones)
                {
                    if (b == null)
                        continue;
                    if (!b.name.ToLowerInvariant().Contains("cls_gun"))
                        continue;
                    if (canvasRest.ContainsKey(b))
                        continue;
                    canvasBones.Add(b);
                    canvasRest[b] = b.localRotation;
                }
            }

            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string tn = t.name.ToLowerInvariant();
                if (tn.Contains("bone_gun_barrel") || tn.Contains("bone_gun"))
                {
                    trunnionBone = t;
                    trunnionRest = t.localRotation;
                    if (tn.Contains("bone_gun_barrel"))
                        break;
                }
            }

            // pivoting point = rear face of the gun barrel group (the physical trunnion)
            if (barrels.Count > 0)
            {
                Bounds gb = new Bounds();
                bool first = true;
                foreach (var b in barrels)
                {
                    var rr = b.GetComponent<Renderer>();
                    if (rr == null)
                        continue;
                    if (first)
                    {
                        gb = rr.bounds;
                        first = false;
                    }
                    else
                        gb.Encapsulate(rr.bounds);
                }

                if (!first)
                {
                    Vector3 fwd = ourTurret != null ? ourTurret.forward : Vector3.forward;
                    float minProj = float.MaxValue, maxProj = float.MinValue;
                    foreach (var c in new[]
                    {
                        gb.min,
                        gb.max,
                        new Vector3(gb.min.x, gb.min.y, gb.max.z),
                        new Vector3(gb.max.x, gb.min.y, gb.min.z),
                        new Vector3(gb.min.x, gb.max.y, gb.max.z),
                        new Vector3(gb.max.x, gb.max.y, gb.min.z)
                    }

                    )
                    {
                        float p2 = Vector3.Dot(c, fwd);
                        if (p2 < minProj)
                            minProj = p2;
                        if (p2 > maxProj)
                            maxProj = p2;
                    }

                    trunnionPoint = gb.center - fwd * ((maxProj - minProj) * 0.5f);
                    ModLog.Trace("[TG] trunnionPoint=" + trunnionPoint.ToString("0.00"));
                }
            }

            // bind our gun to the game's own slewable turret gun node (it owns elevation + limits)
            Transform gunNode = null;
            foreach (var mb in vehicle.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                if (mb.GetType().Name != "SlewableTurret")
                    continue;
                var f = mb.GetType().GetField("Gun");
                var go = f != null ? f.GetValue(mb) as GameObject : null;
                if (go != null)
                {
                    gunNode = go.transform;
                    break;
                }

                var fp = mb.GetType().GetField("GunPivotPoint");
                var tp = fp != null ? fp.GetValue(mb) as Transform : null;
                if (tp != null)
                {
                    gunNode = tp;
                    break;
                }
            }

            if (gunNode != null)
            {
                // the prefab has an explicit GUN pivot object - use it by name
                Transform ourGun = null;
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name == "GUN")
                    {
                        ourGun = t;
                        break;
                    }

                if (ourGun != null && ourGun != gunNode && ourGun != ourTurret)
                {
                    ourGun.SetParent(gunNode, true);
                    ModLog.Trace("[TG] gun parented to game Gun node: " + ourGun.name + " -> " + gunNode.name);
                }
            }

            // the gun parts are SKINNED meshes, and Unity does not deform them for this rig: pin each
            // gun SMR directly to its bone so the breech cannot be left behind when the turret turns
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                    continue;
                string nm = smr.gameObject.name.ToLowerInvariant();
                if (!nm.StartsWith("gun_"))
                    continue;
                // SMR "GUN_bone_gun" corresponds to the bone "bone_gun": strip the part prefix
                string boneName = nm.StartsWith("gun_") ? nm.Substring(4) : nm;
                Transform boneT = null;
                foreach (var b in GetComponentsInChildren<Transform>(true))
                {
                    if (b == null)
                        continue;
                    string bn = b.name.ToLowerInvariant();
                    if (bn == boneName || bn == nm)
                    {
                        boneT = b;
                        break;
                    }
                }

                if (boneT != null)
                    gunSmrByBone[smr.gameObject.name] = boneT;
                ModLog.Trace("[TG] gunSMR " + smr.gameObject.name + " -> bone " + (boneT != null ? boneT.name : "NULL") + " (tried '" + boneName + "')");
            }

            // the breech mesh (GUN_bone_gun) ships with a transform that parks it 2.3 m below the ring:
            // align it to its own bone by BOUNDS CENTRE every frame so it sits on the trunnion
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (r.name.ToLowerInvariant() != "gun_bone_gun")
                    continue;
                breechMesh = r.transform;
                break;
            }

            if (breechMesh != null)
            {
                // must be the BONE, not the mesh object that carries the same name
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    if (t.name.ToLowerInvariant() != "bone_gun")
                        continue;
                    if (t.GetComponent<Renderer>() != null)
                        continue;
                    breechBone = t;
                    break;
                }
            }

            // static turret rig: drive the two pivot empties instead of bones
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string tn2 = t.name.ToUpperInvariant();
                if (tn2 == "TURRET_PIVOT")
                    pivotTurret = t;
                else if (tn2 == "GUN_PIVOT")
                    pivotGun = t;
            }

            if (pivotTurret != null && pivotGun != null && pivotGun.parent != pivotTurret)
            {
                pivotGun.SetParent(pivotTurret, true); // the gun must ride on the turret or it will not turn
                ModLog.Trace("[TG] gun pivot parented under turret pivot");
            }

            ModLog.Trace("[TG] pivots turret=" + (pivotTurret != null) + " gun=" + (pivotGun != null));
            BindToGameNodes();
            ModLog.Trace("[TG] pinned gun SMRs=" + gunSmrByBone.Count + " breech=" + (breechMesh != null) + " bone=" + (breechBone != null));
            ModLog.Trace("[TG] gameTurret=" + N(gameTurret) + " gameGun=" + N(gameGun) + " ourTurret=" + N(ourTurret) + " barrels=" + barrels.Count + " canvas=" + canvas.Count);
        }

        private void BindToGameNodes()
        {
            // rolled back: the game nodes carry their own tilt, and binding under them made the turret
            // pitch around Y and the gun fly off. The gun now rides the turret in the prefab itself.
            nodeBound = false;
            return;
            if (nodeBound || pivotTurret == null || gameTurret == null)
                return;
            Transform root = pivotTurret;
            while (root.parent != null && root.parent != transform)
                root = root.parent;
            Transform ringB = null;
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == "bone_turret")
                {
                    ringB = t;
                    break;
                }

            Vector3 ws = root.lossyScale;
            // the model front is +X while the game nodes face +Z: -90 yaw aligns them; adopt the game node
            // axes directly instead of counter-rotating (counter-rotation caused the pitch-around-Y flip)
            Quaternion alignYaw = Quaternion.Euler(0f, -90f, 0f);
            // desired root world position: such that OUR pivot lands exactly on the game turret pivot
            Vector3 rootPos = (ringB != null ? ringB.position : pivotTurret.position) - (pivotTurret.position - root.position);
            root.SetParent(gameTurret, false);
            root.localPosition = gameTurret.InverseTransformPoint(rootPos);
            root.localRotation = alignYaw;
            Vector3 ls = gameTurret.lossyScale;
            root.localScale = new Vector3(ws.x / Mathf.Max(1e-4f, ls.x), ws.y / Mathf.Max(1e-4f, ls.y), ws.z / Mathf.Max(1e-4f, ls.z));
            Transform gunNode = FindGameGun();
            if (gunNode != null && pivotGun != null && pivotGun.parent != gunNode)
            {
                Transform hullGun = null;
                foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name == "bone_gun")
                    {
                        hullGun = t;
                        break;
                    }

                Vector3 gs = pivotGun.lossyScale;
                Vector3 gunTarget = hullGun != null ? hullGun.position : pivotGun.position;
                pivotGun.SetParent(gunNode, false);
                pivotGun.localPosition = gunNode.InverseTransformPoint(gunTarget);
                pivotGun.localRotation = alignYaw;
                Vector3 gls = gunNode.lossyScale;
                pivotGun.localScale = new Vector3(gs.x / Mathf.Max(1e-4f, gls.x), gs.y / Mathf.Max(1e-4f, gls.y), gs.z / Mathf.Max(1e-4f, gls.z));
            }

            nodeBound = true;
            ModLog.Trace("[TG] bound to game nodes: root=" + root.name + " under=" + gameTurret.name + " gun=" + (gunNode != null ? gunNode.name : "null"));
        }

        private Transform RootUnderMe(Transform t)
        {
            while (t.parent != null && t.parent != transform)
                t = t.parent;
            return t;
        }

        private float _nextProbe;
        public Vector3 turretOffset = new Vector3(0f, 0f, 0f);
        // turret ring centre in the prefab local space (measured from the model, root at origin)
        public Vector3 localRingCentre = new Vector3(-0.006f, 0.039f, 1.438f);
        public bool seatOnRing = false;
        public float ringTiltX = 0f; // rolled back
        public float ringTiltZ = 0f;
        private void LateUpdate()
        {
            if (pivotTurret != null && gameTurret != null)
            {
                if (!axisReady)
                {
                    axisReady = true;
                    turRest = pivotTurret.localRotation;
                    gunRest = pivotGun != null ? pivotGun.localRotation : Quaternion.identity;
                    // the model up/right are NOT necessarily local Y/X: derive the axes from the vehicle itself
                    // the ring plane is horizontal in WORLD space: use the world vertical, not the model up
                    yawAxis = pivotTurret.parent != null ? pivotTurret.parent.InverseTransformDirection(Vector3.up) : Vector3.up;
                    // elevation axis must be horizontal and perpendicular to the bore, whatever the model axes are
                    Vector3 fwdW = pivotTurret.forward;
                    Vector3 lateralW = Vector3.Cross(Vector3.up, fwdW);
                    if (lateralW.sqrMagnitude < 1e-6f)
                        lateralW = Vector3.right;
                    lateralW.Normalize();
                    pitchAxis = pivotGun != null && pivotGun.parent != null ? pivotGun.parent.InverseTransformDirection(lateralW) : Vector3.right;
                    ModLog.Trace("[TG] axes yaw=" + yawAxis.ToString("F2") + " pitch=" + pitchAxis.ToString("F2"));
                }

                // track the WORLD azimuth of the game turret: that already contains the stabiliser
                // compensation, so with the stabiliser on we hold heading and with it off we follow the hull
                {
                    float worldYaw = gameTurret.eulerAngles.y;
                    if (float.IsNaN(gameYaw0))
                    {
                        gameYaw0 = worldYaw;
                        turRestWorld = pivotTurret.rotation; // keep the model own rest orientation
                        foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
                            if (t != null && t.name == "bone_turret")
                            {
                                ringBone = t;
                                break;
                            }

                        ModLog.Trace("[TG] world yaw baseline captured");
                    }

                    // only the RELATIVE change is applied around world up, so the prefab rest pose (and its
                    // axis conversion) is preserved
                    float dWorld = Mathf.DeltaAngle(gameYaw0, worldYaw);
                    pivotTurret.rotation = Quaternion.AngleAxis(dWorld, Vector3.up) * turRestWorld;
                }
            }

            if (pivotGun != null && gameGun != null)
            {
                // elevation straight from the game gun forward vector: pitch above the horizon
                Vector3 gf = gameGun.forward;
                float elevDeg = Mathf.Asin(Mathf.Clamp(gf.y, -1f, 1f)) * Mathf.Rad2Deg;
                pivotGun.localRotation = Quaternion.AngleAxis(-elevDeg, pitchAxis) * gunRest;
            }

            if (breechMesh != null && breechBone != null)
            {
                // measured in Blender: the breech centre sits (0.030, 0.224, 0.029) m from the bone
                // head in bone space, so place it there instead of jamming the centre onto the head
                breechMesh.rotation = breechBone.rotation;
                // target centre in bone space; then shift only by the difference so the object own
                // scale/orientation stay untouched and the GEOMETRY centre lands on the target
                Vector3 target = breechBone.TransformPoint(new Vector3(0.030f, 0.224f, 0.029f));
                var rr2 = breechMesh.GetComponent<Renderer>();
                if (rr2 != null)
                    breechMesh.position += (target - rr2.bounds.center);
            }

            // keep the skinned gun parts glued to their bones (skinning is broken on this rig)
            foreach (var kv in gunSmrByBone)
            {
                if (kv.Value == null)
                    continue;
                var t2 = transform.Find(kv.Key);
                if (t2 == null)
                {
                    foreach (var c in GetComponentsInChildren<Transform>(true))
                        if (c != null && c.name == kv.Key)
                        {
                            t2 = c;
                            break;
                        }
                }

                if (t2 == null)
                    continue;
                t2.position = kv.Value.position;
                t2.rotation = kv.Value.rotation;
            }

            if (gameTurret == null || ourTurret == null)
                return;
            if (!boneSearched)
            {
                boneSearched = true;
                // ourTurret can resolve to bone_gun, so search the whole vehicle for the turret bone
                Transform searchRoot = ourTurret;
                for (var p2 = ourTurret; p2 != null; p2 = p2.parent)
                    searchRoot = p2;
                foreach (var t in searchRoot.GetComponentsInChildren<Transform>(true))
                    if (t.name == "bone_turret")
                    {
                        ourBone = t;
                        break;
                    }

                prevBoneYaw = gameTurret.eulerAngles.y;
                ModLog.Trace("[TG] bone turret=" + (ourBone == null ? "NULL" : PathOf(ourBone)));
            }

            // proven approach (same as the pre-bone build): let the game drive the traverse, applied to
            // the bone that carries the ring axis instead of the whole object
            if (ourBone != null)
            {
                float yaw = gameTurret.eulerAngles.y;
                float delta = Mathf.DeltaAngle(prevBoneYaw, yaw);
                if (Mathf.Abs(delta) > 0.0001f)
                {
                    ourBone.localRotation = ourBone.localRotation * Quaternion.Euler(0f, delta, 0f);
                    prevBoneYaw = yaw;
                }
            }

            // Parent once: the game owns the turret node (position + traverse + ring pivot). Letting it
            // drive our turret is exactly how the vanilla vehicle works - no rotation math on our side.
            if (useParenting && !turretParented)
            {
                // Unity has no "set pivot" at runtime; the standard trick is to insert an empty at the
                // desired pivot and parent the object to it. The empty sits on the ring axis, is
                // invisible and is not part of the model, so the model itself is untouched.
                Transform hullT = gameTurret.parent != null ? gameTurret.parent : gameTurret;
                var pivotGo = new GameObject("TURRET_PIVOT");
                pivot = pivotGo.transform;
                pivot.SetParent(hullT, false);
                // pivot must sit on OUR turret ring centre, otherwise the base swings away from the ring
                pivot.position = ourTurret.TransformPoint(localRingCentre);
                pivot.rotation = gameTurret.rotation;
                ourTurret.SetParent(pivot, true); // model is never moved afterwards
                turretParented = true;
                ModLog.Trace("[TG] turret pivot inserted: " + PathOf(pivot) + " pivotPos=" + pivot.position.ToString("0.000") + " modelPos=" + ourTurret.position.ToString("0.000"));
            }

            if (pivot != null)
                pivot.rotation = gameTurret.rotation * Quaternion.Euler(ringTiltX, 0f, ringTiltZ);
            if (turretParented)
                return;
            // EXACTLY what the game does (SlewableTurret.Update):
            //   Turret.transform.RotateAround(TurretPivotPoint.position, TurretPivotPoint.up, delta)
            // the pivot's own "up" carries the ring lean, so no angle math is needed on our side
            if (turretPivot != null)
            {
                float yaw = gameTurret.eulerAngles.y;
                float delta = Mathf.DeltaAngle(prevYaw, yaw);
                if (Mathf.Abs(delta) > 0.0001f)
                {
                    ourTurret.RotateAround(turretPivot.position, turretPivot.up, delta);
                    prevYaw = yaw;
                }
            }
            else
            {
                // Everything is computed in HULL space, otherwise world-yaw and hull-tilt mix and skew.
                // The ring is a fixed inclined plane: front edge lower. The turret sits on it and spins
                // about the plane normal, so facing forward it tips down, facing rear it tips up.
                Transform hullT = gameTurret.parent != null ? gameTurret.parent : gameTurret;
                Quaternion qYawHull = Quaternion.Inverse(hullT.rotation) * gameTurret.rotation;
                float yawHull = qYawHull.eulerAngles.y;
                Vector3 nLocal = Quaternion.Euler(ringTiltX, 0f, ringTiltZ) * Vector3.up;
                Quaternion align = Quaternion.FromToRotation(Vector3.up, nLocal);
                Quaternion rHull = Quaternion.AngleAxis(yawHull, nLocal) * align;
                ourTurret.rotation = hullT.rotation * rHull;
            }

            // keep the ring contact: after rotating, re-seat the model so its own ring centre sits on
            // the game ring axis, otherwise the turret lifts off the ring while traversing
            if (seatOnRing)
            {
                Vector3 ringWorld = ourTurret.TransformPoint(localRingCentre);
                ourTurret.position += gameTurret.position - ringWorld;
            }

            // bind the cannon to the game gun node; retry every frame until it succeeds
            if (!slewDumped && slewAttempts < 600)
            {
                slewAttempts++;
                var sb = new System.Text.StringBuilder();
                Transform vroot = vehicle != null ? vehicle : transform;
                foreach (var mb in vroot.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || mb.GetType().Name != "SlewableTurret")
                        continue;
                    var ty = mb.GetType();
                    foreach (var fname in new[]
                    {
                        "Turret",
                        "Gun",
                        "TurretPivotPoint",
                        "GunPivotPoint",
                        "TurretIdentity",
                        "GunIdentity"
                    }

                    )
                    {
                        var f = ty.GetField(fname);
                        if (f == null)
                        {
                            ModLog.Trace("[SLEW] " + fname + " = <no field>");
                            continue;
                        }

                        var o = f.GetValue(mb);
                        var tr = o as Transform;
                        if (tr == null)
                        {
                            var g2 = o as GameObject;
                            if (g2 != null)
                                tr = g2.transform;
                        }

                        if (fname == "TurretPivotPoint")
                            turretPivot = tr;
                        string line = "[SLEW] " + fname + " = " + (tr == null ? "null" : PathOf(tr) + " localRot=" + tr.localEulerAngles.ToString("0.00"));
                        ModLog.Trace(line);
                        sb.AppendLine(line);
                    }

                    if (sb.Length > 0)
                        slewDumped = true;
                    break;
                }

                if (sb.Length > 0)
                {
                    try
                    {
                        System.IO.File.WriteAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "B3A_SLEW.txt"), sb.ToString());
                    }
                    catch
                    {
                    }
                }
            }

            if (!gunBound && !wholeVehicleMode && Time.time >= _nextProbe)
            {
                _nextProbe = Time.time + 5f;
                Transform g = FindOurGun();
                Transform gn = FindGameGun();
                ModLog.Trace("[TGprobe] game=" + (gn == null ? "null" : gn.eulerAngles.ToString("0.0")) + " parentOfGame=" + (gn != null && gn.parent != null ? gn.parent.name : "-") + " | ours=" + (g == null ? "null" : g.eulerAngles.ToString("0.0")) + " parent=" + (g != null && g.parent != null ? g.parent.name : "-"));
            }

            // whole-vehicle mode: the gun lives inside our own rig, parented to our bones. Re-parenting it
            // to the STOCK gun node is exactly what left the breech floating beside the tank at a wrong spot.
            if (!gunBound && !wholeVehicleMode)
            {
                Transform gunNode = FindGameGun();
                Transform g = FindOurGun();
                if (gunNode != null && g != null && g != ourTurret)
                {
                    g.SetParent(gunNode, true);
                    gunBound = true;
                    ModLog.Trace("[TG] gun parented to game Gun node: " + g.name + " -> " + PathOf(gunNode));
                }
                else if (!gunWarned)
                {
                    gunWarned = true;
                    ModLog.Trace("[TG] gun bind pending: gameGun=" + (gunNode == null ? "null" : gunNode.name) + " ourGun=" + (g == null ? "null" : g.name));
                }
            }
        }

        private Transform FindGameGun()
        {
            // 1) the game hierarchy has TURRET/GUN - use it first (confirmed from the runtime dump)
            if (gameTurret != null)
            {
                // the node that actually rotates is the OUTERMOST "GUN" (its local X carries elevation);
                // inner ones (muzzle identity / inner GUN / gun_recoil) merely inherit its rotation
                Transform best = null;
                int bestDepth = int.MaxValue;
                foreach (var t in gameTurret.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    if (t.name.Replace("(Clone)", "").Trim() != "GUN")
                        continue;
                    int depth = 0;
                    for (var p = t.parent; p != null; p = p.parent)
                        depth++;
                    if (depth < bestDepth)
                    {
                        bestDepth = depth;
                        best = t;
                    }
                }

                if (best != null)
                    return best;
            }

            Transform root = vehicle != null ? vehicle : transform;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "SlewableTurret")
                    continue;
                var f = mb.GetType().GetField("Gun");
                var go = f != null ? f.GetValue(mb) as GameObject : null;
                if (go != null)
                    return go.transform;
                var fp = mb.GetType().GetField("GunPivotPoint");
                var tp = fp != null ? fp.GetValue(mb) as Transform : null;
                if (tp != null)
                    return tp;
            }

            return null;
        }

        private Transform FindOurGun()
        {
            // only look inside our own turret object, otherwise the game's GUN node is matched first
            Transform root = ourTurret != null ? ourTurret : (vehicle != null ? vehicle : transform);
            if (ourTurret == null)
                return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (t == ourTurret)
                    continue;
                if (t.name.Replace("(Clone)", "").Trim() != "GUN")
                    continue;
                if (gameTurret != null && t.IsChildOf(gameTurret))
                    continue;
                return t;
            }

            return null;
        }

        private static string PathOf(Transform t)
        {
            string s = t.name;
            for (var p = t.parent; p != null; p = p.parent)
                s = p.name + "/" + s;
            return s;
        }

        private static string N(Transform t)
        {
            return t == null ? "null" : t.name;
        }
    }
}

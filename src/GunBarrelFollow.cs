using UnityEngine;
using System.Collections.Generic;

namespace B3AMod
{
    /// <summary>
    /// Main gun elevation driven by the game's STABILISED aim platform.
    ///
    /// Decompiled GHPC.Weapons.Stabilizer calls
    ///     _platform.SetAimVector(ReferenceTransform.forward, worldSpace: true, stabilized: true)
    /// and GHPC.AimablePlatform exposes `AimVector => Transform.forward`, i.e. the stabilised gun direction
    /// lives on the AimablePlatform transform. Reading the raw GUN node ignores the vertical stabiliser,
    /// which is why the barrel did not hold elevation the way the sight does.
    ///
    /// The desired WORLD elevation comes from that aim vector, is clamped to the gun limits, then converted
    /// into turret-local pitch - so the turret's own forward lean is compensated exactly (no hard-coded
    /// trim) and the barrel matches the sight at any hull attitude.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public class GunBarrelFollow : MonoBehaviour
    {
        public Transform gameGun;
        public Transform turret;
        public bool applyRotation = true; // own solve: sight line + ballistic superelevation
        public float minElevDeg = -4f;
        public float maxElevDeg = 15f;
        // the barrel is AUTHORED pitched up by this much inside the prefab (measured offline: 1.503 deg),
        // and the turret itself leans 0.95 deg forward at runtime; both are removed so the barrel ends up
        // exactly on the stabilised aim angle.
        public float barrelRestPitchDeg = 1.503f; // measured, used only as a first guess
        public float trimDeg = 0f;
        // total visual compensation: 1.503 (barrel rest pitch) + 0.95 (turret lean) = 2.453
        // dynamic spawn trim, computed from measured model data at Start (before the driver runs):
        //   barrel world pitch at spawn = A + aim0 - 1.503 + trim ; set it to 0 -> trim = 1.503 - A - aim0
        public float visualTrimDeg = 1.28f; // fallback, overwritten in Start by the computed value
        private float restCorrection;
        public float autoRestCorrection;
        private bool restCalibrated;
        private float corr; // kept for logging only
        private Vector3 restAxisTurret; // barrel axis at rest, in turret space
        private bool axisTaken;
        private Vector3 localTip, localRear; // barrel axis sample points (mesh space)
        private bool restFixTaken;
        private Quaternion gunRestFix;
        private Transform barrelT;
        public string[] excludeNames =
        {
            "gun_barrel_02"
        };
        private Transform trunnion;
        private bool ready;
        private float lastLog;
        private GHPC.AimablePlatform platform;
        private GHPC.Weapons.FireControlSystem fcs;
        /// <summary>world direction of the barrel axis, measured from the mesh (single source of truth)</summary>
        public static GunBarrelFollow Instance { get; private set; }

        public static bool VerboseMeshDump = false; // diagnostics only
        /// <summary>clear the static cache on scene reload (the old component is destroyed with the old scene)</summary>
        public static void ResetStatics()
        {
            Instance = null;
        }

        public Vector3 BarrelWorldDir { get; private set; }
        public Vector3 BarrelTipWorld { get; private set; }
        /// <summary>ballistic direction = sight line + superelevation, WITHOUT visual trim (what rounds fly along)</summary>
        public Vector3 BallisticDir { get; private set; }
        /// <summary>current FCS range in metres (0 when nothing is ranged)</summary>
        public float CurrentRangeMeters { get; private set; }

        public bool useGameDriver = false; // the gun's LateFollowTarget only drives colliders, not visuals
        private Transform gameDriver;
        private readonly List<Transform> parts = new List<Transform>();
        private void Start()
        {
            if (turret == null)
                turret = transform;
            Instance = this;
            foreach (var r in turret.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                bool excluded = false;
                foreach (var ex in excludeNames)
                    if (n == ex.ToLowerInvariant())
                    {
                        excluded = true;
                        break;
                    }

                if (excluded)
                    continue;
                if (n == "bone_gun" || n.StartsWith("gun_barrel"))
                    if (!parts.Contains(r.transform))
                        parts.Add(r.transform);
            }

            // the parts may live under the game's platform node now: search the whole scene near the turret
            if (parts.Count == 0)
            {
                foreach (var r in SceneGate.All<Renderer>())
                {
                    if (r == null || r.gameObject == null || !r.gameObject.scene.IsValid())
                        continue;
                    string n = r.name.ToLowerInvariant();
                    if (n != "gun_barrel" && n != "bone_gun")
                        continue;
                    if (Vector3.Distance(r.transform.position, turret.position) > 15f)
                        continue;
                    if (!parts.Contains(r.transform))
                        parts.Add(r.transform);
                }
            }

            if (parts.Count == 0)
            {
                ModLog.Trace("[Gun] no gun parts found");
                return;
            }

            Vector3 pivotLocal = new Vector3(0f, 0.282f, 0.899f) / 0.025f;
            var go = new GameObject("GunTrunnion");
            trunnion = go.transform;
            trunnion.SetParent(turret, false);
            trunnion.localPosition = pivotLocal;
            trunnion.localRotation = Quaternion.identity;
            // barrel axis sample points for the closed loop
            foreach (var pr in parts)
            {
                if (pr.name.ToLowerInvariant() != "gun_barrel")
                    continue;
                barrelT = pr;
                break;
            }

            if (barrelT == null && parts.Count > 0)
                barrelT = parts[parts.Count - 1];
            if (barrelT != null)
            {
                SampleBarrelAxis();
                CaptureRestAxis();
                // the trim is BAKED INTO THE MODEL now: just measure the authored rest and use it directly
                float A = MeasureBarrelWorldPitch(); // authored rest, driver not yet running
                // use the CURRENT model rest angle (Start runs before TurretYaw tilts the turret), so the
                // formula always cancels exactly what the mesh has - including any bake done in Blender
                barrelRestPitchDeg = A;
                visualTrimDeg = 0f;
                ModLog.Trace("[Gun] rest pitch in model: " + A.ToString("F2"));
                ModLog.Trace("[Gun] baked rest measured: A=" + A.ToString("F2") + " (expected ~0.55 after the 0.95 bake)");
            }

            var names = new System.Text.StringBuilder();
            foreach (var p in parts)
            {
                p.SetParent(trunnion, true);
                names.Append(p.name).Append(",");
            }

            var movingBone = parts.Find(part => part.name == "bone_gun");
            if (movingBone != null)
            {
                UpdateBarrelSample();
                CanvasCoverDeform.InstallAtRest(turret, movingBone, BarrelWorldDir.sqrMagnitude > .5f ? BarrelWorldDir : turret.forward);
            }

            // adopt EVERY copy of the gun meshes near this turret (a stale duplicate that we do not drive
            // is the only remaining explanation for "the transform rotates but the picture does not")
            int adopted = 0;
            // OFF by default: reparenting every "gun_barrel" renderer in the scene is dangerous while the engine is
            // still tearing the previous scene down (mission restart crashed here) and it could steal a
            // neighbour vehicle's mesh. Only used when diagnosing on a fresh load.
            if (VerboseMeshDump)
                foreach (var rr in SceneGate.All<Renderer>())
                {
                    if (rr == null || rr.gameObject == null || !rr.gameObject.scene.IsValid())
                        continue;
                    string rn = rr.name.ToLowerInvariant();
                    if (rn != "gun_barrel" && rn != "bone_gun")
                        continue;
                    if (Vector3.Distance(rr.transform.position, turret.position) > 15f)
                        continue;
                    if (rr.transform.IsChildOf(trunnion))
                        continue;
                    rr.transform.SetParent(trunnion, true);
                    adopted++;
                    ModLog.Trace("[Gun] adopted stray copy " + rr.name + " from " + (rr.transform.parent != null ? rr.transform.parent.name : "-"));
                }

            if (adopted > 0)
                ModLog.Trace("[Gun] adopted=" + adopted + " extra gun meshes");
            // full hierarchy dump: every mesh that could be the visible gun, with its chain and size.
            // OFF by default: this only exists for diagnostics, and enumerating every renderer while the engine is
            // still tearing the previous scene down is what took the loader out on a mission restart.
            if (VerboseMeshDump)
            {
                var dump = new System.Text.StringBuilder("[Gun] gunMeshes:");
                foreach (var rr in SceneGate.All<Renderer>())
                {
                    // during a mission restart this enumeration can still contain objects that are being destroyed;
                    // touching .bounds on those throws and used to take the whole loader down
                    if (rr == null || rr.gameObject == null || !rr.gameObject.scene.IsValid())
                        continue;
                    string rn;
                    Bounds rb;
                    try
                    {
                        rn = rr.name.ToLowerInvariant();
                        rb = rr.bounds;
                    }
                    catch
                    {
                        continue;
                    }

                    if (rn.IndexOf("gun") < 0 && rn.IndexOf("barrel") < 0)
                        continue;
                    if (Vector3.Distance(rr.transform.position, turret.position) > 20f)
                        continue;
                    string chain = rr.transform.name;
                    Transform pt = rr.transform.parent;
                    for (int k = 0; k < 4 && pt != null; k++)
                    {
                        chain = pt.name + " < " + chain;
                        pt = pt.parent;
                    }

                    dump.Append("\n   ").Append(rr.GetType().Name).Append(" ").Append(chain).Append(" size=").Append(rb.size.ToString("F2")).Append(" enabled=").Append(rr.enabled).Append(" underTrunnion=").Append(trunnion != null && rr.transform.IsChildOf(trunnion));
                }

                ModLog.Trace(dump.ToString());
            }

            ready = true;
            ModLog.Trace("[Gun] parts=" + parts.Count + " [" + names.ToString().TrimEnd(',') + "]" + " limits=[" + minElevDeg + "," + maxElevDeg + "]");
        }

        private void LateUpdate()
        {
            if (!ready || trunnion == null)
                return;
            // Mirror mode DISABLED: the stock GUN node rests near -4.7 deg (measured with the Harmony probe),
            // so copying it pointed the barrel into the ground. The platform solve below is the version that
            // produced correct impacts.
            if (false && gameGun != null)
            {
                if (!restFixTaken)
                {
                    restFixTaken = true;
                    gunRestFix = Quaternion.Inverse(gameGun.rotation) * trunnion.rotation;
                    ModLog.Trace("[Gun] mirror mode: restFix taken from " + gameGun.name);
                }

                trunnion.rotation = gameGun.rotation * gunRestFix;
                return;
            }

            if (useGameDriver)
            {
                if (gameDriver == null)
                    FindGameDriver();
                if (gameDriver != null)
                {
                    if (trunnion.parent != gameDriver)
                    {
                        trunnion.SetParent(gameDriver, true); // world pose preserved
                        ModLog.Trace("[Gun] barrel now rides LateFollowTarget: " + Name(gameDriver));
                    }

                    return; // the game drives it from here
                }
            }

            FindPlatform();
            Vector3 aim = Vector3.zero;
            FindFcs();
            // the gun platform ALREADY carries stabilisation AND ballistic superelevation
            // (log proof: platform pitch jumped 0 -> 2.9 deg after ranging); nothing else may override it
            // sight line first (no ballistic offset), platform as fallback; the superelevation is added
            // separately below so the two can never be counted twice
            if (platform != null && platform.Transform != null)
                aim = platform.Transform.forward;
            else if (fcs != null && fcs.AimWorldVector.sqrMagnitude > 0.01f)
                aim = fcs.AimWorldVector;
            else if (platform != null && platform.Transform != null)
                aim = platform.Transform.forward;
            else if (platform != null && platform.Transform != null)
                aim = platform.Transform.forward;
            else if (gameGun != null)
                aim = gameGun.forward;
            if (aim.sqrMagnitude < 0.01f)
                return;
            var modernSight = GetComponentInParent<SosnaFireControl>();
            if (platform != null && modernSight != null && modernSight.IsInstalled)
            {
                // Native platform includes ammunition drop, lead and slew.
                // Remove authored mesh pitch geometrically, without spawn trim.
                AlignWorldPointBore(modernSight.MainFireControl, aim);
                CurrentRangeMeters = CurrentRange();
                BallisticDir = BarrelWorldDir;
                if (!spawnCheckDone)
                {
                    spawnCheckDone = true;
                    ModLog.Info("[Gun] native bore alignment enabled; legacy spawn trim bypassed");
                }

                return;
            }

            float aimPitch = Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;
            aimPitch = Mathf.Clamp(aimPitch, minElevDeg, maxElevDeg);
            CurrentRangeMeters = CurrentRange();
            float se = SuperelevationDeg(); // ballistic solution for the current ammo/range
            // VISUAL barrel angle: sight line + superelevation - the barrel visibly follows the rangefinder
            // (compensation trim is applied separately below and is NOT touched here)
            // VISUAL barrel: sight line + superelevation -> visibly follows the rangefinder
            var sosna = GetComponentInParent<SosnaFireControl>();
            // Native modern FCS FinalSetAimVector already applies the ballistic
            // solution to its mounts. Do not add it a second time to that mount.
            bool compensatedPlatform = platform != null && sosna != null && sosna.IsInstalled;
            float elevWorld = aimPitch + (compensatedPlatform ? 0f : se) + spawnPitchFixDeg;
            // se is no longer added to the visual barrel: it enters through the aim vector itself
            // superelevation deliberately NOT added: the platform value already produced an overshoot,
            // and the earlier short fall was caused by the muzzle pointing down, not by missing elevation
            Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
            if (flat.sqrMagnitude < 0.001f)
                flat = Vector3.ProjectOnPlane(turret.forward, Vector3.up);
            flat.Normalize();
            float rr = elevWorld * Mathf.Deg2Rad;
            Vector3 dWorld = flat * Mathf.Cos(rr) + Vector3.up * Mathf.Sin(rr);
            // BALLISTIC direction = sight line MINUS superelevation: the aim vector points above the target
            // by se (that is why firing along it landed far), so rounds hit when fired along aim - se
            Vector3 flatA = Vector3.ProjectOnPlane(aim, Vector3.up);
            if (flatA.sqrMagnitude < 0.001f)
                flatA = Vector3.ProjectOnPlane(turret.forward, Vector3.up);
            flatA.Normalize();
            float ra = aimPitch * Mathf.Deg2Rad; // known-good line: platform aim only
            BallisticDir = (flatA * Mathf.Cos(ra) + Vector3.up * Mathf.Sin(ra)).normalized;
            Vector3 dLocal = turret.InverseTransformDirection(dWorld);
            float pitchLocal = Mathf.Atan2(dLocal.y, new Vector2(dLocal.x, dLocal.z).magnitude) * Mathf.Rad2Deg;
            // OPEN LOOP with the computed compensation:
            //   needed = barrel rest pitch (1.503, measured) + turret lean (0.95, tiltDeg)
            // written as one constant so the behaviour is predictable and cannot drift
            // total compensation = 1.503 (barrel rest pitch) + 0.95 (turret lean) = 2.453
            // fixed formula: authored rest pitch removed, then the turret tilt is compensated by 0.95
            float applied = pitchLocal - barrelRestPitchDeg + visualTrimDeg;
            if (applyRotation)
                trunnion.localRotation = Quaternion.AngleAxis(-applied, Vector3.right);
            if (!spawnCheckDone && Time.time > 2f)
            {
                spawnCheckDone = true;
                float bp = MeasureBarrelWorldPitch();
                float ap = Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;
                visualOffsetDeg = bp; // the real visible barrel pitch: fire direction subtracts exactly this
                ModLog.Trace("[Gun] SPAWNCHECK barrelPitch=" + bp.ToString("F2") + " aimPitch=" + ap.ToString("F2") + " restA=" + barrelRestPitchDeg.ToString("F2") + " delta=" + (bp - ap).ToString("F2"));
            }

            UpdateBarrelSample();
            if (Time.time > lastLog + 0.5f)
            {
                lastLog = Time.time;
                float gunNodePitch = gameGun != null ? Mathf.Asin(Mathf.Clamp(gameGun.forward.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
                float platPitch = (platform != null && platform.Transform != null) ? Mathf.Asin(Mathf.Clamp(platform.Transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
                float curBarrel = MeasureBarrelWorldPitch();
                string boundsInfo = "-";
                if (barrelT != null)
                {
                    var bRend = barrelT.GetComponent<Renderer>();
                    if (bRend != null)
                        boundsInfo = bRend.bounds.center.ToString("F2") + " h=" + bRend.bounds.max.y.ToString("F2");
                }
            }
        }

        internal void AlignBore(Vector3 aim)
        {
            UpdateBarrelSample();
            if (applyRotation && BarrelWorldDir.sqrMagnitude > .5f && aim.sqrMagnitude > .01f)
            {
                var boreLocal = trunnion.InverseTransformDirection(BarrelWorldDir);
                var aimLocal = trunnion.parent != null ? trunnion.parent.InverseTransformDirection(aim.normalized) : aim.normalized;
                // Solve from the authored local axis each time. Incremental
                // world corrections would accumulate roll while traversing.
                trunnion.localRotation = Quaternion.FromToRotation(boreLocal, aimLocal);
            }

            UpdateBarrelSample();
        }

        internal void AlignWorldPointBore(GHPC.Weapons.FireControlSystem system, Vector3 platformDirection)
        {
            if (system == null || !system.StabsActive || system.CurrentStabMode != GHPC.Weapons.StabilizationMode.WorldPoint || system.CurrentRange <= 0f || platform == null || platform.Transform == null)
            {
                AlignBore(platformDirection);
                return;
            }

            var point = system.SuperelevateWeapon ? system.CompensatedWeaponAimPoint(system.SuperleadWeapon) : system.AimPoint;
            var nativeVector = point - platform.Transform.position;
            if (nativeVector.sqrMagnitude < 1f)
            {
                AlignBore(platformDirection);
                return;
            }

            // Preserve the mount's current slew error. The settled visual
            // bore converges from its own muzzle instead of the native pivot.
            var slew = Quaternion.FromToRotation(nativeVector.normalized, platformDirection.normalized);
            UpdateBarrelSample();
            for (int i = 0; i < 6; i++)
            {
                var desired = (slew * (point - BarrelTipWorld)).normalized;
                if ((desired - BarrelWorldDir).sqrMagnitude < 1e-12f)
                    break;
                AlignBore(desired);
            }
        }

        internal void RefreshForShot()
        {
            if (!ready || trunnion == null)
                return;
            var sight = GetComponentInParent<SosnaFireControl>();
            if (sight == null || !sight.IsInstalled)
                return;
            var gunPlatform = sight.MainGunPlatform;
            if (gunPlatform == null)
                return;
            platform = gunPlatform;
            AlignWorldPointBore(sight.MainFireControl, platform.Transform.forward);
        }

        private void SampleBarrelAxis()
        {
            if (BoreGeometry.Sample(barrelT, transform.forward, out localTip, out localRear))
                return;
            Mesh m = null;
            var mf = barrelT.GetComponent<MeshFilter>();
            if (mf != null)
                m = mf.sharedMesh;
            else
            {
                var smr = barrelT.GetComponent<SkinnedMeshRenderer>();
                if (smr != null)
                    m = smr.sharedMesh;
            }

            if (m == null)
                return;
            Vector3 fwdLocal = barrelT.InverseTransformDirection(transform.forward).normalized;
            float best = float.MinValue, worst = float.MaxValue;
            foreach (var v in m.vertices)
            {
                float d = Vector3.Dot(v, fwdLocal);
                if (d > best)
                {
                    best = d;
                    localTip = v;
                }

                if (d < worst)
                {
                    worst = d;
                    localRear = v;
                }
            }
        }

        private void UpdateBarrelSample()
        {
            if (barrelT == null)
                return;
            BarrelTipWorld = barrelT.TransformPoint(localTip);
            // Avoid subtracting two nearly equal world positions. At distant
            // map coordinates that loses precision in this short bore sample.
            BarrelWorldDir = barrelT.TransformVector(localTip - localRear).normalized;
        }

        private float MeasureBarrelWorldPitch()
        {
            if (barrelT == null)
                return 0f;
            Vector3 a = barrelT.TransformPoint(localRear);
            Vector3 b = barrelT.TransformPoint(localTip);
            Vector3 d = b - a;
            return Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        private string RangeInfo()
        {
            if (fcs == null)
                return "no-fcs";
            try
            {
                var t = typeof(GHPC.Weapons.FireControlSystem);
                var fiBc = t.GetField("_bc", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var fiAmmo = t.GetField("_bcAmmo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var fiRange = t.GetField("_currentRange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fiBc == null || fiRange == null)
                    return "no-fields";
                var bc = fiBc.GetValue(fcs) as GHPC.Weapons.BallisticComputerRepository;
                var ammo = fiAmmo != null ? fiAmmo.GetValue(fcs) as AmmoType : null;
                float range = (float)fiRange.GetValue(fcs);
                float se = (bc != null && ammo != null) ? bc.GetSuperelevation(ammo, range) : 0f;
                return "range=" + range.ToString("F0") + " superelev=" + se.ToString("F2") + " ammo=" + (ammo != null ? "yes" : "no");
            }
            catch (System.Exception e)
            {
                return "fail:" + e.GetType().Name;
            }
        }

        private float _seLog;
        private bool spawnCheckDone;
        public float spawnPitchFixDeg = 2.0f;
        // measured automatically 2 s after spawn: the real world pitch of the visible barrel. Only the FIRE
        // direction is corrected by it, the visible barrel keeps its approved pose
        public float visualOffsetDeg;
        private float CurrentRange()
        {
            if (fcs == null)
                return 0f;
            try
            {
                var fi = typeof(GHPC.Weapons.FireControlSystem).GetField("_currentRange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fi == null)
                    return 0f;
                return (float)fi.GetValue(fcs);
            }
            catch
            {
                return 0f;
            }
        }

        private float SuperelevationDeg()
        {
            if (fcs == null)
                return 0f;
            try
            {
                var t = typeof(GHPC.Weapons.FireControlSystem);
                var fiBc = t.GetField("_bc", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var fiAmmo = t.GetField("_bcAmmo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var fiRange = t.GetField("_currentRange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fiBc == null || fiRange == null)
                    return 0f;
                var bc = fiBc.GetValue(fcs) as GHPC.Weapons.BallisticComputerRepository;
                var ammo = fiAmmo != null ? fiAmmo.GetValue(fcs) as AmmoType : null;
                float range = (float)fiRange.GetValue(fcs);
                if (bc == null || ammo == null || range < 100f)
                    return 0f;
                float se = bc.GetSuperelevation(ammo, range);
                return Mathf.Clamp(se, -2f, 6f);
            }
            catch (System.Exception e)
            {
                if (Time.time > lastLog + 4f)
                    ModLog.Trace("[Gun] superelev failed: " + e.GetType().Name);
                return 0f;
            }
        }

        private void FindGameDriver()
        {
            // the stock gun carries a LateFollowTarget whose follower[0] is the transform the game poses;
            // both shipping model-replacement mods parent their visual parts under exactly that transform
            Transform root = gameGun != null ? gameGun : turret;
            Transform[] scan = new Transform[]
            {
                root,
                root.parent,
                root.parent != null ? root.parent.parent : null
            };
            foreach (var node in scan)
            {
                if (node == null)
                    continue;
                foreach (var mb in node.GetComponents<MonoBehaviour>())
                {
                    if (mb == null)
                        continue;
                    var t = mb.GetType();
                    if (t.Name.IndexOf("LateFollow", System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    foreach (var f in t.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        if (f.Name.IndexOf("ollower", System.StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        var val = f.GetValue(mb);
                        var cand = new System.Collections.Generic.List<Transform>();
                        var arr = val as System.Array;
                        if (arr != null)
                            foreach (var o in arr)
                            {
                                var c = o as Component;
                                if (c != null)
                                    cand.Add(c.transform);
                                else if (o is Transform t2)
                                    cand.Add(t2);
                            }

                        var list = val as System.Collections.IList;
                        if (list != null && arr == null)
                            foreach (var o in list)
                            {
                                var c = o as Component;
                                if (c != null)
                                    cand.Add(c.transform);
                                else if (o is Transform t2)
                                    cand.Add(t2);
                            }

                        var single = val as Transform;
                        if (single != null)
                            cand.Add(single);
                        if (cand.Count == 0)
                            continue;
                        // several followers exist (colliders, visual, muzzle...): take the one nearest the gun
                        Vector3 gunPos = gameGun != null ? gameGun.position : turret.position;
                        Transform best = null;
                        float bestD = float.MaxValue;
                        var sb = new System.Text.StringBuilder("[Gun] followers:");
                        foreach (var c in cand)
                        {
                            float d = Vector3.Distance(c.position, gunPos);
                            sb.Append(" [").Append(Name(c)).Append(" d=").Append(d.ToString("F2")).Append("]");
                            if (d < bestD)
                            {
                                bestD = d;
                                best = c;
                            }
                        }

                        ModLog.Trace(sb.ToString());
                        if (best != null)
                        {
                            gameDriver = best;
                            return;
                        }
                    }
                }
            }

            if (Time.time > lastLog + 5f)
            {
                lastLog = Time.time;
                ModLog.Trace("[Gun] no LateFollowTarget found; keeping own solve");
            }
        }

        private void FindFcs()
        {
            if (fcs != null)
                return;
            GHPC.Weapons.FireControlSystem best = null;
            float bestD = float.MaxValue;
            Vector3 p = turret.position;
            var owner = GetComponentInParent<GHPC.Vehicle.Vehicle>();
            foreach (var f in SceneGate.All<GHPC.Weapons.FireControlSystem>())
            {
                if (f == null || f.gameObject == null || !f.gameObject.scene.IsValid())
                    continue;
                if (owner != null && f.GetComponentInParent<GHPC.Vehicle.Vehicle>() != owner)
                    continue;
                float d = Vector3.Distance(f.transform.position, p);
                if (d > 25f)
                    continue;
                if (d < bestD)
                {
                    bestD = d;
                    best = f;
                }
            }

            fcs = best;
            if (fcs != null)
            {
                var wa = fcs.WeaponAuthoritativeAimable;
                ModLog.Trace("[Gun] fcs=" + Name(fcs.transform) + " authoritative=" + (wa != null && wa.Transform != null ? Name(wa.Transform) : "null") + " mounts=" + (fcs.Mounts != null ? fcs.Mounts.Length : 0));
                if (wa != null && wa.Transform != null)
                    ModLog.Trace("[Gun] authoritative pitch=" + (Mathf.Asin(Mathf.Clamp(wa.Transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg).ToString("F1"));
                if (fcs.Mounts != null)
                    for (int mi = 0; mi < fcs.Mounts.Length; mi++)
                        if (fcs.Mounts[mi] != null && fcs.Mounts[mi].Transform != null)
                            ModLog.Trace("[Gun] mount" + mi + " " + Name(fcs.Mounts[mi].Transform) + " pitch=" + (Mathf.Asin(Mathf.Clamp(fcs.Mounts[mi].Transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg).ToString("F1"));
            }
            else
                ModLog.Trace("[Gun] no FireControlSystem found");
        }

        private static string Name(Transform t)
        {
            var s = t.name;
            int guard = 0;
            while (t.parent != null && guard++ < 4)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }

            return s;
        }

        private void CaptureRestAxis()
        {
            if (barrelT == null)
                return;
            Vector3 a = barrelT.TransformPoint(localRear);
            Vector3 b = barrelT.TransformPoint(localTip);
            if ((b - a).sqrMagnitude < 1e-6f)
                return;
            restAxisTurret = turret.InverseTransformDirection((b - a).normalized);
            // sanity: if the sampled axis is not pointing forward, use the measured constant instead
            if (restAxisTurret.z < 0.5f)
            {
                restAxisTurret = new Vector3(0.034f, 0.026f, 0.999f).normalized; // measured in Blender/Unity
                ModLog.Trace("[Gun] rest axis fell back to measured constant");
            }

            ModLog.Trace("[Gun] restAxisTurret=" + restAxisTurret.ToString("F4") + " pitch=" + (Mathf.Asin(restAxisTurret.y) * Mathf.Rad2Deg).ToString("F2"));
        }

        private void FindPlatform()
        {
            var control = GetComponentInParent<SosnaFireControl>();
            var nativeGun = control != null ? control.MainGunPlatform : null;
            if (nativeGun != null)
            {
                platform = nativeGun;
                return;
            }

            if (platform != null)
                return;
            GHPC.AimablePlatform best = null;
            float bestD = float.MaxValue;
            Vector3 gunPos = gameGun != null ? gameGun.position : turret.position;
            foreach (var p in SceneGate.All<GHPC.AimablePlatform>())
            {
                if (p == null || p.gameObject == null || !p.gameObject.scene.IsValid())
                    continue;
                var owner = GetComponentInParent<GHPC.Vehicle.Vehicle>();
                if (owner != null && p.GetComponentInParent<GHPC.Vehicle.Vehicle>() != owner)
                    continue;
                if (Vector3.Distance(p.transform.position, gunPos) > 20f)
                    continue;
                if (gameGun != null && (p.transform == gameGun || gameGun.IsChildOf(p.transform) || p.transform.IsChildOf(gameGun)))
                {
                    best = p;
                    bestD = -1f;
                    break;
                }

                float d = Vector3.Distance(p.transform.position, gunPos);
                if (d < bestD)
                {
                    bestD = d;
                    best = p;
                }
            }

            platform = best;
            // dump every candidate so the data shows which one actually carries the ballistic solution
            if (!ModLog.Verbose)
                return;
            var sb = new System.Text.StringBuilder("[Gun] platforms:");
            foreach (var p in SceneGate.All<GHPC.AimablePlatform>())
            {
                if (p == null || p.gameObject == null || !p.gameObject.scene.IsValid())
                    continue;
                if (Vector3.Distance(p.transform.position, gunPos) > 30f)
                    continue;
                float pitch = Mathf.Asin(Mathf.Clamp(p.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                sb.Append(" [").Append(Name(p.transform)).Append(" pitch=").Append(pitch.ToString("F1")).Append(" stab=").Append(p.Stabilized).Append("]");
            }

            ModLog.Trace(sb.ToString());
            if (platform != null)
                ModLog.Trace("[Gun] chosen=" + Name(platform.transform) + " stabilized=" + platform.Stabilized);
            else
                ModLog.Trace("[Gun] no AimablePlatform found near the gun");
        }
    }
}

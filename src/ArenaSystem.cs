using System.Collections.Generic;
using System.IO;
using GHPC.Utility;
using GHPC.Vehicle;
using GHPC.Weapons;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Per-vehicle state: owns the mounted visual and the ammo pool.
    /// Placement is interactive: while mounted, numpad keys nudge the kit and the
    /// current values are logged, so one in-game session can dial it in.
    /// </summary>
    public class ArenaSystem : MonoBehaviour
    {
        public Vehicle vic;
        public int remaining;
        public bool mounted;
        private GameObject instance;
        private Vector3 base_local_pos;
        private Quaternion base_local_rot;
        private Vector3 base_local_scale = Vector3.one;
        private Vector3 turret_base_world_pos;
        private Quaternion turret_base_world_rot;
        private Vector3 turret_base_local_scale = Vector3.one;
        private Bounds stock_turret_bounds;
        private bool has_stock_bounds;
        private static bool fine_mode;
        private static int nudge_level = 0;
        private static float MoveStep()
        {
            return nudge_level == 0 ? 0.1f : 0.01f;
        }

        private static float RotStep()
        {
            if (nudge_level == 0)
                return 1.0f;
            if (nudge_level == 1)
                return 0.1f;
            return 0.01f;
        }

        private float track_until;
        private float next_track;
        private Quaternion prefab_local_rot = Quaternion.identity;
        private Transform turret_tr;
        private float mount_time;
        private Renderer turretRenderer;
        private readonly System.Collections.Generic.List<MeshRenderer> cells = new System.Collections.Generic.List<MeshRenderer>();
        private readonly System.Collections.Generic.List<Transform> missile_roots = new System.Collections.Generic.List<Transform>();
        private float[] missile_base = new float[0];
        private readonly Vector3[] adj_pos = new Vector3[12];
        private readonly Vector3[] adj_rot = new Vector3[12];
        private readonly Quaternion[] adj_quat = new Quaternion[12];
        private readonly Vector3[] MissileSnap = new Vector3[12];
        private bool SnapDone;
        private int selected_missile;
        private int cell_index;
        private int missile_index;
        // per-tube facing direction in kit local space; a tube engages anything inside a
        // +/-90 degree cone around it, so opposite tubes stay unused
        private Vector3[] facing_local = new Vector3[0];
        private bool[] spent = new bool[0];
        private int[] sector = new int[0];
        private int last_hit = -1;
        // rounds already engaged by the detection zone, so one shell cannot eat two tubes
        private static readonly HashSet<int> handled_rounds = new HashSet<int>();
        private static readonly List<ArenaSystem> active_systems = new List<ArenaSystem>();
        private readonly HashSet<int> before_snapshot = new HashSet<int>();
        private float next_round_scan;
        private float next_ubh_check;
        /// <summary>
        /// Called from the LiveRound.DoUpdate postfix: engages a round if it is inside the
        /// detection zone of any equipped vehicle and still closing on it.
        /// </summary>
        public static void TryZoneIntercept(LiveRound rd)
        {
            if (rd == null || active_systems.Count == 0)
                return;
            int id = rd.GetInstanceID();
            if (handled_rounds.Contains(id))
                return;
            Vector3 p = rd.transform.position;
            for (int s = 0; s < active_systems.Count; s++)
            {
                var sys = active_systems[s];
                if (sys == null || sys.instance == null || sys.remaining <= 0)
                    continue;
                float radius = ArenaMod.detect_radius != null ? ArenaMod.detect_radius.Value : 6f;
                if (radius <= 0.1f)
                    continue;
                Vector3 centre = sys.instance.transform.position;
                if ((p - centre).sqrMagnitude > radius * radius)
                    continue;
                float speed = rd.CurrentSpeed;
                float caliber = 0f;
                try
                {
                    caliber = rd.ShotInfo.TypeInfo.Caliber;
                }
                catch
                {
                }

                if (caliber != 0f && caliber < ArenaMod.min_caliber.Value)
                    continue;
                if (speed < ArenaMod.min_speed.Value || speed > ArenaMod.max_speed.Value)
                    continue;
                Vector3 toTank = centre - p;
                Vector3 motion = rd.transform.forward;
                if (toTank.sqrMagnitude > 0.01f && motion.sqrMagnitude > 0.01f && Vector3.Dot(motion.normalized, toTank.normalized) < 0f)
                    continue;
                // Make sure the round is really coming at this tank: a shell that merely
                // passes nearby must not be engaged, otherwise the APS of an AI T-72 fires
                // at rounds aimed somewhere else and the intercept happens far away.
                float missAllow = 3f;
                try
                {
                    if (ArenaMod.miss_allow != null)
                        missAllow = ArenaMod.miss_allow.Value;
                }
                catch
                {
                }

                if (toTank.sqrMagnitude > 0.01f && motion.sqrMagnitude > 0.01f)
                {
                    Vector3 dirN = motion.normalized;
                    float along = Vector3.Dot(toTank, dirN);
                    if (along > 0f)
                    {
                        Vector3 closest = p + dirN * along;
                        if ((closest - centre).magnitude > missAllow)
                            continue;
                    }
                }

                if (!sys.TryConsumeDirectional(p, speed))
                    continue;
                handled_rounds.Add(id);
                sys.OnIntercept(p);
                sys.PlayInterceptFx(p);
                sys.CleanUpDecals(p);
                MelonLogger.Msg("T-72B3A: detection zone intercept at " + (p - centre).magnitude.ToString("0.0") + " m (" + caliber + "mm, " + speed.ToString("0") + " m/s)");
                try
                {
                    BlastRound(rd);
                }
                catch (System.Exception e)
                {
                    MelonLogger.Warning("T-72B3A: zone detonate failed: " + e.Message);
                }

                return;
            }
        }

        public static bool IsHandled(LiveRound round)
        {
            return round != null && handled_rounds.Contains(round.GetInstanceID());
        }

        /// <summary>Marks a round as already engaged so no second tube is wasted on it.</summary>
        public static void MarkHandled(LiveRound round)
        {
            if (round != null)
                handled_rounds.Add(round.GetInstanceID());
        }

        /// <summary>
        /// Stops the incoming round and plays a game explosion at the intercept point, then a
        /// brief camera shake. The blast comes from the game itself so it matches the rest of
        /// the effects, and no custom debris is left behind.
        /// </summary>
        internal static void BlastRound(LiveRound rd)
        {
            if (rd == null)
                return;
            Vector3 point = rd.transform.position;
            RegisterInAfterActionReport(rd);
            try
            {
                var blast = typeof(LiveRound).GetMethod("DoExplosiveBlast", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (blast != null)
                    blast.Invoke(rd, null);
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: intercept blast failed: " + e.Message);
            }

            // Current GHPC records and repools a round from its normal termination path.
            // Calling AddShot directly also enqueues it for repooling and can record it twice.
            rd.Detonate();
            rd.ForceDestroy();
            if (ArenaMod.intercept_shake == null || ArenaMod.intercept_shake.Value)
            {
                float amp = 0.06f;
                try
                {
                    if (ArenaMod.shake_amp != null)
                        amp = ArenaMod.shake_amp.Value;
                }
                catch
                {
                }

                ArenaShake.Play(amp, 0.22f);
            }
        }

        /// <summary>Prepares the intercepted shot for the game's termination queue.</summary>
        internal static void RegisterInAfterActionReport(LiveRound rd)
        {
            if (rd == null)
                return;
            if (rd.ShotInfo != null)
            {
                rd.ShotInfo.IsHit = true;
                rd.ShotInfo.StopPosition = rd.transform.position;
                rd.ShotInfo.Story = rd.Story;
            }

            var addEvent = typeof(LiveRound).GetMethod("AddEvent", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
            if (addEvent != null)
                addEvent.Invoke(rd, new object[] { "Arena-M interception" });
        }

        /// <summary>
        /// Removes the turret rear Relikt bags and slat screens at runtime, on the spawned
        /// vehicle only. This leaves legacy's shared kit prefab untouched, so the T-72B3
        /// conversion keeps working, while the turret rear stays clear for the launchers.
        /// </summary>
        private void StripTurretRearUbh(Transform turret)
        {
            if (turret == null || vic == null)
                return;
            if (ArenaMod.strip_turret_ubh == null || !ArenaMod.strip_turret_ubh.Value)
                return;
            int hidden = 0;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == turret)
                    continue;
                string n = t.name.ToLowerInvariant();
                // the kit is attached under the hull, so look for the kit itself and for the
                // Relikt / slat parts it brings along
                bool kitPart = n.Contains("ubh") || n.Contains("relikt") || n.Contains("slat");
                if (!kitPart && !UnderKit(t))
                    continue;
                Vector3 offset = t.position - turret.position;
                if (Vector3.Dot(turret.forward, offset) > 0.15f)
                    continue; // front half stays
                if (t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    hidden++;
                }
            }

            if (hidden > 0)
                MelonLogger.Msg("T-72B3A: hid " + hidden + " turret rear kit objects");
        }

        /// <summary>True when the transform sits inside legacy's UBH kit hierarchy.</summary>
        private static bool UnderKit(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
            {
                if (p.name != null && p.name.ToLowerInvariant().Contains("ubh kit"))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Swaps legacy's T-72B3 turret skin for the finished T-72B3A model, which already has the
        /// Arena launcher boxes and the twelve interceptors seated in their cells. The gun and
        /// the machine guns stay the game's own, only the turret shell is hidden.
        /// </summary>
        private void MountTurretReplacement(Transform turret)
        {
            // New, self contained path: every number is measured at runtime by TurretSwap.
            var swapped = TurretSwap.CreateInstance();
            if (swapped != null && turretRenderer != null)
            {
                if (instance != null)
                    Destroy(instance);
                stock_turret_bounds = turretRenderer.bounds;
                if (TurretSwap.Fit(swapped, turret != null ? turret : turretRenderer.transform, turretRenderer, vic != null ? vic.transform : turret))
                {
                    TurretSwap.HideStockTurret(turret != null ? turret : turretRenderer.transform, turretRenderer, swapped);
                    instance = swapped;
                    base_local_pos = swapped.transform.localPosition;
                    base_local_rot = swapped.transform.localRotation;
                    base_local_scale = swapped.transform.localScale;
                    MelonLogger.Msg("T-72B3A: turret swap done (TurretSwap module)");
                    return;
                }

                Destroy(swapped);
                MelonLogger.Warning("T-72B3A: TurretSwap fit failed, falling back");
            }

            var turretPrefab = ArenaMod.GetTurretPrefab();
            if (turretPrefab == null)
            {
                MelonLogger.Warning("T-72B3A: turret bundle missing, keeping the stock turret");
                return;
            }

            if (instance != null)
                Destroy(instance);
            // capture the stock turret bounds before its renderers are switched off, otherwise
            // the bounds collapse and every translation derived from them is garbage
            Bounds stockBounds = turretRenderer != null ? turretRenderer.bounds : new Bounds(turret.position, Vector3.zero);
            stock_turret_bounds = stockBounds;
            has_stock_bounds = turretRenderer != null;
            var go = Instantiate(turretPrefab);
            go.name = "T72B3A TURRET";
            // Map the model straight into the vehicle's own coordinate frame. The asset was
            // authored inside the full tank (its turret sits at about (-0.11, 1.92, -0.12) from
            // the hull origin), so copying the vehicle root transform places it exactly where
            // the artist put it: no offsets, no pivot maths, no scale guessing.
            Transform bindTarget = turretRenderer != null ? turretRenderer.transform : turret;
            Transform vehicleRoot = vic != null ? vic.transform : bindTarget;
            go.transform.SetParent(bindTarget, false); // inherit the turret transform
            go.transform.localPosition = Vector3.zero; // ring centre already at the origin
            go.transform.localRotation = Quaternion.identity;
            Vector3 parentScale = bindTarget.lossyScale;
            go.transform.localScale = new Vector3(Mathf.Abs(parentScale.x) > 0.0001f ? 1f / parentScale.x : 1f, Mathf.Abs(parentScale.y) > 0.0001f ? 1f / parentScale.y : 1f, Mathf.Abs(parentScale.z) > 0.0001f ? 1f / parentScale.z : 1f);
            // apply the saved local nudges: they live in the parent's space, so they are stable
            // while the tank drives and after a restart
            try
            {
                Vector3 lp = new Vector3(ArenaMod.turret_off_x.Value, ArenaMod.turret_off_y.Value, ArenaMod.turret_off_z.Value);
                Vector3 lr = new Vector3(ArenaMod.turret_pitch.Value, ArenaMod.turret_yaw.Value, ArenaMod.turret_roll.Value);
                if (lp.sqrMagnitude > 0.0000001f || lr.sqrMagnitude > 0.0000001f)
                {
                    go.transform.localPosition = lp;
                    go.transform.localRotation = Quaternion.Euler(lr);
                    Physics.SyncTransforms();
                    MelonLogger.Msg("T-72B3A: applied local nudge pos=" + lp.ToString("0.000") + " rot=" + lr.ToString("0.00"));
                }
            }
            catch
            {
            }

            // Optional world-space auto alignment (off by default). It is kept behind the
            // "Turret auto align" switch because the player's hand-tuned placement is preferred.
            if (ArenaMod.turret_autoalign != null && ArenaMod.turret_autoalign.Value)
                AlignTubeNow(go);
            AfterMountLog(go, bindTarget, parentScale);
        }

        /// <summary>
        /// Measures the model's gun tube against the reference axis and rotates the model about
        /// its own centre until both are parallel. Called at mount and, when the switch is on,
        /// every few seconds so the result can be observed live.
        /// </summary>
        private void AlignTubeNow(GameObject go)
        {
            try
            {
                Renderer body = null, tube = null;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    string n = r.name.ToLowerInvariant();
                    if (n == "bone_turret")
                        body = r;
                    else if (n == "gun_barrel")
                        tube = r;
                }

                if (body != null && tube != null && vic != null)
                {
                    Vector3 dir = tube.bounds.center - body.bounds.center;
                    dir.y = 0f;
                    // reference: the stock gun bone points along the real barrel, which is far
                    // more reliable than the vehicle root axes
                    Vector3 fwd = Vector3.zero;
                    string refName = "none";
                    Transform bone = null;
                    foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                    {
                        string tn = t.name.ToLowerInvariant();
                        if (tn == "gun" || tn == "bone_gun" || tn == "gun_root")
                        {
                            bone = t;
                            break;
                        }
                    }

                    if (bone != null)
                    {
                        Vector3 bf = bone.forward;
                        bf.y = 0f;
                        if (bf.sqrMagnitude > 0.01f)
                        {
                            fwd = bf;
                            refName = bone.name + ".forward";
                        }
                    }

                    if (fwd.sqrMagnitude < 0.01f)
                    {
                        Transform tn = turret_tr != null ? turret_tr : go.transform.parent;
                        if (tn != null)
                        {
                            Vector3 tf = tn.forward;
                            tf.y = 0f;
                            if (tf.sqrMagnitude > 0.01f)
                            {
                                fwd = tf;
                                refName = tn.name + ".forward";
                            }
                        }
                    }

                    if (fwd.sqrMagnitude < 0.01f)
                    {
                        Vector3 vf = vic.transform.forward;
                        vf.y = 0f;
                        fwd = vf;
                        refName = "vehicle.forward";
                    }

                    MelonLogger.Msg("T-72B3A: align reference=" + refName + " dir=" + fwd.ToString("0.00") + " ourTube=" + dir.normalized.ToString("0.00"));
                    if (dir.sqrMagnitude > 0.01f && fwd.sqrMagnitude > 0.01f)
                    {
                        float delta = Vector3.SignedAngle(dir.normalized, fwd.normalized, Vector3.up);
                        go.transform.RotateAround(body.bounds.center, Vector3.up, delta);
                        Physics.SyncTransforms();
                        Vector3 after = tube.bounds.center - body.bounds.center;
                        after.y = 0f;
                        MelonLogger.Msg("T-72B3A: tube aligned, yaw=" + delta.ToString("0.0") + " residual=" + Vector3.Angle(after.normalized, fwd.normalized).ToString("0.0") + " deg");
                        // Slide the model sideways until its turret body sits on the stock turret
                        // centre, measured along the axis perpendicular to the gun. This removes
                        // the lateral offset without touching rotation or height.
                        Vector3 stockCentre = turretRenderer != null ? turretRenderer.bounds.center : (turret_tr != null ? turret_tr.position : body.bounds.center + fwd * 10f);
                        Vector3 lateral = Vector3.Cross(Vector3.up, fwd.normalized).normalized;
                        float shift = Vector3.Dot(stockCentre - body.bounds.center, lateral);
                        if (Mathf.Abs(shift) > 0.02f && Mathf.Abs(shift) < 3f)
                        {
                            go.transform.position += lateral * shift;
                            Physics.SyncTransforms();
                            MelonLogger.Msg("T-72B3A: lateral centred, shift=" + shift.ToString("0.000") + " m along " + lateral.ToString("0.00"));
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: tube alignment failed: " + e.Message);
            }
        }

        private void AfterMountLog(GameObject go, Transform bindTarget, Vector3 parentScale)
        {
            Physics.SyncTransforms();
            MelonLogger.Msg("T-72B3A: model mapped into vehicle space, bound under '" + bindTarget.name + "' parentScale=" + parentScale.ToString("0.000") + " worldSize=" + RendererBounds(go).size.ToString("0.000"));
            if (turretRenderer != null)
                MelonLogger.Msg("T-72B3A: stock turret size=" + turretRenderer.bounds.size.ToString("0.000"));
            MelonLogger.Msg("T-72B3A: turret bound to '" + bindTarget.name + "' local=" + go.transform.localPosition.ToString("0.00") + " rot=" + go.transform.localEulerAngles.ToString("0.0"));
            // so only the player's optional tweaks are applied here
            ApplyTurretTweaks(go);
            instance = go;
            // the update loop keeps the kit at this transform, so it has to be the one the new
            // turret ends up with, not the values the old APS frame used
            base_local_pos = go.transform.localPosition;
            base_local_rot = go.transform.localRotation;
            base_local_scale = go.transform.localScale;
            MelonLogger.Msg("T-72B3A: turret replaced, interceptors=" + go.GetComponentsInChildren<Transform>(true).Length);
        }

        /// <summary>
        /// Moves the new model's barrel under the stock gun bone, so it elevates and follows the
        /// gun the same way the original barrel did.
        /// </summary>
        private void BindBarrelToGunBoneLegacy(GameObject newTurret, Transform turret)
        {
            Transform bone = null;
            foreach (var t in turret.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "gun" || n == "bone_gun" || n == "gun_root")
                {
                    bone = t;
                    break;
                }
            }

            if (bone == null)
            {
                MelonLogger.Warning("T-72B3A: gun bone not found, barrel stays on the turret");
                return;
            }

            Transform barrel = null;
            foreach (var t in newTurret.GetComponentsInChildren<Transform>(true))
                if (t.name == "gun_barrel")
                {
                    barrel = t;
                    break;
                }

            if (barrel == null)
            {
                MelonLogger.Warning("T-72B3A: new barrel not found");
                return;
            }

            var keepPos = barrel.position;
            var keepRot = barrel.rotation;
            barrel.SetParent(bone, true);
            barrel.position = keepPos;
            barrel.rotation = keepRot;
            MelonLogger.Msg("T-72B3A: barrel bound to '" + bone.name + "'");
        }

        /// <summary>
        /// Removes the stock turret's colliders and copies their armour components onto fresh
        /// mesh colliders built from the new turret, so damage behaves like it did before.
        /// </summary>
        private void ReplaceTurretArmour(GameObject newTurret, Transform turret)
        {
            var stockColliders = new System.Collections.Generic.List<Collider>();
            foreach (var c in turret.GetComponentsInChildren<Collider>(true))
            {
                if (c == null)
                    continue;
                if (IsUnder(newTurret.transform, c.transform))
                    continue;
                stockColliders.Add(c);
            }

            // remember one prototype component per type, to mirror them on the new colliders
            var prototypes = new System.Collections.Generic.Dictionary<System.Type, Component>();
            foreach (var c in stockColliders)
            {
                foreach (var comp in c.GetComponents<Component>())
                {
                    if (comp == null)
                        continue;
                    if (comp is Transform || comp is Collider)
                        continue;
                    if (!prototypes.ContainsKey(comp.GetType()))
                        prototypes[comp.GetType()] = comp;
                }
            }

            int disabled = 0;
            foreach (var c in stockColliders)
            {
                // only the collider is disabled: the object may carry turret scripts
                if (c.enabled)
                {
                    c.enabled = false;
                    // STATUS 99: RaycastColliderGroup re-enables childColliders on every armour raycast, so enabled=false
                    // alone does not keep a stock plate out of the way; the object has to be deactivated.
                    if (c.gameObject != null)
                        c.gameObject.SetActive(false);
                    disabled++;
                }
            }

            // new hit geometry from the replacement turret
            int made = 0;
            foreach (var r in newTurret.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                // only the solid body takes hits, not the barrel or the tiny details
                if (!n.Contains("bone_turret"))
                    continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var mc = r.gameObject.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = r.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                made++;
                foreach (var kv in prototypes)
                {
                    // Only armour/damage logic may be mirrored. Copying MeshFilter, MeshRenderer
                    // or Reparent drew the turret a second time in white and re-parented parts,
                    // which is what tore the model apart in game.
                    string tn = (kv.Key != null ? kv.Key.Name : "").ToLowerInvariant();
                    bool wanted = tn.Contains("armor") || tn.Contains("armour") || tn.Contains("hitbox") || tn.Contains("damage") || tn.Contains("penetrat");
                    if (!wanted)
                        continue;
                    if (r.gameObject.GetComponent(kv.Key) != null)
                        continue;
                    var added = r.gameObject.AddComponent(kv.Key);
                    CopyFields(kv.Value, added);
                }
            }

            MelonLogger.Msg("T-72B3A: turret armour swapped, stock colliders disabled=" + disabled + " new hull colliders=" + made + " component types=" + prototypes.Count);
            foreach (var kv in prototypes)
                MelonLogger.Msg("T-72B3A: mirrored armour component " + kv.Key.Name);
        }

        /// <summary>
        /// Parents the model's gun tube under the game's gun bone, keeping its world transform,
        /// so it follows elevation and aim. The stock barrel mesh is switched off.
        /// </summary>
        private void BindBarrelToGunBone(GameObject go, Transform turret)
        {
            Transform bone = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "gun" || n == "bone_gun" || n == "gun_root" || n == "gun_pivot")
                {
                    bone = t;
                    break;
                }
            }

            if (bone == null)
                foreach (var t in turret.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (n.Contains("gun") && !n.Contains("mg") && !n.Contains("nsv"))
                    {
                        bone = t;
                        break;
                    }
                }

            // hide the stock barrel so it does not sit inside the new one
            int stockHidden = 0;
            foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                if (IsUnder(go.transform, r.transform))
                    continue;
                string n = r.name.ToLowerInvariant();
                if (!n.Contains("barrel") || n.Contains("_02"))
                    continue;
                r.enabled = false;
                stockHidden++;
            }

            MelonLogger.Msg("T-72B3A: hid " + stockHidden + " stock barrel renderer(s)");
            if (bone == null)
            {
                MelonLogger.Warning("T-72B3A: gun bone not found, barrel stays on the turret");
                return;
            }

            Transform barrel = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == "gun_barrel")
                {
                    barrel = t;
                    break;
                }

            if (barrel == null)
            {
                MelonLogger.Warning("T-72B3A: model barrel not found");
                return;
            }

            Vector3 keepPos = barrel.position;
            Quaternion keepRot = barrel.rotation;
            Vector3 keepScale = barrel.lossyScale;
            barrel.SetParent(bone, true);
            barrel.position = keepPos;
            barrel.rotation = keepRot;
            barrel.localScale = new Vector3(Mathf.Abs(bone.lossyScale.x) > 0.0001f ? keepScale.x / bone.lossyScale.x : keepScale.x, Mathf.Abs(bone.lossyScale.y) > 0.0001f ? keepScale.y / bone.lossyScale.y : keepScale.y, Mathf.Abs(bone.lossyScale.z) > 0.0001f ? keepScale.z / bone.lossyScale.z : keepScale.z);
            Physics.SyncTransforms();
            MelonLogger.Msg("T-72B3A: barrel bound to gun bone '" + bone.name + "' worldPos=" + barrel.position.ToString("0.00"));
        }

        /// <summary>
        /// Places the replacement turret by pure computation: rotate it until its gun tube is
        /// parallel to the stock gun, then move it so both turret bodies share the same centre.
        /// Nothing is stored, so the result is identical on every spawn and every restart.
        /// </summary>
        private void PlaceByComputation(GameObject go, Transform turret)
        {
            Renderer mineBody = null, mineBarrel = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n == "bone_turret")
                    mineBody = r;
                else if (n == "gun_barrel")
                    mineBarrel = r;
            }

            if (mineBody == null)
            {
                MelonLogger.Warning("T-72B3A: no turret body found, keeping the mapped pose");
                return;
            }

            // direction the stock gun points, taken from its bone if there is one
            Vector3 stockDir = turret.forward;
            Transform bone = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "gun" || n == "bone_gun" || n == "gun_root" || n == "gun_pivot")
                {
                    bone = t;
                    break;
                }
            }

            if (bone != null)
            {
                Vector3 d = bone.position - turret.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f)
                    stockDir = d.normalized;
            }

            stockDir.y = 0f;
            // direction our own tube points, and the axis it has to match
            if (mineBarrel != null)
            {
                Vector3 ours = mineBarrel.bounds.center - mineBody.bounds.center;
                ours.y = 0f;
                if (ours.sqrMagnitude > 0.01f && stockDir.sqrMagnitude > 0.01f)
                {
                    float yaw = Vector3.SignedAngle(ours.normalized, stockDir.normalized, Vector3.up);
                    Vector3 pivot = mineBody.bounds.center;
                    go.transform.RotateAround(pivot, Vector3.up, yaw);
                    Physics.SyncTransforms();
                    MelonLogger.Msg("T-72B3A: computed yaw " + yaw.ToString("0.0") + " deg");
                }
            }

            // put both turret bodies on the same spot; height is matched on the base plane
            Bounds stock = has_stock_bounds ? stock_turret_bounds : new Bounds(turret.position, Vector3.zero);
            Bounds mine = mineBody.bounds;
            Vector3 delta = new Vector3(stock.center.x - mine.center.x, stock.min.y - mine.min.y, stock.center.z - mine.center.z);
            go.transform.position += delta;
            Physics.SyncTransforms();
            MelonLogger.Msg("T-72B3A: computed placement delta=" + delta.ToString("0.000") + " mine=" + mine.center.ToString("0.000") + " stock=" + stock.center.ToString("0.000") + " worldSize=" + RendererBounds(go).size.ToString("0.00"));
        }

        /// <summary>
        /// Legacy centre alignment helper, kept for reference but no longer called.
        /// </summary>
        private void AlignOnTurretCentreLegacy(GameObject go)
        {
            if (instance == null && go == null)
                return;
            if (!has_stock_bounds)
                return;
            Renderer body = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && r.name.ToLowerInvariant() == "bone_turret")
                {
                    body = r;
                    break;
                }
            }

            if (body == null)
            {
                MelonLogger.Warning("T-72B3A: turret body not found, centre alignment skipped");
                return;
            }

            Vector3 stock = stock_turret_bounds.center;
            Vector3 mine = body.bounds.center;
            Vector3 delta = stock - mine;
            delta.y = 0f; // keep the authored height
            go.transform.position += delta;
            Physics.SyncTransforms();
            MelonLogger.Msg("T-72B3A: turret centre aligned, delta=" + delta.ToString("0.000") + " mine=" + mine.ToString("0.000") + " stock=" + stock.ToString("0.000"));
        }

        /// <summary>
        /// Shifts the replacement turret so its gun tube sits on the stock gun: the stock gun
        /// bone gives the reference point, and only a translation is applied. Nothing is
        /// re-parented and no scale is touched, so the model cannot blow up.
        /// </summary>
        private void AlignOnGunBone(GameObject go, Transform turret)
        {
            Transform bone = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "gun" || n == "bone_gun" || n == "gun_root" || n == "gun_pivot")
                {
                    bone = t;
                    break;
                }
            }

            if (bone == null)
            {
                MelonLogger.Warning("T-72B3A: gun bone not found, turret keeps its authored spot");
                return;
            }

            Renderer barrel = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && r.name.ToLowerInvariant() == "gun_barrel")
                {
                    barrel = r;
                    break;
                }
            }

            if (barrel == null)
            {
                MelonLogger.Warning("T-72B3A: model barrel not found, alignment skipped");
                return;
            }

            Vector3 target = bone.position;
            Vector3 current = barrel.bounds.center;
            Vector3 delta = target - current;
            go.transform.position += delta;
            Physics.SyncTransforms();
            MelonLogger.Msg("T-72B3A: aligned on gun bone '" + bone.name + "' delta=" + delta.ToString("0.000") + " barrelNow=" + barrel.bounds.center.ToString("0.000"));
        }

        /// <summary>
        /// Legacy barrel alignment, kept for reference but no longer called.
        /// </summary>
        private void AlignBarrelsUnusedLegacy(GameObject go, Transform turret)
        {
            Renderer stockBarrel = null, stockBody = null;
            foreach (var r in turret.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (IsUnder(go.transform, r.transform))
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n == "gun_barrel" || n == "barrel")
                {
                    stockBarrel = r;
                    continue;
                }

                if (n == "bone_turret" || n.Contains("skin_turret"))
                    stockBody = r;
            }

            Renderer mineBarrel = null, mineBody = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n == "gun_barrel")
                    mineBarrel = r;
                else if (n == "bone_turret")
                    mineBody = r;
            }

            if (stockBarrel == null || mineBarrel == null || mineBody == null)
            {
                MelonLogger.Warning("T-72B3A: barrel align skipped stock=" + (stockBarrel != null) + " mine=" + (mineBarrel != null) + " body=" + (mineBody != null));
                return;
            }

            Vector3 stockDir = stockBarrel.bounds.center - (stockBody != null ? stockBody.bounds.center : turret.position);
            Vector3 mineDir = mineBarrel.bounds.center - mineBody.bounds.center;
            stockDir.y = 0f;
            mineDir.y = 0f;
            MelonLogger.Msg("T-72B3A: barrel align mine=" + mineDir.normalized.ToString("0.00") + " stock=" + stockDir.normalized.ToString("0.00") + " stockCentre=" + stockBarrel.bounds.center.ToString("0.00"));
            if (stockDir.sqrMagnitude > 0.0001f && mineDir.sqrMagnitude > 0.0001f)
            {
                float yaw = Vector3.SignedAngle(mineDir.normalized, stockDir.normalized, Vector3.up);
                Vector3 pivot = mineBody.bounds.center;
                go.transform.RotateAround(pivot, Vector3.up, yaw);
                Physics.SyncTransforms();
                MelonLogger.Msg("T-72B3A: barrel yaw corrected by " + yaw.ToString("0.0"));
            }

            Vector3 shift = stockBarrel.bounds.center - mineBarrel.bounds.center;
            go.transform.position += shift;
            Physics.SyncTransforms();
            MelonLogger.Msg("T-72B3A: barrel aligned, shift=" + shift.ToString("0.000") + " now=" + mineBarrel.bounds.center.ToString("0.000"));
        }

        /// <summary>
        /// Switches off every renderer of legacy UBH kit that would poke through the new turret.
        /// Called again for a while after mounting because legacy builds the kit late.
        /// </summary>
        internal void HideKitRenderers(GameObject newTurret)
        {
            if (vic == null)
                return;
            int hidden = 0;
            foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                if (newTurret != null && IsUnder(newTurret.transform, r.transform))
                    continue;
                string rn = r.name.ToLowerInvariant();
                bool kit = UnderKit(r.transform) || rn.Contains("relikt") || rn.Contains("slat") || rn.Contains("ubh") || rn.Contains("turret stuff");
                if (!kit)
                    continue;
                r.enabled = false;
                hidden++;
            }

            if (hidden > 0)
                MelonLogger.Msg("T-72B3A: hid " + hidden + " late UBH kit renderers");
        }

        /// <summary>
        /// Rotates and shifts the replacement turret until its gun tube lies on top of the
        /// stock barrel: same axis, same position. That fixes yaw, pitch and height in one step
        /// instead of guessing each one.
        /// </summary>
        private void AlignToStockBarrel(GameObject go, Transform turret)
        {
            Renderer stockBarrel = null;
            foreach (var r in turret.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (IsUnder(go.transform, r.transform))
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("barrel") || n.Contains("gun_barrel") || n == "gun")
                {
                    stockBarrel = r;
                    break;
                }
            }

            Renderer ourBarrel = null, ourBody = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n == "gun_barrel")
                    ourBarrel = r;
                else if (n == "bone_turret")
                    ourBody = r;
            }

            if (stockBarrel == null || ourBarrel == null || ourBody == null)
            {
                MelonLogger.Warning("T-72B3A: barrel alignment skipped (stock=" + (stockBarrel != null) + " ours=" + (ourBarrel != null) + ")");
                return;
            }

            Vector3 stockCentre = stockBarrel.bounds.center;
            Vector3 stockDir = stockCentre - turret.position;
            if (stockDir.sqrMagnitude < 0.01f)
                stockDir = stockBarrel.transform.forward;
            Vector3 ourCentre = ourBarrel.bounds.center;
            Vector3 ourDir = ourCentre - ourBody.bounds.center;
            MelonLogger.Msg("T-72B3A: barrel align ours=" + ourDir.ToString("0.00") + " stock=" + stockDir.ToString("0.00"));
            if (ourDir.sqrMagnitude > 0.0001f && stockDir.sqrMagnitude > 0.0001f)
            {
                Quaternion rot = Quaternion.FromToRotation(ourDir.normalized, stockDir.normalized);
                go.transform.rotation = rot * go.transform.rotation;
                Physics.SyncTransforms();
            }

            // recompute after the rotation and slide the tube onto the stock one
            ourCentre = ourBarrel.bounds.center;
            Vector3 shift = stockCentre - ourCentre;
            go.transform.position += shift;
            Physics.SyncTransforms();
            MelonLogger.Msg("T-72B3A: barrel aligned, shift=" + shift.ToString("0.00"));
        }

        /// <summary>
        /// Hides stock turret renderers that appear after the swap (legacy builds parts late),
        /// leaving the replacement model and the machine guns alone.
        /// </summary>
        internal void HideLateStockTurretParts(GameObject newTurret)
        {
            if (turret_tr == null || newTurret == null)
                return;
            int hidden = 0;
            foreach (var r in turret_tr.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                if (IsUnder(newTurret.transform, r.transform))
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("nsv") || n.Contains("mg") || n.Contains("coax"))
                    continue;
                r.enabled = false;
                hidden++;
            }

            if (hidden > 0)
                MelonLogger.Msg("T-72B3A: hid " + hidden + " late stock turret renderers");
        }

        /// <summary>Shallow copies serialisable fields from one component to another.</summary>
        private static void CopyFields(Component from, Component to)
        {
            if (from == null || to == null)
                return;
            var type = from.GetType();
            foreach (var f in type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            {
                if (f.IsStatic)
                    continue;
                try
                {
                    f.SetValue(to, f.GetValue(from));
                }
                catch
                {
                }
            }
        }

        private static bool IsUnder(Transform root, Transform candidate)
        {
            for (var p = candidate; p != null; p = p.parent)
                if (p == root)
                    return true;
            return false;
        }

        /// <summary>
        /// Lines the new turret up with the stock one: the barrel points along the turret's
        /// forward axis and the turret body sits where the old body was.
        /// </summary>
        private void ApplyTurretTweaks(GameObject go)
        {
            Transform barrel = null;
            Transform body = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "gun_barrel")
                    barrel = t;
                else if (t.name == "bone_turret")
                    body = t;
            }

            // the prefab pivot is already the turret centre with the barrel on +Z
            Physics.SyncTransforms();
            float s = 1f, yaw = 0f, pitch = 0f, roll = 0f;
            Vector3 off = Vector3.zero;
            try
            {
                if (ArenaMod.turret_scale != null)
                    s = ArenaMod.turret_scale.Value;
                if (ArenaMod.turret_yaw != null)
                    yaw = ArenaMod.turret_yaw.Value;
                if (ArenaMod.turret_pitch != null)
                    pitch = ArenaMod.turret_pitch.Value;
                if (ArenaMod.turret_roll != null)
                    roll = ArenaMod.turret_roll.Value;
                off = new Vector3(ArenaMod.turret_off_x != null ? ArenaMod.turret_off_x.Value : 0f, ArenaMod.turret_off_y != null ? ArenaMod.turret_off_y.Value : 0f, ArenaMod.turret_off_z != null ? ArenaMod.turret_off_z.Value : 0f);
            }
            catch
            {
            }

            if (Mathf.Abs(s - 1f) > 0.001f)
            {
                go.transform.localScale = go.transform.localScale * s;
                Physics.SyncTransforms();
            }

            // rotations are applied around the turret body itself, in world space, so the
            // player can nudge them in game and see the result immediately
            Vector3 pivot = go.transform.position;
            if (Mathf.Abs(pitch) > 0.01f || Mathf.Abs(yaw) > 0.01f || Mathf.Abs(roll) > 0.01f)
            {
                go.transform.RotateAround(pivot, Vector3.up, yaw);
                go.transform.RotateAround(pivot, go.transform.right, pitch);
                go.transform.RotateAround(pivot, go.transform.forward, roll);
                Physics.SyncTransforms();
            }

            if (off.sqrMagnitude > 0.0001f)
            {
                go.transform.position += go.transform.TransformDirection(off);
                Physics.SyncTransforms();
            }
        }

        /// <summary>Combined bounds of every renderer under a game object.</summary>
        private static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                b.Encapsulate(rs[i].bounds);
            return b;
        }

        private GameObject radar_volume;
        public void Init(Vehicle vehicle, Transform turret)
        {
            vic = vehicle;
            remaining = ArenaMod.ammo.Value;
            if (!active_systems.Contains(this))
                active_systems.Add(this);
            turret_tr = turret;
            turretRenderer = FindTurretRenderer(turret);
            // Replacement mode is self contained: the new turret model already carries the
            // launcher boxes and the twelve interceptors, so the old APS frame is never loaded.
            if (ArenaMod.replace_turret != null && ArenaMod.replace_turret.Value)
            {
                MountTurretReplacement(turret);
                if (instance != null)
                {
                    CollectCells();
                    BuildRadarVolume();
                    ArenaMod.RecolorHullUbh(vic);
                    mounted = true;
                    mount_time = Time.time;
                    MelonLogger.Msg("T-72B3A: mounted via turret replacement, ammo " + remaining);
                }

                return;
            }

            var prefab = ArenaMod.GetPrefab();
            if (prefab == null)
                return;
            // Parent to the visual turret mesh itself. LateFollowers[0] turned out to be
            // the turret collider proxy, whose transform carries an extra rotation that
            // tipped the kit onto its side.
            Transform parent = turret;
            var followTarget = turret.GetComponent<LateFollowTarget>();
            Transform follow = null;
            if (followTarget != null && followTarget.LateFollowers != null && followTarget.LateFollowers.Count > 0)
                follow = followTarget.LateFollowers[0].transform;
            instance = Instantiate(prefab);
            instance.name = "T72B3A ARENA";
            instance.transform.SetParent(parent, false);
            prefab_local_rot = instance.transform.localRotation; // keeps the FBX -90 X
            // Whole-turret replacement: the finished T-72B3A model carries its own launcher
            // boxes, so legacy's turret skin is hidden and the new model takes its place.
            if (ArenaMod.replace_turret != null && ArenaMod.replace_turret.Value)
            {
                try
                {
                    MountTurretReplacement(parent);
                }
                catch (System.Exception e)
                {
                    MelonLogger.Warning("T-72B3A: turret swap failed: " + e.Message);
                }
            }

            // Compute the placement once in world space, then store it as a local
            // transform. Driving world position every frame made the kit lag behind
            // the moving vehicle ("sliding forward").
            ApplyWorldPlacement(parent);
            base_local_pos = instance.transform.localPosition;
            base_local_rot = instance.transform.localRotation;
            base_local_scale = instance.transform.localScale;
            ApplyLayout();
            OffsetSmokeRack(parent);
            ApplyMaterial();
            CollectCells();
            BuildRadarVolume();
            ArenaMod.RecolorHullUbh(vic);
            // legacy builds its UBH kit on the same state event, so the node may not exist
            // yet. The Harmony postfix on HandleConversion covers the usual order; the
            // periodic check in Update covers every other order.
            mounted = true;
            mount_time = Time.time;
            bool saw_mount;
            ArenaMod.TryStripTurretUbh(vic, "mount", true, out saw_mount);
            DumpHierarchy(turret, follow);
            if (TryGetBounds(instance, out Bounds kb) && turretRenderer != null)
                MelonLogger.Msg("T-72B3A: kit bounds " + kb.size + " turret bounds " + turretRenderer.bounds.size);
            MelonLogger.Msg("T-72B3A: mounted on " + vic.UniqueName + " parent=" + parent.name + " ammo " + remaining + " " + LayoutString());
        }

        /// <summary>
        /// Average colour of a material's main texture, so the kit can be painted with the
        /// exact hue the vehicle uses instead of a hand picked green.
        /// </summary>
        private static Color AverageTextureColour(Material mat)
        {
            if (mat == null)
                return new Color(0.17f, 0.20f, 0.12f);
            Texture tex = B3ANativeMaterial.BaseMap(mat);
            if (tex == null && mat.HasProperty("_BaseMap"))
                tex = mat.GetTexture("_BaseMap");
            if (tex == null)
                return mat.color;
            RenderTexture rt = null;
            Texture2D copy = null;
            var previous = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(32, 32, 0);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(32, 32, TextureFormat.RGB24, false);
                copy.ReadPixels(new Rect(0, 0, 32, 32), 0, 0);
                copy.Apply();
                var pixels = copy.GetPixels();
                Color sum = Color.black;
                for (int i = 0; i < pixels.Length; i++)
                    sum += pixels[i];
                Color avg = sum / Mathf.Max(1, pixels.Length);
                avg.a = 1f;
                // sanity check: camo masks and unreadable textures often come back almost
                // black or blown out, which turned the kit black. Only trust a plausible
                // mid tone, otherwise keep the tuned green.
                float lum = 0.2126f * avg.r + 0.7152f * avg.g + 0.0722f * avg.b;
                if (lum < 0.06f || lum > 0.60f)
                {
                    MelonLogger.Warning("T-72B3A: texture average not usable (lum " + lum.ToString("0.00") + "), keeping the tuned colour");
                    return new Color(0.17f, 0.20f, 0.12f);
                }

                MelonLogger.Msg("T-72B3A: vehicle material colour sampled " + avg.r.ToString("0.00") + ", " + avg.g.ToString("0.00") + ", " + avg.b.ToString("0.00"));
                return avg;
            }
            catch
            {
                return mat.color;
            }
            finally
            {
                RenderTexture.active = previous;
                if (rt != null)
                    RenderTexture.ReleaseTemporary(rt);
                if (copy != null)
                    Object.Destroy(copy);
            }
        }

        private void ApplyMaterial()
        {
            if (!ArenaMod.use_vehicle_material.Value)
                return;
            // Use a plain built-in shader and drive it with the vehicle's own colour.
            Shader shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Legacy Shaders/Diffuse");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            // mode 1 duplicates the turret material, camo texture included, so the kit has the
            // exact same colour and specular response as the tank
            int mode = 0;
            try
            {
                if (ArenaMod.aps_material_mode != null)
                    mode = ArenaMod.aps_material_mode.Value;
            }
            catch
            {
            }

            // mode 2 keeps whatever material the prefab carries (the APS-1 textures)
            if (mode == 2)
            {
                MelonLogger.Msg("T-72B3A: kit keeps the textured material from the prefab");
                return;
            }

            // mode 3 rebuilds the material at runtime but copies the prefab's albedo and normal
            // maps into it: the bundled material cannot resolve its shader in game, which is
            // what turned the kit white
            if (mode == 3 && instance != null)
            {
                var runtimeShader = Shader.Find("Standard");
                var srcRend = instance.GetComponentInChildren<Renderer>(true);
                var srcMat = srcRend != null ? srcRend.sharedMaterial : null;
                Texture albedo = B3ANativeMaterial.BaseMap(srcMat);
                Texture bump = srcMat != null && srcMat.HasProperty("_BumpMap") ? srcMat.GetTexture("_BumpMap") : null;
                if (runtimeShader != null && (albedo != null || bump != null))
                {
                    var textured = new Material(runtimeShader);
                    textured.name = "Arena textured runtime";
                    if (albedo != null)
                        textured.SetTexture("_MainTex", albedo);
                    if (bump != null)
                    {
                        textured.SetTexture("_BumpMap", bump);
                        textured.EnableKeyword("_NORMALMAP");
                    }

                    textured.SetColor("_Color", Color.white);
                    if (textured.HasProperty("_Metallic"))
                        textured.SetFloat("_Metallic", 0.45f);
                    if (textured.HasProperty("_Glossiness"))
                        textured.SetFloat("_Glossiness", 0.55f);
                    if (textured.HasProperty("_Smoothness"))
                        textured.SetFloat("_Smoothness", 0.55f);
                    foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null)
                            continue;
                        var slots0 = r.sharedMaterials;
                        if (slots0 == null || slots0.Length == 0)
                        {
                            r.sharedMaterial = textured;
                            continue;
                        }

                        for (int i = 0; i < slots0.Length; i++)
                            slots0[i] = textured;
                        r.sharedMaterials = slots0;
                    }

                    MelonLogger.Msg("T-72B3A: textured material built at runtime (albedo=" + (albedo != null ? albedo.name : "none") + ")");
                    return;
                }

                MelonLogger.Warning("T-72B3A: no texture in prefab material, falling back to flat colour");
            }

            Material solid = null;
            if (mode == 1 && turretRenderer != null && turretRenderer.sharedMaterial != null)
            {
                try
                {
                    solid = new Material(turretRenderer.sharedMaterial);
                    solid.name = "Arena vehicle material copy";
                    MelonLogger.Msg("T-72B3A: kit uses the vehicle material (" + turretRenderer.sharedMaterial.name + ")");
                }
                catch
                {
                    solid = null;
                }
            }

            if (solid == null)
            {
                solid = new Material(shader);
                solid.name = "Arena solid metal";
            }

            Color c = new Color(0.17f, 0.20f, 0.12f);
            try
            {
                if (mode == 0 && turretRenderer != null)
                    c = AverageTextureColour(turretRenderer.sharedMaterial);
                if (ArenaMod.aps_tint != null)
                    c *= ArenaMod.aps_tint.Value;
                c.a = 1f;
            }
            catch
            {
            }

            if (mode == 0)
                foreach (var prop in new[]
                {
                    "_Color",
                    "_BaseColor",
                    "_TintColor"
                }

                )
                    if (solid.HasProperty(prop))
                        solid.SetColor(prop, c);
            if (mode == 0)
            {
                foreach (var tex in new[]
                {
                    "_MainTex",
                    "_BaseMap",
                    "_BumpMap",
                    "_MetallicGlossMap",
                    "_GlossMap",
                    "_SpecGlossMap",
                    "_DetailMask",
                    "_OcclusionMap",
                    "_SpecularMap",
                    "_CamoMap",
                    "_EmissionMap"
                }

                )
                    if (solid.HasProperty(tex))
                        solid.SetTexture(tex, null);
                // painted steel: some metallic response and a modest gloss, so rain and sunlight
                // produce the same highlights the rest of the tank has
                float metal = 0.55f;
                float gloss = 0.50f;
                try
                {
                    if (ArenaMod.aps_metallic != null)
                        metal = ArenaMod.aps_metallic.Value;
                    if (ArenaMod.aps_gloss != null)
                        gloss = ArenaMod.aps_gloss.Value;
                }
                catch
                {
                }

                if (solid.HasProperty("_Metallic"))
                    solid.SetFloat("_Metallic", metal);
                if (solid.HasProperty("_Glossiness"))
                    solid.SetFloat("_Glossiness", gloss);
                if (solid.HasProperty("_Smoothness"))
                    solid.SetFloat("_Smoothness", gloss);
                if (solid.HasProperty("_SpecularHighlights"))
                    solid.SetFloat("_SpecularHighlights", 1f);
                if (solid.HasProperty("_GlossyReflections"))
                    solid.SetFloat("_GlossyReflections", 1f);
                if (solid.HasProperty("_SpecColor"))
                    solid.SetColor("_SpecColor", new Color(0.45f, 0.45f, 0.42f));
                solid.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                solid.DisableKeyword("_GLOSSYREFLECTIONS_OFF");
                solid.EnableKeyword("_METALLICGLOSSMAP");
            }

            // the interceptor blocks get their own darker grey so they read as separate
            // hardware instead of blending into the kit's flat green
            var missile_mat = new Material(shader);
            missile_mat.name = "T72B3A interceptor";
            foreach (var prop in new[]
            {
                "_Color",
                "_BaseColor",
                "_TintColor"
            }

            )
                if (missile_mat.HasProperty(prop))
                    missile_mat.SetColor(prop, new Color(0.52f, 0.47f, 0.38f));
            foreach (var tex in new[]
            {
                "_MainTex",
                "_BaseMap",
                "_BumpMap",
                "_MetallicGlossMap",
                "_GlossMap",
                "_SpecGlossMap",
                "_DetailMask",
                "_OcclusionMap"
            }

            )
                if (missile_mat.HasProperty(tex))
                    missile_mat.SetTexture(tex, null);
            if (missile_mat.HasProperty("_Metallic"))
                missile_mat.SetFloat("_Metallic", 0.35f);
            if (missile_mat.HasProperty("_Glossiness"))
                missile_mat.SetFloat("_Glossiness", 0.25f);
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                bool is_missile = false;
                for (var t = r.transform; t != null && t != instance.transform; t = t.parent)
                    if (t.name.StartsWith("MISSILE_"))
                    {
                        is_missile = true;
                        break;
                    }

                var mat = is_missile ? missile_mat : solid;
                // multi-material meshes keep their other slots unless every one is replaced
                var slots = r.sharedMaterials;
                if (slots == null || slots.Length == 0)
                {
                    r.sharedMaterial = mat;
                    continue;
                }

                for (int i = 0; i < slots.Length; i++)
                    slots[i] = mat;
                r.sharedMaterials = slots;
            }

            MelonLogger.Msg("T-72B3A: matte material " + shader.name);
        }

        /// <summary>
        /// Collects what each interception should blank out. The interceptor blocks that
        /// sit in the cells come first; the old tube meshes are only a fallback for
        /// bundles that were built without them.
        /// </summary>
        private void CollectCells()
        {
            cells.Clear();
            missile_roots.Clear();
            if (instance == null)
                return;
            // one entry per interceptor block object, not per mesh: a block is a small
            // hierarchy and moving its renderers individually tears it apart
            foreach (var tr in instance.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null)
                    continue;
                if (!tr.name.StartsWith("MISSILE_", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (tr.parent != null && tr.parent.name.StartsWith("MISSILE_", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                missile_roots.Add(tr);
            }

            foreach (var r in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null)
                    continue;
                if (r.name.StartsWith("MISSILE_", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (UnderLaunchers(r.transform))
                    cells.Add(r);
            }

            cells.Sort((a, b) => string.CompareOrdinal(a.transform.name, b.transform.name));
            missile_roots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            missile_base = new float[missile_roots.Count];
            for (int i = 0; i < adj_quat.Length; i++)
                adj_quat[i] = Quaternion.identity;
            for (int i = 0; i < missile_roots.Count; i++)
            {
                missile_base[i] = 1f;
                var mf = missile_roots[i].GetComponentInChildren<MeshFilter>(true);
                if (mf == null || mf.sharedMesh == null)
                    continue;
                Vector3 bs = mf.sharedMesh.bounds.size;
                missile_base[i] = Mathf.Max(bs.x, Mathf.Max(bs.y, bs.z));
                if (missile_base[i] < 0.0000001f)
                    missile_base[i] = 1f;
            }

            MelonLogger.Msg("T-72B3A: interceptor blocks = " + missile_roots.Count + ", other launcher meshes = " + cells.Count);
            if (ArenaMod.show_missiles != null && !ArenaMod.show_missiles.Value)
            {
                foreach (var m in missile_roots)
                    if (m != null)
                        m.gameObject.SetActive(false);
                MelonLogger.Msg("T-72B3A: interceptor models hidden (placement not finalised)");
                return;
            }

            // the interceptors are modelled in place inside the APS frame: their transforms
            // are never touched, so they always follow the kit exactly as authored.
            MelonLogger.Msg("T-72B3A: interceptors follow the APS frame, no repositioning");
            // Each tube is assigned to one of four sectors of the turret: front-left,
            // front-right, rear-left, rear-right. A threat is handled by the tubes of the
            // sector it comes from, which is how the launcher is laid out in the model.
            facing_local = new Vector3[missile_roots.Count];
            spent = new bool[missile_roots.Count];
            sector = new int[missile_roots.Count];
            Transform fwd = turret_tr != null ? turret_tr : (instance != null ? instance.transform : transform);
            // classify against the chassis, which is what the player sees as front/back,
            // instead of the turret node whose local axes can be rotated on some models
            Transform chassis = vic != null ? vic.transform : fwd;
            Vector3 centreW = instance != null ? instance.transform.position : transform.position;
            for (int i = 0; i < missile_roots.Count; i++)
            {
                Vector3 w = Vector3.zero;
                if (missile_roots[i] != null)
                {
                    Vector3 c = Vector3.zero;
                    int n = 0;
                    foreach (var t in missile_roots[i].GetComponentsInChildren<Transform>(true))
                    {
                        c += t.position;
                        n++;
                    }

                    if (n > 0)
                        c /= n;
                    w = c - instance.transform.position;
                }

                if (w.sqrMagnitude < 0.0001f)
                    w = Vector3.right;
                facing_local[i] = instance.transform.InverseTransformDirection(w.normalized);
                Vector3 tubePos = centreW;
                if (missile_roots[i] != null)
                {
                    var rend = missile_roots[i].GetComponentInChildren<Renderer>(true);
                    tubePos = rend != null ? rend.bounds.center : missile_roots[i].transform.position;
                }

                Vector3 toTube = tubePos - centreW;
                toTube.y = 0f;
                // hard-coded layout confirmed by the player against the numbered diagram:
                // 0/1 rear-right, 2/3/4 front-right, 5 rear-right,
                // 6/7/8 rear-left, 9/10/11 front-left
                if (i < SectorByModelIndex.Length && missile_roots.Count == SectorByModelIndex.Length)
                {
                    sector[i] = SectorByModelIndex[i];
                    continue;
                }

                bool front, right;
                if (toTube.sqrMagnitude < 0.0001f)
                {
                    front = true;
                    right = true;
                }
                else
                {
                    front = Vector3.Dot(chassis.forward, toTube) * SignFront() >= 0f;
                    right = Vector3.Dot(chassis.right, toTube) * SignRight() >= 0f;
                }

                sector[i] = (front ? 0 : 2) + (right ? 1 : 0); // 0 FL, 1 FR, 2 RL, 3 RR
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder("T72B3A tube sectors:");
            for (int i = 0; i < sector.Length; i++)
                sb.Append(" ").Append(i).Append("=").Append(SectorName(sector[i]));
            MelonLogger.Msg(sb.ToString());
            // bearing of every tube relative to the chassis: 0 = straight ahead,
            // +90 = right side, +/-180 = straight behind
            var bearings = new System.Text.StringBuilder("T72B3A tube bearings (0=front, +right):");
            for (int i = 0; i < missile_roots.Count; i++)
            {
                var m = missile_roots[i];
                if (m == null)
                {
                    bearings.Append(" ").Append(i).Append("=?");
                    continue;
                }

                var rend = m.GetComponentInChildren<Renderer>(true);
                Vector3 w = rend != null ? rend.bounds.center : m.transform.position;
                Vector3 v = w - centreW;
                v.y = 0f;
                if (v.sqrMagnitude < 1e-6f)
                {
                    bearings.Append(" ").Append(i).Append("=0");
                    continue;
                }

                float fComp = Vector3.Dot(chassis.forward, v);
                float rComp = Vector3.Dot(chassis.right, v);
                float ang = Mathf.Atan2(rComp, fComp) * Mathf.Rad2Deg;
                bearings.Append(" ").Append(i).Append("=").Append(ang.ToString("0"));
            }

            MelonLogger.Msg(bearings.ToString());
        }

        private static readonly int[] SectorByModelIndex =
        {
            3,
            3, // 0,1  rear-right group
            1,
            1,
            1, // 2,3,4 front-right group
            3, // 5    rear-right group
            2,
            2,
            2, // 6,7,8
            0,
            0,
            0 // 9,10,11
        };
        /// <summary>
        /// Returns the group whose tubes, on average, point closest to the threat bearing.
        /// Derived from the model positions, so it cannot drift from what the player sees.
        /// </summary>
        private int GroupWithBestBearing(Vector3 threatFlat)
        {
            if (sector == null || sector.Length == 0)
                return 0;
            var sums = new Vector3[4];
            var counts = new int[4];
            Vector3 centreW = instance != null ? instance.transform.position : transform.position;
            for (int i = 0; i < missile_roots.Count && i < sector.Length; i++)
            {
                var m = missile_roots[i];
                if (m == null)
                    continue;
                var rend = m.GetComponentInChildren<Renderer>(true);
                Vector3 w = rend != null ? rend.bounds.center : m.transform.position;
                Vector3 v = w - centreW;
                v.y = 0f;
                if (v.sqrMagnitude < 1e-6f)
                    continue;
                v.Normalize();
                int s = Mathf.Clamp(sector[i], 0, 3);
                sums[s] += v;
                counts[s]++;
            }

            int bestGroup = 0;
            float bestDot = -2f;
            for (int s = 0; s < 4; s++)
            {
                if (counts[s] == 0)
                    continue;
                Vector3 avg = sums[s] / counts[s];
                if (avg.sqrMagnitude < 1e-6f)
                    continue;
                float d = Vector3.Dot(avg.normalized, threatFlat);
                if (d > bestDot)
                {
                    bestDot = d;
                    bestGroup = s;
                }
            }

            return bestGroup;
        }

        private static float SignFront()
        {
            try
            {
                return ArenaMod.sector_front_sign != null ? (ArenaMod.sector_front_sign.Value >= 0f ? 1f : -1f) : -1f;
            }
            catch
            {
                return -1f;
            }
        }

        private static float SignRight()
        {
            try
            {
                return ArenaMod.sector_right_sign != null ? (ArenaMod.sector_right_sign.Value >= 0f ? 1f : -1f) : 1f;
            }
            catch
            {
                return 1f;
            }
        }

        private static string SectorName(int s)
        {
            switch (s)
            {
                case 0:
                    return "FL";
                case 1:
                    return "FR";
                case 2:
                    return "RL";
                default:
                    return "RR";
            }
        }

        /// <summary>
        /// Casts a fan of rays from every interceptor through the launcher mesh and keeps the
        /// direction with the shortest exit distance: that is the cell's own opening.
        /// </summary>
        private void RefineFacingFromGeometry()
        {
            if (instance == null || missile_roots.Count == 0)
                return;
            var mf = instance.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null)
                return;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = false;
            Physics.SyncTransforms();
            int refined = 0;
            var dirs = new List<Vector3>();
            for (int a = 0; a < 12; a++)
            {
                float yaw = a * 30f * Mathf.Deg2Rad;
                for (int e = -2; e <= 2; e++)
                {
                    float pitch = e * 22f * Mathf.Deg2Rad;
                    dirs.Add(new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)));
                }
            }

            for (int i = 0; i < missile_roots.Count; i++)
            {
                var root = missile_roots[i];
                if (root == null)
                    continue;
                Vector3 origin = root.transform.position;
                float bestDist = float.MaxValue;
                Vector3 bestDir = Vector3.zero;
                foreach (var dWorld in dirs)
                {
                    Vector3 d = instance.transform.TransformDirection(dWorld);
                    RaycastHit hit;
                    if (!Physics.Raycast(origin, d, out hit, 1.2f))
                        continue;
                    if (hit.distance < bestDist)
                    {
                        bestDist = hit.distance;
                        bestDir = d;
                    }
                }

                if (bestDir.sqrMagnitude > 0.0001f)
                {
                    facing_local[i] = instance.transform.InverseTransformDirection(bestDir.normalized);
                    refined++;
                }
            }

            Destroy(mc);
            MelonLogger.Msg("T-72B3A: tube bearings refined from geometry for " + refined + " interceptors");
        }

        /// <summary>
        /// Finds the 12 recesses of the launcher arms by raycasting down onto the kit in the
        /// game's world space (no prefab-local maths involved) and drops one block into each.
        /// </summary>
        private void SnapMissilesToRecesses()
        {
            if (instance == null || missile_roots.Count == 0)
                return;
            // the kit mesh itself: GetComponentInChildren would happily return a missile block
            Transform kitT = instance.transform.Find("APS_KIT");
            if (kitT == null)
            {
                foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                    if (t.name == "APS_KIT")
                    {
                        kitT = t;
                        break;
                    }
            }

            if (kitT == null)
            {
                MelonLogger.Warning("T-72B3A: APS_KIT node not found, snap skipped");
                ApplyMissileLayout();
                return;
            }

            var mf = kitT.GetComponent<MeshFilter>();
            var rend = kitT.GetComponent<Renderer>();
            if (mf == null || rend == null)
            {
                MelonLogger.Warning("T-72B3A: APS_KIT has no mesh renderer, snap skipped");
                ApplyMissileLayout();
                return;
            }

            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            Bounds b = rend.bounds;
            const float step = 0.008f;
            var heights = new Dictionary<long, float>();
            int ixMax = Mathf.CeilToInt((b.max.x - b.min.x) / step);
            int izMax = Mathf.CeilToInt((b.max.z - b.min.z) / step);
            float top = b.max.y + 0.5f;
            for (int ix = 0; ix <= ixMax; ix++)
            {
                for (int iz = 0; iz <= izMax; iz++)
                {
                    var o = new Vector3(b.min.x + ix * step, top, b.min.z + iz * step);
                    RaycastHit hit;
                    if (Physics.Raycast(o, Vector3.down, out hit, b.size.y + 1f))
                        heights[Key(ix, iz)] = hit.point.y;
                }
            }

            Object.Destroy(mc);
            if (heights.Count == 0)
            {
                MelonLogger.Warning("T-72B3A: snap found no surface under the kit");
                ApplyMissileLayout();
                return;
            }

            // plate = the most common height (2 cm buckets)
            var hist = new Dictionary<int, int>();
            foreach (var v in heights.Values)
            {
                int k = Mathf.RoundToInt(v * 50f);
                int c;
                hist.TryGetValue(k, out c);
                hist[k] = c + 1;
            }

            int bestK = 0, bestC = -1;
            foreach (var kv in hist)
                if (kv.Value > bestC)
                {
                    bestC = kv.Value;
                    bestK = kv.Key;
                }

            float plate = bestK / 50f;
            var recess = new HashSet<long>();
            foreach (var kv in heights)
            {
                float d = plate - kv.Value;
                if (d >= 0.008f && d <= 0.20f)
                    recess.Add(kv.Key);
            }

            MelonLogger.Msg("T-72B3A: snap plate=" + plate.ToString("0.###") + " samples=" + heights.Count + " recessPts=" + recess.Count);
            // depth histogram, to see how the surface is distributed
            var depths = new Dictionary<int, int>();
            foreach (var v in heights.Values)
            {
                int k = Mathf.RoundToInt((plate - v) * 100f);
                int c;
                depths.TryGetValue(k, out c);
                depths[k] = c + 1;
            }

            var topBuckets = new List<KeyValuePair<int, int>>(depths);
            topBuckets.Sort((a, b2) => b2.Value.CompareTo(a.Value));
            string hist_txt = "";
            for (int i = 0; i < Mathf.Min(6, topBuckets.Count); i++)
                hist_txt += topBuckets[i].Key + "cm:" + topBuckets[i].Value + " ";
            MelonLogger.Msg("T-72B3A: snap depth histogram " + hist_txt);
            var clusters = new List<List<long>>();
            var seen = new HashSet<long>();
            foreach (var start in recess)
            {
                if (seen.Contains(start))
                    continue;
                var stack = new Stack<long>();
                var comp = new List<long>();
                stack.Push(start);
                seen.Add(start);
                while (stack.Count > 0)
                {
                    long cur = stack.Pop();
                    comp.Add(cur);
                    int cx = (int)(cur >> 32);
                    int cz = (int)(cur & 0xffffffff);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            long n = Key(cx + dx, cz + dz);
                            if (recess.Contains(n) && !seen.Contains(n))
                            {
                                seen.Add(n);
                                stack.Push(n);
                            }
                        }
                }

                if (comp.Count >= 8)
                    clusters.Add(comp);
            }

            var slots = new List<Vector3>();
            int logged = 0;
            foreach (var comp in clusters)
            {
                float sx = 0, sy = 0, sz = 0;
                foreach (long k in comp)
                {
                    int ix = (int)(k >> 32);
                    int iz = (int)(k & 0xffffffff);
                    sx += b.min.x + ix * step;
                    sz += b.min.z + iz * step;
                    sy += heights[k];
                }

                Vector3 world = new Vector3(sx / comp.Count, sy / comp.Count, sz / comp.Count);
                Vector3 local = instance.transform.InverseTransformPoint(world);
                if (logged < 20)
                {
                    MelonLogger.Msg("T-72B3A: snap cluster pts=" + comp.Count + " local=" + local.ToString("0.##"));
                    logged++;
                }

                if (Mathf.Abs(local.x) < 0.30f)
                    continue; // launcher arms only
                slots.Add(local);
            }

            MelonLogger.Msg("T-72B3A: snap clusters=" + clusters.Count + " arm slots=" + slots.Count);
            slots.Sort((a, b2) => (Mathf.Abs(a.x) - Mathf.Abs(b2.x)) != 0f ? (a.x < 0 ? -1 : 1) : a.y.CompareTo(b2.y));
            float halfHeight = 0.1f;
            var r0 = missile_roots[0].GetComponentInChildren<Renderer>();
            if (r0 != null)
                halfHeight = r0.bounds.extents.y;
            // --- bounding-box normalised placement ------------------------------
            // The kit mesh and the source model share the same shape, so mapping the model
            // coordinates proportionally into the mesh's world bounds works no matter what
            // scale or rotation the prefab ended up with.
            {
                Bounds kb = rend.bounds;
                int placed = 0;
                for (int i = 0; i < missile_roots.Count && i < ModelSlots.Length; i++)
                {
                    var root = missile_roots[i];
                    if (root == null)
                        continue;
                    Vector3 n = ModelSlots[i]; // 0..1 fractions of the model bounding box
                    root.position = new Vector3(kb.min.x + n.x * kb.size.x, kb.min.y + n.y * kb.size.y, kb.min.z + n.z * kb.size.z);
                    placed++;
                }

                MelonLogger.Msg("T-72B3A: bbox placement for " + placed + " blocks, kit size " + kb.size);
                SnapDone = false;
                return;
            }
        }

        private static long Key(int x, int z)
        {
            return ((long)x << 32) | (uint)z;
        }

        /// <summary>
        /// Slot centres as 0..1 fractions of the kit model's bounding box, ordered like the
        /// block names: L_0..L_5 then R_0..R_5. Width from the model's x, height from z,
        /// length from y.
        /// </summary>
        private static readonly Vector3[] ModelSlots =
        {
            new Vector3(0.117f, 0.456f, 0.598f),
            new Vector3(0.149f, 0.456f, 0.574f),
            new Vector3(0.122f, 0.456f, 0.498f),
            new Vector3(0.099f, 0.456f, 0.439f),
            new Vector3(0.072f, 0.456f, 0.408f),
            new Vector3(0.057f, 0.456f, 0.352f),
            new Vector3(0.825f, 0.456f, 0.558f),
            new Vector3(0.760f, 0.456f, 0.617f),
            new Vector3(0.862f, 0.456f, 0.586f),
            new Vector3(0.860f, 0.456f, 0.480f),
            new Vector3(0.892f, 0.456f, 0.432f),
            new Vector3(0.920f, 0.456f, 0.398f),
        };
        /// <summary>
        /// Places the 12 interceptor blocks from the base layout plus each block's own
        /// offset, in kit local space. Everything is tuned in game with Alt + numpad and
        /// then frozen as defaults.
        /// </summary>
        public void ApplyMissileLayout()
        {
            if (instance == null || missile_roots.Count == 0)
                return;
            if (ArenaMod.missile_size == null)
                return;
            var origin = new Vector3(ArenaMod.missile_x.Value, ArenaMod.missile_y.Value, ArenaMod.missile_z.Value);
            var step = new Vector3(ArenaMod.missile_sx.Value, ArenaMod.missile_sy.Value, ArenaMod.missile_sz.Value);
            float size = Mathf.Max(0.02f, ArenaMod.missile_size.Value);
            var base_rot = new Vector3(ArenaMod.missile_rx.Value, ArenaMod.missile_ry.Value, ArenaMod.missile_rz.Value);
            for (int i = 0; i < missile_roots.Count; i++)
            {
                var root = missile_roots[i];
                if (root == null)
                    continue;
                int index = i % 6;
                Vector3 p;
                if (SnapDone && i < MissileSnap.Length)
                {
                    p = MissileSnap[i];
                }
                else
                {
                    p = origin + step * index;
                    if (root.name.ToUpperInvariant().Contains("_L"))
                        p.x = -p.x;
                }

                p += adj_pos[i];
                float scale = size / (i < missile_base.Length ? missile_base[i] : 1f);
                root.localPosition = p;
                root.localRotation = Quaternion.Euler(base_rot) * adj_quat[i];
                root.localScale = Vector3.one * scale;
            }
        }

        private static bool UnderLaunchers(Transform t)
        {
            for (int i = 0; i < 8 && t != null; i++, t = t.parent)
                if (t.name == "LAUNCHERS")
                    return true;
            return false;
        }

        /// <summary>
        /// A trigger sphere around the vehicle. It is what makes the APS react at
        /// standoff: rounds hit it before the armour, and the penCheck patch turns that
        /// hit into an interception. Triggers never push the tank, which is why the
        /// earlier solid colliders were removed.
        /// </summary>
        private void BuildRadarVolume()
        {
            if (radar_volume != null)
                return;
            radar_volume = new GameObject("APS RADAR VOLUME");
            radar_volume.transform.SetParent(vic.transform, false);
            float s = Mathf.Abs(vic.transform.lossyScale.x);
            if (s < 0.0001f)
                s = 1f;
            radar_volume.transform.localScale = Vector3.one / s;
            Vector3 centre = turretRenderer != null ? turretRenderer.bounds.center : vic.transform.position;
            radar_volume.transform.position = centre;
            var sphere = radar_volume.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = Mathf.Max(0.5f, ArenaMod.intercept_radius.Value);
            radar_volume.layer = 8;
            try
            {
                radar_volume.tag = "Penetrable";
            }
            catch
            {
            }

            var vol = radar_volume.AddComponent<ArenaApsVolume>();
            vol.system = this;
            MelonLogger.Msg("T-72B3A: radar volume radius " + sphere.radius + " at " + centre);
        }

        /// <summary>
        /// The game still stamps its bullet-hole decal at the point the round was stopped,
        /// leaving a floating impact mark in mid air. Sweep those away a couple of frames
        /// after the interception, but never touch anything that belongs to a vehicle.
        /// </summary>
        public void CleanUpDecals(Vector3 point)
        {
            StartCoroutine(CleanDecalsRoutine(point));
        }

        private System.Collections.IEnumerator CleanDecalsRoutine(Vector3 point)
        {
            // snapshot what already exists around the impact before the game spawns its
            // effects, so only the leftovers created by this hit can be removed
            var before = new HashSet<int>();
            var snapshot = new HashSet<int>();
            Renderer[] all;
            try
            {
                all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            }
            catch
            {
                yield break;
            }

            foreach (var r in all)
            {
                if (r == null)
                    continue;
                if ((r.transform.position - point).sqrMagnitude > 225f)
                    continue;
                before.Add(r.GetInstanceID());
                snapshot.Add(r.GetInstanceID());
            }

            before_snapshot.Clear();
            foreach (var id in snapshot)
                before_snapshot.Add(id);
            // let the game spawn its explosion + decal, then sweep the leftovers twice so
            // nothing keeps floating where the round died
            yield return new WaitForSeconds(1.1f);
            int removed = Sweep(point);
            yield return new WaitForSeconds(2.0f);
            removed += Sweep(point);
            if (removed > 0)
                MelonLogger.Msg("T-72B3A: cleared " + removed + " leftovers from the interception");
        }

        private int Sweep(Vector3 point)
        {
            int removed = 0;
            Renderer[] all;
            try
            {
                all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            }
            catch
            {
                return 0;
            }

            foreach (var r in all)
            {
                if (r == null)
                    continue;
                if (before_snapshot.Contains(r.GetInstanceID()))
                    continue;
                if ((r.transform.position - point).sqrMagnitude > 225f)
                    continue; // within 15 m
                if (r.GetComponentInParent<Vehicle>() != null)
                    continue; // never the tank
                // never touch our own launcher or its interceptors, and never anything the
                // Arena kit owns: the kit can be parented to a follow-proxy that has no
                // Vehicle component above it
                if (instance != null && r.transform.IsChildOf(instance.transform))
                    continue;
                if (r.gameObject.name.StartsWith("MISSILE_"))
                    continue;
                if (r.gameObject.name.StartsWith("Arena"))
                    continue;
                Destroy(r.gameObject);
                removed++;
            }

            return removed;
        }

        /// <summary>Kept for compatibility; the interceptor plays no custom effect.</summary>
        public void PlayInterceptFx(Vector3 point)
        {
        }

        /// <summary>Called from the penCheck prefix once a round has been assigned to us.</summary>
        public void OnIntercept(Vector3 point)
        {
            string gone = "no visual";
            int idx = last_hit;
            if (idx >= 0 && idx < missile_roots.Count && missile_roots[idx] != null)
            {
                var missile = missile_roots[idx];
                missile.gameObject.SetActive(false); // this cell is now empty
                gone = missile.name;
            }
            else if (cell_index < cells.Count)
            {
                var cell = cells[cell_index++];
                if (cell != null)
                {
                    cell.enabled = false;
                    gone = cell.name;
                }
            }

            MelonLogger.Msg("T-72B3A: intercepted at " + point + ", removed " + gone + ", cells left " + remaining);
        }

        private void ApplyWorldPlacement(Transform parent)
        {
            if (turretRenderer == null)
                return;
            float parentScale = Mathf.Abs(parent.lossyScale.x);
            if (parentScale < 0.0001f)
                parentScale = 1f;
            Bounds tb = turretRenderer.bounds;
            instance.transform.localScale = Vector3.one * (ArenaMod.scale.Value / parentScale);
            instance.transform.position = tb.center;
            instance.transform.rotation = turretRenderer.transform.rotation * prefab_local_rot;
            AttachApsArmour(instance);
        }

        private static void AttachApsArmour(GameObject apsRoot)
        {
            if (apsRoot == null)
            {
                MelonLoader.MelonLogger.Msg("[APS] root null");
                return;
            }

            int made = 0, scanned = 0, kit = 0;
            // (old counter removed)
            foreach (var mf in apsRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                scanned++;
                string n = mf.gameObject.name.ToLowerInvariant();
                if (!n.Contains("aps_kit"))
                    continue; // launcher body only; missiles are separate objects
                kit++;
                if (mf.GetComponent<MeshCollider>() != null)
                    continue;
                mf.gameObject.layer = 8;
                mf.gameObject.tag = "Penetrable";
                var rb = mf.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                mc.isTrigger = false; // rounds ignore triggers
                var ua = mf.gameObject.AddComponent<GHPC.UniformArmor>();
                ua.PrimarySabotRha = 10f;
                ua.PrimaryHeatRha = 12f;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                var fi = typeof(GHPC.UniformArmor).GetField("_name", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (fi != null)
                    fi.SetValue(ua, "Arena APS launcher");
                if (mf.gameObject.GetComponent<B3AArmourMarker>() == null)
                    mf.gameObject.AddComponent<B3AArmourMarker>();
                made++;
            }

            // log the scan even when nothing matched: "no line at all" was indistinguishable from "code never ran"
            MelonLoader.MelonLogger.Msg("[APS] scanned=" + scanned + " kit=" + kit + " attached=" + made);
        }

        /// <summary>
        /// Alt + numpad moves the interceptor group so it can be seated in the cells in a
        /// single session; the values are logged and then frozen as defaults.
        /// </summary>
        private void TuneMissiles()
        {
            // prefab mode means the Unity-authored transforms win; nothing to tune
            if (ArenaMod.missile_from_prefab != null && ArenaMod.missile_from_prefab.Value)
                return;
            float s = 0.01f * (Input.GetKey(KeyCode.LeftShift) ? 5f : 1f);
            float deg = 1f * (Input.GetKey(KeyCode.LeftShift) ? 5f : 1f);
            bool changed = false;
            bool switch_only = false;
            // cycle through the 12 blocks
            if (Input.GetKeyDown(KeyCode.LeftBracket))
            {
                selected_missile = (selected_missile + missile_roots.Count - 1) % Mathf.Max(1, missile_roots.Count);
                switch_only = true;
            }

            if (Input.GetKeyDown(KeyCode.RightBracket))
            {
                selected_missile = (selected_missile + 1) % Mathf.Max(1, missile_roots.Count);
                switch_only = true;
            }

            if (selected_missile >= adj_pos.Length)
                selected_missile = 0;
            if (Input.GetKeyDown(KeyCode.Keypad8))
            {
                adj_pos[selected_missile].y += s;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad2))
            {
                adj_pos[selected_missile].y -= s;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad4))
            {
                adj_pos[selected_missile].x -= s;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad6))
            {
                adj_pos[selected_missile].x += s;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad7))
            {
                adj_pos[selected_missile].z += s;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad9))
            {
                adj_pos[selected_missile].z -= s;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.KeypadDivide))
            {
                adj_quat[selected_missile] *= Quaternion.Euler(-deg, 0, 0);
                adj_rot[selected_missile].x -= deg;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.KeypadDivide))
            {
                adj_quat[selected_missile] *= Quaternion.Euler(deg, 0, 0);
                adj_rot[selected_missile].x += deg;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad1))
            {
                adj_quat[selected_missile] *= Quaternion.Euler(0, -deg, 0);
                adj_rot[selected_missile].y -= deg;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad3))
            {
                adj_quat[selected_missile] *= Quaternion.Euler(0, deg, 0);
                adj_rot[selected_missile].y += deg;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad0))
            {
                adj_quat[selected_missile] *= Quaternion.Euler(0, 0, -deg);
                adj_rot[selected_missile].z -= deg;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.KeypadPeriod))
            {
                adj_quat[selected_missile] *= Quaternion.Euler(0, 0, deg);
                adj_rot[selected_missile].z += deg;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.KeypadPlus))
            {
                ArenaMod.missile_size.Value += s * 2f;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.KeypadMinus))
            {
                ArenaMod.missile_size.Value -= s * 2f;
                changed = true;
            }

            if (!changed && !switch_only)
                return;
            ApplyMissileLayout();
            MelonLogger.Msg("T72B3A missile selected #" + selected_missile + " " + (missile_roots.Count > selected_missile ? missile_roots[selected_missile].name : "?") + " adjPos=" + adj_pos[selected_missile] + " adjRot=" + adj_rot[selected_missile] + " size=" + ArenaMod.missile_size.Value.ToString("0.###"));
        }

        /// <summary>
        /// Slides the turret smoke launchers (and their emission anchors) outboard so the
        /// tubes no longer poke through the APS frame.
        /// </summary>
        private void OffsetSmokeRack(Transform turret)
        {
            if (turret == null || ArenaMod.smoke_rack == null)
                return;
            float d = ArenaMod.smoke_rack.Value;
            if (Mathf.Abs(d) < 0.0005f)
                return;
            int moved = 0;
            foreach (var t in turret.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (t.name != "smoke rack" && t.name != "Smoke Transforms")
                    continue;
                Vector3 local = turret.InverseTransformPoint(t.position);
                Vector3 outwards = turret.TransformDirection(new Vector3(Mathf.Sign(local.x), 0f, 0f));
                t.position += outwards * d;
                moved++;
            }

            if (moved > 0)
                MelonLogger.Msg("T-72B3A: smoke rack moved outboard by " + d.ToString("0.###") + " m (" + moved + " groups)");
        }

        /// <summary>Pure local adjustment: the parent hierarchy carries all motion.</summary>
        private void ApplyLayout()
        {
            if (instance == null)
                return;
            // the replacement turret is placed by its own mapping code; the old APS frame
            // layout must never touch it, or it gets re-scaled to the old kit proportions
            if (ArenaMod.replace_turret != null && ArenaMod.replace_turret.Value)
                return;
            instance.transform.localPosition = base_local_pos + new Vector3(ArenaMod.off_x.Value, ArenaMod.off_y.Value, ArenaMod.off_z.Value);
            instance.transform.localRotation = base_local_rot * Quaternion.Euler(ArenaMod.rot_x.Value, ArenaMod.rot_y.Value, ArenaMod.rot_z.Value);
            instance.transform.localScale = base_local_scale * ArenaMod.scale.Value;
        }

        private static string LayoutString()
        {
            return string.Format("[scale {0:0.###} pos ({1:0.###}, {2:0.###}, {3:0.###}) rot ({4:0.###}, {5:0.###}, {6:0.###})]", ArenaMod.scale.Value, ArenaMod.off_x.Value, ArenaMod.off_y.Value, ArenaMod.off_z.Value, ArenaMod.rot_x.Value, ArenaMod.rot_y.Value, ArenaMod.rot_z.Value);
        }

        private bool ubh_done;
        private int diag_step;
        private readonly float[] diag_at = new float[]
        {
            6f,
            25f,
            70f
        };
        private bool ubh_verbose_done;
        private void Update()
        {
            // Temporary instrumentation: print the replacement turret size once a second for the
            // first ten seconds, so a later resize can be traced to whatever code causes it.
            if (instance != null && Time.time - mount_time < 10f && Time.frameCount % 60 == 0)
            {
                MelonLogger.Msg("T-72B3A: track t=" + (Time.time - mount_time).ToString("0.0") + "s size=" + RendererBounds(instance).size.ToString("0.00") + " lossy=" + instance.transform.lossyScale.ToString("0.000") + " local=" + instance.transform.localScale.ToString("0.000"));
            }

            // legacy assembles the T-72B3 conversion on a state event whose order relative
            // to this component is not guaranteed, so keep looking for the turret half
            // of the UBH kit for a while instead of guessing a single moment.
            if (!ubh_done && Time.time - mount_time > 2f && Time.time >= next_ubh_check)
            {
                next_ubh_check = Time.time + 2f;
                bool verbose = !ubh_verbose_done;
                ubh_verbose_done = true;
                bool saw;
                int removed = ArenaMod.TryStripTurretUbh(vic, "poll", verbose, out saw);
                if (removed > 0)
                {
                    ubh_done = true;
                    ArenaMod.DumpVehicle(vic, "T72B3A_after_poll.txt");
                }
                else if (saw)
                {
                    ubh_done = true;
                    MelonLogger.Msg("T-72B3A: turret UBH node present but nothing matched inside it");
                    ArenaMod.DumpVehicle(vic, "T72B3A_after_poll.txt");
                }
                else if (Time.time - mount_time > 90f)
                {
                    ubh_done = true;
                    MelonLogger.Msg("T-72B3A: no turret UBH node after 90 s, giving up");
                }
            }

            if (diag_step < 3 && Time.time - mount_time > diag_at[diag_step])
            {
                diag_step++;
                ArenaMod.DumpVehicle(vic, "T72B3A_diag" + (diag_step == 1 ? "6" : diag_step == 2 ? "25" : "70") + ".txt");
            }

            if (instance == null)
                return;
            // legacy attaches its UBH kit a moment after the conversion, so keep checking for a
            // while and hide the turret rear halves as soon as they show up
            if (Time.time < next_ubh_check)
                return;
            next_ubh_check = Time.time + 1.5f;
            if (Time.time - mount_time < 45f)
                StripTurretRearUbh(turret_tr);
        }

        /// <summary>Writes the vehicle hierarchy to Mods\T72B3A_hierarchy.txt for offline inspection.</summary>
        private void DumpHierarchy(Transform turret, Transform follow)
        {
            try
            {
                var lines = new System.Collections.Generic.List<string>();
                lines.Add("=== vehicle " + vic.UniqueName + " ===");
                foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                {
                    var path = new System.Collections.Generic.List<string>();
                    for (var c = t; c != null; c = c.parent)
                        path.Insert(0, c.name);
                    lines.Add((t.gameObject.activeSelf ? "+ " : "- ") + string.Join("/", path));
                }

                if (follow != null)
                {
                    lines.Add("=== follow " + follow.name + " ===");
                    foreach (var t in follow.GetComponentsInChildren<Transform>(true))
                    {
                        var path = new System.Collections.Generic.List<string>();
                        for (var c = t; c != null; c = c.parent)
                            path.Insert(0, c.name);
                        lines.Add((t.gameObject.activeSelf ? "+ " : "- ") + string.Join("/", path));
                    }
                }

                System.IO.File.WriteAllLines(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "T72B3A_hierarchy.txt"), lines);
                MelonLogger.Msg("T-72B3A: hierarchy dumped (" + lines.Count + " entries)");
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: dump failed " + e.Message);
            }
        }

        private static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return true;
        }

        private static Renderer FindTurretRenderer(Transform turret)
        {
            Renderer named = null, largest = null;
            float namedVol = 0f, largestVol = 0f;
            foreach (var r in turret.GetComponentsInChildren<Renderer>(true))
            {
                Vector3 s = r.bounds.size;
                float vol = s.x * s.y * s.z;
                if (r.gameObject.name.ToLowerInvariant().Contains("turret") && vol > namedVol)
                {
                    named = r;
                    namedVol = vol;
                }

                if (vol > largestVol)
                {
                    largest = r;
                    largestVol = vol;
                }
            }

            return namedVol > 0f ? named : largest;
        }

        /// <summary>
        /// Picks the interceptor that owns the quadrant the round comes from: front-left,
        /// front-right, rear-left or rear-right. Inside that quadrant the tube whose bearing
        /// is closest to the threat is used, so the visible launch always points at it.
        /// Only the selected tube is spent.
        /// </summary>
        public bool TryConsumeDirectional(Vector3 worldPoint, float speed)
        {
            if (remaining <= 0 || instance == null)
                return false;
            Transform fwd = turret_tr != null ? turret_tr : instance.transform;
            // classify the threat with the same chassis frame the tubes were classified in
            Transform chassis = vic != null ? vic.transform : fwd;
            Vector3 centreW = instance.transform.position;
            Vector3 toThreat = worldPoint - centreW;
            toThreat.y = 0f;
            // The quadrant of the threat is decided by the groups themselves: each group's
            // average tube direction stands for that quadrant, so the mapping always follows
            // the model (0/1/5 rear-right, 2/3/4 front-right, 6/7/8 rear-left, 9/10/11 front-left).
            Vector3 dir = (worldPoint - centreW);
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector3.up;
            dir.Normalize();
            int best = -1;
            float bestDot = -2f;
            float bestAngle = 0f;
            Vector3 threatFlat = toThreat;
            if (threatFlat.sqrMagnitude < 1e-6f)
                threatFlat = chassis.forward;
            threatFlat.Normalize();
            float groupOffset = 0f;
            try
            {
                if (ArenaMod.group_offset != null)
                    groupOffset = ArenaMod.group_offset.Value;
            }
            catch
            {
            }

            Vector3 lookFlat = threatFlat;
            if (Mathf.Abs(groupOffset) > 0.01f)
                lookFlat = Quaternion.Euler(0f, groupOffset, 0f) * threatFlat;
            int threatSector = GroupWithBestBearing(lookFlat);
            for (int i = 0; i < missile_roots.Count && i < facing_local.Length; i++)
            {
                if (spent != null && i < spent.Length && spent[i])
                    continue;
                var m = missile_roots[i];
                if (m == null || !m.gameObject.activeInHierarchy)
                    continue;
                if (sector != null && i < sector.Length && sector[i] != threatSector)
                    continue;
                var tubeRend = m.GetComponentInChildren<Renderer>(true);
                Vector3 tubeWorld = tubeRend != null ? tubeRend.bounds.center : m.transform.position;
                Vector3 tubeVec = tubeWorld - centreW;
                tubeVec.y = 0f;
                Vector3 tubeFlat = tubeVec;
                if (tubeFlat.sqrMagnitude < 1e-6f)
                    continue;
                tubeFlat.Normalize();
                float d = Vector3.Dot(tubeFlat, threatFlat);
                float angle = Mathf.Acos(Mathf.Clamp(d, -1f, 1f)) * Mathf.Rad2Deg;
                if (d > bestDot)
                {
                    bestDot = d;
                    best = i;
                    bestAngle = angle;
                }
            }

            if (best < 0)
            {
                // sector fallback: if the launcher has no tube left in that quadrant, use
                // whichever tube is closest in bearing so the system still works
                for (int i = 0; i < missile_roots.Count && i < facing_local.Length; i++)
                {
                    if (spent != null && i < spent.Length && spent[i])
                        continue;
                    var m2 = missile_roots[i];
                    if (m2 == null || !m2.gameObject.activeInHierarchy)
                        continue;
                    Vector3 f = instance.transform.TransformDirection(facing_local[i]);
                    Vector3 fh = new Vector3(f.x, 0f, f.z);
                    if (fh.sqrMagnitude < 1e-6f)
                        continue;
                    fh.Normalize();
                    float d2 = Vector3.Dot(fh, dir);
                    if (d2 > bestDot)
                    {
                        bestDot = d2;
                        best = i;
                        bestAngle = Mathf.Acos(Mathf.Clamp(d2, -1f, 1f)) * Mathf.Rad2Deg;
                    }
                }

                if (best >= 0)
                    MelonLogger.Msg("T-72B3A: sector " + SectorName(threatSector) + " empty, falling back to nearest tube " + missile_roots[best].name);
            }

            if (best < 0)
            {
                MelonLogger.Msg("T-72B3A: no interceptor available for bearing " + dir);
                return false;
            }

            float chance = ChanceFor(speed);
            if (chance < 1f && Random.value > chance)
            {
                MelonLogger.Msg("T-72B3A: interception failed at " + speed.ToString("0") + " m/s (chance " + chance.ToString("0.##") + "), tube kept");
                return false;
            }

            if (spent == null || spent.Length < missile_roots.Count)
                spent = new bool[missile_roots.Count];
            spent[best] = true;
            last_hit = best;
            remaining--;
            MelonLogger.Msg("T-72B3A: " + SectorName(threatSector) + " threat matched " + missile_roots[best].name + " (offset " + bestAngle.ToString("0.#") + " deg, chance " + chance.ToString("0.##") + "), " + remaining + " left");
            return true;
        }

        /// <summary>
        /// Probability that the system defeats a round of this speed. Everything at or below
        /// 1000 m/s is always stopped; above that it falls linearly to the configured value
        /// at the maximum engageable speed.
        /// </summary>
        public static float ChanceFor(float speed)
        {
            float slow = ArenaMod.chance_slow != null ? ArenaMod.chance_slow.Value : 1f;
            float at1000 = ArenaMod.chance_1000 != null ? ArenaMod.chance_1000.Value : 1f;
            float top = ArenaMod.chance_top != null ? ArenaMod.chance_top.Value : 1f;
            float maxV = ArenaMod.max_speed != null ? ArenaMod.max_speed.Value : 1800f;
            if (speed <= 1000f)
                return Mathf.Clamp01(speed < 1000f ? slow : at1000);
            float span = Mathf.Max(1f, maxV - 1000f);
            float k = Mathf.Clamp01((speed - 1000f) / span);
            return Mathf.Clamp01(Mathf.Lerp(at1000, top, k));
        }

        public void OnDestroy()
        {
            active_systems.Remove(this);
            if (instance != null)
                Destroy(instance);
        }
    }
}// build marker 1224
// rebuild marker

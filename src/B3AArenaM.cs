using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using GHPC.Weapons;
using UnityEngine;
using NativeShotInfo = GHPC.Weapons.ShotInfo;

namespace B3AMod
{
    [DefaultExecutionOrder(540)]
    internal sealed class B3AArenaRound : MonoBehaviour
    {
        internal bool Spent;
        Renderer visual;
        Material diagram, paint;
        bool? showingDiagram;

        internal void SetPaint(Material finish)
        {
            if (!visual || !finish) return;
            if (!diagram) diagram = visual.sharedMaterial;
            paint = finish;
            showingDiagram = null;
        }

        internal void Restore()
        {
            if (visual && diagram) visual.sharedMaterial = diagram;
            paint = null;
            showingDiagram = null;
        }

        void Awake()
        {
            visual = GetComponent<Renderer>();
        }

        void LateUpdate()
        {
            Apply();
        }

        internal void Apply()
        {
            if (visual == null)
                visual = GetComponent<Renderer>();
            if (visual == null)
                return;
            bool xray = AarController.ShowXray;
            if (showingDiagram != xray && paint && diagram)
            {
                visual.sharedMaterial = xray ? diagram : paint;
                showingDiagram = xray;
            }
            bool hide = Spent || (xray && !B3AXrayDisplay.Full);
            visual.enabled = !hide;
            visual.forceRenderingOff = hide;
            visual.gameObject.layer = xray ? 15 : 0;
        }

        internal void Spend()
        {
            Spent = true;
            Apply();
        }
    }

    [DefaultExecutionOrder(550)]
    internal sealed class B3AArenaM : MonoBehaviour
    {
        internal sealed class Slot
        {
            internal ArenaAnchor Anchor;
            internal MeshFilter Model;
            internal B3AArenaRound State;
            internal Transform Launch;
        }

        sealed class Attempt
        {
            internal NativeShotInfo Shot;
            internal bool Success, Pending;
            internal float Launched;
            internal Vector3 Origin, Axis;
        }

        sealed class Decision
        {
            internal NativeShotInfo Shot;
            internal string Reason;
            internal int Count;
        }

        static readonly List<B3AArenaM> rigs = new List<B3AArenaM>();
        static readonly FieldInfo detonated = typeof(LiveRound).GetField("_detonated", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo failed = typeof(LiveRound).GetField("_failedToDetonate", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo impactCount = typeof(LiveRound).GetField("_impactEffectCount", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo nonTerrainFx = typeof(LiveRound).GetField("_didNonTerrainImpactVfx", BindingFlags.Instance | BindingFlags.NonPublic);
        internal Vehicle Owner;
        internal Transform Frame;
        internal readonly List<Slot> Slots = new List<Slot>();
        readonly Dictionary<LiveRound, Attempt> attempts = new Dictionary<LiveRound, Attempt>();
        readonly Dictionary<LiveRound, Decision> decisions = new Dictionary<LiveRound, Decision>();
        int diagnosticBudget = 24;
        float nextDiagnosticBudget;
        // The HUD follows the four groups in the artwork. Group by the authored
        // display axes, since consecutive model numbers are not always neighbours.
        readonly float[] panelFlashes = new float[24];
        internal int PanelCounts()
        {
            int packed = 0;
            foreach (var slot in Slots)
            {
                if (slot.State == null || slot.State.Spent)
                    continue;
                var axis = slot.Anchor.Axis;
                int group = (axis.z > 0 ? 1 : 0) + (axis.x > 0 ? 2 : 0);
                packed += 1 << (2 * group);
            }

            return packed;
        }

        internal void DrawInstrument(bool thermal, bool laser)
        {
            string style = B3APlayerPreferences.ArenaStyle();
            if (style == "off" || !B3AArenaSettings.Current.enabled || (!ready && !faulted))
                return;
            int mask = 0;
            for (int i = 0; i < panelFlashes.Length; i++)
                if (panelFlashes[i] > Time.time)
                    mask |= 1 << i;
            B3AInstrumentHud.DrawArena(B3APlayerPreferences.InstrumentLanguage("Arena Panel Language"), B3AInstrumentHud.Tint(thermal), style == "dial", PanelCounts(), mask, !Owner.Neutralized, faulted || Owner.Neutralized, laser, thermal);
        }

        bool ready, faulted;
        Material exteriorPaint;
        // One finish for this vehicle's twelve exposed rounds. Keep the
        // diagram material intact, including for vehicles sharing the model.
        Material RoundPaint()
        {
            if (exteriorPaint) return exteriorPaint;
            var shader = Shader.Find("Standard");
            if (!shader || !shader.isSupported) return null;
            exteriorPaint = new Material(shader) {
                name = "Arena-M matte olive grey", color = new Color(.235f, .245f, .185f, 1)
            };
            exteriorPaint.SetFloat("_Metallic", .17f);
            exteriorPaint.SetFloat("_Glossiness", .23f);
            exteriorPaint.DisableKeyword("_EMISSION");
            return exteriorPaint;
        }

        float nextBind, nextClean;
        internal static void Arm(Vehicle owner)
        {
            if (owner != null && owner.GetComponent<B3AArenaM>() == null)
            {
                var c = owner.gameObject.AddComponent<B3AArenaM>();
                c.Owner = owner;
            }
        }

        void LateUpdate()
        {
            B3AArenaReplay.Ensure();
            B3AArenaSettings.Refresh();
            if (!ready && !faulted && Time.unscaledTime >= nextBind)
            {
                nextBind = Time.unscaledTime + 1;
                var frame = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Turret" && t.parent != null && t.parent.name == "B3A INTERIOR");
                if (frame != null)
                    try
                    {
                        Bind(frame);
                    }
                    catch (Exception e)
                    {
                        faulted = true;
                        ModLog.Info("[ARENA_M] binding failed: " + e);
                    }
            }

            if (Time.unscaledTime < nextClean)
                return;
            nextClean = Time.unscaledTime + 2;
            foreach (var key in attempts.Keys.Where(r => r == null || r.Pooled || r.IsDestroyed || r.ShotInfo != attempts[r].Shot).ToArray())
                attempts.Remove(key);
            foreach (var key in decisions.Keys.Where(r => r == null || r.Pooled || r.IsDestroyed || r.ShotInfo != decisions[r].Shot).ToArray())
                decisions.Remove(key);
        }

        internal void Bind(Transform frame)
        {
            if (ready)
                return;
            if (failed == null || detonated == null || impactCount == null || nonTerrainFx == null)
                throw new MissingFieldException("Native round termination fields unavailable");
            Frame = frame;
            var models = frame.GetComponentsInChildren<MeshFilter>(true).ToDictionary(m => m.name);
            foreach (var a in B3AArenaAnchors.All)
                if (!models.ContainsKey(a.Model))
                    throw new InvalidOperationException("Missing APS round " + a.Model);
            foreach (var a in B3AArenaAnchors.All)
            {
                var model = models[a.Model];
                var state = model.GetComponent<B3AArenaRound>();
                if (state == null)
                    state = model.gameObject.AddComponent<B3AArenaRound>();
                state.SetPaint(RoundPaint());
                var launch = new GameObject(a.Bone + "_APS_launch").transform;
                launch.SetParent(frame, false);
                launch.localPosition = a.Point;
                launch.localRotation = Quaternion.LookRotation(a.Axis, Vector3.up);
                Slots.Add(new Slot { Anchor = a, Model = model, State = state, Launch = launch });
                state.Apply();
                ModLog.Info("[ARENA_M_SLOT] model=" + a.Model + " bone=" + a.Bone + " fixedAxis=" + a.Axis.ToString("F4") + " launchPitch=" + Mathf.Asin(a.Axis.y) * Mathf.Rad2Deg);
            }

            ready = true;
            rigs.Add(this);
            ModLog.Info("[ARENA_M] ready slots=12 normalAndXray=1 fixedSourceBoneAxes=1 legacySectorFallback=0");
        }

        // Rectangular angular envelope about the fixed authored bearing/elevation.
        // Selection never rotates an anchor, even when every other cell is spent.
        internal static bool InEnvelope(Vector3 axis, Vector3 direction, float horizontal, float vertical)
        {
            if (axis.sqrMagnitude < 1e-8f || direction.sqrMagnitude < 1e-8f)
                return false;
            axis.Normalize();
            direction.Normalize();
            float yawA = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg, yawD = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitchA = Mathf.Asin(Mathf.Clamp(axis.y, -1, 1)) * Mathf.Rad2Deg, pitchD = Mathf.Asin(Mathf.Clamp(direction.y, -1, 1)) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(yawA, yawD)) <= horizontal + .0001f && Mathf.Abs(pitchA - pitchD) <= vertical + .0001f;
        }

        internal int Select(Vector3 point, ArenaMSettings c)
        {
            int selected = -1;
            float best = float.PositiveInfinity;
            Vector3 centre = Vector3.zero;
            foreach (var s in Slots)
                centre += s.Launch.position;
            centre /= Slots.Count;
            var direction = Frame.InverseTransformDirection(point - centre);
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            foreach (var s in Slots)
            {
                if (s.State.Spent || !s.Model.gameObject.activeInHierarchy)
                    continue;
                float bearing = Mathf.Atan2(s.Anchor.Axis.x, s.Anchor.Axis.z) * Mathf.Rad2Deg;
                var engagementAxis = Quaternion.Euler(-c.verticalCenterElevation, bearing, 0) * Vector3.forward;
                if (!InEnvelope(engagementAxis, direction, c.horizontalHalfAngle, c.verticalHalfAngle))
                    continue;
                float angle = Mathf.Abs(Mathf.DeltaAngle(bearing, yaw));
                if (angle < best)
                {
                    best = angle;
                    selected = Slots.IndexOf(s);
                }
            }

            return selected;
        }

        internal static bool Approach(Vector3 point, Vector3 direction, Vector3 centre, float radius, float miss, out float entry)
        {
            entry = 0;
            if (direction.sqrMagnitude < 1e-8f)
                return false;
            direction.Normalize();
            var delta = centre - point;
            float along = Vector3.Dot(delta, direction);
            if (along <= 0)
                return false;
            float distanceSq = Mathf.Max(0, delta.sqrMagnitude - along * along);
            if (distanceSq > miss * miss || distanceSq > radius * radius)
                return false;
            entry = Mathf.Max(0, along - Mathf.Sqrt(Mathf.Max(0, radius * radius - distanceSq)));
            return true;
        }

        bool ClearPath(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            if (delta.sqrMagnitude < .0001f)
                return true;
            var ownRoots = VehicleArmourScope.Roots(Owner.gameObject);
            foreach (var hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.collider.GetComponentInParent<Vehicle>() == Owner || hit.collider.GetComponentInParent<B3AArenaM>() == this)
                    continue;
                if (ownRoots.Any(root => hit.collider.transform == root || hit.collider.transform.IsChildOf(root)))
                    continue;
                // Ignore presentation-only meshes; terrain, buildings and other armor block LOS.
                if (hit.collider.gameObject.layer == 15)
                    continue;
                return false;
            }

            return true;
        }

        internal static float SpeedOf(LiveRound round) => round.Guided && round.Info != null ? round.Info.MuzzleVelocity : round.CurrentSpeed;
        internal static Vector3 StepDirection(LiveRound round, float dt)
        {
            var forward = round.transform.forward;
            // Guided DoUpdate moves at Info.MuzzleVelocity and turns its displacement
            // toward GoalVector. CurrentSpeed belongs to the ballistic state branch.
            if (round.Guided && round.Info != null && round.GoalVector.sqrMagnitude > 1e-8f)
                return Vector3.RotateTowards(forward, round.GoalVector, Mathf.Max(0, round.Info.TurnSpeed) * dt, 0).normalized;
            return forward;
        }

        internal static float TargetCaliber(LiveRound round)
        {
            var c = round.Info.Caliber;
            return c > 0 && ArenaMSettings.Finite(c) ? c : round.Info.Radius * 2000f;
        }

        bool Skip(LiveRound round, string reason, float speed, float size)
        {
            if (!decisions.TryGetValue(round, out var d) || d.Shot != round.ShotInfo)
                decisions[round] = d = new Decision
                {
                    Shot = round.ShotInfo
                };
            if (d.Reason == reason || d.Count >= 3)
                return false;
            d.Reason = reason;
            d.Count++;
            if (Time.unscaledTime >= nextDiagnosticBudget)
            {
                nextDiagnosticBudget = Time.unscaledTime + 10;
                diagnosticBudget = 24;
            }

            if (diagnosticBudget-- > 0)
                ModLog.Info("[ARENA_M_SKIP] ammo=" + round.Info.Name + " guided=" + round.Guided + " speed=" + speed.ToString("F1") + " nativeCurrentSpeed=" + round.CurrentSpeed.ToString("F1") + " caliber=" + size.ToString("F1") + " reason=" + reason);
            return false;
        }

        internal bool Observe(LiveRound round, float dt)
        {
            var c = B3AArenaSettings.Current;
            if (!c.enabled || !ready || faulted || Owner == null || Owner.Destroyed || round.Info == null || round.ShotInfo == null || round.IsSpall || round.Shooter == Owner || round.ShotInfo.Shooter == Owner)
                return false;
            float speed = SpeedOf(round);
            if (!ArenaMSettings.Finite(speed) || speed <= 0)
                return false;
            var point = round.transform.position;
            var direction = StepDirection(round, dt);
            float size = TargetCaliber(round);
            // Use the mean authored launch location, so the detection sphere follows the
            // real turret and cannot inherit the old stock turret's displaced origin.
            Vector3 centre = Vector3.zero;
            foreach (var s in Slots)
                centre += s.Launch.position;
            centre /= Slots.Count;
            // Swept entry preserves detection even when a high-speed round crosses both
            // configured radii in one update.
            if ((point - centre).sqrMagnitude > c.detectionRadius * c.detectionRadius && (!Approach(point, direction, centre, c.detectionRadius, c.maximumMissDistance, out var detectedAt) || detectedAt > speed * dt))
                return false;
            bool approach = Approach(point, direction, centre, c.interceptRadius, c.maximumMissDistance, out var entry);
            if (attempts.TryGetValue(round, out var attempt) && attempt.Shot != round.ShotInfo)
            {
                attempts.Remove(round);
                attempt = null;
            }

            if (attempt != null)
            {
                if (!attempt.Pending)
                    return false;
                if (Time.time - attempt.Launched > .4f)
                {
                    attempt.Pending = false;
                    return false;
                }

                if (!approach || entry > speed * dt)
                    return false;
                attempt.Pending = false;
                var contact = point + direction.normalized * entry;
                if (c.effects)
                {
                    B3AArenaEffects.Countermeasure(round.Info, attempt.Origin, attempt.Axis, contact);
                    if (attempt.Success)
                        B3AArenaEffects.Burst(round.Info, contact, direction);
                }

                if (!attempt.Success)
                    return false;
                Finish(round, contact, Owner);
                return true;
            }

            float chance = c.Chance(speed);
            if (chance <= 0)
                return Skip(round, "speedRangeOrZeroProbability", speed, size);
            if (!ArenaMSettings.Finite(size) || size < c.minimumCaliberMm)
                return Skip(round, "targetSize", speed, size);
            if (!approach)
                return Skip(round, "trajectoryMissOrOutgoing", speed, size);
            if (entry > speed * (dt + c.launchLeadSeconds))
                return false;
            var intercept = point + direction.normalized * entry;
            int index = Select(intercept, c);
            if (index < 0)
                return Skip(round, "directionOrEmptySector", speed, size);
            var slot = Slots[index];
            if (!ClearPath(point, intercept) || !ClearPath(slot.Launch.position, intercept))
                return Skip(round, "obstructedLineOfSight", speed, size);
            bool success = chance >= 1 || UnityEngine.Random.value < chance;
            attempt = new Attempt
            {
                Shot = round.ShotInfo,
                Pending = true,
                Success = success,
                Launched = Time.time,
                Origin = slot.Launch.position,
                Axis = slot.Launch.forward
            };
            attempts[round] = attempt;
            // Every launched round is physically spent, including a failed interception.
            if (c.effects)
                B3AArenaEffects.Launch(slot.Model, slot.Launch.position, slot.Launch.forward, round.Info);
            round.Story?.TryAddStoryEvent("Arena-M countermeasure: " + slot.Anchor.Bone);
            slot.State.Spend();
            var local = transform.InverseTransformPoint(point);
            int sector = Mathf.RoundToInt(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg / 15f);
            panelFlashes[(sector + 24) % 24] = Time.time + 1.5f;
            ModLog.Info("[ARENA_M_LAUNCH] " + slot.Anchor.Model + " bone=" + slot.Anchor.Bone + " speed=" + speed.ToString("F0") + " mode=" + c.mode + " chance=" + (chance * 100).ToString("F1") + " success=" + success + " remaining=" + Slots.Count(s => !s.State.Spent));
            if (entry > speed * dt)
                return false;
            attempt.Pending = false;
            if (c.effects)
            {
                B3AArenaEffects.Countermeasure(round.Info, attempt.Origin, attempt.Axis, intercept);
                if (success)
                    B3AArenaEffects.Burst(round.Info, intercept, direction);
            }

            if (!success)
                return false;
            Finish(round, intercept, Owner);
            return true;
        }

        internal static void Finish(LiveRound round, Vector3 contact, Vehicle protectedVehicle)
        {
            round.transform.position = contact;
            // Like the community Trophy implementation, defeat the incoming warhead
            // without invoking its damaging HE blast; effects are independent particles.
            failed.SetValue(round, true);
            impactCount.SetValue(round, 1);
            nonTerrainFx.SetValue(round, true);
            try
            {
                RecordInterception(round, contact, protectedVehicle);
            }
            catch (Exception e)
            {
                ModLog.Info("[ARENA_M] replay frame unavailable: " + e);
            }

            try
            {
                round.Detonate();
            }
            finally
            {
                round.ForceDestroy();
            }

            ModLog.Info("[ARENA_M_INTERCEPT] stopped at " + contact.ToString("F2") + " nativeTermination=1 damagingWarheadBlast=0");
        }

        internal static void RecordInterception(LiveRound round, Vector3 contact, Vehicle protectedVehicle)
        {
            var shot = round.ShotInfo;
            if (shot == null)
                return;
            ArenaSystem.RegisterInAfterActionReport(round);
            // An APS stops the round before penCheck creates a terminal frame. AAR needs
            // that frame and the protected unit for its hit/player filters and poses.
            // This is a non-damaging interception record, with no armor penetration.
            var parent = protectedVehicle != null ? protectedVehicle.transform : null;
            // The shot-camera replay requires an approach leg before its terminal leg.
            if (shot.AllShotFrames.Count == 0)
                shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(shot.StartPosition, shot.StartPosition, round.transform.forward, null, null, null, false));
            // Use the native serializable frame directly, without NotifyStruck: APS
            // metadata must not generate an artificial physical hit/AI damage response.
            shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(parent != null ? parent.InverseTransformPoint(contact) : contact, contact, round.transform.forward, parent, null, protectedVehicle, false));
            // Visual-only disrupted HEAT jet. Native serializable frames survive AAR
            // reload, but never invoke HeatJet, penetration, blast or NotifyStruck.
            if (round.Info.Category == AmmoType.AmmoCategory.ShapedCharge)
            {
                var direction = round.transform.forward.normalized;
                var side = Vector3.Cross(direction, Vector3.up).normalized;
                for (int i = 1; i <= 6; i++)
                {
                    var point = contact + direction * (i * .85f) + side * (i % 2 == 0 ? -.10f : .08f) * i;
                    shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(parent != null ? parent.InverseTransformPoint(point) : point, point, direction, parent, null, null, true));
                }
            }

            if (protectedVehicle != null)
            {
                shot.RegisterUnitToStatusList(protectedVehicle, false);
                if (GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == protectedVehicle)
                {
                    shot.HitPlayerUnit = true;
                    shot.HitPlayerUnitFirst = shot.HitUnits.Count == 1;
                }
            }

            shot.StopPosition = contact;
            shot.Distance = Vector3.Distance(shot.StartPosition, contact);
            shot.ForceUnitPoses();
            shot.TempUnitPoses = false;
            ModLog.Info("[ARENA_M_AAR] terminalFrames=" + shot.AllShotFrames.Count + " poses=" + shot.UnitPoses.Count + " protectedUnit=" + (protectedVehicle != null ? protectedVehicle.UniqueName : "none") + " hitPlayer=" + shot.HitPlayerUnit + " damaging=" + shot.IsDamagingShot);
        }

        public static bool BeforeRound(LiveRound __instance, float dt)
        {
            if (__instance == null || __instance.Pooled || __instance.IsDestroyed || __instance.IsSpall || !ArenaMSettings.Finite(dt) || dt <= 0 || Time.timeScale == 0 || ArenaMod.enabled == null || !ArenaMod.enabled.Value || (detonated != null && (bool)detonated.GetValue(__instance)))
                return true;
            for (int i = 0; i < rigs.Count; i++)
            {
                var rig = rigs[i];
                if (rig == null || !rig.isActiveAndEnabled || rig.faulted)
                    continue;
                try
                {
                    if (rig.Observe(__instance, dt))
                        return false;
                }
                catch (Exception e)
                {
                    rig.faulted = true;
                    ModLog.Info("[ARENA_M] interception stopped on this vehicle: " + e);
                }
            }

            return true;
        }

        void OnDestroy()
        {
            rigs.Remove(this);
            foreach (var slot in Slots)
                if (slot.State) slot.State.Restore();
            if (exteriorPaint) Destroy(exteriorPaint);
            attempts.Clear();
            decisions.Clear();
        }
    }
}

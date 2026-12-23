using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using NativeCameraFollow = GHPC.Camera.BufferedCameraFollow;
using GHPC.Vehicle;
using GHPC.Weapons;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Weaponry;
using HarmonyLib;
using MelonLoader.Utils;
using Reticle;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.Rendering;

namespace B3AMod
{
    [DefaultExecutionOrder(5)]
    internal sealed class SosnaFireControl : MonoBehaviour
    {
        internal static readonly Vector3 DayWindow = new Vector3(-.211347866f, 2.157483864f, -.644700480f);
        internal static readonly Vector3 ThermalWindow = new Vector3(-.211224675f, 2.157522774f, -.763853216f);
        internal static readonly Vector3 CommanderWindow = new Vector3(-.849581f, 2.249438f, .588770f);
        internal static readonly Vector3 BackupGlass = new Vector3(-.677085781f, 1.982582664f, -.487482691f);
        internal static readonly Vector3 BackupNormal = new Vector3(-.999737263f, -.022921436f, 0);
        // Match the native peri_basic surround's 0.187 m eye-to-window offset.
        internal static readonly Vector3 BackupEye = BackupGlass - BackupNormal * .187f;
        static readonly Vector3 WindowNormal = new Vector3(-.9792824f, -.2023673f, .0073133f);
        readonly List<CameraSlot> commanders = new List<CameraSlot>();
        readonly B3AScopeCanvas scopeCanvas = new B3AScopeCanvas();
        readonly List<CameraSlot> backups = new List<CameraSlot>();
        readonly Dictionary<CameraSlot, Vector3> anchorPositions = new Dictionary<CameraSlot, Vector3>();
        readonly List<GameObject> backupSurrounds = new List<GameObject>();
        Transform poseRoot;
        ReticleSO dayDisplay, tvDisplay;
        ReticleSO backupDisplay, backupDrum;
        string backupFile, reticleFolder;
        bool backupRangeInitialized;
        float backupRange, backupRangeVelocity;
        Vehicle lockedTarget;
        float lockLostTime;
        Vector3 lockOffset, lockLastSetAim, lockLastCenter, lockVelocity;
        float lockLastCenterTime;
        bool lockVelValid;
        bool lockLeadLogged, lockLeadVectorLogged;
        Vector3 lockVisualVelocity;
        bool lockVisualValid;
        float lockEngagedTime;
        Quaternion lockCommanderOffset = Quaternion.identity, lockCommanderLastRot = Quaternion.identity;
        bool lockCommanderInit;
        WeaponSystem telemetryWeapon;
        LiveRound telemetryRound;
        float telemetryMinDist, telemetryShotStart;
        Vector3 telemetryMinToTarget, telemetryCenter, telemetryTargetVel;
        bool telemetryFinished, telemetryActive, telemetryCenterValid;
        bool lockOrigPointStab, lockOrigInertiaVertical, lockOrigCounterMotion, lockOrigHorizontalOnly, leadFlagsCaptured;
        ReticleMesh backupReticle;
        ReticleSO backupTree;
        SkinnedMeshRenderer backupRenderer;
        Vector3 nativeReticleLocalPos, nativeReticleWorldScale;
        Quaternion nativeReticleLocalRot = Quaternion.identity;
        Vector3 referenceVelocity;
        bool holdingCommanderPoint;
        Vector3 commanderPoint, commanderForward;
        CameraSlot selectedSight;
        SlewableTurret sightTurret;
        bool limitLogged;
        float viewMin = -6f, viewMax = 14f;
        Transform pitchFrame;
        readonly SosnaTargetBox targetBox = new SosnaTargetBox();
        readonly List<PostProcessVolume> thermalVolumes = new List<PostProcessVolume>();
        readonly List<PostProcessVolume> replacedNightVolumes = new List<PostProcessVolume>();
        struct RenderState
        {
            internal ShadowCastingMode Shadow;
            internal bool Off;
        }

        readonly Dictionary<Renderer, RenderState> hidden = new Dictionary<Renderer, RenderState>();
        readonly HashSet<Camera> renderPasses = new HashSet<Camera>();
        Renderer[] vehicleRenderers;
        Transform frame, laser;
        UsableOptic day, night;
        FireControlSystem fcs;
        bool installed, failed;
        float born, nextRenderScan, nextShotLog;
        int hiddenFrame = -1;
        CameraSlot lastLogged;
        Vehicle vehicle;
        float? savedGateAngle;
        Transform guidanceAim;
        WeaponSystem mainWeapon;
        bool ownershipKnown, wasPlayerOwned;
        PostProcessLayer dayAaLayer;
        PostProcessLayer.Antialiasing dayAaOriginal;
        Camera dayAaCamera;
        Transform stableSightRoot;
        FireControlSystem commanderOverride;
        static SosnaFireControl commanderOwner;
        static readonly FieldInfo AimOverrideFrames = typeof(FireControlSystem).GetField("_aimOverrideFrameBuffer", Private);
        static readonly MethodInfo SetOverriding = typeof(FireControlSystem).GetProperty("IsOverridingNow").GetSetMethod(true);
        internal void IsolateGunnerSlots()
        {
            if (stableSightRoot == null)
            {
                stableSightRoot = new GameObject("B3A stabilized sight roots").transform;
                stableSightRoot.SetParent(transform, false);
            }

            foreach (var optic in new[]
            {
                day,
                night
            }

            )
                if (optic != null && optic.slot != null)
                {
                    var pupil = optic.slot.transform;
                    if (pupil.GetComponentsInChildren<WeaponSystem>(true).Length != 0 || pupil.GetComponentsInChildren<AimablePlatform>(true).Length != 0)
                        throw new InvalidOperationException("Optic slot contains a weapon mount; refusing to reparent it");
                    pupil.SetParent(stableSightRoot, true);
                    optic.Transform = pupil;
                }

            ModLog.Info("[SOSNA_LOS] gunner slots isolated from weapon mounts; pupil=slot; earlyPoseUpdate=1 weaponAuthoritative=" + fcs.WeaponAuthoritative);
        }

        void Update()
        {
            if (!installed || failed)
                return;
            if (wasPlayerOwned || IsPlayerVehicle())
            {
                RefreshPitchLimits();
                UpdateGunnerPose();
            }
            else
                ownershipKnown = true;
        }

        internal void UpdateGunnerPose()
        {
            SynchronizeOwnership();
            Place(day, DayWindow + WindowNormal * .035f);
            Place(night, ThermalWindow + WindowNormal * .035f);
            StabilizeView(day);
            StabilizeView(night);
            var camera = CameraManager.MainCam;
            var active = CameraSlot.ActiveInstance;
            if (active != null && backups.Contains(active) && wasPlayerOwned)
                PlaceBackup(active);
            if (camera != null && active != null && (active == day.slot || active == night.slot || backups.Contains(active)) && camera.transform.parent == active.transform && CanAlignPupil(CameraManager.Instance != null ? CameraManager.Instance.CameraFollow : null))
            {
                camera.transform.localRotation = Quaternion.identity;
                if (backups.Contains(active))
                    camera.transform.localPosition = Vector3.zero;
            }
        }

        static readonly FieldInfo CameraSuspended = typeof(GHPC.Camera.BufferedCameraFollow).GetField("suspendMovement", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static bool CanAlignPupil(GHPC.Camera.BufferedCameraFollow follow)
        {
            return follow == null || CameraSuspended != null && (bool)CameraSuspended.GetValue(follow);
        }

        internal bool IsInstalled
        {
            get
            {
                return installed;
            }
        }

        internal FireControlSystem MainFireControl => fcs;

        internal AimablePlatform MainGunPlatform
        {
            get
            {
                if (!installed || fcs == null || fcs.Mounts == null)
                    return null;
                for (int i = fcs.Mounts.Length - 1; i >= 0; --i)
                {
                    var mount = fcs.Mounts[i];
                    if (mount != null && mount.Transform != null && mount != fcs.TurretPlatform)
                        return mount;
                }

                return null;
            }
        }

        internal bool CoaxSolution(WeaponSystem weapon, Vector3 muzzle, out Vector3 direction)
        {
            direction = Vector3.zero;
            if (!installed || fcs == null || weapon == null || weapon.CurrentAmmoType == null || fcs.CurrentRange <= 0)
                return false;
            // Use the native sight target/lead, but the selected PKT ammunition's
            // own drag/drop table. A main-gun launch vector is not a sight ray.
            var point = fcs.ImpactPointWorldPosition(fcs.SuperleadWeapon);
            float drop = BallisticComputerRepository.Instance.GetFallOfShot(weapon.CurrentAmmoType, fcs.CurrentRange);
            direction = (point + Vector3.up * drop - muzzle).normalized;
            return direction.sqrMagnitude > .5f;
        }

        internal bool IsScopeRendering
        {
            get
            {
                return ScopeView();
            }
        }

        internal bool IsInstrumentScopeRendering
        {
            get
            {
                return ScopeView() && !backups.Contains(CameraSlot.ActiveInstance);
            }
        }

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        internal static void Arm(Vehicle vehicle)
        {
            if (vehicle == null || vehicle.GetComponent<SosnaFireControl>() != null)
                return;
            var control = vehicle.gameObject.AddComponent<SosnaFireControl>();
            control.vehicle = vehicle;
            control.born = Time.time;
        }

        void OnEnable()
        {
            Camera.onPreCull += BeforeRender;
            Camera.onPreRender += BeforeDraw;
            Camera.onPostRender += AfterRender;
            CameraSlot.ActiveInstanceChanged += OnSlotChanged;
        }

        void OnDisable()
        {
            Camera.onPreCull -= BeforeRender;
            Camera.onPreRender -= BeforeDraw;
            Camera.onPostRender -= AfterRender;
            CameraSlot.ActiveInstanceChanged -= OnSlotChanged;
            SetPlayerGate(false);
            scopeCanvas.Hide();
            UpdateBackupPresentation(false);
            StopShotTracking();
            ReleaseLock("disabled");
            ReleaseCommander();
            RestoreDayAA();
            RestoreRendering();
            foreach (var volume in thermalVolumes)
                if (volume != null)
                    volume.enabled = false;
        }

        void OnDestroy()
        {
            if (backupTree != null)
                Destroy(backupTree);
            if (backupDisplay != null)
                Destroy(backupDisplay);
            if (backupDrum != null)
                Destroy(backupDrum);
        }

        void StopShotTracking()
        {
            if (telemetryWeapon != null)
                telemetryWeapon.Fired -= OnMainGunFired;
            telemetryWeapon = null;
            telemetryActive = false;
            telemetryRound = null;
        }

        void LateUpdate()
        {
            if (hidden.Count > 0 && hiddenFrame != Time.frameCount)
                RestoreRendering();
            if (failed)
                return;
            if (!installed)
            {
                if (Time.time - born < 3f)
                    return;
                frame = transform.Find("B3A_FINE_ERA_TURRET");
                var optics = GetComponentsInChildren<UsableOptic>(true);
                day = optics.FirstOrDefault(o => o.FCS != null && o.slot != null && o.slot.LinkedNightSight != null);
                if (day != null)
                    night = optics.FirstOrDefault(o => o.slot == day.slot.LinkedNightSight);
                if (frame == null || day == null || night == null)
                {
                    if (Time.time - born > 30f)
                    {
                        failed = true;
                        ModLog.Info("[SOSNA] Missing native gunner slots or new turret frame; original sights retained");
                    }

                    return;
                }

                try
                {
                    Install();
                    installed = true;
                    ModLog.Info("[SOSNA] installed day=day_NOFOV gunnerThermal=TV_nofov commanderThermalSlots=" + commanders.Count + " ownerScoped=1");
                }
                catch (Exception e)
                {
                    failed = true;
                    ModLog.Info("[SOSNA] installation failed: " + e);
                    return;
                }
            }

            if (!IsPlayerVehicle())
            {
                if (wasPlayerOwned)
                    SynchronizeOwnership();
                return;
            }

            // Subscribe the firing weapon's Fired event all the time (not only
            // while locked) so commander-view shots also produce diagnostics.
            var shotInput = PlayerInput.Instance;
            WeaponSystem shotWeapon = shotInput?.CurrentPlayerWeapon?.Weapon;
            if (shotWeapon != null && shotWeapon.FCS != fcs)
                shotWeapon = null;
            if (shotWeapon != telemetryWeapon)
            {
                if (telemetryWeapon != null)
                    telemetryWeapon.Fired -= OnMainGunFired;
                telemetryWeapon = shotWeapon;
                if (telemetryWeapon != null)
                    telemetryWeapon.Fired += OnMainGunFired;
            }

            var active = CameraSlot.ActiveInstance;
            foreach (var slot in commanders)
                if (slot != null)
                    slot.transform.position = Position(slot, CommanderWindow);
            bool commanderView = CommanderView(CameraManager.Instance?.CameraFollow);
            if (commanderView)
                CameraManager.MainCam.transform.position = active.transform.position;
            else if (commanderOverride != null)
                ReleaseCommander();
            // BufferedCameraFollow consumes mouse input in LateUpdate, after
            // PlayerInput.Update. Commit the actual displayed pose before the
            // next frame can fire. A lock owns its own point below.
            if (commanderView && commanderOverride == fcs)
                AimCommander(shotInput);
            if (lockedTarget != null)
                UpdateReferenceVelocity();
            UpdateLockTracking();
            ClampAimLimits();
            if (lockedTarget != null && fcs != null)
                lockLastSetAim = fcs.AimPoint;
            if (telemetryActive)
                UpdateShotTelemetry();
            UpdateGunnerPose();
            // Never let the old optic's LookAt drive the weapon mounts back
            // from a camera transform parented to that same moving weapon.
            ConfigureDayAA();
            bool rendering = ScopeView();
            bool showThermal = rendering && active.VisionType == NightVisionType.Thermal;
            UpdateBackupPresentation(rendering && backups.Contains(active));
            if (active != lastLogged)
            {
                lastLogged = active;
                if (OwnSlot(active))
                    ModLog.Info("[SOSNA_VIEW] slot=" + Hierarchy(active.transform) + " vision=" + active.VisionType + " freeLook=" + active.AllowFreeLook + " binocularZoom=" + active.AllowFreeZoom + " fov=" + active.CurrentFov + " backup=" + backups.Contains(active));
            }

            RefreshLaserPose(fcs);
            if (showThermal)
            {
                var thermal = GHPC.Thermals.FLIRCamera.Instance;
                if (thermal != null)
                {
                    thermal.WidthOverride = 1920;
                    thermal.HeightOverride = 1080;
                    thermal.TextureFiltering = FilterMode.Bilinear;
                    thermal.DoMechanicalScan = false;
                }
            }

            foreach (var volume in thermalVolumes)
                if (volume != null)
                    volume.enabled = showThermal;
            if (OwnSlot(active) && active.VisionType == NightVisionType.Thermal)
                foreach (var volume in replacedNightVolumes)
                    if (volume != null)
                        volume.enabled = false;
            if (showThermal && lockedTarget == null && !backups.Contains(active) && !vehicle.Neutralized)
                targetBox.Scan(CameraManager.MainCam, vehicle);
            else
                targetBox.Clear();
            if (Time.time >= nextRenderScan)
            {
                nextRenderScan = Time.time + 2f;
                vehicleRenderers = GetComponentsInChildren<Renderer>(true).Where(IsVehicleMesh).ToArray();
            }

            if (isActiveAndEnabled)
                UpdateScopeCanvas();
        }

        void Install()
        {
            string folder = Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "Sights");
            reticleFolder = folder;
            // Keep the original T-72/1A40 reticle tree before the day optic is
            // replaced; the backup sight uses it so GHPC's own range-scale
            // alignment (VerticalRange/RotaryRange) drives the 1A40 scale.
            var nativeTree = day != null && day.reticleMesh != null ? day.reticleMesh.reticleSO : null;
            if (nativeTree != null && day.slot != null)
            {
                var rt = day.reticleMesh.transform;
                nativeReticleLocalPos = day.slot.transform.InverseTransformPoint(rt.position);
                nativeReticleLocalRot = Quaternion.Inverse(day.slot.transform.rotation) * rt.rotation;
                nativeReticleWorldScale = rt.lossyScale;
            }

            // Parse before touching the working native sights.
            var dayTree = SosnaReticle.Build(Path.Combine(folder, "sosna_day_NOFOV.blk"), false, day.reticleMesh.reticleSO);
            var tvTree = SosnaReticle.Build(Path.Combine(folder, "sosna_u_TV_nofov.blk"), true, day.reticleMesh.reticleSO);
            fcs = day.FCS;
            CameraSlot donor = null;
            dayDisplay = dayTree;
            tvDisplay = tvTree;
            ConfigureOptic(day);
            ConfigureOptic(night);
            day.slot.DefaultFov = 12;
            day.slot.OtherFovs = new[]
            {
                4f
            };
            day.slot.fovAspect = false;
            typeof(CameraSlot).GetProperty("FovIndex").GetSetMethod(true).Invoke(day.slot, new object[] { 0 });
            day.slot.NightSightAtNightOnly = false;
            day.slot.LinkedNightSight = night.slot;
            night.slot.LinkedDaySight = day.slot;
            night.slot.IsLinkedNightSight = true;
            night.RegisterAtStart = false;
            ApplyReticle(day, dayTree);
            ApplyReticle(night, tvTree);
            MakeThermal(night.slot, night, donor);
            foreach (var slot in GetComponentsInChildren<CameraSlot>(true))
            {
                if (slot == day.slot || slot == night.slot || slot.name == RoofStation.SightName)
                    continue;
                string path = Hierarchy(slot.transform).ToLowerInvariant();
                if (!slot.AllowFreeLook && !path.Contains("commander head") && !path.Contains("driver") && (path.Contains("turret") || path.Contains("t p d") || path.Contains("tpd-k1")))
                {
                    backups.Add(slot);
                    continue;
                }

                if (!path.Contains("commander head"))
                    continue;
                // The ordinary commander head is also the external observation
                // anchor. Preserve it; only its linked NOD channel becomes FLIR.
                if (!slot.IsLinkedNightSight && slot.LinkedDaySight == null && slot.name.IndexOf("NOD", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                commanders.Add(slot);
                MakeThermal(slot, slot.PairedOptic, donor);
                slot.AllowFreeZoom = false;
                if (slot.PairedOptic == null)
                    AddCommanderReticle(slot, tvTree);
                else
                    ApplyReticle(slot.PairedOptic, tvTree);
            }

            poseRoot = TurretPivot.Find(GetComponent<Vehicle>());
            Capture(day.slot, DayWindow + WindowNormal * .035f);
            Capture(night.slot, ThermalWindow + WindowNormal * .035f);
            foreach (var slot in commanders)
                Capture(slot, CommanderWindow);
            foreach (var slot in backups)
            {
                // 1A40-4 is viewed from the main gun sight position.
                Capture(slot, DayWindow + WindowNormal * .035f);
                // Retain the existing fixed FOV for the player's backup display.
                slot.DefaultFov = 6.2f;
                slot.OtherFovs = new float[0];
                slot.AllowFreeZoom = false;
                slot.fovAspect = false;
                typeof(CameraSlot).GetProperty("FovIndex").GetSetMethod(true).Invoke(slot, new object[] { 0 });
                slot.VibrationShakeMultiplier = 0f;
                slot.VibrationBlurScale = 0f;
                slot.AdditiveJiggler = null;
                var surround = slot.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "peri_basic");
                if (surround != null)
                {
                    var copy = Instantiate(surround.gameObject, slot.transform);
                    copy.name = "B3A emergency periscope surround";
                    copy.GetComponent<Renderer>().enabled = true;
                    copy.GetComponent<Renderer>().forceRenderingOff = false;
                    surround.enabled = false;
                    copy.SetActive(false);
                    backupSurrounds.Add(copy);
                }
            }

            fcs.ReferenceTransform = day.slot.transform;
            fcs.AuthoritativeOptic = null;
            // The TPD's coupled drive uses the weapon mount's PrevAimVector
            // on every mouse input. Sosna has an independently stabilized LOS;
            // retaining that native TPD mode snaps back to the stale AI aim.
            fcs.WeaponAuthoritative = false;
            laser = new GameObject("B3A Sosna laser origin").transform;
            laser.SetParent(frame, false);
            fcs.LaserOrigin = laser;
            guidanceAim = new GameObject("B3A Sosna guidance LOS").transform;
            guidanceAim.SetParent(transform, false);
            foreach (var guidance in GetComponentsInChildren<MissileGuidanceUnit>(true))
                BindGuidance(guidance);
            fcs.LaserAim = LaserAimMode.Reference;
            fcs.SuperelevateWeapon = true;
            fcs.SuperleadWeapon = true;
            fcs.RefreshAimOnAmmoChange = true;
            // Native 1A40 (Fulda FireControlSystem1A40) disables InertialCompensation:
            // its chassis-velocity lead plus aim-rate lead double-counts own motion
            // and makes moving-target / 90-180 deg lateral cases unstable.
            fcs.RecordTraverseRateBuffer = true;
            fcs.TraverseBufferSeconds = 1;
            fcs.DynamicLead = true;
            fcs.InertialCompensation = false;
            // GHPC's doTrackingUpdate adds its own point-stab counter-motion
            // angular rate (PointStabAffectsLead) and vertical inertia rate on
            // top of _lastAngleAdjust. We inject the target-relative velocity
            // for a target lock, so those extras must be off ONLY while locked
            // (double-counting own motion is what made moving-vs-moving miss).
            // Keep the native values for manual aiming and restore them on
            // unlock.
            if (!leadFlagsCaptured)
            {
                lockOrigPointStab = GetPrivateBool(fcs, "PointStabAffectsLead");
                lockOrigInertiaVertical = GetPrivateBool(fcs, "InertiaLeadIncludesVertical");
                lockOrigCounterMotion = GetPrivateBool(fcs, "_counterMotionLeadAlwaysOn");
                lockOrigHorizontalOnly = GetPrivateBool(fcs, "_horizontalLeadOnly");
                leadFlagsCaptured = true;
            }

            fcs.ImperfectFixedRangePointStab = false;
            fcs.ImperfectDeltaD = false;
            // Point stabilization only holds the world aim point when Delta-D is
            // active. The T-72M1 FCS this mod starts from has UseDeltaD=false,
            // which made "point stabilization" behave like plain vector stabilization.
            fcs.UseDeltaD = true;
            fcs.PointStabIncludesVertical = true;
            fcs.EnableRangeInterpolation = false;
            fcs.RangeInterpolationSmoothTime = .03f;
            fcs.MaxLaserRange = 5000;
            fcs.RegisteredRangeLimits = new Vector2(25, 5000);
            fcs.RangeGranularity = 0;
            SetPrivate(fcs, "_originalRangeLimits", new Vector2(25, 5000));
            if (fcs.CurrentRange < 25)
            {
                SetPrivate(fcs, "_currentRange", 800f);
                fcs.TargetRange = 800;
                SetPrivate(fcs, "<DefaultRange>k__BackingField", 800f);
            }

            if (fcs.UseDeltaD && !fcs.ActiveDeltaD)
                SosnaManualRange.ActiveDeltaD.SetValue(fcs, true);
            SyncBackupReticle();
            if (backupDisplay == null)
                InstallBackupReticle(nativeTree);
            ModLog.Info("[SOSNA_FCS] UseDeltaD=" + fcs.UseDeltaD + " ActiveDeltaD=" + fcs.ActiveDeltaD + " stabMode=" + fcs.CurrentStabMode + " pointStabVertical=" + fcs.PointStabIncludesVertical + " gateAngle=" + fcs.FireGateAngle + " backupReticle=" + (backupFile ?? "none"));
            // Accurate Delta-D holds AimPoint. Vector-mode input updates only
            // AimWorldVector, so the following native update undoes every input.
            // Use point-mode input with point-mode stabilization as one system.
            fcs.CurrentStabMode = StabilizationMode.WorldPoint;
            var initialDirection = fcs.AimWorldVector.sqrMagnitude > .01f ? fcs.AimWorldVector.normalized : PhysicalGunDirection();
            SetPrivate(fcs, "<AimPoint>k__BackingField", day.slot.transform.position + initialDirection * fcs.CurrentRange);
            SetPrivate(fcs, "_originalSuperelevationMode", true);
            SetPrivate(fcs, "_originalSuperleadMode", true);
            SetPrivate(fcs, "_originalMainOpticAlign", OpticAlignment.Fixed);
            SetPrivate(fcs, "_fixParallaxForVectorMode", true);
            ConfigureFireGate();
            IsolateGunnerSlots();
            SosnaDefaultSight.Refresh(day.slot);
            foreach (var old in GetComponentsInChildren<SightInteriorFix>(true))
                old.enabled = false;
            vehicleRenderers = GetComponentsInChildren<Renderer>(true).Where(IsVehicleMesh).ToArray();
            var active = CameraSlot.ActiveInstance;
            selectedSight = OwnSlot(active) ? active : null;
            if (OwnSlot(active) && CameraManager.Instance != null)
            {
                if (active.VisionType == NightVisionType.Thermal && GHPC.Thermals.FLIRCamera.Instance != null)
                    CameraSlot.SetActiveSlot(active);
                CameraManager.Instance.UpdateLightMode(active.VisionType);
                active.ForceUpdateFov();
            }

            ModLog.Info("[SOSNA] thermal=nativeDefault resolution=1920x1080 commanderOpticalZoom=1 backupSlots=" + backups.Count + " poseBeforeNativeFLIR=1 overlayReticles=1");
        }

        internal void ConfigureFireGate()
        {
            // Keep the existing mount-based behaviour for AI-controlled vehicles.
            ModLog.Info("[SOSNA_GATE] replacing sight reference=" + (fcs.FireGateOverrideTransform != null ? Hierarchy(fcs.FireGateOverrideTransform) : "none") + " angle=" + fcs.FireGateAngle + " originalGates=" + (fcs.GatedAimablePlatforms?.Length ?? 0) + " weaponMounts=" + (fcs.Mounts?.Length ?? 0));
            fcs.FireGateOverrideTransform = null;
            if (fcs.Mounts != null && fcs.Mounts.Length > 0)
                fcs.GatedAimablePlatforms = fcs.Mounts.Where(m => m != null).ToArray();
        }

        internal void SetPlayerGate(bool owned)
        {
            if (fcs == null)
                return;
            if (owned)
            {
                if (!savedGateAngle.HasValue)
                    savedGateAngle = fcs.FireGateAngle;
                // Firing gate (zashchitnaya strel'ba): keep the native threshold
                // (GHPC TPD/Sosna uses 0.0286 deg ~ 0.5 mrad). The previous mod
                // set 180 deg here, which silently disabled the gate for players.
                float gate = savedGateAngle.Value > 0f ? savedGateAngle.Value : 0.0286f;
                // Native 0.0286 deg (~0.5 mrad) is too tight for a stabilized
                // sight on rough ground: tiny hull transients latch the gate and
                // block firing. Loosen the player gate; still blocks real
                // misalignment only.
                if (gate < 0.15f)
                    gate = 0.15f;
                if (Mathf.Abs(fcs.FireGateAngle - gate) > 0.00001f)
                    fcs.FireGateAngle = gate;
                if (fcs.Mounts != null && fcs.Mounts.Length > 0 && (fcs.GatedAimablePlatforms == null || fcs.GatedAimablePlatforms.Length == 0))
                    fcs.GatedAimablePlatforms = fcs.Mounts;
            }
            else if (savedGateAngle.HasValue)
            {
                fcs.FireGateAngle = savedGateAngle.Value;
                savedGateAngle = null;
            }
        }

        internal void TraceShot(WeaponSystem weapon, bool result)
        {
            if (!ModLog.Verbose || weapon.FCS == null || Time.unscaledTime < nextShotLog)
                return;
            nextShotLog = Time.unscaledTime + .75f;
            var muzzle = weapon.MuzzleIdentity;
            var solution = weapon.FCS.CompensatedWeaponAimPoint(weapon.FCS.SuperleadWeapon);
            var error = muzzle != null ? Vector3.Angle(muzzle.forward, solution - muzzle.position) : -1f;
            ModLog.Trace("[SOSNA_FIRE] result=" + result + " slot=" + (CameraSlot.ActiveInstance != null ? CameraSlot.ActiveInstance.name : "external") + " blocked=" + weapon.FCS.FiringBlocked + " range=" + weapon.FCS.CurrentRange + " boreErrorDeg=" + error.ToString("F3"));
        }

        void ConfigureOptic(UsableOptic optic)
        {
            SetPrivate(optic, "_waitLaser", new WaitForSeconds(.15f));
            optic.RangeBlinkInterval = .1f;
            optic.OverrideRangeLimits = new Vector2(25, 5000);
            SetPrivate(optic, "<HasOverrideRangeLimits>k__BackingField", true);
            optic.Alignment = OpticAlignment.Fixed;
            optic.RotateElevation = false;
            optic.RotateAzimuth = false;
            optic.Mounts = new AimablePlatform[0];
            optic.UseRotationForShake = false;
            optic.CantCorrect = false;
            optic.LevelTransform = frame;
            optic.ForceHorizontalReticleAlign = true;
            optic.slot.NightSightAtNightOnly = false;
            optic.slot.VibrationShakeMultiplier = 0;
            optic.slot.AdditiveJiggler = null;
            if (optic == day)
                optic.slot.VibrationBlurScale = 0f;
            if (optic == night)
            {
                optic.LocalElevationLimits = day.LocalElevationLimits;
                optic.LocalAzimuthLimits = day.LocalAzimuthLimits;
                optic.CantCorrectMaxSpeed = day.CantCorrectMaxSpeed;
            }
        }

        void StabilizeView(UsableOptic optic)
        {
            optic.Alignment = OpticAlignment.Fixed;
            var direction = wasPlayerOwned ? SightDirection(optic.slot.transform.position) : PhysicalGunDirection();
            if (direction.sqrMagnitude > .01f)
                optic.slot.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            if (wasPlayerOwned)
                ClampViewPitch(optic.slot.transform);
        }

        void PlaceBackup(CameraSlot slot)
        {
            var pupil = slot.transform;
            pupil.position = Position(slot, DayWindow + WindowNormal * .035f);
            var sight = SightDirection(pupil.position);
            if (sight.sqrMagnitude > .01f)
                pupil.rotation = Quaternion.LookRotation(sight, Vector3.up);
            ClampViewPitch(pupil);
        }

        internal bool IsDaySlot(CameraSlot slot) => day != null && slot == day.slot;
        internal bool IsGunnerOpticActive
        {
            get
            {
                var slot = CameraSlot.ActiveInstance;
                return slot != null && (slot == day?.slot || slot == night?.slot) && ScopeView();
            }
        }

        // Keep the gunner-only HUD predicate separate. Neither the commander
        // observation camera nor an arbitrary interior slot is a firing sight.
        internal bool IsFiringSightActive
        {
            get
            {
                var slot = CameraSlot.ActiveInstance;
                if (!enabled || failed || slot == null || !IsPlayerVehicle() || !ScopeView() || !CanAim(PlayerInput.Instance))
                    return false;
                if (commanders.Contains(slot))
                    return commanderOverride == fcs && commanderOwner == this;
                // A slot can remain selected while the camera has detached.
                return CameraManager.MainCam.transform.parent == slot.transform && CanAlignPupil(CameraManager.Instance?.CameraFollow) && (slot == day.slot || slot == night.slot || backups.Contains(slot));
            }
        }

        string ActiveViewName()
        {
            var slot = CameraSlot.ActiveInstance;
            if (slot == null || !ScopeView())
                return "external";
            if (backups.Contains(slot))
                return "1A40";
            if (commanders.Contains(slot))
                return "commander";
            return slot == night.slot ? "gunner-thermal" : "gunner-day";
        }

        internal Vector3 PhysicalGunDirection()
        {
            if (mainWeapon == null || mainWeapon.MuzzleIdentity == null)
                mainWeapon = fcs.LinkedWeaponSystems?.FirstOrDefault(w => w != null && w.MuzzleIdentity != null);
            return mainWeapon != null ? mainWeapon.MuzzleIdentity.forward : (poseRoot != null ? poseRoot.forward : frame.forward);
        }

        bool IsPlayerVehicle() => PlayerInput.Instance != null && PlayerInput.Instance.CurrentPlayerUnit == (vehicle != null ? vehicle : vehicle = GetComponent<Vehicle>());
        Vector3 SightDirection(Vector3 origin)
        {
            if (!fcs.StabsActive)
                return PhysicalGunDirection();
            if (fcs.CurrentStabMode == StabilizationMode.WorldPoint && fcs.ActiveDeltaD)
            {
                var direction = fcs.AimPoint - origin;
                if (direction.sqrMagnitude > 1f)
                    return direction;
            }

            return fcs.AimWorldVector;
        }

        internal void SynchronizeOwnership()
        {
            bool owned = IsPlayerVehicle();
            SetPlayerGate(owned);
            if (owned && (!ownershipKnown || !wasPlayerOwned))
            {
                var optic = CameraSlot.ActiveInstance == night.slot ? night : day;
                fcs.ReferenceTransform = optic.slot.transform;
                // Keep the new vehicle's current sight direction and discard
                // pending input and the AI's previous tracking correction.
                var direction = fcs.StabsActive && fcs.AimWorldVector.sqrMagnitude > .5f ? fcs.AimWorldVector : PhysicalGunDirection();
                fcs.ZeroOutLead();
                SetPrivate(fcs, "_trackingEnabled", false);
                SetPrivate(fcs, "_leadUpdatesLocked", false);
                SetPrivate(fcs, "_lastAngleAdjust", Vector2.zero);
                SetPrivate(fcs, "_laseQueued", false);
                AimOverrideFrames.SetValue(fcs, 0);
                SetOverriding.Invoke(fcs, new object[] { false });
                if (fcs.StabsActive)
                    fcs.SetAimWorldPosition(optic.slot.transform.position + direction * fcs.CurrentRange);
                else
                    fcs.SetAimVector(direction, true);
                ModLog.Info("[SOSNA_TAKEOVER] reset carried tracking state for " + name);
            }

            if (!owned && wasPlayerOwned)
            {
                selectedSight = null;
                SetPrivate(fcs, "_laseQueued", false);
                UpdateBackupPresentation(false);
                scopeCanvas.Hide();
                targetBox.Clear();
                foreach (var volume in thermalVolumes)
                    if (volume != null)
                        volume.enabled = false;
                StopShotTracking();
                ReleaseLock("lost vehicle");
                ReleaseCommander();
                fcs.ReferenceTransform = day.slot.transform;
            }

            wasPlayerOwned = owned;
            ownershipKnown = true;
        }

        internal void ConfigureDayAA()
        {
            // Keep the native AA/projection. Vegetation must cull against the
            // same stable camera pose, rather than replacing post processing.
            RestoreDayAA();
        }

        void RestoreDayAA()
        {
            if (dayAaLayer != null)
            {
                dayAaLayer.antialiasingMode = dayAaOriginal;
                dayAaLayer.ResetHistory();
                if (dayAaCamera != null)
                    dayAaCamera.ResetProjectionMatrix();
            }

            dayAaLayer = null;
            dayAaCamera = null;
        }

        internal static SosnaFireControl CommanderControl(NativeCameraFollow follow = null)
        {
            var slot = CameraSlot.ActiveInstance;
            if (slot == null)
                return null;
            var control = slot.GetComponentInParent<SosnaFireControl>(true);
            return control != null && control.CommanderView(follow ?? CameraManager.Instance?.CameraFollow) ? control : null;
        }

        bool CommanderView(NativeCameraFollow follow)
        {
            var slot = CameraSlot.ActiveInstance;
            if (!enabled || !installed || failed || slot == null || !commanders.Contains(slot) || slot.VisionType != NightVisionType.Thermal || follow == null || !follow.IsCommanderMode || follow.UsingBinoculars || follow.IsInFreeFlyMode || CanAlignPupil(follow) || AarController.InAar || AarController.ShowXray)
                return false;
            var camera = CameraManager.MainCam;
            if (camera == null || camera != follow.BufferedCamera || follow.TargetObject != slot.transform)
                return false;
            var thermal = GHPC.Thermals.FLIRCamera.Instance;
            return thermal == null || thermal.isActiveAndEnabled;
        }

        void OnSlotChanged(CameraSlot slot)
        {
            // Lase() queues the ray until the native LateUpdate. If the player
            // left this sight in between, never cast that request from a new one.
            if (installed && fcs != null && IsPlayerVehicle() && selectedSight != null && selectedSight != slot)
                SetPrivate(fcs, "_laseQueued", false);
            selectedSight = OwnSlot(slot) ? slot : null;
            holdingCommanderPoint = false;
            scopeCanvas.Bookmark.Clear();
            ReleaseLock("slot changed");
            if (commanderOverride != null && !commanders.Contains(slot))
                ReleaseCommander();
            UpdateBackupPresentation(false);
            if (!installed || fcs == null || !IsPlayerVehicle() || !OwnSlot(slot))
                return;
            // A traverse history in the previous camera's coordinate system
            // must not shift a newly selected view's first measured point.
            fcs.ZeroOutLead();
            SetPrivate(fcs, "_lastAngleAdjust", Vector2.zero);
            if (!commanders.Contains(slot))
                RefreshLaserPose(fcs);
        }

        internal void ReleaseCommander()
        {
            holdingCommanderPoint = false;
            if (commanderOwner == this)
                commanderOwner = null;
            if (commanderOverride != null)
            {
                AimOverrideFrames.SetValue(commanderOverride, 0);
                SetOverriding.Invoke(commanderOverride, new object[] { false });
                commanderOverride = null;
            }

            if (installed && fcs != null && day != null && night != null)
            {
                var optic = CameraSlot.ActiveInstance == night.slot ? night : day;
                var active = CameraSlot.ActiveInstance;
                var reference = active != null && backups.Contains(active) ? active.transform : optic.slot.transform;
                fcs.ReferenceTransform = reference;
                if (commanders.Any(slot => slot != null && slot.PairedOptic != null && slot.PairedOptic == fcs.MainOptic))
                    fcs.NotifyActiveOpticChanged(optic);
                if (laser != null)
                    laser.SetPositionAndRotation(reference.position, reference.rotation);
            }
        }

        internal static void ReleaseInactiveCommander()
        {
            if (commanderOwner != null)
                commanderOwner.ReleaseCommander();
        }

        internal void RefreshLaserPose(FireControlSystem system)
        {
            if (!installed || system == null || system != fcs || laser == null || day == null || night == null)
                return;
            var active = CameraSlot.ActiveInstance;
            var camera = CameraManager.MainCam;
            if (camera != null && commanderOverride == fcs && IsPlayerVehicle() && CommanderView(CameraManager.Instance?.CameraFollow))
            {
                active.transform.position = Position(active, CommanderWindow);
                camera.transform.position = active.transform.position;
                if (commanderOverride == fcs)
                    ClampViewPitch(camera.transform);
                laser.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                fcs.ReferenceTransform = laser;
                return;
            }

            Transform reference;
            if (active != null && backups.Contains(active) && IsPlayerVehicle())
            {
                PlaceBackup(active);
                reference = active.transform;
            }
            else
            {
                var optic = active == night.slot ? night : day;
                Place(optic, optic == night ? ThermalWindow + WindowNormal * .035f : DayWindow + WindowNormal * .035f);
                reference = optic.slot.transform;
                var direction = SightDirection(reference.position);
                if (direction.sqrMagnitude > .01f)
                    reference.rotation = Quaternion.LookRotation(direction, Vector3.up);
                if (wasPlayerOwned)
                    ClampViewPitch(reference);
            }

            fcs.ReferenceTransform = reference;
            laser.SetPositionAndRotation(reference.position, reference.rotation);
        }

        internal void BindGuidance(MissileGuidanceUnit guidance)
        {
            if (guidanceAim == null)
                return;
            guidance.AimElement = guidanceAim;
            guidance.ResetAimOnLaunch = false;
        }

        internal void RefreshGuidancePose(MissileGuidanceUnit guidance)
        {
            if (!installed || guidanceAim == null || guidance.AimElement != guidanceAim)
                return;
            var active = CameraSlot.ActiveInstance;
            var optic = active == night.slot ? night : day;
            var reference = optic.slot.transform;
            Place(optic, optic == night ? ThermalWindow + WindowNormal * .035f : DayWindow + WindowNormal * .035f);
            if (IsPlayerVehicle() && CommanderView(CameraManager.Instance?.CameraFollow))
                reference = CameraManager.MainCam.transform;
            var direction = SightDirection(reference.position);
            if (direction.sqrMagnitude > .01f)
                guidanceAim.SetPositionAndRotation(reference.position, Quaternion.LookRotation(direction, Vector3.up));
        }

        bool CanAim(PlayerInput input)
        {
            if (input == null || !input.AllowPlayerStrictLiveInput || !input.PlayerCanControlGunnerNow || fcs == null || fcs.FcsFault || vehicle == null || vehicle.Neutralized || input.CurrentPlayerUnit != vehicle)
                return false;
            var crew = input.CurrentPlayerCrewBrain;
            var weapons = crew?.WeaponsModule;
            return weapons?.ActiveWeapon != null && weapons.ActiveWeapon.FCS == fcs && !crew.Suspended && !crew.Incapacitated && !weapons.AimLockedOutManually && !weapons.BusyRestocking;
        }

        internal void RememberCommanderPoint()
        {
            if (commanderOverride != fcs || commanderOwner != this || lockedTarget != null || fcs.ReferenceTransform != laser || !fcs.UseDeltaD || !IsFiringSightActive)
                return;
            commanderPoint = fcs.AimPoint;
            commanderForward = laser.forward;
            holdingCommanderPoint = true;
        }

        internal void AimCommander(GHPC.Player.PlayerInput input)
        {
            if (!CanAim(input) || !CommanderView(CameraManager.Instance?.CameraFollow))
            {
                if (commanderOverride != null)
                    ReleaseCommander();
                return;
            }

            var weapons = input.CurrentPlayerCrewBrain.WeaponsModule;
            commanderOverride = fcs;
            commanderOwner = this;
            RefreshLaserPose(fcs);
            var paired = CameraSlot.ActiveInstance.PairedOptic;
            if (paired != null && fcs.MainOptic != paired)
                fcs.NotifyActiveOpticChanged(paired);
            weapons.NotifyAimOverride(weapons.ActiveWeapon.Role);
            if (lockedTarget != null)
                return;
            // The native free-look input uses an intermediate cursor point.
            // Project the actual reticle at the range accepted by GHPC, using
            // the same origin as DoLase. Keep crew restrictions and mount slew.
            if (!fcs.StabsActive || fcs.CurrentStabMode != StabilizationMode.WorldPoint || fcs.CurrentRange <= 0f)
            {
                holdingCommanderPoint = false;
                weapons.SetAimVector(weapons.ActiveWeapon.Role, laser.forward);
                return;
            }

            if (!fcs.ActiveDeltaD || fcs.IsInManualMode)
                holdingCommanderPoint = false;
            // Translation with no change of look direction must leave the last
            // ranged point in world space. A deliberate pan selects a new point.
            var toPoint = commanderPoint - laser.position;
            if (holdingCommanderPoint && (laser.forward - commanderForward).sqrMagnitude < 1e-12f && Vector3.Dot(toPoint, laser.forward) >= Mathf.Max(1f, fcs.RegisteredRangeLimits.x) && !LimitDirection(toPoint, out _))
            {
                var view = CameraManager.MainCam.transform;
                view.rotation = Quaternion.LookRotation(toPoint, Vector3.up);
                laser.rotation = view.rotation;
            }
            else
                commanderPoint = laser.position + laser.forward * fcs.CurrentRange;
            commanderForward = laser.forward;
            weapons.SetAimPosition(weapons.ActiveWeapon.Role, commanderPoint);
        }

        static void SetPrivate(object obj, string name, object value)
        {
            var field = obj.GetType().GetField(name, Private);
            if (field != null)
                field.SetValue(obj, value);
        }

        static bool GetPrivateBool(object obj, string name)
        {
            var field = obj.GetType().GetField(name, Private);
            if (field == null)
                return false;
            var value = field.GetValue(obj);
            return value is bool && (bool)value;
        }

        static string Hierarchy(Transform t)
        {
            return t.parent == null ? t.name : Hierarchy(t.parent) + "/" + t.name;
        }

        static void ApplyReticle(UsableOptic optic, ReticleSO tree)
        {
            var extra = typeof(UsableOptic).GetField("AdditionalReticleMeshes", Private);
            var previous = extra.GetValue(optic) as ReticleMesh[];
            if (previous != null)
                foreach (var mesh in previous)
                    if (mesh != null && mesh != optic.reticleMesh)
                        mesh.gameObject.SetActive(false);
            extra.SetValue(optic, new ReticleMesh[0]);
            SosnaReticle.Apply(optic.reticleMesh, tree);
            SuppressNativeReticle(optic.reticleMesh);
        }

        internal static void SuppressNativeReticle(ReticleMesh mesh)
        {
            // UsableOptic can re-enable its renderer during activation. Keep its
            // alignment/light machinery, but give that renderer no drawable geometry.
            var renderer = mesh.GetComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = new Mesh
            {
                name = "B3A empty native reticle; screen overlay owns strokes"
            };
            renderer.enabled = false;
            renderer.forceRenderingOff = true;
        }

        void MakeThermal(CameraSlot slot, UsableOptic optic, CameraSlot donor)
        {
            foreach (var volume in slot.GetComponentsInChildren<PostProcessVolume>(true))
                if (!thermalVolumes.Contains(volume) && !replacedNightVolumes.Contains(volume))
                {
                    volume.enabled = false;
                    replacedNightVolumes.Add(volume);
                }

            slot.VisionType = NightVisionType.Thermal;
            slot.DefaultFov = 6.75f;
            slot.OtherFovs = new[]
            {
                2.25f,
                1.125f
            };
            slot.fovAspect = false;
            slot.AllowFreeZoom = true;
            slot.WrapFovLevels = false;
            slot.NightSightAtNightOnly = false;
            slot.OverrideFLIRResolution = true;
            slot.FLIRWidth = 1920;
            slot.FLIRHeight = 1080;
            slot.FLIRFilterMode = FilterMode.Bilinear;
            slot.FLIRBlitMaterialOverride = null;
            slot.SpriteType = CameraSpriteManager.SpriteType.DefaultScope;
            slot.BaseBlur = 0;
            slot.VibrationBlurScale = 0;
            slot.VibrationShakeMultiplier = 0;
            slot.AdditiveJiggler = null;
            slot.CanToggleFlirPolarity = true;
            slot.DoMechanicalFLIR = false;
            if (optic != null)
            {
                if (optic.post != null)
                    optic.post.enabled = false;
                if (optic.AltNightPost != null)
                    optic.AltNightPost.enabled = false;
                foreach (var volume in optic.postAdditional)
                    if (volume != null)
                        volume.enabled = false;
                optic.post = null;
                optic.AltNightPost = null;
                optic.postAdditional = new PostProcessVolume[0];
            }
        // Use the native default FLIR pass. Scene donors can be modified by
        // unrelated mods and can carry green intensifier tint or low resolution.
        }

        void AddCommanderReticle(CameraSlot slot, ReticleSO tree)
        {
            var go = new GameObject("B3A commander Sosna display");
            go.SetActive(false);
            go.transform.SetParent(slot.transform, false);
            var meshGo = new GameObject("Reticle Mesh");
            meshGo.layer = day.reticleMesh.gameObject.layer;
            meshGo.transform.SetParent(go.transform, false);
            var mesh = meshGo.AddComponent<ReticleMesh>();
            mesh.reticleSO = tree;
            var optic = go.AddComponent<UsableOptic>();
            optic.Transform = slot.transform;
            optic.slot = slot;
            optic.RegisterAtStart = false;
            optic.FCS = null;
            optic.Alignment = OpticAlignment.Fixed;
            optic.Mounts = new AimablePlatform[0];
            optic.RegisteredAmmoTypes = new GHPC.Weaponry.AmmoCodexScriptable[0];
            optic.reticleMesh = mesh;
            optic.postAdditional = new PostProcessVolume[0];
            optic.OtherRangeBlinkText = new TMPro.TMP_Text[0];
            meshGo.GetComponent<SkinnedMeshRenderer>().forceRenderingOff = true;
            var fovItems = typeof(UsableOptic).GetField("FovLimitedItems", Private);
            fovItems.SetValue(optic, Array.CreateInstance(fovItems.FieldType.GetElementType(), 0));
            go.SetActive(true);
        }

        void Place(UsableOptic optic, Vector3 source)
        {
            // Preserve native stabilized rotation; only relocate the entrance pupil.
            var position = Position(optic.slot, source);
            var camera = optic.slot.transform;
            if (optic.Transform != null && camera != optic.Transform && camera.IsChildOf(optic.Transform))
                optic.Transform.position = position;
            camera.position = position;
            if (optic.Transform != null && camera != optic.Transform && !camera.IsChildOf(optic.Transform))
                optic.Transform.position = position;
        }

        void Capture(CameraSlot slot, Vector3 source)
        {
            if (poseRoot != null)
                anchorPositions[slot] = poseRoot.InverseTransformPoint(frame.TransformPoint(source));
        }

        Vector3 Position(CameraSlot slot, Vector3 source)
        {
            return poseRoot != null && anchorPositions.TryGetValue(slot, out var local) ? poseRoot.TransformPoint(local) : frame.TransformPoint(source);
        }

        bool OwnSlot(CameraSlot slot)
        {
            return slot != null && (day != null && slot == day.slot || night != null && slot == night.slot || commanders.Contains(slot) || backups.Contains(slot));
        }

        bool ScopeView()
        {
            var slot = CameraSlot.ActiveInstance;
            var main = CameraManager.MainCam;
            if (!installed || !OwnSlot(slot) || main == null || AarController.InAar || AarController.ShowXray)
                return false;
            var manager = CameraManager.Instance;
            if (manager != null && manager.CameraFollow != null && (manager.CameraFollow.UsingBinoculars || manager.CameraFollow.IsInFreeFlyMode))
                return false;
            if (commanders.Contains(slot))
                return CommanderView(manager?.CameraFollow);
            if (manager != null && !slot.AllowFreeLook && !manager.ExteriorMode)
                return true;
            // A selected slot can remain set while the player camera is detached
            // or observing externally. Selection alone is not an optic render.
            return (main.transform.position - slot.transform.position).sqrMagnitude < .64f;
        }

        static bool IsVehicleMesh(Renderer r)
        {
            // A UsableOptic may contain window/housing meshes as well as the
            // reticle. Excluding its entire subtree leaves glass in the eye.
            return r != null && (r is MeshRenderer || r is SkinnedMeshRenderer) && r.GetComponentInParent<ReticleMesh>() == null && r.GetComponentInParent<Canvas>() == null;
        }

        static bool TransparentSurface(Renderer r)
        {
            return r.sharedMaterials.Any(m => m != null && (m.renderQueue >= 2450 || m.GetTag("RenderType", false, "").IndexOf("Transparent", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        void BeforeDraw(Camera camera)
        {
            if (!renderPasses.Contains(camera))
                return;
            // Optic/native view scripts can update renderer state between
            // culling and drawing. Reassert only the currently scoped pass.
            foreach (var pair in hidden)
                if (pair.Key != null)
                {
                    if (pair.Value.Shadow == ShadowCastingMode.Off || TransparentSurface(pair.Key))
                        pair.Key.forceRenderingOff = true;
                    else
                        pair.Key.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }

            foreach (var optic in new[]
            {
                day,
                night
            }

            )
                if (optic != null && optic.reticleMesh != null)
                {
                    var r = optic.reticleMesh.GetComponent<Renderer>();
                    if (r != null)
                        r.forceRenderingOff = true;
                }
        }

        void BeforeRender(Camera camera)
        {
            if (!ScopeView())
                return;
            ConfigureDayAA();
            var flir = GHPC.Thermals.FLIRCamera.Instance;
            if (camera != CameraManager.MainCam && (flir == null || camera != flir.GetComponent<Camera>()))
                return;
            if (hidden.Count > 0 && hiddenFrame != Time.frameCount)
                RestoreRendering();
            hiddenFrame = Time.frameCount;
            if (!renderPasses.Add(camera))
                return;
            if (vehicleRenderers == null)
                return;
            // Keep the shadow caster present during all passes. Toggling
            // forceRenderingOff also toggled shadows and caused visible pops.
            foreach (var renderer in vehicleRenderers)
                if (renderer != null)
                {
                    if (backups.Contains(CameraSlot.ActiveInstance))
                    {
                        // Preserve the real surround, hull and gun visible from
                        // this port. Only remove the opaque turret/window mesh.
                        if (renderer.transform.IsChildOf(CameraSlot.ActiveInstance.transform) || !IsBackupBlocker(renderer))
                            continue;
                    }

                    if (!hidden.ContainsKey(renderer))
                        hidden.Add(renderer, new RenderState { Shadow = renderer.shadowCastingMode, Off = renderer.forceRenderingOff });
                    if (hidden[renderer].Shadow == ShadowCastingMode.Off || TransparentSurface(renderer))
                        renderer.forceRenderingOff = true;
                    else
                        renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
        }

        static bool IsBackupBlocker(Renderer r)
        {
            var mesh = r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
            return r.name == "bone_turret" || (mesh != null && mesh.name == "bone_turret");
        }

        void AfterRender(Camera camera)
        {
            if (renderPasses.Remove(camera) && renderPasses.Count == 0)
                RestoreRendering();
        }

        void RestoreRendering()
        {
            foreach (var pair in hidden)
                if (pair.Key != null)
                {
                    pair.Key.shadowCastingMode = pair.Value.Shadow;
                    pair.Key.forceRenderingOff = pair.Value.Off;
                }

            hidden.Clear();
            renderPasses.Clear();
        }

        void MountBackupReticle(Transform graticule, CameraSlot slot)
        {
            graticule.SetParent(slot.transform, false);
            graticule.localPosition = nativeReticleLocalPos;
            graticule.localRotation = nativeReticleLocalRot;
            var scale = slot.transform.lossyScale;
            graticule.localScale = new Vector3(Mathf.Abs(scale.x) > .000001f ? nativeReticleWorldScale.x / scale.x : 1f, Mathf.Abs(scale.y) > .000001f ? nativeReticleWorldScale.y / scale.y : 1f, Mathf.Abs(scale.z) > .000001f ? nativeReticleWorldScale.z / scale.z : 1f);
        }

        void InstallBackupReticle(ReticleSO nativeTree)
        {
            if (nativeTree == null || backups.Count == 0 || day == null || day.reticleMesh == null)
                return;
            var go = new GameObject("B3A 1A40 native reticle");
            go.SetActive(false);
            ReticleSO tree = null;
            try
            {
                MountBackupReticle(go.transform, backups[0]);
                go.layer = day.reticleMesh.gameObject.layer;
                var renderer = go.AddComponent<SkinnedMeshRenderer>();
                var mesh = go.AddComponent<ReticleMesh>();
                // The artwork is read-only. Copy the lists without serializing
                // their managed references. Each mesh owns its alignment bones.
                tree = ScriptableObject.CreateInstance<ReticleSO>();
                tree.planes.AddRange(nativeTree.planes);
                tree.lights.AddRange(nativeTree.lights);
                tree.name = "B3A 1A40 native";
                mesh.reticleSO = tree;
                mesh.smoothTime = .04f;
                mesh.maxSpeed = 100000f;
                // Generate before enabling. Native OnEnable reuses a populated
                // renderer, including when the slot starts inactive.
                mesh.Load();
                if (renderer.sharedMesh == null || renderer.sharedMesh.vertexCount == 0)
                    throw new InvalidDataException("empty 1A40 reticle mesh");
                // Keep the rotating range scale. The weapon already applies
                // the vertical correction, so the crosshair stays centred.
                var field = typeof(ReticleMesh).GetField("alignFPTs", Private);
                var align = field?.GetValue(mesh) as System.Collections.IDictionary;
                if (align == null)
                    throw new InvalidDataException("reticle alignment unavailable");
                align.Remove(ReticleTree.GroupBase.Alignment.VerticalRange);
                renderer.enabled = false;
                go.SetActive(true);
                backupRenderer = renderer;
                backupReticle = mesh;
                backupTree = tree;
                ModLog.Info("[SOSNA_BACKUP] native 1A40 reticle ready from " + nativeTree.name);
            }
            catch (Exception e)
            {
                go.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(go);
                    if (tree != null)
                        Destroy(tree);
                }
                else
                {
                    DestroyImmediate(go);
                    if (tree != null)
                        DestroyImmediate(tree);
                }

                ModLog.Info("[SOSNA_BACKUP] using local artwork for backup sight: " + e.Message);
            }
        }

        void UpdateReferenceVelocity()
        {
            if (fcs == null)
                return;
            // Use exactly the Rigidbody that the firing WeaponSystem adds to
            // the muzzle velocity (GetComponentInParent<Rigidbody>()), not the
            // FCS's own CurrentWeaponSystem, which can differ from the weapon
            // the player actually fires. If the firing weapon has no rigidbody,
            // projectiles get zero platform velocity and we must NOT subtract
            // chassis speed.
            WeaponSystem ws = null;
            var input = PlayerInput.Instance;
            if (input != null && input.CurrentPlayerWeapon != null)
                ws = input.CurrentPlayerWeapon.Weapon;
            if (ws == null)
                ws = fcs.CurrentWeaponSystem;
            if (ws == null && fcs.LinkedWeaponSystems != null && fcs.LinkedWeaponSystems.Length > 0)
                ws = fcs.LinkedWeaponSystems[0];
            Rigidbody rb = ws != null ? ws.GetComponentInParent<Rigidbody>() : null;
            // No low-pass: a rigidbody velocity is already smooth, and the
            // 0.12s lag previously made the lead wrong while accelerating or
            // turning (the exact moving-vs-moving cases that miss).
            referenceVelocity = rb != null ? rb.velocity : Vector3.zero;
        }

        void EngageLock(Vehicle target)
        {
            holdingCommanderPoint = false;
            UpdateReferenceVelocity();
            lockedTarget = target;
            lockLostTime = 0f;
            lockOffset = Vector3.zero;
            lockVelocity = Vector3.zero;
            lockVelValid = false;
            lockLeadLogged = false;
            lockLeadVectorLogged = false;
            lockEngagedTime = Time.time;
            lockVisualVelocity = Vector3.zero;
            lockVisualValid = false;
            lockCommanderOffset = Quaternion.identity;
            lockCommanderLastRot = Quaternion.identity;
            lockCommanderInit = false;
            if (targetBox.WorldCenter(target, out var center))
            {
                lockLastCenter = center;
                lockLastCenterTime = Time.time;
            }

            if (fcs != null)
            {
                lockLastSetAim = fcs.AimPoint;
                fcs.ZeroOutLead();
                if (ModLog.Verbose)
                    ModLog.Trace("[SOSNA_LOCK] engaged lead tracking for " + (target != null ? target.name : "null"));
            }

            ModLog.Info("[SOSNA_LOCK] lock " + (target != null ? target.name : "null") + " autoTrack=1 softBox=1 lead=targetRate");
        }

        void ReleaseLock(string reason)
        {
            if (fcs != null && lockedTarget != null)
                RestoreNativeLeadExtras();
            if (lockedTarget != null)
            {
                ModLog.Info("[SOSNA_LOCK] " + reason + " " + lockedTarget.name);
                if (fcs != null && IsPlayerVehicle())
                    fcs.ZeroOutLead();
            }

            lockedTarget = null;
            lockLostTime = 0f;
            lockVelocity = Vector3.zero;
            lockVelValid = false;
            lockOffset = Vector3.zero;
            lockLeadLogged = false;
            lockLeadVectorLogged = false;
            lockVisualVelocity = Vector3.zero;
            lockVisualValid = false;
            lockCommanderOffset = Quaternion.identity;
            lockCommanderLastRot = Quaternion.identity;
            lockCommanderInit = false;
        }

        void UpdateLockTracking()
        {
            if (lockedTarget == null || fcs == null || !installed)
                return;
            if (!IsPlayerVehicle())
            {
                ReleaseLock("lost vehicle");
                return;
            }

            // Auto-track in the gunner thermal view and in the commander's
            // hunter-killer thermal view; the player can still move the
            // crosshair inside the lock box.
            bool commander = CommanderView(CameraManager.Instance?.CameraFollow);
            bool gunnerThermal = CameraSlot.ActiveInstance == night?.slot && ScopeView();
            if (lockedTarget.Neutralized || !HasPlayerLock(fcs) || (!commander && !gunnerThermal))
            {
                ReleaseLock("target or view unavailable");
                return;
            }

            if (!targetBox.WorldCenter(lockedTarget, out var center))
                return;
            float now = Time.time, dt = now - lockLastCenterTime;
            // The target's visible centre movement is the ground truth for the
            // point we keep on the reticle; its Chassis.Rigidbody.velocity is
            // kept only as a cross-check/fallback. AI/non-physical targets can
            // report a rigidbody velocity that does not match their actual
            // on-screen movement.
            var trb = lockedTarget.Chassis != null ? lockedTarget.Chassis.Rigidbody : null;
            Vector3 rbVel = trb != null ? trb.velocity : Vector3.zero;
            if (dt > 0.0001f && dt < 0.5f)
            {
                Vector3 instant = (center - lockLastCenter) / dt;
                if (instant.sqrMagnitude > 250f * 250f)
                    instant = Vector3.zero;
                lockVisualVelocity = Vector3.Lerp(lockVisualVelocity, instant, 1f - Mathf.Exp(-dt / 0.12f));
                lockVisualValid = true;
            }
            else
            {
                lockVisualVelocity = Vector3.zero;
                lockVisualValid = false;
            }

            lockVelocity = lockVisualValid ? lockVisualVelocity : (trb != null ? rbVel : Vector3.zero);
            lockVelValid = lockVisualValid || trb != null;
            lockLastCenter = center;
            lockLastCenterTime = now;
            if (!lockLeadLogged && lockVelValid && Time.time - lockEngagedTime > .35f)
            {
                lockLeadLogged = true;
                var inp = PlayerInput.Instance;
                WeaponSystem firingWs = inp != null && inp.CurrentPlayerWeapon != null ? inp.CurrentPlayerWeapon.Weapon : null;
                if (firingWs == null)
                    firingWs = fcs.CurrentWeaponSystem;
                Rigidbody fwrb = firingWs != null ? firingWs.GetComponentInParent<Rigidbody>() : null;
                Rigidbody cwrb = fcs.CurrentWeaponSystem != null ? fcs.CurrentWeaponSystem.GetComponentInParent<Rigidbody>() : null;
                ModLog.Info("[SOSNA_LOCK] velocities used=" + lockVelocity.ToString("F2") + " targetRb=" + rbVel.ToString("F2") + " targetVisual=" + lockVisualVelocity.ToString("F2") + " platform=" + referenceVelocity.ToString("F2") + " rel=" + (lockVelocity - referenceVelocity).ToString("F2") + " targetRbOk=" + (trb != null ? 1 : 0) + " firingRb=" + (fwrb != null ? fwrb.velocity.ToString("F2") : "none") + " fcsRb=" + (cwrb != null ? cwrb.velocity.ToString("F2") : "none"));
            }

            if (commander)
            {
                TrackCommanderLock(center);
                return;
            }

            var reference = fcs.ReferenceTransform;
            if (reference == null)
                return;
            // The FCS adjusts its aim point from PlayerInput during Update. Our
            // delta accumulates the gunner's stick/mouse offset (the reticle can
            // move inside the lock box) relative to the auto-tracked target.
            Vector3 delta = fcs.AimPoint - lockLastSetAim;
            if (delta.sqrMagnitude > 100f)
                delta = Vector3.zero;
            Vector3 offset = lockOffset + delta;
            if (targetBox.WorldBounds(lockedTarget, out var bounds))
            {
                Vector3 right = reference.right, up = reference.up;
                Vector3 ar = new Vector3(Mathf.Abs(right.x), Mathf.Abs(right.y), Mathf.Abs(right.z));
                Vector3 au = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
                float halfW = Vector3.Dot(bounds.extents, ar), halfH = Vector3.Dot(bounds.extents, au);
                float ox = Mathf.Clamp(Vector3.Dot(offset, right), -halfW, halfW);
                float oy = Mathf.Clamp(Vector3.Dot(offset, up), -halfH, halfH);
                offset = right * ox + up * oy;
            }

            lockOffset = offset;
            fcs.SetAimWorldPosition(center + lockOffset);
            lockLastSetAim = fcs.AimPoint;
        }

        void OnMainGunFired(AmmoType ammo, LiveRound round)
        {
            if (round == null || fcs == null || !IsPlayerVehicle())
                return;
            bool locked = lockedTarget != null;
            if (locked)
            {
                telemetryCenterValid = targetBox.WorldCenter(lockedTarget, out telemetryCenter);
                telemetryTargetVel = lockVelocity;
                telemetryRound = round;
                telemetryMinDist = float.MaxValue;
                telemetryMinToTarget = Vector3.zero;
                telemetryShotStart = Time.time;
                telemetryFinished = false;
                telemetryActive = telemetryCenterValid;
            }

            Rigidbody rb = telemetryWeapon != null ? telemetryWeapon.GetComponentInParent<Rigidbody>() : null;
            Vector3 plat = rb != null ? rb.velocity : Vector3.zero;
            Vector3 vel = round.transform != null ? round.transform.forward * round.CurrentSpeed : Vector3.zero;
            float range = Mathf.Max(fcs.CurrentRange, 25f);
            float flight = ammo != null ? BallisticComputerRepository.Instance.GetFlightTime(ammo, range) : 0f;
            float drop = ammo != null ? BallisticComputerRepository.Instance.GetFallOfShot(ammo, range) : 0f;
            var cam = CameraManager.MainCam;
            Vector3 gunDir = vel - plat;
            Vector3 cross = Vector3.zero, sol = Vector3.zero;
            float crossAngle = -1f, solAngle = -1f;
            if (gunDir.sqrMagnitude > .01f)
            {
                gunDir.Normalize();
                if (cam != null)
                {
                    cross = cam.transform.forward;
                    if (cross.sqrMagnitude > .01f)
                    {
                        cross.Normalize();
                        crossAngle = Vector3.Angle(gunDir, cross);
                    }
                }

                if (telemetryWeapon != null && telemetryWeapon.MuzzleIdentity != null)
                {
                    Vector3 comp = fcs.CompensatedWeaponAimPoint(fcs.SuperleadWeapon);
                    sol = comp - telemetryWeapon.MuzzleIdentity.position;
                    if (sol.sqrMagnitude > .01f)
                    {
                        sol.Normalize();
                        solAngle = Vector3.Angle(gunDir, sol);
                    }
                }
            }

            ModLog.Info("[SOSNA_SHOT] fired view=" + ActiveViewName() + " locked=" + (locked ? 1 : 0) + " superlead=" + fcs.SuperleadWeapon + " superelev=" + fcs.SuperelevateWeapon + " deltaD=" + fcs.ActiveDeltaD + " stab=" + fcs.CurrentStabMode + " range=" + range.ToString("F0") + " targetRange=" + fcs.TargetRange.ToString("F0") + " drop=" + drop.ToString("F1") + " flight=" + flight.ToString("F2") + " speed=" + round.CurrentSpeed.ToString("F1") + " vel=" + vel.ToString("F2") + " platform=" + plat.ToString("F2") + " crosshairAngleDeg=" + crossAngle.ToString("F2") + " solutionAngleDeg=" + solAngle.ToString("F2") + " targetVel=" + lockVelocity.ToString("F2"));
        }

        void UpdateShotTelemetry()
        {
            if (!telemetryActive || !telemetryCenterValid)
                return;
            if (telemetryRound != null && telemetryRound.transform != null)
            {
                float d = Vector3.Distance(telemetryRound.transform.position, telemetryCenter);
                if (d < telemetryMinDist)
                {
                    telemetryMinDist = d;
                    telemetryMinToTarget = telemetryCenter - telemetryRound.transform.position;
                }

                if (d < 2f)
                {
                    FinishShotTelemetry();
                    return;
                }
            }

            if (Time.time - telemetryShotStart > 4f)
                FinishShotTelemetry();
        }

        void FinishShotTelemetry()
        {
            if (telemetryFinished || !telemetryActive)
                return;
            telemetryFinished = true;
            telemetryActive = false;
            float along = 0f;
            if (telemetryTargetVel.sqrMagnitude > .25f)
                along = Vector3.Dot(telemetryMinToTarget, telemetryTargetVel.normalized);
            ModLog.Info("[SOSNA_SHOT] closest=" + telemetryMinDist.ToString("F1") + "m alongTarget=" + along.ToString("F1") + " atT=" + (Time.time - telemetryShotStart).ToString("F2") + " targetVel=" + telemetryTargetVel.ToString("F2"));
            telemetryRound = null;
        }

        void TrackCommanderLock(Vector3 center)
        {
            var cam = CameraManager.MainCam;
            if (cam == null)
                return;
            var ct = cam.transform;
            Quaternion current = ct.rotation;
            if (!lockCommanderInit)
            {
                lockCommanderOffset = Quaternion.identity;
                lockCommanderLastRot = current;
                lockCommanderInit = true;
                ModLog.Info("[SOSNA_LOCK] commander lock fcs superlead=" + fcs.SuperleadWeapon + " superelev=" + fcs.SuperelevateWeapon + " range=" + fcs.CurrentRange.ToString("F0") + " deltaD=" + fcs.ActiveDeltaD + " stab=" + fcs.CurrentStabMode);
            }

            // PlayerInput/NativeCameraFollow have already applied this frame's
            // mouse rotation to the camera; measure how far it moved from the
            // rotation we commanded last frame. That delta becomes the manual
            // "inside the box" offset while the target itself keeps tracking.
            Quaternion delta = Quaternion.Inverse(lockCommanderLastRot) * current;
            lockCommanderOffset = lockCommanderOffset * delta;
            Vector3 off = lockCommanderOffset.eulerAngles;
            off.x = off.x > 180f ? off.x - 360f : off.x;
            off.y = off.y > 180f ? off.y - 360f : off.y;
            off.z = 0f;
            float dist = Mathf.Max(25f, Vector3.Distance(ct.position, center));
            Vector3 dir = center - ct.position;
            if (dir.sqrMagnitude < 1f)
                return;
            Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float yawMax = 2f, pitchMax = 2f;
            if (targetBox.WorldBounds(lockedTarget, out var bounds))
            {
                Vector3 right = look * Vector3.right, up = look * Vector3.up;
                Vector3 ar = new Vector3(Mathf.Abs(right.x), Mathf.Abs(right.y), Mathf.Abs(right.z));
                Vector3 au = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
                float halfW = Vector3.Dot(bounds.extents, ar), halfH = Vector3.Dot(bounds.extents, au);
                yawMax = Mathf.Atan2(halfW, dist) * Mathf.Rad2Deg;
                pitchMax = Mathf.Atan2(halfH, dist) * Mathf.Rad2Deg;
            }

            off.y = Mathf.Clamp(off.y, -yawMax, yawMax);
            off.x = Mathf.Clamp(off.x, -pitchMax, pitchMax);
            lockCommanderOffset = Quaternion.Euler(off.x, off.y, 0f);
            Quaternion desired = look * lockCommanderOffset;
            ct.rotation = desired;
            ClampViewPitch(ct);
            lockCommanderLastRot = ct.rotation;
            laser.SetPositionAndRotation(ct.position, ct.rotation);
            fcs.ReferenceTransform = laser;
            Vector3 aim = ct.position + ct.forward * dist;
            fcs.SetAimWorldPosition(aim);
            // FixedUpdate applies the tracked range.
            fcs.TargetRange = dist;
            lockLastSetAim = fcs.AimPoint;
        }

        void DisableNativeLeadExtras()
        {
            if (fcs == null || !leadFlagsCaptured)
                return;
            SetPrivate(fcs, "PointStabAffectsLead", false);
            SetPrivate(fcs, "InertiaLeadIncludesVertical", false);
            SetPrivate(fcs, "_counterMotionLeadAlwaysOn", false);
            SetPrivate(fcs, "_horizontalLeadOnly", false);
        }

        void RestoreNativeLeadExtras()
        {
            if (fcs == null || !leadFlagsCaptured)
                return;
            SetPrivate(fcs, "PointStabAffectsLead", lockOrigPointStab);
            SetPrivate(fcs, "InertiaLeadIncludesVertical", lockOrigInertiaVertical);
            SetPrivate(fcs, "_counterMotionLeadAlwaysOn", lockOrigCounterMotion);
            SetPrivate(fcs, "_horizontalLeadOnly", lockOrigHorizontalOnly);
        }

        internal bool TryGetLockMotion(out Vector3 motion)
        {
            motion = Vector3.zero;
            if (!HasPlayerLock(fcs) || fcs.CurrentAmmoType == null || fcs.CurrentAmmoType.NoLeadCompensation)
                return false;
            var flight = BallisticComputerRepository.Instance.GetFlightTime(fcs.CurrentAmmoType, Mathf.Max(fcs.CurrentRange, 25f));
            motion = referenceVelocity * flight;
            return true;
        }

        bool HasPlayerLock(FireControlSystem system) => lockedTarget != null && !lockedTarget.Neutralized && installed && system != null && system == fcs && (CameraSlot.ActiveInstance == night?.slot || commanderOverride == fcs) && IsFiringSightActive;
        internal bool TryLockLeadWorldOffset(FireControlSystem system, out Vector3 lead)
        {
            lead = Vector3.zero;
            if (!HasPlayerLock(system))
                return false;
            if (system.CurrentAmmoType == null || system.CurrentAmmoType.NoLeadCompensation)
                return true;
            float range = Mathf.Max(system.CurrentRange, 25f);
            float flight = BallisticComputerRepository.Instance.GetFlightTime(system.CurrentAmmoType, range);
            // GetLeadWorldOffset is subtracted from the weapon aim point.
            // Desired gun point = aim + (Vtarget - Vown) * flight.
            Vector3 relative = (lockVelValid ? lockVelocity : Vector3.zero) - referenceVelocity;
            lead = -relative * flight;
            if (!lockLeadVectorLogged && Time.time - lockEngagedTime > .35f)
            {
                lockLeadVectorLogged = true;
                ModLog.Info("[SOSNA_LOCK] lead range=" + range.ToString("F1") + " flight=" + flight.ToString("F2") + " rel=" + relative.ToString("F2") + " leadOffset=" + lead.ToString("F2"));
            }

            return true;
        }

        internal bool TryLockLead(FireControlSystem system, out Vector2 adjust)
        {
            adjust = Vector2.zero;
            if (lockedTarget == null || system != fcs || !installed)
                return false;
            var reference = system.ReferenceTransform;
            if (reference == null)
                return false;
            DisableNativeLeadExtras();
            // Use the firing weapon's rigidbody velocity right now (the lead
            // may be queried before the LateUpdate that refreshes
            // referenceVelocity).
            WeaponSystem ws = null;
            var input = PlayerInput.Instance;
            if (input != null && input.CurrentPlayerWeapon != null)
                ws = input.CurrentPlayerWeapon.Weapon;
            if (ws == null)
                ws = system.CurrentWeaponSystem;
            Rigidbody rb = ws != null ? ws.GetComponentInParent<Rigidbody>() : null;
            Vector3 plat = rb != null ? rb.velocity : Vector3.zero;
            Vector3 v = (lockVelValid ? lockVelocity : Vector3.zero) - plat;
            float range = Mathf.Max(system.CurrentRange, 25f), deg = Mathf.Deg2Rad, dt = Time.deltaTime;
            // FCS GetLeadWorldOffset uses average traverse rate:
            //   x: +right, y: -up  (see GHPC FireControlSystem.GetLeadWorldOffset)
            float rx = Vector3.Dot(v, reference.right) / (range * deg);
            float ry = -Vector3.Dot(v, reference.up) / (range * deg);
            adjust = new Vector2(rx * dt, ry * dt);
            return true;
        }

        void RefreshPitchLimits()
        {
            // AimablePlatform applies its limits in the mount parent's space.
            // Unity positive X looks down unless the mount reverses its axis.
            var gun = MainGunPlatform;
            if (gun != null && !gun.BallTurret && gun.Axis == GHPC.Utility.EnumHelpers.Axis3.X)
            {
                var limits = gun.LocalEulerLimits;
                float lo = Mathf.DeltaAngle(0f, limits.x);
                float hi = Mathf.DeltaAngle(0f, limits.y);
                if (lo < hi && lo > -90f && hi < 90f)
                {
                    pitchFrame = gun.Transform.parent;
                    viewMin = gun.ReverseLocalEuler ? lo : -hi;
                    viewMax = gun.ReverseLocalEuler ? hi : -lo;
                    return;
                }
            }

            if (sightTurret == null)
                sightTurret = GetComponentInChildren<SlewableTurret>(true);
            if (sightTurret == null)
                return;
            pitchFrame = sightTurret.Turret != null ? sightTurret.Turret.transform : sightTurret.TurretIdentity;
            if (sightTurret.MaxDepression < sightTurret.MaxElevation)
            {
                viewMin = sightTurret.MaxDepression;
                viewMax = sightTurret.MaxElevation;
            }
        }

        bool LimitDirection(Vector3 direction, out Vector3 result)
        {
            result = direction;
            if (direction.sqrMagnitude < .01f)
                return false;
            var local = pitchFrame != null ? pitchFrame.InverseTransformDirection(direction) : direction;
            var pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
            var clamped = Mathf.Clamp(pitch, viewMin, viewMax);
            if (Mathf.Abs(pitch - clamped) < .0001f)
                return false;
            var heading = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            var bounded = Quaternion.Euler(-clamped, heading, 0f) * Vector3.forward;
            result = pitchFrame != null ? pitchFrame.TransformDirection(bounded) : bounded;
            return true;
        }

        void ClampAimLimits()
        {
            if (!installed || fcs == null || fcs.ReferenceTransform == null || !IsFiringSightActive)
                return;
            if (!limitLogged)
            {
                limitLogged = true;
                ModLog.Info("[SOSNA_LIMIT] elevation=" + viewMin + ".." + viewMax + " frame=" + (pitchFrame != null ? Hierarchy(pitchFrame) : "world"));
            }

            if (LimitDirection(fcs.AimWorldVector, out var clamped))
                fcs.SetAimWorldPosition(fcs.ReferenceTransform.position + clamped * Mathf.Max(fcs.CurrentRange, 25f));
        }

        void ClampViewPitch(Transform pupil)
        {
            if (LimitDirection(pupil.forward, out var clamped))
                pupil.rotation = Quaternion.LookRotation(clamped, Vector3.up);
        }

        string BackupReticleFile()
        {
            if (mainWeapon == null && fcs != null)
                mainWeapon = fcs.LinkedWeaponSystems?.FirstOrDefault(w => w != null && w.CurrentAmmoType != null && w.CurrentAmmoType.Caliber >= 100f) ?? fcs.LinkedWeaponSystems?.FirstOrDefault(w => w != null && w.MuzzleIdentity != null);
            var ammo = mainWeapon != null ? mainWeapon.CurrentAmmoType : null;
            string name = ammo != null && ammo.Name != null ? ammo.Name : "";
            return name.IndexOf("3BM22", StringComparison.OrdinalIgnoreCase) >= 0 ? "1a40_3bm22_withAC.blk" : "1a40_3bm42_withAC.blk";
        }

        void SyncBackupReticle()
        {
            if (reticleFolder == null || day == null || day.reticleMesh == null || day.reticleMesh.reticleSO == null)
                return;
            string wanted = BackupReticleFile();
            if (backupFile == wanted)
                return;
            string path = Path.Combine(reticleFolder, wanted);
            if (!File.Exists(path))
                path = Path.Combine(reticleFolder, "1a40_3bm42_withAC.blk");
            if (!File.Exists(path))
            {
                if (backupFile != wanted)
                {
                    backupFile = wanted;
                    ModLog.Info("[SOSNA_BACKUP] reticle file missing: " + path);
                }

                return;
            }

            try
            {
                string artwork = Path.GetFileNameWithoutExtension(path);
                var tree = SosnaReticle.Build(path, false, day.reticleMesh.reticleSO, true, artwork + "_backup");
                var drum = SosnaReticle.Build(path, false, day.reticleMesh.reticleSO, true, artwork + "_drum", true);
                if (backupDisplay != null)
                    Destroy(backupDisplay);
                if (backupDrum != null)
                    Destroy(backupDrum);
                backupDisplay = tree;
                backupDrum = drum;
                backupFile = wanted;
                ModLog.Info("[SOSNA_BACKUP] reticle=" + Path.GetFileName(path) + " backupSlots=" + backups.Count + " fov=" + (backups.Count > 0 ? backups[0].DefaultFov : 0f));
            }
            catch (Exception e)
            {
                backupFile = wanted;
                ModLog.Info("[SOSNA_BACKUP] reticle failed " + e);
            }
        }

        void UpdateScopeCanvas()
        {
            var slot = CameraSlot.ActiveInstance;
            var input = PlayerInput.Instance;
            bool backup = slot != null && backups.Contains(slot);
            if (fcs == null || !(IsInstrumentScopeRendering || (backup && ScopeView())) || !B3AScopeCanvas.CanShow(input))
            {
                backupRangeInitialized = false;
                scopeCanvas.Hide();
                return;
            }

            if (backup)
            {
                ReleaseLock("slot changed");
                scopeCanvas.Begin();
                try
                {
                    SyncBackupReticle();
                    float rangeMeters = fcs.CurrentRange;
                    float displayRange = AnimateBackupRange(rangeMeters, Time.deltaTime);
                    SosnaDisplay.DrawBackup(backupDisplay, backupDrum, slot.CurrentFov, displayRange, rangeMeters);
                }
                finally
                {
                    scopeCanvas.End(transform);
                }

                return;
            }

            scopeCanvas.Begin();
            try
            {
                // The source's animated WT number glyphs cannot read GHPC range.
                // Show the actual native laser/range setting, including ammo changes.
                bool thermal = slot.VisionType == NightVisionType.Thermal;
                string tint = B3AInstrumentHud.Tint(thermal), lang = B3APlayerPreferences.InstrumentLanguage("FCS Panel Language");
                bool panelEnabled = B3APlayerPreferences.InstrumentEnabled("FCS Panel Enabled");
                bool panel = panelEnabled && B3AInstrumentHud.FcsAvailable(lang, tint);
                B3AInstrumentHud.DrawScopeMask(thermal);
                SosnaDisplay.Draw(slot == day.slot ? dayDisplay : tvDisplay, slot == day.slot, slot.CurrentFov, fcs.ReportedRange, !fcs.RangeInvalid, !panel);
                B3AInstrumentHud.DrawScopeFrame(thermal);
                var active = input?.CurrentPlayerWeapon;
                var weapon = active?.Weapon ?? fcs.CurrentWeaponSystem;
                bool ready = weapon != null && weapon.AbleToFire;
                if (panel)
                {
                    var feed = weapon?.Feed;
                    B3AInstrumentHud.DrawFcs(lang, tint, fcs.ReportedRange, !fcs.RangeInvalid, B3AInstrumentHud.AmmoIndex(weapon?.CurrentAmmoType), feed != null && (feed.Reloading || feed.Cycling), ready, thermal);
                    if (thermal)
                        B3AInstrumentHud.DrawWeapon(lang, active != null ? active.Role == WeaponSystemRole.Coaxial : weapon != null && weapon.CurrentAmmoType != null && weapon.CurrentAmmoType.Caliber < 20);
                }

                DrawScopeBookmark(slot, input, tint, panelEnabled, panel, thermal);
                if (B3APlayerPreferences.InstrumentEnabled("Turret Azimuth Enabled"))
                {
                    var vehicle = GetComponent<Vehicle>();
                    var gun = GetComponentsInChildren<GunBarrelFollow>(true).FirstOrDefault();
                    var axis = gun != null && gun.BarrelWorldDir.sqrMagnitude > .1f ? gun.BarrelWorldDir : frame.forward;
                    B3AInstrumentHud.DrawAzimuth(B3APlayerPreferences.InstrumentLanguage("Turret Azimuth Language"), tint, B3AInstrumentHud.Azimuth(vehicle.RootTransform, axis));
                }

                GetComponent<B3ALaserWarning>()?.DrawPanel(true, thermal);
            }
            finally
            {
                scopeCanvas.End(transform);
            }
        }

        readonly B3ABackupFrame backupFrame = new B3ABackupFrame();
        bool BackupMeshReady => backupReticle != null && backupRenderer != null && backupRenderer.sharedMesh != null && backupRenderer.sharedMesh.vertexCount > 0;

        // The scale uses the accepted range. The fixed reticle and camera pose
        // do not move while the displayed drum catches up.
        float AnimateBackupRange(float reportedRange, float deltaTime)
        {
            if (float.IsNaN(reportedRange) || float.IsInfinity(reportedRange) || reportedRange < 0f)
                return backupRange;
            if (!backupRangeInitialized)
            {
                backupRange = reportedRange;
                backupRangeVelocity = 0f;
                backupRangeInitialized = true;
            }
            else if (deltaTime > 0f)
            {
                backupRange = Mathf.SmoothDamp(backupRange, reportedRange, ref backupRangeVelocity, .13f, Mathf.Infinity, Mathf.Min(deltaTime, .05f));
            }

            return backupRange;
        }

        void UpdateBackupPresentation(bool show)
        {
            if (!show)
                backupRangeInitialized = false;
            backupFrame.Hide();
            foreach (var surround in backupSurrounds)
                if (surround != null && surround.activeSelf)
                    surround.SetActive(false);
            if (backupRenderer == null)
                return;
            var slot = CameraSlot.ActiveInstance;
            show = show && backupDisplay == null && BackupMeshReady && slot != null && backups.Contains(slot) && fcs != null && IsPlayerVehicle() && B3AScopeCanvas.CanShow(PlayerInput.Instance);
            if (show)
            {
                if (backupReticle.transform.parent != slot.transform)
                    MountBackupReticle(backupReticle.transform, slot);
                backupReticle.SetRange(fcs.CurrentAmmoType, fcs.ReportedRange, !backupRenderer.enabled);
            }

            if (backupRenderer.enabled != show)
                backupRenderer.enabled = show;
        }

        void DrawScopeBookmark(CameraSlot slot, PlayerInput input, string tint, bool panelEnabled, bool panel, bool thermal)
        {
            var bookmark = scopeCanvas.Bookmark;
            bool commanderView = commanders.Contains(slot) && CommanderView(CameraManager.Instance?.CameraFollow);
            bool playerGunnerView = IsPlayerVehicle() && (slot == day.slot || slot == night.slot || commanderView);
            var camera = CameraManager.MainCam;
            if (!playerGunnerView || camera == null)
            {
                bookmark.Clear();
                ReleaseLock("view changed");
                if (panel && thermal && targetBox.ScreenBounds(camera, out var originalBox))
                    B3AInstrumentHud.DrawCandidate(originalBox, tint);
                return;
            }

            bookmark.Clear();
            if (!thermal)
            {
                ReleaseLock("view changed");
                if (targetBox.ScreenBounds(camera, out var dayBox))
                    B3AInstrumentHud.DrawCandidate(dayBox, tint);
                return;
            }

            var viewport = B3AInstrumentHud.ThermalViewport(Screen.width, Screen.height);
            bool canInput = Application.isFocused && !input.BlockKeyboardInput && IsFiringSightActive && Time.timeScale > 0f;
            if (canInput && Input.GetKeyDown(KeyCode.X))
            {
                if (lockedTarget != null)
                    ReleaseLock("unlock");
                else
                {
                    // Re-scan immediately instead of using the 50 ms cached
                    // candidate; sweeping onto a target otherwise misses X.
                    var acquired = targetBox.Acquire(camera, GetComponent<Vehicle>());
                    if (acquired != null)
                        EngageLock(acquired);
                    else
                        ModLog.Info("[SOSNA_LOCK] no target at X view=" + (commanderView ? "commander" : "gunner") + " center=" + targetBox.CenterHitInfo(camera, GetComponent<Vehicle>()));
                }
            }

            if (lockedTarget != null)
            {
                if (lockedTarget.Neutralized)
                {
                    ReleaseLock("target neutralized");
                }
                else if (targetBox.BoundsFor(lockedTarget, camera, out var box) && B3AScopeBookmark.TryClip(box, viewport, out var clipped))
                {
                    lockLostTime = 0f;
                    B3AInstrumentHud.DrawBookmarkedBox(clipped);
                    return;
                }
                else
                {
                    if (lockLostTime <= 0f)
                    {
                        lockLostTime = Time.unscaledTime;
                        ModLog.Info("[SOSNA_LOCK] tracking interrupted " + lockedTarget.name);
                    }

                    if (Time.unscaledTime - lockLostTime > 1.25f)
                        ReleaseLock("lost");
                }
            }

            if (targetBox.ScreenBounds(camera, out var detected) && B3AScopeBookmark.TryClip(detected, viewport, out var candidate))
                B3AInstrumentHud.DrawCandidate(candidate, tint);
        }
    }

    [HarmonyPatch(typeof(PlayerInput), "SetPlayerUnit")]
    internal static class SosnaPlayerTakeover
    {
        static void Prefix(PlayerInput __instance, out Unit __state) => __state = __instance.CurrentPlayerUnit;
        static void Postfix(PlayerInput __instance, Unit __state)
        {
            var active = __instance.CurrentPlayerUnit;
            if (__state == active)
                return;
            foreach (var unit in new[]
            {
                __state,
                active
            }

            )
            {
                if (unit == null)
                    continue;
                var control = unit.GetComponent<SosnaFireControl>();
                if (control != null && control.IsInstalled)
                    control.SynchronizeOwnership();
            }
        }
    }

    [HarmonyPatch]
    internal static class SosnaMissilePose
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MissileGuidanceUnit), "PerformGuidance");
            yield return AccessTools.Method(typeof(MissileGuidanceUnit), nameof(MissileGuidanceUnit.AddMissile));
        }

        static void Prefix(MissileGuidanceUnit __instance)
        {
            __instance.AimElement?.GetComponentInParent<SosnaFireControl>()?.RefreshGuidancePose(__instance);
        }
    }
}

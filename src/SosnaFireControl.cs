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
        readonly Dictionary<CameraSlot, Quaternion> backupRotations = new Dictionary<CameraSlot, Quaternion>();
        readonly List<GameObject> backupSurrounds = new List<GameObject>();
        Transform poseRoot;
        ReticleSO dayDisplay, tvDisplay;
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
                UpdateGunnerPose();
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
            if (camera != null && (active == day.slot || active == night.slot) && camera.transform.parent == active.transform && CanAlignPupil(CameraManager.Instance != null ? CameraManager.Instance.CameraFollow : null))
                camera.transform.localRotation = Quaternion.identity;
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
        internal AimablePlatform MainGunPlatform => installed ? fcs?.Mounts?.LastOrDefault(m => m != null && m.Transform != null && m != fcs.TurretPlatform) : null;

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
            ReleaseCommander();
            RestoreDayAA();
            RestoreRendering();
            foreach (var volume in thermalVolumes)
                if (volume != null)
                    volume.enabled = false;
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

            if (!IsPlayerVehicle() && !OwnSlot(CameraSlot.ActiveInstance))
            {
                fcs.ReferenceTransform = day.slot.transform;
                return;
            }

            foreach (var slot in backups)
                if (slot != null)
                {
                    slot.transform.position = Position(slot, BackupEye);
                    if (backupRotations.TryGetValue(slot, out var rotation))
                        slot.transform.rotation = (poseRoot != null ? poseRoot.rotation : frame.rotation) * rotation;
                }

            UpdateGunnerPose();
            // Never let the old optic's LookAt drive the weapon mounts back
            // from a camera transform parented to that same moving weapon.
            ConfigureDayAA();
            foreach (var slot in commanders)
                if (slot != null)
                    slot.transform.position = Position(slot, CommanderWindow);
            var active = CameraSlot.ActiveInstance;
            foreach (var surround in backupSurrounds)
                if (surround != null)
                    surround.SetActive(backups.Contains(active) && ScopeView());
            bool commanderView = CommanderView(CameraManager.Instance?.CameraFollow);
            if (commanderView)
                CameraManager.MainCam.transform.position = active.transform.position;
            else if (commanderOverride != null)
                ReleaseCommander();
            if (active != lastLogged)
            {
                lastLogged = active;
                if (OwnSlot(active))
                    ModLog.Info("[SOSNA_VIEW] slot=" + Hierarchy(active.transform) + " vision=" + active.VisionType + " freeLook=" + active.AllowFreeLook + " binocularZoom=" + active.AllowFreeZoom + " fov=" + active.CurrentFov + " backup=" + backups.Contains(active));
            }

            RefreshLaserPose(fcs);
            if (ScopeView() && active.VisionType == NightVisionType.Thermal)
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
                    volume.enabled = ScopeView() && active.VisionType == NightVisionType.Thermal;
            if (OwnSlot(active) && active.VisionType == NightVisionType.Thermal)
                foreach (var volume in replacedNightVolumes)
                    if (volume != null)
                        volume.enabled = false;
            if (ScopeView() && !backups.Contains(active) && active.VisionType == NightVisionType.Thermal)
                targetBox.Scan(CameraManager.MainCam, GetComponent<Vehicle>());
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
                if (slot == day.slot || slot == night.slot)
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
                Capture(slot, BackupEye);
                var rotation = Quaternion.LookRotation(frame.TransformDirection(BackupNormal), frame.up);
                backupRotations[slot] = Quaternion.Inverse(poseRoot != null ? poseRoot.rotation : frame.rotation) * rotation;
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
            fcs.RecordTraverseRateBuffer = true;
            fcs.TraverseBufferSeconds = 1;
            fcs.DynamicLead = true;
            fcs.InertialCompensation = true;
            fcs.ImperfectFixedRangePointStab = false;
            fcs.ImperfectDeltaD = false;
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
            if (owned && !savedGateAngle.HasValue && fcs.FireGateAngle > 0f)
            {
                savedGateAngle = fcs.FireGateAngle;
                // Let GHPC reevaluate and clear a previously blocked HUD state.
                // A zero setting would skip the update and leave it latched.
                fcs.FireGateAngle = 180f;
            }
            else if (!owned && savedGateAngle.HasValue)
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
                ReleaseCommander();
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
            if (commanderOverride != null && !commanders.Contains(slot))
                ReleaseCommander();
        }

        internal void ReleaseCommander()
        {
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
                fcs.ReferenceTransform = optic.slot.transform;
                if (commanders.Any(slot => slot != null && slot.PairedOptic != null && slot.PairedOptic == fcs.MainOptic))
                    fcs.NotifyActiveOpticChanged(optic);
                if (laser != null)
                    laser.SetPositionAndRotation(optic.slot.transform.position, optic.slot.transform.rotation);
            }
        }

        internal static void ReleaseInactiveCommander()
        {
            if (commanderOwner != null)
                commanderOwner.ReleaseCommander();
        }

        internal void RefreshLaserPose(FireControlSystem system)
        {
            if (!installed || system != fcs || laser == null || day == null || night == null)
                return;
            var active = CameraSlot.ActiveInstance;
            var optic = active == night.slot ? night : day;
            var reference = optic.slot.transform;
            Place(optic, optic == night ? ThermalWindow + WindowNormal * .035f : DayWindow + WindowNormal * .035f);
            var camera = CameraManager.MainCam;
            if (camera != null && IsPlayerVehicle() && CommanderView(CameraManager.Instance?.CameraFollow))
            {
                laser.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                fcs.ReferenceTransform = laser;
                return;
            }

            fcs.ReferenceTransform = reference;
            var direction = SightDirection(reference.position);
            if (direction.sqrMagnitude > .01f)
                reference.rotation = Quaternion.LookRotation(direction, Vector3.up);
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

        internal void AimCommander(GHPC.Player.PlayerInput input)
        {
            if (input == null || !input.AllowPlayerStrictLiveInput || !input.PlayerCanControlGunnerNow || input.CurrentPlayerUnit != GetComponent<Vehicle>() || !CommanderView(CameraManager.Instance?.CameraFollow))
            {
                ReleaseCommander();
                return;
            }

            var weapons = input.CurrentPlayerCrewBrain?.WeaponsModule;
            if (weapons?.ActiveWeapon == null || weapons.ActiveWeapon.FCS != fcs)
            {
                ReleaseCommander();
                return;
            }

            var view = CameraManager.MainCam.transform;
            if (CameraSlot.ActiveInstance.PairedOptic != null && fcs.MainOptic != CameraSlot.ActiveInstance.PairedOptic)
                fcs.NotifyActiveOpticChanged(CameraSlot.ActiveInstance.PairedOptic);
            laser.SetPositionAndRotation(view.position, view.rotation);
            fcs.ReferenceTransform = laser;
            // Native crew commands retain reload, trigger and damage checks.
            weapons.SetAimVector(weapons.ActiveWeapon.Role, view.forward);
            weapons.NotifyAimOverride(weapons.ActiveWeapon.Role);
            commanderOverride = fcs;
            commanderOwner = this;
        }

        static void SetPrivate(object obj, string name, object value)
        {
            var field = obj.GetType().GetField(name, Private);
            if (field != null)
                field.SetValue(obj, value);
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

        void UpdateScopeCanvas()
        {
            var slot = CameraSlot.ActiveInstance;
            if (fcs == null || !IsInstrumentScopeRendering || !B3AScopeCanvas.CanShow(GHPC.Player.PlayerInput.Instance))
            {
                scopeCanvas.Hide();
                return;
            }

            scopeCanvas.Begin();
            try
            {
                // The source's animated WT number glyphs cannot read GHPC range.
                // Show the actual native laser/range setting, including ammo changes.
                bool thermal = slot.VisionType == NightVisionType.Thermal;
                string tint = B3AInstrumentHud.Tint(thermal), lang = B3APlayerPreferences.InstrumentLanguage("FCS Panel Language");
                bool panel = B3APlayerPreferences.InstrumentEnabled("FCS Panel Enabled") && B3AInstrumentHud.FcsAvailable(lang, tint);
                B3AInstrumentHud.DrawScopeMask(thermal);
                SosnaDisplay.Draw(slot == day.slot ? dayDisplay : tvDisplay, slot == day.slot, slot.CurrentFov, fcs.ReportedRange, !fcs.RangeInvalid, !panel);
                B3AInstrumentHud.DrawScopeFrame(thermal);
                if (panel)
                {
                    var active = GHPC.Player.PlayerInput.Instance?.CurrentPlayerWeapon;
                    var weapon = active?.Weapon ?? fcs.CurrentWeaponSystem;
                    var feed = weapon != null ? weapon.Feed : null;
                    B3AInstrumentHud.DrawFcs(lang, tint, fcs.ReportedRange, !fcs.RangeInvalid, B3AInstrumentHud.AmmoIndex(weapon != null ? weapon.CurrentAmmoType : null), feed != null && (feed.Reloading || feed.Cycling), weapon != null && weapon.AbleToFire, thermal);
                    if (thermal)
                        B3AInstrumentHud.DrawWeapon(lang, active != null ? active.Role == WeaponSystemRole.Coaxial : weapon != null && weapon.CurrentAmmoType != null && weapon.CurrentAmmoType.Caliber < 20);
                    if (thermal && targetBox.ScreenBounds(CameraManager.MainCam, out var box))
                        B3AInstrumentHud.DrawCandidate(box, tint);
                }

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

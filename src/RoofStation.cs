using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using GHPC.Crew;
using GHPC.Mission;
using GHPC.Player;
using GHPC.Utility;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace B3AMod
{
    // One station per model, with its own feed and camera. Only the immutable
    // ammunition definitions, sounds and muzzle effects come from the game.
    [DefaultExecutionOrder(8000)]
    internal sealed class RoofStation : MonoBehaviour
    {
        internal const string SightName = "K-10T reflex sight";
        const int Belt = 50, SpareBelts = 10;
        static readonly Dictionary<WeaponSystem, RoofStation> guns = new Dictionary<WeaponSystem, RoofStation>();
        static readonly Dictionary<FireControlSystem, RoofStation> mounts = new Dictionary<FireControlSystem, RoofStation>();
        static readonly MethodInfo resetStick = AccessTools.Method(typeof(PlayerInput), "ResetJoystick");
        static readonly FieldInfo validSlots = AccessTools.Field(typeof(CameraManager), "_validCamSlots");
        static bool installed;
        Vehicle owner;
        Transform azimuth, elevation, emitter;
        WeaponSystemInfo info;
        WeaponSystem gun;
        FireControlSystem control;
        CameraSlot sight, previous;
        CrewBrainWeaponsModule gunner;
        K10Sight display;
        Support left, right;
        Quaternion lastElevation;
        AsyncOperationHandle<GameObject> handle;
        string model;
        GameObject equipment;
        bool registered;
        bool Selected => registered && owner && PlayerInput.Instance && PlayerInput.Instance.CurrentPlayerUnit == owner && PlayerInput.Instance.CurrentPlayerWeapon == info;

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            // Keep the player's binding and the game's normal F/previous weapon
            // loop. No keyboard polling, duplicate firing loop, or global mode.
            void Prefix(Type type, string method, string handler, Type[] args = null)
            {
                var target = AccessTools.Method(type, method, args);
                if (target == null)
                    throw new MissingMethodException(type.FullName, method);
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(RoofStation), handler));
            }

            Prefix(typeof(CameraManager), "AttachCamToSlotDirect", nameof(UseRoofSight));
            Prefix(typeof(CameraManager), "CycleCameraSlot", nameof(AllowCycle));
            harmony.Patch(AccessTools.Method(typeof(CameraManager), "SlotAvailabilityChanged"), postfix: new HarmonyMethod(typeof(RoofStation), nameof(KeepReturnSlot)));
            Prefix(typeof(FireControlSystem), "FinalSetAimVector", nameof(AllowWorldAim));
            Prefix(typeof(FireControlSystem), "AdjustAimByRatio", nameof(AllowManualAim));
            Prefix(typeof(WeaponSystem), "Fire", nameof(AllowFire), new[] { typeof(IUnit) });
            installed = true;
        }

        static RoofStation SelectedStation()
        {
            var input = PlayerInput.Instance;
            var weapon = input ? input.CurrentPlayerWeapon?.Weapon : null;
            return weapon && guns.TryGetValue(weapon, out var s) && s && s.Selected ? s : null;
        }

        static void UseRoofSight(CameraManager __instance, ref CameraSlot __0)
        {
            if (!__0 || __0.IsExterior || __0.AllowFreeLook || __instance.ExteriorMode)
                return;
            var s = SelectedStation();
            if (!s || !s.sight || s.sight == __0 || !__0.transform.IsChildOf(s.owner.transform))
                return;
            s.previous = __0;
            __0 = s.sight;
        }

        // A direct-only slot isn't in the normal camera list. When an
        // optic becomes unavailable, GHPC rebuilds that list and indexes
        // the active camera (-1 for a direct slot). Keep a usable return
        // index without putting K-10T in the gunner's ordinary C cycle.
        static void KeepReturnSlot(CameraManager __instance, CameraSlot ____currentCamSlot, List<CameraSlot> ____validCamSlots, ref int ____interiorSlotIndex)
        {
            if (__instance.ExteriorMode || !____currentCamSlot || ____interiorSlotIndex >= 0)
                return;
            var s = ____currentCamSlot.GetComponentInParent<RoofStation>();
            if (!s || s.sight != ____currentCamSlot)
                return;
            var prior = s.previous;
            if (prior && prior.IsLinkedNightSight)
                prior = prior.LinkedDaySight;
            ____interiorSlotIndex = Mathf.Max(0, ____validCamSlots.IndexOf(prior));
        }

        static bool AllowCycle(CameraManager __instance)
        {
            return __instance.ExteriorMode || !SelectedStation();
        }

        // GHPC sends the sight a pair of rates, but both exterior cameras
        // send the direction to the player's cursor. Accept just that command
        // while the player holds the normal aim binding. The two unstabilized
        // platforms consume it for one frame and then hold their local angles.
        static bool AllowWorldAim(FireControlSystem __instance, Vector3 __0, bool __1, bool __2)
        {
            if (!mounts.TryGetValue(__instance, out var s))
                return true;
            if (!s || !s.Selected || !__1 || __2 || AarController.InAar)
                return false;
            var input = PlayerInput.Instance;
            var camera = CameraManager.Instance;
            if (!input.AllowPlayerStrictLiveInput || !input.PlayerCanControlGunnerNow || input.SuspendCameraInputs || input.UsingBinoculars || !camera || !camera.ExteriorMode || !camera.CameraFollow || camera.CameraFollow.IsInFreeFlyMode || !InputUtil.MainPlayer.GetButton("Smooth Aim"))
                return false;
            var cursor = GHPC.UI.Hud.AimingCursorManager.Instance;
            return cursor && (cursor.AimWorldPosition - s.gun.transform.position - __0).sqrMagnitude < .0001f;
        }

        static bool AllowManualAim(FireControlSystem __instance) => !mounts.TryGetValue(__instance, out var s) || (s && s.Selected && s.sight && s.sight.IsActive && !AarController.InAar);
        static bool AllowFire(WeaponSystem __instance) => !guns.TryGetValue(__instance, out var s) || (s && s.Selected && !AarController.InAar);
        // Solve each rod/sleeve pair in the rotating base's local frame.
        // Both ends retain their modelled lengths and pin locations, even
        // when the main turret itself is moving.
        sealed class Support
        {
            readonly Transform rod, sleeve;
            readonly Vector3 rest;
            readonly Quaternion rodBind, sleeveBind;
            internal Support(Transform h, Transform v, string top, string bottom)
            {
                rod = v.Find(top);
                sleeve = h.Find(bottom);
                if (!rod || !sleeve)
                    return;
                rest = v.localPosition + v.localRotation * rod.localPosition - sleeve.localPosition;
                rodBind = v.localRotation * rod.localRotation;
                sleeveBind = sleeve.localRotation;
            }

            internal void Pose(Transform v)
            {
                if (!rod || !sleeve)
                    return;
                var line = v.localPosition + v.localRotation * rod.localPosition - sleeve.localPosition;
                var turn = Quaternion.FromToRotation(rest, line);
                sleeve.localRotation = turn * sleeveBind;
                rod.localRotation = Quaternion.Inverse(v.localRotation) * turn * rodBind;
            }
        }

        internal static void Attach(Vehicle owner, Transform h, Transform v, Transform marker, string model, string rightRod, string rightSleeve)
        {
            if (!owner || !h || !v || !marker || !v.IsChildOf(h) || !marker.IsChildOf(v) || v.GetComponent<RoofStation>())
                return;
            var station = v.gameObject.AddComponent<RoofStation>();
            station.owner = owner;
            station.azimuth = h;
            station.elevation = v;
            station.emitter = marker;
            station.model = model;
            station.left = new Support(h, v, "roll_05", "roll_06");
            station.right = new Support(h, v, rightRod, rightSleeve);
            station.lastElevation = v.localRotation;
        }

        // Hold an independent Addressables reference while the cloned equipment
        // is alive. Never spawn a donor vehicle or change the lookup's handle.
        IEnumerator Start()
        {
            var until = Time.realtimeSinceStartup + 90f;
            while (owner && (!owner.CrewManager || !owner.WeaponsManager || !UnitSpawner.Instance) && Time.realtimeSinceStartup < until)
                yield return null;
            if (!owner || !owner.CrewManager || !owner.WeaponsManager || !UnitSpawner.Instance)
                yield break;
            var manager = owner.WeaponsManager;
            if (manager.Weapons.Any(x => x.Role == WeaponSystemRole.RoofGun))
                yield break;
            WeaponSystem source = null;
            foreach (var key in new[]
            {
                "T64A84",
                "T64B"
            }

            )
            {
                var prefab = UnitSpawner.Instance.GetPrefabByUniqueName(key);
                if (prefab == null || !prefab.RuntimeKeyIsValid())
                    continue;
                handle = Addressables.LoadAssetAsync<GameObject>(prefab.RuntimeKey);
                yield return handle;
                if (!owner)
                    yield break;
                if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result)
                    source = handle.Result.GetComponentsInChildren<WeaponSystem>(true).FirstOrDefault(w => w.name == "12.7mm Machine Gun NSV" && w.Feed && w.Feed.ReadyRack);
                if (source)
                    break;
                ReleaseHandle();
            }

            if (!source)
            {
                MelonLogger.Warning("[RoofMG] Missing native 12.7 mm equipment for " + model);
                yield break;
            }

            try
            {
                Prepare(source);
            }
            catch (Exception ex)
            {
                MelonLogger.Error("[RoofMG] Cannot prepare " + model + " " + ex);
                if (equipment)
                    Destroy(equipment);
                yield break;
            }

            // Awake fills the rack, Start loads the first belt. Publish only
            // after the gunner has his original weapon list and the feed is live.
            do
            {
                yield return null;
                if (!owner || !gun || !owner.CrewManager)
                    yield break;
                gunner = owner.CrewManager.GetCrewBrain(CrewPosition.Gunner)?.WeaponsModule;
            }
            while ((gunner?.Weapons == null || gunner.Weapons.Count == 0 || gun.Feed.LoadedClipType == null) && Time.realtimeSinceStartup < until);
            if (gunner?.Weapons == null || gunner.Weapons.Count == 0 || gun.Feed.LoadedClipType == null || manager.Weapons.Any(x => x.Role == info.Role) || gunner.Weapons.Any(x => x.Role == info.Role))
            {
                MelonLogger.Warning("[RoofMG] Cannot register " + model + " on gunner station");
                Destroy(equipment);
                yield break;
            }

            RecordJoints(manager);
            guns.Add(gun, this);
            mounts.Add(control, this);
            manager.Weapons = manager.Weapons.Concat(new[] { info }).ToArray();
            gunner.Weapons.Add(info);
            gunner.WeaponSystemChanged += Changed;
            registered = true;
            MelonLogger.Msg("[RoofMG] " + model + " on " + owner.name + " belt=" + gun.Feed.CurrentClipRemainingCount + " spare=" + gun.Feed.ReadyRack.StoredClips.Count * Belt + " K-10T manual");
        }

        AimablePlatform Axis(Transform joint, EnumHelpers.Axis3 axis, float speed, Vector2 limits)
        {
            var node = new GameObject("Manual " + axis);
            node.transform.SetParent(equipment.transform, false);
            var platform = node.AddComponent<AimablePlatform>();
            platform.Transform = joint;
            platform.LocalRotation = joint.localRotation;
            platform.Axis = axis;
            platform.LocalEulerLimits = limits;
            platform.HitZones = Array.Empty<GHPC.Equipment.DestructibleComponent>();
            platform.Stabilized = false;
            platform.SpeedPowered = platform.SpeedUnpowered = speed;
            return platform;
        }

        void Prepare(WeaponSystem native)
        {
            equipment = new GameObject(model + " roof equipment");
            equipment.SetActive(false);
            equipment.transform.SetParent(elevation, false);
            var clone = Instantiate(native.gameObject, equipment.transform, false);
            clone.name = "12.7mm Machine Gun " + model;
            clone.transform.position = emitter.position;
            clone.transform.localRotation = Quaternion.identity;
            clone.transform.localScale = Vector3.one;
            var transfer = clone.GetComponent<Reparent>();
            if (transfer)
                transfer.NewParent = equipment.transform;
            gun = clone.GetComponent<WeaponSystem>();
            gun.DamageName = model;
            gun.BreechHitZone = null;
            gun.BarrelHitZone = KordInterior.Hit(equipment.transform);
            gun.GuidanceUnit = null;
            gun.Feed.Autoloader = null;
            gun.Feed.Carousel = null;
            if (!gun.Feed.transform.IsChildOf(clone.transform) || !gun.Feed.ReadyRack.transform.IsChildOf(clone.transform))
                throw new InvalidOperationException("Missing local belt feed");
            AccessTools.Field(typeof(WeaponSystem), "_muzzleIdentity").SetValue(gun, clone.transform);
            if (gun.WeaponSound)
            {
                gun.WeaponSound.Transform = gun.transform;
                gun.WeaponSound.Rigidbody = owner.GetComponentInParent<Rigidbody>();
            }

            var rack = gun.Feed.ReadyRack;
            var belt = new AmmoType.AmmoClip
            {
                Name = "12.7×108 mm",
                Capacity = Belt,
                MinimalPattern = rack.ClipTypes[0].MinimalPattern.ToArray()
            };
            rack.UseFixedAmmoLoad = true;
            rack.UseVisibleRounds = false;
            rack.ClipCapacity = 1 + SpareBelts;
            rack.ClipTypes = new[]
            {
                belt
            };
            AccessTools.Field(typeof(GHPC.Weapons.AmmoRack), "_compartment").SetValue(rack, null);
            AccessTools.Field(typeof(GHPC.Weapons.AmmoRack), "_initialClipCounts").SetValue(rack, new[] { rack.ClipCapacity });
            var yaw = Axis(azimuth, EnumHelpers.Axis3.Y, 60f, Vector2.zero);
            var pitch = Axis(elevation, EnumHelpers.Axis3.X, 40f, new Vector2(-75f, 5f));
            pitch.ParentPlatform = yaw;
            pitch.ProtectFromBadProjection = true;
            control = equipment.AddComponent<FireControlSystem>();
            control.LinkedWeaponSystems = new[]
            {
                gun
            };
            control.Mounts = new[]
            {
                yaw,
                pitch
            };
            control.TurretPlatform = yaw;
            control.WeaponAuthoritative = true;
            control.WeaponAuthoritativeAimable = pitch;
            control.ReferenceTransform = gun.transform;
            control.GatedAimablePlatforms = Array.Empty<AimablePlatform>();
            control.ManualModeTriggers = Array.Empty<GHPC.Equipment.FcsManualModeStartTrigger>();
            control.AutoModeTriggers = Array.Empty<GHPC.Equipment.FcsManualModeCancelTrigger>();
            control.CurrentStabMode = StabilizationMode.None;
            control.MaxLaserRange = 0;
            control.RegisteredRangeLimits = Vector2.zero;
            control.DynamicLead = control.InertialCompensation = control.RefreshAimOnAmmoChange = false;
            control.SuperleadWeapon = control.SuperelevateWeapon = false;
            gun.FCS = control;
            info = new WeaponSystemInfo
            {
                Name = clone.name,
                Weapon = gun,
                FCS = control,
                Role = WeaponSystemRole.RoofGun,
                ExcludeFromAutoAmmoSelection = true
            };
            var eye = new GameObject(SightName);
            eye.transform.SetParent(equipment.transform, false);
            // Open reflex glass on the right of the gun. Stand just in front
            // of the solid exported lens, with the camera parallel to the bore.
            eye.transform.localPosition = new Vector3(.138f, .226f, .16f);
            sight = eye.AddComponent<CameraSlot>();
            sight.DirectAttachOnly = true;
            sight.IsExterior = sight.AllowFreeLook = sight.AllowFreeZoom = false;
            sight.DefaultFov = 60f;
            sight.OtherFovs = Array.Empty<float>();
            sight.ExclusiveItems = Array.Empty<GameObject>();
            sight.ZeroScaleItems = Array.Empty<Transform>();
            sight.ExclusiveWeapons = Array.Empty<WeaponSystem>();
            sight.ActiveChanged += SightChanged;
            clone.SetActive(true);
            equipment.SetActive(true);
        }

        void Changed(WeaponSystemInfo from, WeaponSystemInfo to)
        {
            if (from != info && to != info)
                return;
            if (from == info)
            {
                if (gun)
                    gun.StopFiring();
                display?.Hide();
            }

            var input = PlayerInput.Instance;
            var camera = CameraManager.Instance;
            if (!input || input.CurrentPlayerUnit != owner || !camera || camera.ExteriorMode || !sight || AarController.InAar)
                return;
            CameraSlot active = CameraSlot.ActiveInstance;
            if (to == info && active && active != sight && !active.AllowFreeLook)
            {
                previous = active;
                camera.TempAttachToSlot(sight);
            }
            else if (from == info && active == sight)
            {
                if (previous && previous.IsAvailable && previous.transform.IsChildOf(owner.transform))
                    camera.TempAttachToSlot(previous);
                else if (validSlots.GetValue(camera)is List<CameraSlot> slots && slots.Count > 0)
                    camera.ResetTempAttach();
                else
                    camera.ForceDetachCamera(0f);
                previous = null;
            }
        }

        void SightChanged(bool active)
        {
            if (!active)
                display?.Hide();
            var input = PlayerInput.Instance;
            if (input && input.CurrentPlayerUnit == owner)
                resetStick?.Invoke(input, null);
        }

        // Measured glass centre in the local frame of the rotating ring.
        static readonly Vector3 Glass = new Vector3(.007281f, .147857f, -.264693f);
        internal bool HasWindow => azimuth && azimuth.parent && owner && !owner.Neutralized;
        internal Vector3 WindowForward => -azimuth.forward;
        internal Vector3 WindowPosition => azimuth.TransformPoint(Glass) + WindowForward * .068f;

        internal void LookThroughWindow(Vector3 view)
        {
            if (!HasWindow || AarController.InAar)
                return;
            Vector3 local = azimuth.parent.InverseTransformDirection(-view);
            if (local.x * local.x + local.z * local.z < .0001f)
                return;
            var yaw = Quaternion.AngleAxis(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, Vector3.up);
            if (control && control.TurretPlatform)
                control.TurretPlatform.LocalRotation = yaw;
            azimuth.localRotation = yaw;
        }

        void LateUpdate()
        {
            if (elevation && !elevation.localRotation.Equals(lastElevation))
            {
                lastElevation = elevation.localRotation;
                left.Pose(elevation);
                right.Pose(elevation);
            }

            if (!sight || !sight.IsActive)
                return;
            var input = PlayerInput.Instance;
            if (!Selected || input.IsMapActive || input.SuspendCameraInputs || WorldScript.HideHud || AarController.InAar || (input.MenuController != null && input.MenuController.HasActiveMenu) || !CameraManager.MainCam || CameraManager.MainCam.transform.parent != sight.transform)
            {
                display?.Hide();
                return;
            }

            if (display == null)
                display = new K10Sight();
            display.Show(!GHPC.SceneController.IsDaytime, sight);
        }

        void OnDisable()
        {
            display?.Hide();
            if (registered && gun)
                gun.StopFiring();
        }

        AnimatedPart reviewPart;
        Transform[] registeredAxes;
        // Unit caches the list before roof equipment exists. Its animated parts
        // have a per-instance list of additional transforms read for every shot.
        // Register the joints there without changing AI or gun control.
        void RecordJoints(WeaponsManager manager)
        {
            var parts = owner.AnimatedParts;
            if (parts == null || !(reviewPart = parts.FirstOrDefault(p => p)))
                return;
            var ring = manager.Weapons.FirstOrDefault(w => w?.Role == WeaponSystemRole.MainGun)?.Weapon?.Feed?.Carousel?.RotationTransform;
            var known = new HashSet<Transform>(owner.AimablePlatforms.Where(p => p).Select(p => p.Transform));
            foreach (var p in parts)
            {
                if (!p)
                    continue;
                known.Add(p.Transform);
                if (p.OtherAarTransforms != null)
                    known.UnionWith(p.OtherAarTransforms);
            }

            registeredAxes = new[]
            {
                azimuth,
                elevation,
                ring
            }.Where(t => t && known.Add(t)).ToArray();
            reviewPart.OtherAarTransforms = (reviewPart.OtherAarTransforms ?? Array.Empty<Transform>()).Concat(registeredAxes).ToArray();
        }

        void ForgetJoints()
        {
            if (reviewPart && reviewPart.OtherAarTransforms != null && registeredAxes != null)
                reviewPart.OtherAarTransforms = reviewPart.OtherAarTransforms.Where(t => !registeredAxes.Any(added => ReferenceEquals(t, added))).ToArray();
        }

        void ReleaseHandle()
        {
            if (handle.IsValid())
                Addressables.Release(handle);
            handle = default;
        }

        void OnDestroy()
        {
            if (sight)
                sight.ActiveChanged -= SightChanged;
            if (registered)
            {
                registered = false;
                ForgetJoints();
                gunner.WeaponSystemChanged -= Changed;
                gunner.Weapons?.Remove(info);
                guns.Remove(gun);
                mounts.Remove(control);
                if (owner && owner.WeaponsManager && owner.WeaponsManager.Weapons != null)
                    owner.WeaponsManager.Weapons = owner.WeaponsManager.Weapons.Where(w => w != info).ToArray();
            }

            display?.Dispose();
            ReleaseHandle();
        }
    }
}

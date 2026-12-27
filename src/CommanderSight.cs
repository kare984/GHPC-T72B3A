using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using GHPC.Player;
using GHPC.Equipment.Optics;
using UnityEngine;

namespace B3AMod
{
    internal sealed partial class SosnaFireControl
    {
        static readonly PropertyInfo ZoomIndex = typeof(CameraSlot).GetProperty(nameof(CameraSlot.FovIndex));
        static readonly MethodInfo RestoreOrbit = typeof(CameraManager).GetMethod("AttachCamToSlot", Private);
        static readonly FieldInfo ExteriorIndex = typeof(CameraManager).GetField("_exteriorSlotIndex", Private);
        static readonly FieldInfo ValidSlots = typeof(CameraManager).GetField("_validCamSlots", Private);
        static readonly PropertyInfo WasOrbit = typeof(CameraManager).GetProperty(nameof(CameraManager.ExteriorSlotWasNull));

        // Keep the two equipment-linked apertures, including their damage state.
        // Save just the parameters that differ from normal hatch observation.
        sealed class ViewState
        {
            readonly CameraSlot slot;
            readonly Vector3 local;
            readonly float def, blur, shake, vibration;
            readonly float[] fovs;
            readonly Transform centre;
            readonly bool aspect, free, linked, wrap, nightOnly;
            readonly CameraSpriteManager.SpriteType sprite;
            readonly int index;
            readonly Action restoreJiggle;

            internal ViewState(CameraSlot s)
            {
                slot = s;
                local = s.transform.localPosition;
                def = s.DefaultFov;
                fovs = s.OtherFovs;
                index = s.FovIndex;
                aspect = s.fovAspect;
                free = s.AllowFreeZoom;
                wrap = s.WrapFovLevels;
                linked = s.WasUsingNightMode;
                nightOnly = s.NightSightAtNightOnly;
                sprite = s.SpriteType;
                centre = s.AutoCenterTransform;
                blur = s.BaseBlur;
                shake = s.VibrationShakeMultiplier;
                vibration = s.VibrationBlurScale;
                var jiggle = s.AdditiveJiggler;
                restoreJiggle = () => s.AdditiveJiggler = jiggle;
                ZoomIndex.SetValue(s, 0);
                if (s.VisionType != NightVisionType.Thermal)
                {
                    s.OtherFovs = new[] { 18f, 8f };
                    s.DefaultFov = 55f;
                }
                s.fovAspect = false;
                s.AllowFreeZoom = false;
                s.WrapFovLevels = false;
                s.WasUsingNightMode = false;
                s.NightSightAtNightOnly = false;
                s.SpriteType = CameraSpriteManager.SpriteType.DefaultScope;
                s.AutoCenterTransform = null;
                s.BaseBlur = s.VibrationBlurScale = s.VibrationShakeMultiplier = 0;
                s.AdditiveJiggler = null;
            }

            internal void Restore()
            {
                if (!slot)
                    return;
                slot.transform.localPosition = local;
                slot.DefaultFov = def;
                slot.OtherFovs = fovs;
                ZoomIndex.SetValue(slot, index);
                slot.fovAspect = aspect;
                slot.AllowFreeZoom = free;
                slot.WrapFovLevels = wrap;
                slot.WasUsingNightMode = linked;
                slot.NightSightAtNightOnly = nightOnly;
                slot.SpriteType = sprite;
                slot.AutoCenterTransform = centre;
                slot.BaseBlur = blur;
                slot.VibrationBlurScale = vibration;
                slot.VibrationShakeMultiplier = shake;
                restoreJiggle();
            }
        }

        CameraSlot head, intensifier, previous;
        bool commanderEnabled, changingSlot, returnExterior, returnOrbit;
        int returnIndex;
        ViewState headState, nightState;
        readonly ReticleLight commanderLight = new ReticleLight();
        RoofStation cupola;
        bool faceWindow, takeoverRequested, waitForRelease;
        float deniedUntil;
        internal bool UsingCommander => commanderEnabled;

        internal bool HasControl => commanderEnabled && takeoverRequested && commanderOwner == this &&
            commanderOverride && commanderOverride == fcs && fcs.IsOverridingNow &&
            CommanderView(CameraManager.Instance?.CameraFollow) && CanAim(PlayerInput.Instance);

        // 0 observe, 1 gun under commander control, 2 takeover declined.
        int SelectorState => HasControl ? 1 : Time.unscaledTime < deniedUntil ? 2 : 0;

        internal bool PermitInput(PlayerInput input, bool trigger)
        {
            if (trigger && waitForRelease)
                return false;
            if (!commanderEnabled)
                return true;
            // When in control the window supplies the direction instead of
            // the third-person aim cursor. Only pass a confirmed trigger.
            return trigger && HasControl;
        }

        bool WindowReady => head && head.IsAvailable && intensifier && vehicle && !vehicle.Neutralized &&
            (cupola || (cupola = GetComponentInChildren<RoofStation>(true))) && cupola.HasWindow;

        void BindCommander()
        {
            head = GetComponentsInChildren<CameraSlot>(true).FirstOrDefault(s =>
                s.name == "commander head" && s.IsExterior && s.AllowFreeLook);
            if (head && head.LinkedNightSight && head.LinkedNightSight.VisionType == NightVisionType.Thermal)
            {
                intensifier = head.LinkedNightSight;
                commanders.Add(head);
            }
            else
                MelonLoader.MelonLogger.Warning("[T72B3A] Missing cupola day / thermal link");
        }

        internal void AlignCommander()
        {
            if (!commanderEnabled || !cupola || !cupola.HasWindow || !head || !intensifier)
                return;
            var follow = CameraManager.Instance?.CameraFollow;
            var camera = CameraManager.MainCam;
            bool attached = camera && CommanderView(follow);
            if (attached && !faceWindow)
                cupola.LookThroughWindow(camera.transform.forward);
            var point = cupola.WindowPosition;
            head.transform.position = point;
            intensifier.transform.position = point;
            if (!attached)
                return;
            camera.transform.position = point;
            // The slot-change event arrives before the camera is attached.
            // Initialise only the observer, never the main turret.
            if (faceWindow)
            {
                follow.ForceAimPoint(point + cupola.WindowForward * 500f);
                faceWindow = false;
            }
        }

        void EnterWindow(CameraManager cm, CameraSlot restore)
        {
            previous = restore;
            returnExterior = cm.ExteriorMode;
            returnOrbit = cm.ExteriorSlotWasNull;
            returnIndex = (int)ExteriorIndex.GetValue(cm);
            headState = new ViewState(head);
            nightState = new ViewState(intensifier);
            commanderEnabled = faceWindow = true;
            takeoverRequested = false;
            deniedUntil = 0;
            AlignCommander();
        }

        void GiveBack()
        {
            takeoverRequested = false;
            if (commanderOverride)
            {
                SetPrivate(fcs, "_laseQueued", false);
                ReleaseLock("commander released");
                ReleaseCommander();
            }
        }

        internal void ReadCommanderKey()
        {
            if (!installed || !isActiveAndEnabled || failed || !IsPlayerVehicle())
                return;
            var input = PlayerInput.Instance;
            var cm = CameraManager.Instance;
            if (waitForRelease && !GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire"))
                waitForRelease = false;
            if (commanderEnabled && (!WindowReady || !commanders.Contains(CameraSlot.ActiveInstance) ||
                AarController.InAar || (cm && cm.CameraFollow && cm.CameraFollow.IsInFreeFlyMode)))
                StopCommanderSight();
            if (!input || !cm || !cm.CameraFollow || !Application.isFocused || !input.AllowPlayerStrictLiveInput ||
                input.BlockKeyboardInput || input.SuspendCameraInputs || input.IsMapActive || Time.timeScale <= 0 ||
                AarController.InAar || AarController.ShowXray || cm.CameraFollow.IsInFreeFlyMode ||
                cm.CameraFollow.UsingBinoculars || (input.MenuController && input.MenuController.HasActiveMenu))
                return;
            var keys = B3APlayerPreferences.CommanderBinding;
            bool toggle = Input.GetKeyDown(keys.View);
            if (!toggle)
            {
                if (!commanderEnabled || !Input.GetKeyDown(keys.Control))
                    return;
                waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
                if (takeoverRequested)
                    GiveBack();
                else if (!faceWindow && CommanderView(cm.CameraFollow) && CanAim(input))
                {
                    deniedUntil = 0;
                    takeoverRequested = true;
                    holdingCommanderPoint = false;
                    AimCommander(input);
                }
                else
                    deniedUntil = Time.unscaledTime + 1.5f;
                return;
            }

            changingSlot = true;
            try
            {
                if (commanderEnabled)
                {
                    waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
                    var restore = previous;
                    StopCommanderSight();
                    if (!returnExterior)
                    {
                        if (cm.ExteriorMode)
                            cm.ToggleCameraSlotSet();
                        if (restore && restore.IsAvailable && CameraSlot.ActiveInstance != restore)
                            cm.TempAttachToSlot(restore);
                    }
                    else if (restore && restore.IsAvailable)
                        cm.TempAttachToSlot(restore);
                    else
                    {
                        RestoreOrbit.Invoke(cm, new object[] { null });
                        WasOrbit.SetValue(cm, true);
                    }
                    return;
                }

                if (!WindowReady)
                    return;
                EnterWindow(cm, CameraSlot.ActiveInstance);
                if (!cm.ExteriorMode)
                    cm.ToggleCameraSlotSet();
                // T uses ResetTempAttach to get back to the indexed day slot.
                // Selecting a new default here would also schedule automatic
                // night activation and overwrite the player's last exterior view.
                var slots = (System.Collections.Generic.List<CameraSlot>)ValidSlots.GetValue(cm);
                int index = slots.IndexOf(head);
                if (index < 0)
                {
                    StopCommanderSight();
                    if (!returnExterior && cm.ExteriorMode)
                        cm.ToggleCameraSlotSet();
                    return;
                }
                ExteriorIndex.SetValue(cm, index);
                WasOrbit.SetValue(cm, false);
                cm.TempAttachToSlot(head);
                if (CameraSlot.ActiveInstance != head)
                {
                    StopCommanderSight();
                    return;
                }
                AlignCommander();
                head.ForceUpdateFov();
            }
            finally { changingSlot = false; }
        }

        void StopCommanderSight()
        {
            if (!commanderEnabled)
                return;
            var cm = CameraManager.Instance;
            if (cm && IsPlayerVehicle() && (changingSlot || !cm.ExteriorMode || commanders.Contains(CameraSlot.ActiveInstance)))
            {
                // A deliberate cycle to another outside position takes priority.
                ExteriorIndex.SetValue(cm, returnIndex);
                WasOrbit.SetValue(cm, returnOrbit);
            }
            GiveBack();
            commanderEnabled = faceWindow = false;
            deniedUntil = 0;
            headState?.Restore();
            nightState?.Restore();
            headState = nightState = null;
            previous = null;
            scopeCanvas.Hide();
        }

    }
}

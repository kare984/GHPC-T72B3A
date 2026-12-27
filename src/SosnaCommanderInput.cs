using GHPC.Camera;
using NativeCameraFollow = GHPC.Camera.BufferedCameraFollow;
using GHPC.Player;
using HarmonyLib;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace B3AMod
{
    [HarmonyPatch(typeof(PlayerInput), "Update")]
    internal static class SosnaCommanderInput
    {
        // Process a relinquish before the native fire/aim checks on the same frame.
        static void Prefix(PlayerInput __instance)
        {
            var unit = __instance.CurrentPlayerUnit;
            if (unit)
                unit.GetComponent<SosnaFireControl>()?.ReadCommanderKey();
        }

        // Only the local PlayerInput polling these controls is affected. Leave
        // camera zoom, night mode, driving, other crews and button-up intact.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var held = AccessTools.Method(typeof(Rewired.Player), "GetButton", new[] { typeof(string) });
            var down = AccessTools.Method(typeof(Rewired.Player), "GetButtonDown", new[] { typeof(string) });
            var filter = AccessTools.Method(typeof(SosnaCommanderInput), nameof(AllowInput));
            string action = null;
            foreach (var code in instructions)
            {
                yield return code;
                if ((code.Calls(held) && (action == "Fire" || action == "Smooth Aim" || action == "Aim Override")) ||
                    (code.Calls(down) && action == "Smooth Aim"))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(action == "Fire" ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0);
                    yield return new CodeInstruction(OpCodes.Call, filter);
                }
                action = code.opcode == OpCodes.Ldstr ? code.operand as string : null;
            }
        }

        static bool AllowInput(bool pressed, PlayerInput player, bool trigger)
        {
            if (!pressed || !player.CurrentPlayerUnit)
                return pressed;
            var control = player.CurrentPlayerUnit.GetComponent<SosnaFireControl>();
            return !control || control.PermitInput(player, trigger);
        }

        static void Postfix(PlayerInput __instance)
        {
            var control = SosnaFireControl.CommanderControl();
            if (control != null)
                control.AimCommander(__instance);
            else
                SosnaFireControl.ReleaseInactiveCommander();
        }
    }

    [HarmonyPatch(typeof(PlayerInput), "Lase")]
    internal static class SosnaCommanderLase
    {
        static bool Prefix(PlayerInput __instance)
        {
            var unit = __instance.CurrentPlayerUnit;
            var control = unit ? unit.GetComponent<SosnaFireControl>() : null;
            if (!control || !control.UsingCommander)
                return true;
            if (!control.HasControl)
                return false;
            control.AimCommander(__instance);
            return control.HasControl;
        }
    }

    [HarmonyPatch(typeof(NativeCameraFollow), "LateUpdate")]
    internal static class SosnaCommanderCamera
    {
        static readonly FieldInfo Sensitivity = AccessTools.Field(typeof(NativeCameraFollow), "aimSensitivity3P");
        static readonly FieldInfo Smoothing = AccessTools.Field(typeof(NativeCameraFollow), "SNAPPINESS");
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                bool sensitivity = instruction.LoadsField(Sensitivity);
                bool smoothing = instruction.LoadsField(Smoothing);
                yield return instruction;
                if (!sensitivity && !smoothing)
                    continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SosnaCommanderCamera), sensitivity ? nameof(EffectiveSensitivity) : nameof(EffectiveSmoothing)));
            }
        }

        internal static float EffectiveSensitivity(float native, NativeCameraFollow follow) => SosnaFireControl.CommanderControl(follow) != null ? .9375f * CameraSlot.ActiveInstance.CurrentFov / 60f : native;
        internal static float EffectiveSmoothing(float native, NativeCameraFollow follow) => SosnaFireControl.CommanderControl(follow) != null ? .45f : native;
    }
}

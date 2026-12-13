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
        static void Prefix(PlayerInput __instance)
        {
            SosnaFireControl.CommanderControl()?.AimCommander(__instance);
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

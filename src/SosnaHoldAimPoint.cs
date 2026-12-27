using GHPC.Player;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    // GHPC's fixed-range SetRange re-projects AimPoint from the current
    // ReferenceTransform position and the old aim vector. While driving
    // sideways at turret 90/180 deg that shifts the world aim point a little
    // every physics step (visible as view judder). Keep the point-stabilized
    // world aim point exactly where it was across SetRange.
    [HarmonyPatch(typeof(FireControlSystem), "SetRange")]
    internal static class SosnaHoldAimPoint
    {
        static void Prefix(FireControlSystem __instance, out Vector3 __state)
        {
            __state = __instance.AimPoint;
        }

        static void Postfix(FireControlSystem __instance, Vector3 __state)
        {
            if (!__instance.StabsActive || __instance.CurrentStabMode != StabilizationMode.WorldPoint || !__instance.ActiveDeltaD)
                return;
            if (__state.sqrMagnitude < .01f)
                return;
            var unit = PlayerInput.Instance != null ? PlayerInput.Instance.CurrentPlayerUnit : null;
            var control = unit != null ? unit.GetComponent<SosnaFireControl>() : null;
            if (control == null || !control.IsInstalled || control.MainFireControl != __instance)
                return;
            // Sub-centimetre changes accumulate when FixedUpdate runs between camera frames.
            if (!__instance.AimPoint.Equals(__state))
                __instance.SetAimWorldPosition(__state);
        }
    }
}

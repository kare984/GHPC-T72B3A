using System.Reflection;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    // For a thermal target lock, replace GHPC's aim-rate lead pipeline with a
    // direct first-order lead vector: the target's chassis velocity relative to
    // our chassis velocity multiplied by the ballistic flight time. This avoids
    // the double-counted own-motion terms that made moving-vs-moving shots miss.
    [HarmonyPatch(typeof(FireControlSystem), "GetLeadWorldOffset")]
    internal static class SosnaLockLead
    {
        static bool Prefix(FireControlSystem __instance, ref Vector3 __result)
        {
            var control = __instance.GetComponentInParent<SosnaFireControl>(true);
            if (control == null || !control.IsInstalled || control.MainFireControl != __instance)
                return true;
            if (!control.TryLockLeadWorldOffset(__instance, out __result))
                return true;
            return false;
        }
    }
}

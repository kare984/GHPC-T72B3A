using System.Linq;
using HarmonyLib;
using GHPC.Weapons;
using UnityEngine;

namespace B3AMod
{
    [HarmonyPatch(typeof(FireControlSystem), "CompensatedWeaponVector")]
    internal static class SosnaSlewGeometry
    {
        static readonly System.Reflection.FieldInfo FixParallax = AccessTools.Field(typeof(FireControlSystem), "_fixParallaxForVectorMode");
        static void Postfix(FireControlSystem __instance, ref Vector3 __result)
        {
            var owner = __instance.GetComponentInParent<SosnaFireControl>(true);
            if (owner == null || !owner.IsInstalled || owner.MainFireControl != __instance || __instance.CurrentRange <= 0)
                return;
            if (FixParallax == null || !(bool)FixParallax.GetValue(__instance))
                return;
            var muzzle = __instance.LinkedWeaponSystems?.FirstOrDefault(w => w != null && w.MuzzleIdentity != null)?.MuzzleIdentity;
            var elevation = __instance.Mounts?.LastOrDefault(m => m != null && m.Transform != null && m != __instance.TurretPlatform);
            if (muzzle == null || elevation == null)
                return;
            // The native vector solver subtracts a moving muzzle tip. A target inside
            // its circular sweep has no stable solution. Solve around the gun's actual
            // rotation pivot instead; retain the native drop and lead terms unchanged.
            // Project onto the real bore line so an authored lateral barrel offset
            // remains part of the firing solution at long range.
            var borePivot = muzzle.position + muzzle.forward * Vector3.Dot(elevation.Transform.position - muzzle.position, muzzle.forward);
            __result += muzzle.position - borePivot;
        }
    }
}

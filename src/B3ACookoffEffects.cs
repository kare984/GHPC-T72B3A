using System.Collections;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    [HarmonyPatch(typeof(SlewableTurret), "KillAmmo")]
    internal static class B3ACookoffEffects
    {
        static readonly AccessTools.FieldRef<SlewableTurret, DrivableChassis> Hull = AccessTools.FieldRefAccess<SlewableTurret, DrivableChassis>("_hull");
        static SlewableTurret currentTurret;
        static int lastEffectFrame = -1;
        static void Prefix(SlewableTurret __instance, bool fatal, bool detonated, out SlewableTurret __state)
        {
            __state = currentTurret;
            currentTurret = null;
            if (!fatal || !detonated || !__instance.AmmoHitPopsTurret)
                return;
            var owner = __instance.GetComponentInParent<Vehicle>();
            if (owner != null && owner.TryGetComponent<B3AConversionInstalled>(out _))
                currentTurret = __instance;
        }

        static void Finalizer(SlewableTurret __state) => currentTurret = __state;
        internal static bool Defer(TankParticleEffect effect)
        {
            if (currentTurret == null || !currentTurret.PoppedTurret || effect.EffectPrefab == null || effect.Repeatable || effect.RequiresTurret || (effect.Animations?.Length ?? 0) != 0)
                return false;
            var turretEffects = currentTurret.PoppedTurretFx;
            var hullEffects = Hull(currentTurret)?.AmmoFireNoTurretFx;
            if (!Contains(turretEffects, effect) && !Contains(hullEffects, effect))
                return false;
            MelonCoroutines.Start(PlayAfterImpact(effect));
            return true;
        }

        static bool Contains(TankParticleEffect[] effects, TankParticleEffect effect) => effects != null && System.Array.IndexOf(effects, effect) >= 0;
        static IEnumerator PlayAfterImpact(TankParticleEffect effect)
        {
            do
            {
                yield return null;
            }
            while (lastEffectFrame == Time.frameCount);
            if (effect == null || !effect.gameObject.scene.isLoaded)
                yield break;
            lastEffectFrame = Time.frameCount;
            effect.Activate();
        }
    }

    [HarmonyPatch(typeof(TankParticleEffect), nameof(TankParticleEffect.Activate))]
    internal static class B3ACookoffParticleActivate
    {
        static bool Prefix(TankParticleEffect __instance) => !B3ACookoffEffects.Defer(__instance);
    }
}

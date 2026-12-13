using System;
using System.Reflection;
using GHPC;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    // Observe the native return value, without performing a second thickness raycast.
    internal static class ArmorHitTelemetry
    {
        [ThreadStatic]
        static LiveRound current;
        internal sealed class HitState
        {
            internal LiveRound Previous;
            internal bool Record;
            internal float Before;
            internal string Piece;
            internal int ColliderId;
            internal bool FineEra;
            internal bool SpentBefore;
            internal UniformArmor Armor;
        }

        internal static void Register(HarmonyLib.Harmony h)
        {
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            h.Patch(AccessTools.Method(typeof(LiveRound), "penCheck"), prefix: new HarmonyMethod(typeof(ArmorHitTelemetry).GetMethod("Begin", flags)), postfix: new HarmonyMethod(typeof(ArmorHitTelemetry).GetMethod("End", flags)), finalizer: new HarmonyMethod(typeof(ArmorHitTelemetry).GetMethod("Cleanup", flags)));
            foreach (var type in new[]
            {
                typeof(UniformArmor),
                typeof(VariableArmor)
            }

            )
                h.Patch(AccessTools.Method(type, "GetLosThickness"), postfix: new HarmonyMethod(typeof(ArmorHitTelemetry).GetMethod("Measured", flags)));
            ModLog.Info("[ARMORTRACE] Native LOS / ammo-adjusted resistance / remaining penetration enabled; primary rounds only");
        }

        static void Begin(LiveRound __instance, Collider cObject, out HitState __state)
        {
            __state = new HitState
            {
                Previous = current
            };
            current = __instance.IsSpall ? null : __instance;
            if (current == null || cObject == null)
                return;
            var module = cObject.GetComponent<FineEraModule>();
            bool fine = module != null || cObject.GetComponent<FineEraCasing>() != null;
            if (cObject.GetComponent<B3AArmourMarker>() == null && !fine)
                return;
            __state.Record = true;
            __state.ColliderId = cObject.GetInstanceID();
            __state.Before = current.CurrentPenRating;
            var armor = cObject.GetComponent<UniformArmor>();
            __state.Piece = armor != null ? armor.Name : cObject.name;
            __state.FineEra = fine;
            __state.Armor = armor;
            __state.SpentBefore = armor != null && armor.IsDetonated;
        }

        static void Measured(IArmor __instance, ResistanceType type, bool isSpall, bool forcePhysicalDimensionsOnly, float __result)
        {
            if (current == null || isSpall || forcePhysicalDimensionsOnly)
                return;
            var component = __instance as Component;
            if (component == null || (component.GetComponent<B3AArmourMarker>() == null && component.GetComponent<FineEraModule>() == null && component.GetComponent<FineEraCasing>() == null))
                return;
            float adjusted = __result;
            var optimizations = current.Info.ArmorOptimizations;
            if (optimizations != null)
                foreach (var optimization in optimizations)
                    if (optimization.Armor == __instance.ArmorType)
                        adjusted *= optimization.RhaRatio;
            ModLog.Info("[ARMORTRACE] shot=" + current.ID + " ammo=" + current.Info.Name + " piece=" + component.name + " threat=" + type + " nativeLOSmm=" + __result.ToString("F2") + " ammoAdjustedLOSmm=" + adjusted.ToString("F2") + " penBeforeMm=" + current.CurrentPenRating.ToString("F2"));
        }

        static void End(LiveRound __instance, bool __result, HitState __state)
        {
            if (__state != null && __state.Record)
                ModLog.Info("[ARMORRESULT] shot=" + __instance.ID + " piece=" + __state.Piece + " colliderId=" + __state.ColliderId + " continued=" + __result + " penBeforeMm=" + __state.Before.ToString("F2") + " penAfterMm=" + __instance.CurrentPenRating.ToString("F2"));
            if (__state != null && __state.Record && __state.FineEra)
                ModLog.Info("[FINEERABALLISTICS] shot=" + __instance.ID + " ammo=" + __instance.Info.Name + " module=" + __state.Piece + " continued=" + __result + " penBeforeMm=" + __state.Before.ToString("F2") + " penAfterMm=" + __instance.CurrentPenRating.ToString("F2") + " consumedMm=" + (__state.Before - __instance.CurrentPenRating).ToString("F2") + " spentBefore=" + __state.SpentBefore + " spentAfter=" + (__state.Armor != null && __state.Armor.IsDetonated));
        }

        static Exception Cleanup(Exception __exception, HitState __state)
        {
            current = __state != null ? __state.Previous : null;
            return __exception;
        }
    }
}

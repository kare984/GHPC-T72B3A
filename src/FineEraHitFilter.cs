using System;
using System.Reflection;
using GHPC;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    // Native ERA triggers on any penetrating hit. Let fragments and small arms
    // pass the reactive fill without consuming it; the separate steel casing remains.
    internal static class FineEraHitFilter
    {
        static bool registered;
        internal sealed class State
        {
            internal UniformArmor Armor;
            internal float Ke, Ce;
            internal bool Era;
        }

        internal static void Register()
        {
            if (registered)
                return;
            var h = new HarmonyLib.Harmony("B3AMod.FineEraHitFilter");
            h.Patch(AccessTools.Method(typeof(LiveRound), "penCheck"), prefix: new HarmonyMethod(typeof(FineEraHitFilter).GetMethod("Pre", BindingFlags.Static | BindingFlags.NonPublic)), finalizer: new HarmonyMethod(typeof(FineEraHitFilter).GetMethod("Restore", BindingFlags.Static | BindingFlags.NonPublic)));
            registered = true;
        }

        static void Pre(LiveRound __instance, Collider cObject, out State __state)
        {
            __state = null;
            if (cObject == null || cObject.GetComponent<FineEraModule>() == null)
                return;
            bool ignore = __instance.IsSpall || (__instance.Info != null && __instance.Info.Caliber > 0 && __instance.Info.Caliber <= 30f);
            if (!ignore)
                return;
            var a = cObject.GetComponent<UniformArmor>();
            __state = new State
            {
                Armor = a,
                Ke = a.PrimarySabotRha,
                Ce = a.PrimaryHeatRha,
                Era = a.IsEra
            };
            FineEraInstaller.EraFlag.SetValue(a, false);
            a.PrimarySabotRha = 0;
            a.PrimaryHeatRha = 0;
        }

        static Exception Restore(Exception __exception, State __state)
        {
            if (__state != null && __state.Armor != null)
            {
                FineEraInstaller.EraFlag.SetValue(__state.Armor, __state.Era);
                __state.Armor.PrimarySabotRha = __state.Ke;
                __state.Armor.PrimaryHeatRha = __state.Ce;
            }

            return __exception;
        }
    }
}

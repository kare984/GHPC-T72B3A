using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.Vehicle;
using GHPC.AI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace B3AMod
{
    internal sealed class B3ASpawnDecision : MonoBehaviour
    {
        internal bool Selected;
    }

    internal static class B3ASpawnPolicy
    {
        [ThreadStatic]
        static Stack<string> requests;
        internal static bool Eligible(string key) => string.Equals(key, "T72M1", StringComparison.OrdinalIgnoreCase) || string.Equals(key, "T72M", StringComparison.OrdinalIgnoreCase);
        internal static bool Draw(int percent, int roll) => Math.Max(0, Math.Min(100, percent)) > Math.Max(0, Math.Min(99, roll));
        internal static bool IsShowcase => SceneManager.GetActiveScene().name == B3ASpawnerInstaller.Showcase;

        internal static bool SelectExisting(Vehicle vehicle)
        {
            if (vehicle == null)
                return false;
            if (B3AUnitRegistry.IsOurs(vehicle))
                return true;
            var decision = vehicle.GetComponent<B3ASpawnDecision>();
            if (decision != null)
                return decision.Selected;
            if (IsShowcase || !Eligible(vehicle.UniqueName))
                return false;
            return Decide(vehicle, B3APlayerPreferences.MissionReplacementChance(), UnityEngine.Random.Range(0, 100));
        }

        internal static bool Decide(Vehicle vehicle, int percent, int roll)
        {
            var decision = vehicle.GetComponent<B3ASpawnDecision>();
            if (decision != null)
                return decision.Selected;
            decision = vehicle.gameObject.AddComponent<B3ASpawnDecision>();
            decision.Selected = Draw(percent, roll);
            if (decision.Selected)
                B3AUnitRegistry.SetKey(vehicle, B3AUnitRegistry.Key, B3AUnitRegistry.Display);
            return decision.Selected;
        }

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            harmony.CreateClassProcessor(typeof(B3AUnitRegistry.MenuListPatch)).Patch();
            harmony.CreateClassProcessor(typeof(StringSpawn)).Patch();
            harmony.CreateClassProcessor(typeof(SpawnSetup)).Patch();
            harmony.CreateClassProcessor(typeof(LookupPatch)).Patch();
        }

        [HarmonyPatch(typeof(UnitSpawner), "GetMetadataByUniqueName")]
        internal static class LookupPatch
        {
            static void Prefix()
            {
                B3AUnitRegistry.EnsureRegistered();
            }
        }

        [HarmonyPatch(typeof(UnitSpawner), "SpawnUnit", new Type[] { typeof(string), typeof(UnitMetaData), typeof(WaypointHolder), typeof(Transform) })]
        internal static class StringSpawn
        {
            static void Prefix(string __0)
            {
                if (requests == null)
                    requests = new Stack<string>();
                requests.Push(__0);
            }

            static void Postfix(string __0, IUnit __result)
            {
                if (string.Equals(__0, B3AUnitRegistry.Key, StringComparison.OrdinalIgnoreCase) && __result is Vehicle vehicle)
                    B3AUnitRegistry.SetKey(vehicle, B3AUnitRegistry.Key, B3AUnitRegistry.Display);
            }

            static Exception Finalizer(Exception __exception)
            {
                if (requests != null && requests.Count > 0)
                    requests.Pop();
                return __exception;
            }
        }

        [HarmonyPatch(typeof(UnitSpawner), "DoSpawnSetup")]
        internal static class SpawnSetup
        {
            static void Prefix(GameObject unitRootObject)
            {
                var v = unitRootObject.GetComponent<Vehicle>();
                if (v == null)
                    return;
                string request = requests != null && requests.Count > 0 ? requests.Peek() : null;
                if (string.Equals(request, B3AUnitRegistry.Key, StringComparison.OrdinalIgnoreCase) || unitRootObject.name == B3AUnitRegistry.Key)
                {
                    B3AUnitRegistry.SetKey(v, B3AUnitRegistry.Key, B3AUnitRegistry.Display);
                    return;
                }

                if (request != null && !Eligible(request))
                    return;
                SelectExisting(v);
            }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using GHPC;
using GHPC.Mission;
using GHPC.Vehicle;
using GHPC.Mission.Data;
using GHPC.UI.Menu;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Registers T-72B3A as its OWN unit entry, leaving the vanilla T-72M1 untouched.
    ///
    /// Same mechanism the T-90M mod uses: the metadata copies the base unit's PrefabReference (a mod bundle cannot be
    /// referenced by Addressables), but everything else - name, class, army, ammo - is ours. The model swap and our
    /// armour then run for this unit only.
    /// </summary>
    internal static class B3AUnitRegistry
    {
        internal const string Key = "T72B3A";
        internal const string Display = "T-72B3A";
        internal const string Base = "T72M1";
        // Registers through the shared ScriptableObject instance, so ANY menu that lists units (mission editor,
        // proving ground spawner, customizer) sees the entry - not just the mission config panel.
        static readonly System.Reflection.FieldInfo UnitName = AccessTools.Field(typeof(Unit), "_uniqueName");
        static readonly System.Collections.Generic.HashSet<int> logged = new System.Collections.Generic.HashSet<int>();
        /// <summary>True when this vehicle belongs to OUR unit entry, so vanilla T-72M1s stay untouched.</summary>
        internal static bool IsOurs(Vehicle vic)
        {
            if (vic == null)
                return false;
            var unit = vic.GetComponentInParent<Unit>() ?? vic.GetComponentInChildren<Unit>(true);
            if (unit == null)
                return false;
            string n = UnitName != null ? UnitName.GetValue(unit) as string : null;
            if (logged.Add(vic.GetInstanceID()))
                ModLog.Info("[UNIT] spawned vehicle key=[" + n + "]");
            return string.Equals(n, Key, System.StringComparison.OrdinalIgnoreCase);
        }

        internal static string KeyOf(Unit u)
        {
            return u == null || UnitName == null ? null : UnitName.GetValue(u) as string;
        }

        internal static void SetKey(Unit u, string key, string friendly)
        {
            if (u == null)
                return;
            UnitName?.SetValue(u, key);
            var f = AccessTools.Field(typeof(Unit), "_friendlyName");
            f?.SetValue(u, friendly);
        }

        internal static void EnsureRegistered()
        {
            foreach (var lookup in Resources.FindObjectsOfTypeAll<UnitPrefabLookupScriptable>())
            {
                if (lookup == null || lookup.AllUnits == null)
                    continue;
                if (lookup.AllUnits.Any(m => m != null && m.Name == Key))
                    continue;
                Register(lookup);
            }
        }

        /// <summary>The spawner caches the lookup in a dictionary built at Awake, so a late registration is invisible
        /// to the Tab menu until that cache is emptied.</summary>
        static void ClearSpawnerCache()
        {
            var fi = AccessTools.Field(typeof(UnitSpawner), "_prefabLookupCached");
            if (fi == null)
                return;
            foreach (var s in Resources.FindObjectsOfTypeAll<UnitSpawner>())
                if (s != null)
                    fi.SetValue(s, null);
        }

        static UnityEngine.AddressableAssets.AssetReference OwnReference(UnityEngine.AddressableAssets.AssetReference source) => source == null ? null : new UnityEngine.AddressableAssets.AssetReference(source.AssetGUID)
        {
            SubObjectName = source.SubObjectName
        };
        static void Register(UnitPrefabLookupScriptable lookup)
        {
            var baseMeta = lookup.AllUnits.FirstOrDefault(m => m != null && m.Name == Base);
            if (baseMeta == null || baseMeta.PrefabReference == null)
            {
                ModLog.Info("[UNIT] base metadata missing, cannot register");
                return;
            }

            var list = lookup.AllUnits.ToList();
            list.Add(new UnitPrefabLookupScriptable.UnitPrefabMetadata { Name = Key, FriendlyName = Display, PrefabReference = baseMeta.PrefabReference, BaseAmmoClipsReference = OwnReference(baseMeta.BaseAmmoClipsReference), UseDecalLayout = baseMeta.UseDecalLayout, DecalLayout = baseMeta.DecalLayout, Army = baseMeta.Army, Class = baseMeta.Class, AlternativeClasses = baseMeta.AlternativeClasses, AllowInCustomizer = true, });
            lookup.AllUnits = list.ToArray();
            (AccessTools.Field(typeof(MissionConfigMenuPanel), "_unitKeysByClassCached")?.GetValue(null) as System.Collections.IDictionary)?.Clear();
            ClearSpawnerCache();
            ModLog.Info("[UNIT] registered " + Key);
        }

        [HarmonyPatch(typeof(MissionConfigMenuPanel), "GetUnitKeysByClass")]
        internal static class MenuListPatch
        {
            static readonly AccessTools.FieldRef<MissionConfigMenuPanel, UnitPrefabLookupScriptable> AllUnits = AccessTools.FieldRefAccess<MissionConfigMenuPanel, UnitPrefabLookupScriptable>("_allUnitsScriptable");
            static readonly System.Reflection.FieldInfo Cache = AccessTools.Field(typeof(MissionConfigMenuPanel), "_unitKeysByClassCached");
            static void Prefix(MissionConfigMenuPanel __instance)
            {
                var lookup = AllUnits(__instance);
                if (lookup == null || lookup.AllUnits == null)
                    return;
                if (lookup.AllUnits.Any(m => m != null && m.Name == Key))
                    return;
                var baseMeta = lookup.AllUnits.FirstOrDefault(m => m != null && m.Name == Base);
                if (baseMeta == null || baseMeta.PrefabReference == null)
                {
                    ModLog.Info("[UNIT] base metadata missing, cannot register");
                    return;
                }

                var list = lookup.AllUnits.ToList();
                list.Add(new UnitPrefabLookupScriptable.UnitPrefabMetadata { Name = Key, FriendlyName = Display, PrefabReference = baseMeta.PrefabReference, // shared, see the class comment
 BaseAmmoClipsReference = OwnReference(baseMeta.BaseAmmoClipsReference), UseDecalLayout = baseMeta.UseDecalLayout, DecalLayout = baseMeta.DecalLayout, Army = baseMeta.Army, Class = baseMeta.Class, AlternativeClasses = baseMeta.AlternativeClasses, AllowInCustomizer = true, });
                lookup.AllUnits = list.ToArray();
                (Cache?.GetValue(null) as System.Collections.IDictionary)?.Clear();
                (AccessTools.Field(typeof(MissionConfigMenuPanel), "_unitKeysByClassCached")?.GetValue(null) as System.Collections.IDictionary)?.Clear();
                ClearSpawnerCache();
                ModLog.Info("[UNIT] registered " + Key);
            }
        }
    }
}

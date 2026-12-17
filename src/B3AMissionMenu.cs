using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GHPC;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.UI.Menu;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace B3AMod
{
    // Menu-only preset IDs, scoped to the native in-memory customization object.
    // These rows must never enter the game's _ammoDataObjects collection: native
    // rows require an AmmoLogisticsScriptable from the game's own catalog.
    internal static class B3AMissionMenu
    {
        static readonly string[] groups =
        {
            "APFSDS",
            "HEAT",
            "HE",
            "ATGM"
        };
        static readonly ConditionalWeakTable<DynamicMissionMetadataOverrides, Choices> applied = new ConditionalWeakTable<DynamicMissionMetadataOverrides, Choices>();
        static readonly ConditionalWeakTable<MissionConfigMenuPanel, Editor> editors = new ConditionalWeakTable<MissionConfigMenuPanel, Editor>();
        static FieldInfo selection, units, prefab, friendlyParent, enemyParent, dropdown, composer, activeOverrides;
        static MethodInfo refresh, allegiance;
        static bool ready, warned;
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                var panel = typeof(MissionConfigMenuPanel);
                selection = Field(panel, "<SelectedMission>k__BackingField");
                units = Field(panel, "_unitDataObjects");
                prefab = Field(panel, "_ammoDataDisplayPrefab");
                friendlyParent = Field(panel, "_friendlyAmmoDataParent");
                enemyParent = Field(panel, "_enemyAmmoDataParent");
                dropdown = Field(typeof(MissionConfigAmmoSelectionEntry), "_dropdown");
                composer = Field(typeof(DynamicMissionComposer), "_instance");
                activeOverrides = Field(typeof(DynamicMissionComposer), "_flexOverrides");
                refresh = Method(panel, "ForcePanelRefresh");
                allegiance = Method(panel, "GetLabelAllegiance");
                harmony.Patch(Method(panel, "ClearAllContents"), prefix: Hook(nameof(ClearRows)));
                harmony.Patch(Method(panel, "OnDisable"), prefix: Hook(nameof(Discard)));
                harmony.Patch(Method(panel, "OnDestroy"), prefix: Hook(nameof(Discard)));
                harmony.Patch(Method(panel, "RevertPanelData"), prefix: Hook(nameof(Discard)));
                harmony.Patch(Method(panel, "RefreshPanelData"), postfix: Hook(nameof(Render)));
                harmony.Patch(Method(panel, "SavePanelData"), postfix: Hook(nameof(Save)));
                harmony.Patch(Method(panel, "GetAmmoSetsByUnit"), prefix: Hook(nameof(SkipDonor)));
                ready = true;
                ModLog.Info("[B3A_MENU] mission preset rows ready");
            }
            catch (Exception e)
            {
                Warn(e);
            }
        }

        static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.Name, name);
        static MethodInfo Method(Type type, string name) => AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);
        static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(B3AMissionMenu), name);
        static void Warn(Exception e)
        {
            if (warned)
                return;
            warned = true;
            ModLog.Info("[B3A_MENU] local choices unavailable: " + e.GetBaseException().Message);
        }

        static bool IsOurs(string key) => string.Equals(key, B3AUnitRegistry.Key, StringComparison.OrdinalIgnoreCase);
        static bool SkipDonor(string __0, ref List<int> __1, ref List<AmmoLogisticsScriptable> __result)
        {
            if (!ready || !IsOurs(__0))
                return true;
            __1 = new List<int>();
            __result = new List<AmmoLogisticsScriptable>();
            return false;
        }

        internal sealed class Choices
        {
            internal readonly Dictionary<Faction, string[]> Presets = new Dictionary<Faction, string[]>();
            internal Choices Copy()
            {
                var result = new Choices();
                foreach (var item in Presets)
                    result.Presets[item.Key] = (string[])item.Value.Clone();
                return result;
            }
        }

        sealed class Editor
        {
            internal string Mission;
            internal Choices Draft;
            internal readonly List<GameObject> Rows = new List<GameObject>();
            internal void Clear()
            {
                foreach (var row in Rows)
                {
                    if (row == null)
                        continue;
                    row.SetActive(false);
                    if (Application.isPlaying)
                        Object.Destroy(row);
                    else
                        Object.DestroyImmediate(row);
                }

                Rows.Clear();
            }
        }

        static void ClearRows(MissionConfigMenuPanel __instance)
        {
            if (editors.TryGetValue(__instance, out var editor))
                editor.Clear();
        }

        static void Discard(MissionConfigMenuPanel __instance)
        {
            ClearRows(__instance);
            editors.Remove(__instance);
        }

        internal static Choices GetDraft(DynamicMissionMetadataOverrides native) => native != null && applied.TryGetValue(native, out var prior) ? prior.Copy() : new Choices();
        internal static void Commit(DynamicMissionMetadataOverrides native, Choices draft)
        {
            if (native == null)
                return;
            applied.Remove(native);
            if (draft.Presets.Count > 0)
                applied.Add(native, draft.Copy());
        }

        static void Save(MissionConfigMenuPanel __instance)
        {
            if (!ready || !editors.TryGetValue(__instance, out var editor))
                return;
            var native = __instance.LocalTempOverrides;
            if (native == null || native.MissionName != editor.Mission || !ReferenceEquals(native, DynamicMissionLauncher.GetFlexOverrides(editor.Mission)))
                return;
            Commit(native, editor.Draft);
        }

        internal static Faction Side(Faction original, bool friendly)
        {
            if (friendly || original == Faction.Neutral)
                return original;
            return original == Faction.Blue ? Faction.Red : Faction.Blue;
        }

        static void Render(MissionConfigMenuPanel __instance)
        {
            if (!ready)
                return;
            try
            {
                var mission = selection.GetValue(__instance) as MissionMetaData;
                if (mission == null || !mission.IsFlexMission)
                    return;
                var name = mission.MissionSceneReference.Name;
                if (string.IsNullOrEmpty(name))
                    return;
                var original = mission.FlexMissionData.MissionData.PlayerFaction;
                var sides = new Dictionary<Faction, bool>();
                foreach (var go in (List<GameObject>)units.GetValue(__instance))
                {
                    if (go == null || !go.TryGetComponent<MissionConfigUnitSelectionEntry>(out var entry) || !IsOurs(entry.GetSelectedUnitNameKey()))
                        continue;
                    sides[Side(original, entry.IsFriendly)] = entry.IsFriendly;
                }

                var editor = editors.GetValue(__instance, _ => new Editor());
                if (editor.Mission != name)
                {
                    editor.Mission = name;
                    editor.Draft = GetDraft(DynamicMissionLauncher.GetFlexOverrides(name));
                }

                foreach (var side in editor.Draft.Presets.Keys.ToArray())
                    if (!sides.ContainsKey(side))
                        editor.Draft.Presets.Remove(side);
                if (sides.Count == 0)
                    return;
                var global = B3APlayerPreferences.Ammo();
                var template = (GameObject)prefab.GetValue(__instance);
                foreach (var item in sides)
                {
                    var side = item.Key;
                    bool friendly = item.Value;
                    var parent = (Transform)(friendly ? friendlyParent : enemyParent).GetValue(__instance);
                    var prefix = (string)allegiance.Invoke(__instance, new object[] { friendly, original == Faction.Neutral });
                    ShowRows(editor.Draft, side, global, (label, options, index, choose) =>
                    {
                        var row = Object.Instantiate(template, parent);
                        editor.Rows.Add(row);
                        var entry = row.GetComponent<MissionConfigAmmoSelectionEntry>();
                        entry.SetLabel(prefix + B3AUnitRegistry.Display + " " + label);
                        entry.SetMetadata(friendly, index);
                        Bind((TMP_Dropdown)dropdown.GetValue(entry), options, index, value =>
                        {
                            if (row == null || !row.activeInHierarchy || !editor.Rows.Contains(row))
                                return;
                            choose(value);
                            refresh.Invoke(__instance, null);
                        });
                    });
                }
            }
            catch (Exception e)
            {
                Discard(__instance);
                Warn(e);
            }
        }

        internal static void Bind(TMP_Dropdown control, List<string> options, int index, Action<int> changed)
        {
            control.ClearOptions();
            control.AddOptions(options);
            control.SetValueWithoutNotify(index);
            control.RefreshShownValue();
            control.onValueChanged.AddListener(value =>
            {
                if (value >= 0 && value < options.Count)
                    changed(value);
            });
        }

        internal static void ShowRows(Choices draft, Faction side, B3AAmmoSettings global, Action<string, List<string>, int, Action<int>> add)
        {
            var defaults = global.preset ?? new B3APresetAmmo();
            string[] ids =
            {
                defaults.apfsds,
                defaults.heat,
                defaults.he,
                defaults.missile
            };
            bool custom = string.Equals(global.mode, "custom", StringComparison.OrdinalIgnoreCase);
            var selected = draft.Presets.TryGetValue(side, out var saved) ? saved : new string[groups.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                int slot = i;
                var options = B3AAmmoCatalog.Specs.Where(s => s.Family == groups[slot]).Select(s => s.Id).Distinct().ToList();
                if (options.Count == 0)
                    continue;
                string baseline = custom && saved == null ? "Custom" : B3AAmmoCatalog.Normalize(ids[slot]);
                options.Insert(0, "Default (" + baseline + ")");
                int index = Math.Max(0, options.IndexOf(selected[slot]));
                add(groups[slot], options, index, value =>
                {
                    selected[slot] = value == 0 ? null : options[value];
                    if (selected.All(id => id == null))
                        draft.Presets.Remove(side);
                    else
                        draft.Presets[side] = selected;
                });
            }
        }

        // The existing settings provider supplies a fresh copy. An untouched
        // menu (including a custom global setup) is passed through unchanged.
        internal static B3AAmmoSettings WithPreset(DynamicMissionMetadataOverrides native, Faction side, B3AAmmoSettings local)
        {
            if (native == null || !applied.TryGetValue(native, out var saved) || !saved.Presets.TryGetValue(side, out var ids))
                return local;
            var p = local.preset ?? new B3APresetAmmo();
            local.preset = new B3APresetAmmo
            {
                apfsds = ids[0] ?? p.apfsds,
                heat = ids[1] ?? p.heat,
                he = ids[2] ?? p.he,
                missile = ids[3] ?? p.missile
            };
            local.mode = "preset";
            return local;
        }

        internal static B3AAmmoSettings ForCurrentMission(Unit unit, B3AAmmoSettings local)
        {
            if (!ready || unit == null)
                return local;
            try
            {
                if (!IsOurs(B3AUnitRegistry.KeyOf(unit)))
                    return local;
                // Require the live composer's exact in-memory override, not a
                // stale scene name from the last time the menu was opened.
                var current = composer.GetValue(null) as DynamicMissionComposer;
                if (current == null)
                    return local;
                var native = activeOverrides.GetValue(current) as DynamicMissionMetadataOverrides;
                if (native == null || string.IsNullOrEmpty(native.MissionName) || native.MissionName != DynamicMissionComposer.CurrentMissionNameKey || !ReferenceEquals(native, DynamicMissionLauncher.GetFlexOverrides(native.MissionName)))
                    return local;
                return WithPreset(native, unit.Allegiance, local);
            }
            catch (Exception e)
            {
                Warn(e);
                return local;
            }
        }
    }
}

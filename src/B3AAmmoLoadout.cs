using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using GHPC.Weapons;
using GHPC.Weaponry;
using HarmonyLib;
using UnityEngine;
using NativeRack = GHPC.Weapons.AmmoRack;

namespace B3AMod
{
    [DefaultExecutionOrder(350)]
    internal sealed class B3AAmmoLoadout : MonoBehaviour
    {
        static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        internal WeaponSystem Weapon;
        internal B3AAmmoSettings Settings;
        bool done;
        float born;
        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3AAmmoLoadout>() == null)
                v.gameObject.AddComponent<B3AAmmoLoadout>().born = Time.time;
        }

        void LateUpdate()
        {
            if (done || Time.time - born < .25f)
                return;
            Weapon = GetComponentsInChildren<WeaponSystem>(true).FirstOrDefault(w => w.Feed != null && w.Feed.ReadyRack != null && w.Feed.ReadyRack.ClipTypes != null && w.Feed.ReadyRack.ClipTypes.Any(c => c?.MinimalPattern?.Any(a => a != null && a.AmmoType != null && a.AmmoType.Caliber == 125) == true));
            if (Weapon == null)
            {
                if (Time.time - born > 20)
                {
                    done = true;
                    ModLog.Info("[B3A_AMMO] main gun unavailable");
                }

                return;
            }

            try
            {
                Install(B3AAmmoSettings.Read(GetComponent<Unit>()));
                done = true;
            }
            catch (Exception e)
            {
                done = true;
                ModLog.Info("[B3A_AMMO] setup failed: " + e);
            }
        }

        static void Field(object obj, string name, object value)
        {
            obj.GetType().GetField(name, F).SetValue(obj, value);
        }

        internal void Install(B3AAmmoSettings settings)
        {
            var feed = Weapon.Feed;
            var ready = feed.ReadyRack;
            var manager = GetComponentsInChildren<LoadoutManager>(true).FirstOrDefault(m => m.RackLoadouts != null && m.RackLoadouts.Any(r => r.Rack == ready));
            if (manager == null)
                throw new InvalidOperationException("Native main-gun loadout manager missing");
            var reserve = manager.RackLoadouts.Select(r => r.Rack).FirstOrDefault(r => r != null && r != ready);
            if (reserve == null)
                throw new InvalidOperationException("Native reserve rack missing");
            manager.StopRestock();
            Field(manager, "_nextRestockClipIndex", 0);
            Settings = settings;
            bool fallback;
            var entries = settings.Resolve(out fallback);
            if (fallback)
                ModLog.Info("[B3A_AMMO_CONFIG] invalid/over-cap input; entire preset restored");
            var templates = ready.ClipTypes.Concat(reserve.ClipTypes ?? new AmmoType.AmmoClip[0]).Where(c => c?.MinimalPattern != null).SelectMany(c => c.MinimalPattern).Where(a => a != null).Select(a => a.AmmoType).Concat(Resources.FindObjectsOfTypeAll<AmmoCodexScriptable>().Select(c => c.AmmoType)).Where(a => a != null).Distinct().ToArray();
            var ids = entries.Select(e => e.ammo).Distinct().ToArray();
            if (ids.Length == 0)
                ids = new[]
                {
                    "3BM60"
                };
            var clips = ids.Select(id => B3AAmmoCatalog.Get(id, templates)).ToArray();
            var byId = ids.Select((id, i) => new { id, i }).ToDictionary(x => x.id, x => clips[x.i]);
            if (clips.Any(c => c.MinimalPattern[0].AmmoType.VisualModel == null))
                throw new InvalidOperationException("Current mission ammo visuals not ready");
            var compatibility = manager.LoadedAmmoTypes?.FirstOrDefault(c => c != null)?.CompatibleWeaponSystems;
            var codices = clips.Select(c =>
            {
                var so = ScriptableObject.CreateInstance<AmmoClipCodexScriptable>();
                so.name = "B3A " + c.Name;
                so.ClipType = c;
                so.CompatibleWeaponSystems = compatibility;
                return so;
            }).ToArray();
            var list = ScriptableObject.CreateInstance<VehicleAmmoListScriptable>();
            list.name = "B3A configured main gun ammunition";
            list.AmmoClips = codices;
            Field(manager, "_loadedAmmoList", list);
            manager.LoadedAmmoTypes = codices;
            manager.TotalAmmoCounts = ids.Select(id => entries.FirstOrDefault(e => e.ammo == id)?.count ?? 0).ToArray();
            Field(manager, "_totalAmmoTypes", ids.Length);
            Field(manager, "_totalAmmoCount", entries.Sum(e => e.count));
            // Native visual/flammable removal preserves paired charges and the rack's
            // own indices; no synthetic inventory list runs alongside native ammo.
            foreach (var rack in manager.RackLoadouts.Select(r => r.Rack).Where(r => r != null).Distinct())
            {
                foreach (var slot in rack.VisualSlots.ToArray())
                    if (slot != null)
                        typeof(NativeRack).GetMethod("RemoveAmmoVisualFromSlot", F).Invoke(rack, new object[] { slot });
                rack.StoredClips.Clear();
                if (rack != ready && rack != reserve)
                {
                    rack.ClipTypes = new AmmoType.AmmoClip[0];
                    rack.ClipCapacity = 0;
                    rack.UseVisibleRounds = false;
                }
                else
                    rack.ClipTypes = clips;
            }

            // The stock T-72 splits reserves between dry/wet racks. Consolidate all
            // configured reserve rounds into23 paired positions; no hidden stock ammo.
            manager.RackLoadouts = new[]
            {
                manager.RackLoadouts.First(r => r.Rack == ready),
                manager.RackLoadouts.First(r => r.Rack == reserve)
            };
            EnsureSlots(ready, 22);
            EnsureSlots(reserve, 23);
            ready.ClipCapacity = 22;
            reserve.ClipCapacity = 23;
            var readyIds = B3AAmmoSettings.Ready(entries);
            var remaining = entries.ToDictionary(e => e.ammo, e => e.count);
            foreach (string id in readyIds)
                remaining[id]--;
            var reserveIds = new List<string>();
            while (remaining.Any(p => p.Value > 0))
                foreach (string id in remaining.Keys.ToArray())
                    if (remaining[id] > 0)
                    {
                        reserveIds.Add(id);
                        remaining[id]--;
                    }

            var allocations = new[]
            {
                readyIds,
                reserveIds
            };
            var rackCounts = new List<int[]>();
            for (int j = 0; j < 2; j++)
            {
                var rack = j == 0 ? ready : reserve;
                for (int i = 0; i < allocations[j].Count; i++)
                {
                    var clip = byId[allocations[j][i]];
                    if (rack.UseVisibleRounds)
                        rack.AddVisibleClip(i, clip, true);
                    else
                        rack.AddInvisibleClip(clip);
                }

                var counts = ids.Select(id => allocations[j].Count(s => s == id)).ToArray();
                rackCounts.Add(counts);
                var allocation = manager.RackLoadouts.First(r => r.Rack == rack);
                allocation.AmmoCounts = counts;
                allocation.FixedChoices = new LoadoutManager.RackLoadoutFixedChoice[0];
                allocation.ForbiddenAmmoIndices = new int[0];
                allocation.OverrideInitialClips = null;
                allocation.Interleave = true;
            }

            Field(manager, "_nonFixedAmmoClipCountsByRack", rackCounts);
            Field(manager, "_nonFixedAmmoClipRackCapacities", new List<int> { 22, 23 });
            Field(manager, "_totalNonFixedAmmoCounts", new int[ids.Length]);
            foreach (var clip in clips)
                BallisticComputerRepository.Instance.RegisterAmmoType(clip.MinimalPattern[0].AmmoType);
            ((Queue<AmmoType>)typeof(AmmoFeed).GetField("_feedClipMain", F).GetValue(feed)).Clear();
            ((Queue<AmmoType>)typeof(AmmoFeed).GetField("_feedClipAux", F).GetValue(feed)).Clear();
            Field(feed, "<AmmoTypeInBreech>k__BackingField", null);
            Field(feed, "<Reloading>k__BackingField", false);
            Field(feed, "<Cycling>k__BackingField", false);
            Field(feed, "<WaitingOnMissile>k__BackingField", false);
            Field(feed, "<QueuedClipType>k__BackingField", clips[0]);
            Field(feed, "_queuedClipTypeLockedIn", clips[0]);
            if (readyIds.Count > 0)
                typeof(AmmoFeed).GetMethod("TryFinalFeedNewClip", F).Invoke(feed, new object[] { 0 });
            SetupGuidance(feed);
            typeof(LoadoutManager).GetMethod("RefreshSnapshot", F).Invoke(manager, null);
            int total = ready.StoredClips.Count + reserve.StoredClips.Count + feed.CurrentClipRemainingCount;
            if (total != entries.Sum(e => e.count) || total > 45)
                throw new InvalidOperationException("Native inventory conservation failed: " + total);
            ModLog.Info("[B3A_AMMO] configured total=" + total + " ready=" + ready.StoredClips.Count + " reserve=" + reserve.StoredClips.Count + " breech=" + feed.CurrentClipRemainingCount + " distinctReadyTypes=" + readyIds.Distinct().Count() + " subsequentRestock=native-player-choice");
        }

        static void EnsureSlots(NativeRack rack, int count)
        {
            if (!rack.UseVisibleRounds)
                return;
            while (rack.VisualSlots.Count < count)
            {
                var slot = new GameObject("B3A reserve cassette " + (rack.VisualSlots.Count + 1)).transform;
                slot.SetParent(rack.transform, false);
                if (rack.VisualSlots.Count > 0)
                {
                    var previous = rack.VisualSlots.Last();
                    slot.localPosition = previous.localPosition + Vector3.right * .08f;
                    slot.localRotation = previous.localRotation;
                }

                var holder = slot.gameObject.AddComponent<AmmoVisualPlaceholder>();
                holder.RackIndex = rack.VisualSlots.Count;
                holder.PairedChargeSlot = new GameObject("B3A paired reserve charge").transform;
                holder.PairedChargeSlot.SetParent(rack.transform, false);
                holder.PairedChargeSlot.localPosition = slot.localPosition;
                holder.PairedChargeSlot.localRotation = slot.localRotation;
                rack.VisualSlots.Add(slot);
            }
        }

        void SetupGuidance(AmmoFeed feed)
        {
            if (Weapon.GuidanceUnit != null)
                return;
            var go = new GameObject("B3A native barrel missile guidance");
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var guidance = go.AddComponent<MissileGuidanceUnit>();
            guidance.AimElement = Weapon.FCS.LaserOrigin ?? Weapon.FCS.ReferenceTransform;
            guidance.GuidanceComponent = Weapon.FCS.ComputerComponent;
            guidance.ResetAimOnLaunch = false;
            guidance.ResetMounts = new AimablePlatform[0];
            guidance.ResetAdjustMounts = new AimablePlatform[0];
            Weapon.GuidanceUnit = guidance;
            GetComponent<SosnaFireControl>()?.BindGuidance(guidance);
            Field(feed, "_missileGuidance", guidance);
            var handler = typeof(AmmoFeed).GetMethod("MissileGuidanceStopped", F);
            guidance.GuidanceStopped += (Action)Delegate.CreateDelegate(typeof(Action), feed, handler);
            go.SetActive(true);
        }
    }

    [HarmonyPatch(typeof(LiveRound), "Start")]
    internal static class B3AAinetFuze
    {
        static void Prefix(LiveRound __instance)
        {
            if (__instance.Info == null || __instance.IsSpall || __instance.Info.Name != "3OF26 Ainet 定时空爆" || __instance.Shooter == null)
                return;
            var owner = __instance.Shooter.GetComponent<B3AAmmoLoadout>();
            if (owner?.Weapon?.FCS == null)
                return;
            float range = owner.Weapon.FCS.CurrentRange;
            var copy = B3AAmmoCatalog.Copy(__instance.Info);
            copy.RangedFuseTime = 0;
            if (range >= 25 && range <= 5000)
            {
                float before = owner.Settings?.airburstBeforeTargetMeters ?? 5;
                if (float.IsNaN(before) || float.IsInfinity(before))
                    before = 5;
                range = Mathf.Max(20, range - Mathf.Clamp(before, 0, 50));
                var bc = BallisticComputerRepository.Instance.GetOrRegister(copy);
                copy.RangedFuseTime = bc.GetFlightTime(range);
            }

            __instance.Info = copy;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using GHPC.Effects;
using GHPC.Vehicle;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    [HarmonyPatch(typeof(SlewableTurret), "KillAmmo")]
    internal static class B3ACookoffEffects
    {
        static readonly AccessTools.FieldRef<SlewableTurret, DrivableChassis> Hull = AccessTools.FieldRefAccess<SlewableTurret, DrivableChassis>("_hull");
        internal struct Context
        {
            internal SlewableTurret Turret;
            internal DrivableChassis Hull;
            internal bool Popping;
        }

        static Context current;
        static readonly List<TankParticleEffect> pending = new List<TankParticleEffect>();
        static readonly List<CompartmentExit> pendingExits = new List<CompartmentExit>();
        static readonly Dictionary<CompartmentExit, float> pendingRatios = new Dictionary<CompartmentExit, float>();
        static readonly List<(CompartmentExit Exit, bool Smoke)> pendingContinuous = new List<(CompartmentExit, bool)>();
        static int queuedFrame = -1, lastPlaybackFrame = -1;
        static bool playing;
        static double nextDiagnostic;
        static readonly AccessTools.FieldRef<TankParticleEffect, bool> Instantiated = AccessTools.FieldRefAccess<TankParticleEffect, bool>("_instantiated");
        static readonly AccessTools.FieldRef<CompartmentExit, float> FireRatio = AccessTools.FieldRefAccess<CompartmentExit, float>("_fireRatio");
        static readonly AccessTools.FieldRef<CompartmentExit, float> SmokeRatio = AccessTools.FieldRefAccess<CompartmentExit, float>("_smokeRatio");
        static readonly AccessTools.FieldRef<Compartment, FlammablesManager> CompartmentManager = AccessTools.FieldRefAccess<Compartment, FlammablesManager>("_manager");
        static void Prefix(SlewableTurret __instance, bool detonated, out Context __state)
        {
            __state = current;
            current = IsConverted(__instance) ? new Context
            {
                Turret = __instance,
                Hull = Hull(__instance),
                Popping = detonated && __instance.AmmoHitPopsTurret
            }

            : default;
        }

        static void Finalizer(Context __state) => current = __state;
        internal static Context EnterHull(DrivableChassis hull)
        {
            var previous = current;
            current = IsConverted(hull) ? new Context
            {
                Hull = hull
            }

            : default;
            return previous;
        }

        internal static void Restore(Context previous) => current = previous;
        static bool IsConverted(Component component) => component != null && component.GetComponentInParent<Vehicle>()is Vehicle owner && owner.TryGetComponent<B3AConversionInstalled>(out _);
        internal static bool Defer(TankParticleEffect effect)
        {
            if (playing || effect.EffectPrefab == null || effect.Repeatable || effect.RequiresTurret || Instantiated(effect) || (effect.Animations?.Length ?? 0) != 0)
                return false;
            var turret = current.Turret;
            var hull = current.Hull;
            bool popped = turret != null && turret.PoppedTurret;
            bool matches = popped && (Contains(turret.PoppedTurretFx, effect) || hull != null && Contains(hull.AmmoFireNoTurretFx, effect));
            if (!current.Popping)
                matches |= turret != null && Contains(turret.AmmoFireFx, effect) || hull != null && (Contains(hull.AmmoFireFx, effect) || Contains(hull.CompartmentFireFx, effect));
            if (!matches)
                return false;
            if (!pending.Contains(effect))
            {
                BeginBatch();
                pending.Add(effect);
            }

            return true;
        }

        internal static bool DeferBurst(CompartmentExit exit, float ratio, FlammablesManager manager, Compartment compartment, bool allowsFire)
        {
            if (playing)
                return false;
            if (ratio <= 0f || exit.Closed || !allowsFire)
            {
                bool cancelled = pendingRatios.Remove(exit);
                if (cancelled)
                    pendingExits.Remove(exit);
                // A queued burst has no visual instance to stop yet.
                return cancelled && exit.FireBurstParticles == null;
            }

            if (exit.FireBurstParticles != null || manager == null || !compartment.CanDoBurstEffect(ratio) || !manager.TryGetComponent<B3AConversionInstalled>(out _))
                return false;
            if (!pendingRatios.TryGetValue(exit, out var previous))
            {
                BeginBatch();
                pendingExits.Add(exit);
            }

            pendingRatios[exit] = Mathf.Max(ratio, previous);
            return true;
        }

        static bool Contains(TankParticleEffect[] effects, TankParticleEffect effect) => effects != null && Array.IndexOf(effects, effect) >= 0;
        internal static bool DeferContinuous(CompartmentExit exit, Compartment compartment, bool smoke, float ratio, bool spawned, bool allowed)
        {
            if (playing || spawned || compartment == null || (smoke ? exit.SmokeParticles != null : exit.FireParticles != null))
                return false;
            var manager = CompartmentManager(compartment);
            if (manager == null || !manager.TryGetComponent<B3AConversionInstalled>(out _))
                return false;
            // Match the native ratio bookkeeping. The native setters can create
            // a prefab even for a zero ratio. Wait until there's something to play.
            if (smoke)
                SmokeRatio(exit) = ratio;
            else
                FireRatio(exit) = allowed ? ratio : 0f;
            var request = (exit, smoke);
            if (ratio <= 0f || !allowed || exit.Closed)
                pendingContinuous.Remove(request);
            else if (!pendingContinuous.Contains(request))
            {
                BeginBatch();
                pendingContinuous.Add(request);
            }

            return true;
        }

        static void BeginBatch()
        {
            if (pending.Count == 0 && pendingExits.Count == 0 && pendingContinuous.Count == 0)
                queuedFrame = Time.frameCount;
        }

        internal static void Cancel(TankParticleEffect effect) => pending.Remove(effect);
        internal static void Reset()
        {
            pending.Clear();
            pendingExits.Clear();
            pendingRatios.Clear();
            pendingContinuous.Clear();
            queuedFrame = lastPlaybackFrame = -1;
            nextDiagnostic = 0;
        }

        internal static void Pump()
        {
            PumpFrame(Time.frameCount);
        }

        static void PumpFrame(int frame)
        {
            if (Time.timeScale <= 0f || queuedFrame == frame || lastPlaybackFrame == frame)
                return;
            // Activate at most one previously unallocated visual effect per frame.
            // Existing fire, ignition processing and damage stay on the native path.
            if (pendingExits.Count > 0)
            {
                lastPlaybackFrame = frame;
                var exit = pendingExits[0];
                pendingExits.RemoveAt(0);
                var ratio = pendingRatios[exit];
                pendingRatios.Remove(exit);
                var marker = exit.PositionMarker;
                if (marker != null && marker.gameObject.scene.isLoaded && marker.gameObject.activeInHierarchy)
                    Play(() => exit.MakeFireBurst(ratio), "fire burst");
            }
            else if (pending.Count > 0)
            {
                lastPlaybackFrame = frame;
                var effect = pending[0];
                pending.RemoveAt(0);
                if (effect != null && effect.gameObject.scene.isLoaded && effect.gameObject.activeInHierarchy)
                    Play(effect.Activate, "ammo fire");
            }
            else if (pendingContinuous.Count > 0)
            {
                lastPlaybackFrame = frame;
                var request = pendingContinuous[0];
                pendingContinuous.RemoveAt(0);
                var marker = request.Exit.PositionMarker;
                if (request.Exit.Closed || marker == null || !marker.gameObject.scene.isLoaded || !marker.gameObject.activeInHierarchy)
                    return;
                if (request.Smoke)
                {
                    float ratio = SmokeRatio(request.Exit);
                    if (ratio > 0f)
                        Play(() => request.Exit.SetSmokeRatio(ratio), "hatch smoke");
                }
                else
                {
                    float ratio = FireRatio(request.Exit);
                    if (ratio > 0f)
                        Play(() => request.Exit.SetFireRatio(ratio), "hatch flame");
                }
            }
        }

        static void Play(Action activate, string kind)
        {
            long start = Stopwatch.GetTimestamp();
            playing = true;
            try
            {
                activate();
            }
            catch (Exception error)
            {
                ModLog.Info("[B3A_VISUALS] " + kind + " failed: " + error.Message);
            }
            finally
            {
                playing = false;
            }

            double milliseconds = 1000d * (Stopwatch.GetTimestamp() - start) / Stopwatch.Frequency;
            if (milliseconds < 12d || Time.unscaledTime < nextDiagnostic)
                return;
            nextDiagnostic = Time.unscaledTime + 2f;
            ModLog.Info(FormattableString.Invariant($"[B3A_VISUALS] deferred {kind} creation {milliseconds:F1} ms"));
        }
    }

    [HarmonyPatch(typeof(DrivableChassis), nameof(DrivableChassis.KillAmmo))]
    internal static class B3AHullAmmoFire
    {
        static void Prefix(DrivableChassis __instance, out B3ACookoffEffects.Context __state) => __state = B3ACookoffEffects.EnterHull(__instance);
        static void Finalizer(B3ACookoffEffects.Context __state) => B3ACookoffEffects.Restore(__state);
    }

    [HarmonyPatch(typeof(CompartmentExit), nameof(CompartmentExit.MakeFireBurst))]
    internal static class B3ACompartmentFireBurst
    {
        static readonly AccessTools.FieldRef<Compartment, FlammablesManager> Manager = AccessTools.FieldRefAccess<Compartment, FlammablesManager>("_manager");
        static bool Prefix(CompartmentExit __instance, float ratio, Compartment ____compartment, bool ____allowFire) => ____compartment == null || !B3ACookoffEffects.DeferBurst(__instance, ratio, Manager(____compartment), ____compartment, ____allowFire);
    }

    [HarmonyPatch(typeof(CompartmentExit), nameof(CompartmentExit.SetSmokeRatio))]
    internal static class B3ACompartmentSmoke
    {
        static bool Prefix(CompartmentExit __instance, float ratio, Compartment ____compartment, bool ____spawnedSmoke) => !B3ACookoffEffects.DeferContinuous(__instance, ____compartment, true, ratio, ____spawnedSmoke, true);
    }

    [HarmonyPatch(typeof(CompartmentExit), nameof(CompartmentExit.SetFireRatio))]
    internal static class B3ACompartmentFlame
    {
        static bool Prefix(CompartmentExit __instance, float ratio, Compartment ____compartment, bool ____spawnedFire, bool ____allowFire) => !B3ACookoffEffects.DeferContinuous(__instance, ____compartment, false, ratio, ____spawnedFire, ____allowFire);
    }

    [HarmonyPatch(typeof(TankParticleEffect), nameof(TankParticleEffect.Activate))]
    internal static class B3ACookoffParticleActivate
    {
        static bool Prefix(TankParticleEffect __instance) => !B3ACookoffEffects.Defer(__instance);
    }

    [HarmonyPatch(typeof(TankParticleEffect), nameof(TankParticleEffect.Deactivate))]
    internal static class B3ACookoffParticleDeactivate
    {
        static void Prefix(TankParticleEffect __instance) => B3ACookoffEffects.Cancel(__instance);
    }
}

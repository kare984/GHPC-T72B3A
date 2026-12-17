using System;
using System.Collections.Generic;
using GHPC.Effects;
using GHPC.Utility;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    internal static class B3AVisualEffects
    {
        static AccessTools.FieldRef<Compartment, FlammablesManager> manager;
        static bool reportedMissingRenderer, reportedBudget;
        static FrameWindow frames;
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                var update = AccessTools.Method(typeof(FlutterController), "FixedUpdate");
                if (update == null || AccessTools.Field(typeof(FlutterController), "_flutterRendererMaterials")?.FieldType != typeof(List<RendererMaterial>))
                    throw new MissingFieldException();
                harmony.Patch(update, prefix: new HarmonyMethod(typeof(B3AVisualEffects), nameof(BeforeFlutter)));
            }
            catch (Exception e)
            {
                ModLog.Info("[B3A_VISUALS] flutter guard unavailable: " + e.Message);
            }

            try
            {
                manager = AccessTools.FieldRefAccess<Compartment, FlammablesManager>("_manager");
                var attach = AccessTools.Method(typeof(CompartmentExit), "AttachNewParticles", new[] { typeof(GameObject) });
                if (attach == null || attach.ReturnType != typeof(GameObject) || AccessTools.Field(typeof(CompartmentExit), "_compartment")?.FieldType != typeof(Compartment))
                    throw new MissingMethodException();
                harmony.Patch(attach, postfix: new HarmonyMethod(typeof(B3AVisualEffects), nameof(AfterAttach)));
            }
            catch (Exception e)
            {
                ModLog.Info("[B3A_VISUALS] particle budget unavailable: " + e.Message);
            }
        }

        // The game caches renderer references when the vehicle is created. A
        // visual swap can destroy one long before the controller stops ticking.
        static void BeforeFlutter(List<RendererMaterial> ____flutterRendererMaterials)
        {
            var materials = ____flutterRendererMaterials;
            if (materials == null)
                return;
            for (int i = materials.Count - 1; i >= 0; --i)
            {
                if (materials[i].Renderer != null)
                    continue;
                materials.RemoveAt(i);
                if (reportedMissingRenderer)
                    continue;
                reportedMissingRenderer = true;
                ModLog.Info("[B3A_VISUALS] removed invalid flutter renderer");
            }
        }

        // Use the owning manager even if the effect anchor has been detached.
        // The cloned increments are initialized in Awake, before the game plays
        // the selected variant. Never change a shared prefab or poll wrecks.
        static void AfterAttach(GameObject __0, GameObject __result, Compartment ____compartment)
        {
            if (__result == null || __0 == null || ____compartment == null)
                return;
            var owner = manager(____compartment);
            if (owner == null || !owner.TryGetComponent<B3AConversionInstalled>(out _))
                return;
            switch (__0.name)
            {
                case "TurretRing_Explosions":
                case "Hatch_Explosions":
                case "SmallHole_Explosions":
                    break;
                default:
                    return;
            }

            if (!__result.TryGetComponent<NonScalableParticleSystem>(out var effect) || effect.SizeIncrements == null)
                return;
            if (Application.isPlaying)
                frames.Begin(Time.frameCount);
            int changed = 0;
            foreach (var increment in effect.SizeIncrements)
            {
                var particles = increment?.Particles;
                if (particles == null)
                    continue;
                foreach (var system in particles)
                    if (LimitDecoration(system))
                        ++changed;
            }

            if (changed == 0 || reportedBudget)
                return;
            reportedBudget = true;
            ModLog.Info("[B3A_VISUALS] decorative particle budget active");
        }

        // unscaledDeltaTime describes the previous frame. Start sampling on
        // the next update. Concurrent bursts share one short, local log entry.
        internal static void ResetWindow() => frames = default;
        internal static void UpdateWindow()
        {
            if (!frames.Active)
                return;
            if (!Application.isFocused || Time.timeScale <= 0f)
            {
                ResetWindow();
                return;
            }

            if (frames.Sample(Time.frameCount, Time.unscaledDeltaTime))
            {
                ModLog.Info(frames.Summary());
                ResetWindow();
            }
        }

        internal struct FrameWindow
        {
            int lastFrame, batches;
            float elapsed;
            FrameStats start, middle, end;
            internal bool Active => batches > 0;

            internal void Begin(int frame)
            {
                if (!Active)
                    lastFrame = frame;
                ++batches;
            }

            internal bool Sample(int frame, float seconds)
            {
                if (!Active || frame == lastFrame || !(seconds > 0f))
                    return false;
                lastFrame = frame;
                if (elapsed < 1f)
                    start.Add(seconds);
                else if (elapsed < 5f)
                    middle.Add(seconds);
                else
                    end.Add(seconds);
                elapsed += seconds;
                return elapsed >= 12f;
            }

            internal string Summary() => $"[B3A_VISUALS] burst batches={batches}, avg/peak ms, frames>=50ms: 0-1s {start}, 1-5s {middle}, 5-12s {end}";
        }

        struct FrameStats
        {
            int count, slow;
            float sum, peak;
            internal void Add(float seconds)
            {
                ++count;
                if (seconds >= .05f)
                    ++slow;
                sum += seconds;
                peak = Mathf.Max(peak, seconds);
            }

            public override string ToString() => count == 0 ? "n/a" : FormattableString.Invariant($"{sum * 1000 / count:F1}/{peak * 1000:F1} ({slow})");
        }

        internal static bool LimitDecoration(ParticleSystem system)
        {
            if (system == null)
                return false;
            int capacity, burst, rate;
            float lifetime;
            switch (system.name)
            {
                case "SandParticle":
                case "SandParticle Wide":
                    capacity = 96;
                    burst = 96;
                    rate = 1;
                    lifetime = 5f;
                    break;
                case "Embers Quick":
                    capacity = 96;
                    burst = 52;
                    rate = 640;
                    lifetime = 3f;
                    break;
                case "Embers Secondary":
                    capacity = 80;
                    burst = 28;
                    rate = 144;
                    lifetime = 3f;
                    break;
                case "Flame Spout Embers":
                    capacity = 96;
                    burst = 48;
                    rate = 48;
                    lifetime = 4f;
                    break;
                case "Metal Particles Huge N":
                case "Metal Particles Huge SE":
                case "Metal Particles Huge SW":
                    capacity = 8;
                    burst = 8;
                    rate = 0;
                    lifetime = 4f;
                    break;
                case "Metal Particles Small":
                    capacity = 36;
                    burst = 3;
                    rate = 3;
                    lifetime = 4f;
                    break;
                case "Shrapnel Spawner Front":
                case "Shrapnel Spawner N":
                case "Shrapnel Spawner SE":
                case "Shrapnel Spawner SW":
                    capacity = 8;
                    burst = 6;
                    rate = 16;
                    lifetime = 1f;
                    break;
                case "Shrapnel":
                    capacity = 24;
                    burst = 1;
                    rate = 0;
                    lifetime = 5f;
                    break;
                default:
                    return false;
            }

            var collision = system.collision;
            if (system.trigger.enabled || (collision.enabled && (collision.colliderForce != 0f || collision.sendCollisionMessages)))
                return false;
            var main = system.main;
            if (main.maxParticles > capacity)
                main.maxParticles = capacity;
            var life = main.startLifetime;
            if (Cap(ref life, lifetime))
                main.startLifetime = life;
            var emission = system.emission;
            var continuous = emission.rateOverTime;
            if (rate > 0 && Cap(ref continuous, rate))
                emission.rateOverTime = continuous;
            for (int i = 0; i < emission.burstCount; ++i)
            {
                var pulse = emission.GetBurst(i);
                var count = pulse.count;
                if (!Cap(ref count, burst))
                    continue;
                pulse.count = count;
                emission.SetBurst(i, pulse);
            }

            return true;
        }

        // Preserve randomized ranges and never increase an existing setting.
        static bool Cap(ref ParticleSystem.MinMaxCurve curve, float limit)
        {
            if (curve.mode == ParticleSystemCurveMode.Constant && curve.constant > limit)
                curve.constant = limit;
            else if (curve.mode == ParticleSystemCurveMode.TwoConstants && curve.constantMax > limit)
            {
                curve.constantMin *= limit / curve.constantMax;
                curve.constantMax = limit;
            }
            else if ((curve.mode == ParticleSystemCurveMode.Curve || curve.mode == ParticleSystemCurveMode.TwoCurves) && curve.curveMultiplier > limit)
                curve.curveMultiplier = limit;
            else
                return false;
            return true;
        }
    }
}

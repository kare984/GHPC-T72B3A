using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.AI;
using GHPC.AI.Targeting;
using GHPC.PhysicsHelpers;
using GHPC.Utility;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    // An independent game LWR. Arena's radar does not supply laser detections.
    internal sealed class B3ALaserWarning : MonoBehaviour
    {
        internal sealed class Pulse
        {
            internal int Source;
            internal Vector3 Position;
            internal float Time;
        }

        readonly List<Pulse> pulses = new List<Pulse>();
        internal Vehicle Owner;
        AudioSource sound;
        AudioClip tone;
        float nextSound;
        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3ALaserWarning>() == null)
                v.gameObject.AddComponent<B3ALaserWarning>().Owner = v;
        }

        internal static int Sector(Vector3 direction, Transform hull)
        {
            var v = hull.InverseTransformDirection(direction);
            return Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 360) / 45f) % 8;
        }

        internal void Receive(int source, Vector3 position, float time)
        {
            pulses.RemoveAll(p => time - p.Time > 4f);
            var pulse = pulses.FirstOrDefault(p => p.Source == source);
            if (pulse == null)
            {
                pulse = new Pulse
                {
                    Source = source
                };
                pulses.Add(pulse);
            }

            pulse.Position = position;
            pulse.Time = time;
        }

        internal int ActiveMask(float time)
        {
            pulses.RemoveAll(p => time - p.Time > 4f);
            int mask = 0;
            foreach (var p in pulses)
                mask |= 1 << Sector(p.Position - transform.position, Owner != null ? Owner.RootTransform : transform);
            return mask;
        }

        internal int SourceCount(float time)
        {
            ActiveMask(time);
            return pulses.Count;
        }

        internal static bool DarkPanel(bool scope, bool thermal)
        {
            return scope && thermal;
        }

        internal static bool ShowsArena(bool scope, SosnaFireControl control)
        {
            if (!scope || control == null || !control.IsGunnerOpticActive)
                return false;
            var manager = CameraManager.Instance;
            return manager == null || !manager.ExteriorMode;
        }

        bool PlayerOwns()
        {
            return Owner != null && GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == Owner;
        }

        void Update()
        {
            if (!PlayerOwns() || Owner.Neutralized || AarController.InAar || Time.timeScale <= 0 || !B3APlayerPreferences.InstrumentEnabled("Laser Warning Enabled") || !B3APlayerPreferences.InstrumentEnabled("Laser Warning Sound"))
            {
                if (sound != null)
                    sound.Stop();
                return;
            }

            int mask = ActiveMask(Time.time);
            if (mask == 0 || Time.time < nextSound)
                return;
            if (sound == null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = 0;
                sound.volume = .28f;
                const int rate = 22050;
                var data = new float[rate / 7];
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate;
                    float envelope = Mathf.Min(1, t / .008f) * Mathf.Min(1, (data.Length - i) / (rate * .015f));
                    data[i] = Mathf.Sin(t * 2 * Mathf.PI * 1050) * envelope * .4f;
                }

                tone = AudioClip.Create("B3A LWR pulse", data.Length, 1, rate, false);
                tone.SetData(data, 0);
            }

            sound.PlayOneShot(tone);
            nextSound = Time.time + (pulses.Count > 1 ? .32f : .85f);
        }

        void OnDisable()
        {
            pulses.Clear();
            if (sound != null)
                sound.Stop();
        }

        void OnDestroy()
        {
            if (tone != null)
                Destroy(tone);
        }

        internal void DrawPanel(bool scope, bool thermal)
        {
            if ((B3AInstrumentHud.Preview == null && Event.current?.type != EventType.Repaint) || !B3AScopeCanvas.CanShow(GHPC.Player.PlayerInput.Instance) || !PlayerOwns() || AarController.InAar || AarController.ShowXray)
                return;
            bool laser = B3APlayerPreferences.InstrumentEnabled("Laser Warning Enabled");
            if (scope && ShowsArena(scope, GetComponent<SosnaFireControl>()))
            {
                var arena = GetComponent<B3AArenaM>();
                if (arena != null)
                    arena.DrawInstrument(thermal, laser);
            }

            if (laser)
                B3AInstrumentHud.DrawLaser(B3APlayerPreferences.InstrumentLanguage("Laser Warning Language"), DarkPanel(scope, thermal), ActiveMask(Time.time), SourceCount(Time.time) > 1, Owner.Neutralized);
        }

        void OnGUI()
        {
            var control = GetComponent<SosnaFireControl>();
            if (control != null && control.IsInstrumentScopeRendering)
                return;
            DrawPanel(false, false);
        }
    }

    internal static class B3ALaserEvents
    {
        static readonly FieldInfo Destroyed = AccessTools.Field(typeof(FireControlSystem), "_laserDestroyed");
        static readonly Dictionary<GunnerAI, float> aiDue = new Dictionary<GunnerAI, float>();
        internal static bool Available(FireControlSystem fcs)
        {
            return fcs != null && fcs.MaxLaserRange > 0 && fcs.LaserOrigin != null && Destroyed != null && !Equals(Destroyed.GetValue(fcs), true);
        }

        internal static bool Unobscured(float targetDistance, float smokeDistance)
        {
            return smokeDistance < 0 || targetDistance <= smokeDistance;
        }

        internal static void Deliver(FireControlSystem fcs, Ray ray)
        {
            if (!Available(fcs) || AarController.InAar || Time.timeScale <= 0 || ConstantsAndInfoManager.Instance == null || !B3APlayerPreferences.InstrumentEnabled("Laser Warning Enabled"))
                return;
            if (!SosnaRangefinder.Cast(ray, out var hit, fcs.MaxLaserRange, ConstantsAndInfoManager.Instance.LaserRangefinderLayerMask, fcs))
                return;
            float smoke = -1;
            if (Physics.Raycast(ray, out var obscurer, fcs.MaxLaserRange, 1 << CodeUtils.LAYER_INDEX_VISIBILITYONLY) && obscurer.collider.CompareTag("Smoke"))
                smoke = obscurer.distance;
            if (!Unobscured(hit.distance, smoke))
                return;
            var target = CodeUtils.GetParentUnitFollowAware(hit.collider.transform);
            var source = CodeUtils.GetParentUnitFollowAware(fcs.transform);
            if (target == null || target == source || target.Neutralized)
                return;
            var receiver = target.GetComponent<B3ALaserWarning>();
            if (receiver != null)
                receiver.Receive(fcs.GetInstanceID(), ray.origin, Time.time);
        }

        [HarmonyPatch(typeof(FireControlSystem), "DoLase")]
        internal static class ActualPulse
        {
            // Native DoLase updates aim before its LaserFired event. Neither ranges nor aim are changed here.
            static void Postfix(FireControlSystem __instance)
            {
                if (Available(__instance))
                    Deliver(__instance, new Ray(__instance.LaserOrigin.position, __instance.LaserOrigin.forward));
            }
        }

        [HarmonyPatch(typeof(GunnerAI), "RunTask")]
        internal static class AiMeasurement
        {
            static void Postfix(GunnerAI __instance, AIVehicleBase.VehicleAITasks task)
            {
                // GHPC's AI LASE task computes ranges directly and never calls DoLase.
                // Emit only while that real task is running, aimed, laser-equipped and unobscured.
                if (task != AIVehicleBase.VehicleAITasks.LASE || !__instance.isActiveAndEnabled || AarController.InAar || Time.timeScale <= 0)
                    return;
                var ai = __instance.GetComponent<UnitAI>();
                if (ai == null || ai.Unit == null || ai.Unit.Neutralized || ai.RangefinderType != AimTimeCalculator.RangeFinderType.Laser || ai.Target == null || !ai.IsAimingAtTarget)
                    return;
                if (GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == ai.Unit)
                    return;
                if (aiDue.TryGetValue(__instance, out var due) && Time.time < due)
                    return;
                if (aiDue.Count > 256)
                {
                    foreach (var dead in aiDue.Keys.Where(k => k == null).ToArray())
                        aiDue.Remove(dead);
                }

                var info = ai.UCI?.GunnerBrain?.WeaponsModule?.ActiveWeapon;
                var fcs = info != null ? info.Weapon?.FCS : null;
                var target = ai.Target.Owner;
                var receiver = target != null ? target.GetComponent<B3ALaserWarning>() : null;
                if (receiver == null || !Available(fcs))
                    return;
                var point = target.Center != null ? target.Center.position : target.transform.position;
                var direction = point - fcs.LaserOrigin.position;
                if (direction.sqrMagnitude < 1)
                    return;
                aiDue[__instance] = Time.time + 3.5f;
                Deliver(fcs, new Ray(fcs.LaserOrigin.position, direction.normalized));
            }
        }
    }
}

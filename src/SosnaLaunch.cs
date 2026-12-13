using System.Collections.Generic;
using System.Reflection.Emit;
using GHPC.PhysicsHelpers;
using GHPC.Player;
using GHPC.Weapons;
using GHPC.World;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    [HarmonyPatch(typeof(WeaponSystem), "Fire")]
    internal static class SosnaLaunch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var add = AccessTools.Method(typeof(Vector3), "op_Addition");
            foreach (var instruction in instructions)
            {
                if (!instruction.Calls(add))
                {
                    yield return instruction;
                    continue;
                }

                var weapon = new CodeInstruction(OpCodes.Ldarg_0);
                weapon.labels.AddRange(instruction.labels);
                weapon.blocks.AddRange(instruction.blocks);
                yield return weapon;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SosnaLaunch), nameof(LaunchVelocity)));
            }
        }

        static Vector3 LaunchVelocity(Vector3 boreVelocity, Vector3 chassisVelocity, WeaponSystem weapon)
        {
            var native = boreVelocity + chassisVelocity;
            if (!MuzzleBinder.Ours.Contains(weapon) || weapon.FCS == null || weapon.Feed == null)
                return native;
            var player = PlayerInput.Instance?.CurrentPlayerUnit;
            var control = player != null ? player.GetComponent<SosnaFireControl>() : null;
            if (control == null || !control.IsInstalled || control.MainFireControl != weapon.FCS || !control.IsGunnerOpticActive || weapon.FCS.FiringBlocked || weapon.MuzzleIdentity == null)
                return native;
            var system = weapon.FCS;
            var ammo = weapon.Feed.AmmoTypeInBreech;
            if (ammo == null || ammo.Caliber < 100 || ammo.Guidance != AmmoType.GuidanceType.Unguided || !system.StabsActive || system.CurrentStabMode != StabilizationMode.WorldPoint || !system.SuperelevateWeapon || system.IsInManualMode)
                return native;
            var gun = control.MainGunPlatform;
            if (gun == null || gun.DegreesOffset > .15f || Vector3.Angle(boreVelocity, system.CompensatedWeaponAimPoint(system.SuperleadWeapon) - weapon.MuzzleIdentity.position) > .25f)
                return native;
            // Remove the table's drop from the native world-point solution.
            // Its remaining offset carries the native tracking correction.
            // Inertial compensation is solved directly with launch velocity.
            var muzzle = weapon.MuzzleIdentity.position;
            var target = system.CompensatedWeaponAimPoint(system.SuperleadWeapon) - Vector3.up * system.GetFallOfShotDistance();
            if (system.SuperleadWeapon && system.InertialCompensation && system.Chassis != null && system.CurrentAmmoType != null && !system.CurrentAmmoType.NoLeadCompensation)
                target += system.Chassis.Velocity * BallisticComputerRepository.Instance.GetFlightTime(system.CurrentAmmoType, system.CurrentRange);
            return Solve(ammo, muzzle, target, boreVelocity, chassisVelocity);
        }

        internal static Vector3 Solve(AmmoType ammo, Vector3 muzzle, Vector3 target, Vector3 boreVelocity, Vector3 chassisVelocity)
        {
            var native = boreVelocity + chassisVelocity;
            var offset = target - muzzle;
            if (offset.sqrMagnitude < 25f * 25f || offset.sqrMagnitude > 5100f * 5100f)
                return native;
            float speed = boreVelocity.magnitude;
            if (speed < 100f)
                return native;
            float temperature = 1f + .0004f * (WorldEnvironmentManager.AmmoTempFahrenheit - 70f);
            float dt = Mathf.Clamp(Time.fixedDeltaTime, .002f, .05f);
            var axis = offset.normalized;
            var direction = boreVelocity / speed;
            for (int pass = 0; pass < 3; pass++)
            {
                var state = new MotionState
                {
                    position = Vector3.zero,
                    velocity = (direction * speed + chassisVelocity) * temperature
                };
                float remaining = offset.magnitude;
                bool reached = false;
                for (float elapsed = 0; elapsed < 12f; elapsed += dt)
                {
                    var next = ammo.UseErrorCorrection ? BallisticEvaluatorRK4.EvaluateTimestep(state, dt, ammo) : BallisticEvaluatorNonCorrected.EvaluateTimestep(state, dt, ammo);
                    float advance = Vector3.Dot(next.position - state.position, axis);
                    if (!(advance > .001f))
                        return native;
                    if (advance >= remaining)
                    {
                        var miss = offset - Vector3.Lerp(state.position, next.position, remaining / advance);
                        direction = (direction + miss / offset.magnitude).normalized;
                        reached = true;
                        break;
                    }

                    remaining -= advance;
                    state = next;
                }

                if (!reached)
                    return native;
            }

            return Vector3.Angle(direction, boreVelocity) <= 2f ? direction * speed + chassisVelocity : native;
        }
    }
}

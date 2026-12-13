using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    [HarmonyPatch(typeof(LiveRound), "DoUpdateImpl")]
    internal static class B3AMissileSteering
    {
        sealed class Flight
        {
            internal Vector3 TurnRate;
            internal GHPC.Weapons.ShotInfo Shot;
        }

        static readonly ConditionalWeakTable<LiveRound, Flight> flights = new ConditionalWeakTable<LiveRound, Flight>();
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var rotate = AccessTools.Method(typeof(Vector3), nameof(Vector3.RotateTowards));
            var turnSpeed = AccessTools.Field(typeof(AmmoType), nameof(AmmoType.TurnSpeed));
            bool guidanceStep = false;
            foreach (var instruction in instructions)
            {
                if (instruction.LoadsField(turnSpeed))
                    guidanceStep = true;
                if (!guidanceStep || !instruction.Calls(rotate))
                {
                    yield return instruction;
                    continue;
                }

                guidanceStep = false;
                var round = new CodeInstruction(OpCodes.Ldarg_0);
                round.labels.AddRange(instruction.labels);
                round.blocks.AddRange(instruction.blocks);
                yield return round;
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(B3AMissileSteering), nameof(Steer)));
            }
        }

        static Vector3 Steer(Vector3 current, Vector3 target, float maxRadians, float maxMagnitudeDelta, LiveRound round, float dt)
        {
            var name = round.Info.Name;
            if ((name != "9M119M Invar" && name != "9M119M1 Invar-M") || round.Shooter == null || round.Shooter.GetComponent<B3AAmmoLoadout>() == null)
                return Vector3.RotateTowards(current, target, maxRadians, maxMagnitudeDelta);
            var flight = flights.GetOrCreateValue(round);
            if (flight.Shot != round.ShotInfo || round.IsInGuidanceLockout)
            {
                flight.Shot = round.ShotInfo;
                flight.TurnRate = Vector3.zero;
            }

            return round.IsInGuidanceLockout ? current : Turn(current, target, dt, ref flight.TurnRate);
        }

        internal static Vector3 Turn(Vector3 current, Vector3 target, float dt, ref Vector3 rate)
        {
            if (dt <= 0f || current.sqrMagnitude < 1e-8f || target.sqrMagnitude < 1e-8f)
                return current;
            var forward = current.normalized;
            var desired = target.normalized;
            var cross = Vector3.Cross(forward, desired);
            float angle = Mathf.Atan2(cross.magnitude, Mathf.Clamp(Vector3.Dot(forward, desired), -1f, 1f));
            var axis = cross.sqrMagnitude > 1e-10f ? cross.normalized : Vector3.Cross(forward, Mathf.Abs(forward.y) < .9f ? Vector3.up : Vector3.right).normalized;
            // Tune the game response as a gradual change in angular velocity.
            // The native guidance ray continues to follow the current sight.
            var command = axis * Mathf.Min(.32f, angle * 5f);
            rate = Vector3.MoveTowards(Vector3.ProjectOnPlane(rate, forward), command, 1.4f * dt);
            float turn = rate.magnitude * dt;
            if (turn < 1e-7f)
                return current;
            return Quaternion.AngleAxis(turn * Mathf.Rad2Deg, rate.normalized) * current;
        }
    }
}

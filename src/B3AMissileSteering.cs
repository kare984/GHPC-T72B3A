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
        internal static bool RouteInstalled { get; private set; }

        // Keep the vanilla call visible to other transpilers. Both handlers can now
        // inspect the original site, and each round takes just one path at runtime.
        [HarmonyTranspiler, HarmonyBefore("T90MMod.GuidanceAxis")]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = new List<CodeInstruction>(instructions);
            RouteInstalled = false;
            var rotate = AccessTools.Method(typeof(Vector3), nameof(Vector3.RotateTowards));
            var turnSpeed = AccessTools.Field(typeof(AmmoType), nameof(AmmoType.TurnSpeed));
            // Only the adjacent TurnSpeed * dt, 0f call belongs to this patch.
            // Never drift to a later RotateTowards if another mod has changed it.
            for (int i = 4; i + 1 < code.Count; i++)
            {
                if (!code[i - 4].LoadsField(turnSpeed) || code[i - 3].opcode != OpCodes.Ldarg_1 || code[i - 2].opcode != OpCodes.Mul || code[i - 1].opcode != OpCodes.Ldc_R4 || !object.Equals(code[i - 1].operand, 0f) || !code[i].Calls(rotate) || code[i].blocks.Count != 0)
                    continue;
                var other = generator.DefineLabel();
                var done = generator.DefineLabel();
                var check = new CodeInstruction(OpCodes.Ldarg_0);
                check.labels.AddRange(code[i].labels);
                code[i].labels.Clear();
                code[i].labels.Add(other);
                code[i + 1].labels.Add(done);
                code.InsertRange(i, new[] { check, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(B3AMissileSteering), nameof(IsOurs))), new CodeInstruction(OpCodes.Brfalse, other), new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(B3AMissileSteering), nameof(Steer))), new CodeInstruction(OpCodes.Br, done) });
                RouteInstalled = true;
                return code;
            }

            MelonLoader.MelonLogger.Warning("[B3A] No matching vanilla turn site. Left the existing handlers intact.");
            return code;
        }

        static bool IsOurs(LiveRound round)
        {
            var name = round.Info?.Name;
            return (name == "9M119M Invar" || name == "9M119M1 Invar-M") && round.Shooter != null && round.Shooter.GetComponent<B3AAmmoLoadout>() != null;
        }

        static Vector3 Steer(Vector3 current, Vector3 target, float maxRadians, float maxMagnitudeDelta, LiveRound round, float dt)
        {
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

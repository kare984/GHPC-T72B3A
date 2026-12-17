using System.Collections.Generic;
using System.Reflection.Emit;
using GHPC.Weapons;
using GHPC.PhysicsHelpers;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    [HarmonyPatch(typeof(FireControlSystem), "DoLase")]
    internal static class SosnaRangefinder
    {
        internal static readonly System.Reflection.MethodInfo SetRange = AccessTools.Method(typeof(FireControlSystem), "SetRange", new[] { typeof(float), typeof(bool) });
        static readonly RaycastHit[] Returns = new RaycastHit[64];
        static void Prefix(FireControlSystem __instance)
        {
            __instance.GetComponentInParent<SosnaFireControl>(true)?.RefreshLaserPose(__instance);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var native = AccessTools.Method(typeof(RaycastColliderUtils), "Raycast", new[] { typeof(Ray), typeof(RaycastHit).MakeByRefType(), typeof(float), typeof(LayerMask) });
            var setRange = AccessTools.PropertySetter(typeof(FireControlSystem), "TargetRange");
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(native))
                {
                    var load = new CodeInstruction(OpCodes.Ldarg_0);
                    load.labels.AddRange(instruction.labels);
                    load.blocks.AddRange(instruction.blocks);
                    yield return load;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SosnaRangefinder), nameof(Cast)));
                }
                else if (instruction.Calls(setRange))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(SosnaRangefinder), nameof(AcceptRange));
                    yield return instruction;
                }
                else
                    yield return instruction;
            }
        }

        static void AcceptRange(FireControlSystem fcs, float distance)
        {
            fcs.TargetRange = distance;
            var control = fcs.GetComponentInParent<SosnaFireControl>(true);
            if (control == null || !control.IsInstalled || control.MainFireControl != fcs || fcs.FcsFault || fcs.LaserOrigin == null)
                return;
            // Apply the accepted range in the same tick. Commander aiming and Delta-D
            // both run before the next physics step and otherwise still use the old range.
            var laser = fcs.LaserOrigin;
            var origin = laser.position;
            var direction = laser.forward;
            SetRange.Invoke(fcs, new object[] { fcs.TargetRange, false });
            if (fcs.StabsActive && fcs.CurrentStabMode == StabilizationMode.WorldPoint)
            {
                fcs.SetAimWorldPosition(origin + direction * fcs.CurrentRange);
                control.RememberCommanderPoint();
            }

            if (ModLog.Verbose)
                ModLog.Trace("[B3A_LASE] accepted=" + distance.ToString("F1") + " fireControl=" + fcs.CurrentRange.ToString("F1"));
        }

        // Apply the same native range method before Update can overwrite a hand-set
        // value with the distance to the previous Delta-D world point.
        internal static void ApplyManualRange(FireControlSystem fcs)
        {
            var reference = fcs.ReferenceTransform;
            if (reference == null)
                return;
            SosnaManualRange.ActiveDeltaD.SetValue(fcs, false);
            var direction = fcs.AimWorldVector.sqrMagnitude > .5f ? fcs.AimWorldVector : reference.forward;
            SetRange.Invoke(fcs, new object[] { fcs.TargetRange, true });
            if (fcs.StabsActive && fcs.CurrentStabMode == StabilizationMode.WorldPoint)
            {
                fcs.SetAimWorldPosition(reference.position + direction * fcs.CurrentRange);
                // Keep the fixed-range aim point world-locked after manual ranging. With
                // UseDeltaD enabled GHPC otherwise falls back to vector stabilization and
                // the "point stabilizer" quietly stops holding during vehicle movement.
                if (fcs.UseDeltaD)
                    SosnaManualRange.ActiveDeltaD.SetValue(fcs, true);
                fcs.GetComponentInParent<SosnaFireControl>(true)?.RememberCommanderPoint();
            }
        }

        internal static bool Cast(Ray ray, out RaycastHit hit, float distance, LayerMask mask, FireControlSystem fcs)
        {
            bool found = RaycastColliderUtils.Raycast(ray, out hit, distance, mask);
            var owner = fcs.GetComponentInParent<SosnaFireControl>(true);
            if (owner == null || !owner.IsInstalled || owner.MainFireControl != fcs || !found)
                return found;
            var vehicle = owner.GetComponent<GHPC.Vehicle.Vehicle>();
            if (!hit.collider.isTrigger && !IsOwn(hit.collider, owner, vehicle))
            {
                TraceHit(hit);
                return true;
            }

            // Native cast has already activated distant grouped armor. Repeat against
            // those surfaces, excluding only this vehicle, retaining terrain and smoke.
            hit = default(RaycastHit);
            float closest = float.PositiveInfinity;
            int surfaces = (int)mask & ~RaycastColliderUtils.GROUP_LAYER_MASK;
            int count = Physics.RaycastNonAlloc(ray, Returns, distance, surfaces, QueryTriggerInteraction.Ignore);
            var returns = count < Returns.Length ? Returns : Physics.RaycastAll(ray, distance, surfaces, QueryTriggerInteraction.Ignore);
            if (returns != Returns)
                count = returns.Length;
            for (int i = 0; i < count; i++)
            {
                var candidate = returns[i];
                if (candidate.distance >= closest || IsOwn(candidate.collider, owner, vehicle))
                    continue;
                closest = candidate.distance;
                hit = candidate;
            }

            if (hit.collider == null)
                return false;
            TraceHit(hit);
            return true;
        }

        static void TraceHit(RaycastHit hit)
        {
            if (ModLog.Verbose)
                ModLog.Trace("[B3A_LASE] hit=" + hit.collider.name + " layer=" + LayerMask.LayerToName(hit.collider.gameObject.layer) + " distance=" + hit.distance.ToString("F1"));
        }

        static bool IsOwn(Collider collider, SosnaFireControl control, GHPC.Vehicle.Vehicle vehicle)
        {
            var owner = VanillaArmorKill.Owner(collider.transform);
            return owner != null ? owner == vehicle : collider.GetComponentInParent<SosnaFireControl>(true) == control;
        }
    }

    [HarmonyPatch(typeof(FireControlSystem), nameof(FireControlSystem.NotifyManualRangeAdjust))]
    internal static class SosnaManualRange
    {
        internal static readonly System.Reflection.PropertyInfo ActiveDeltaD = AccessTools.Property(typeof(FireControlSystem), nameof(FireControlSystem.ActiveDeltaD));
        static bool Prefix(FireControlSystem __instance)
        {
            var control = __instance.GetComponentInParent<SosnaFireControl>(true);
            if (control == null || !control.IsInstalled || control.MainFireControl != __instance)
                return true;
            SosnaRangefinder.ApplyManualRange(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(FireControlSystem), "Update")]
    internal static class SosnaClosePoint
    {
        static void Prefix(FireControlSystem __instance)
        {
            var fcs = __instance;
            if (!fcs.ActiveDeltaD || !fcs.StabsActive || fcs.CurrentStabMode != StabilizationMode.WorldPoint || fcs.ReferenceTransform == null)
                return;
            var offset = fcs.AimPoint - fcs.ReferenceTransform.position;
            float min = Mathf.Max(fcs.RegisteredRangeLimits.x, 1f);
            if (Vector3.Dot(offset, fcs.AimWorldVector) >= min)
                return;
            var control = fcs.GetComponentInParent<SosnaFireControl>(true);
            if (control == null || !control.IsInstalled || control.MainFireControl != fcs)
                return;
            SosnaRangefinder.ApplyManualRange(fcs);
        }
    }
}

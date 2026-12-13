using System;
using System.Linq;
using System.Reflection;
using GHPC.Camera;
using HarmonyLib;

namespace B3AMod
{
    internal static class SosnaDefaultSight
    {
        static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        internal static CameraSlot[] Prioritize(CameraSlot[] slots)
        {
            if (slots == null)
                return slots;
            var day = slots.FirstOrDefault(s => s != null && s.GetComponentInParent<SosnaFireControl>(true)?.IsDaySlot(s) == true);
            return day == null ? slots : slots.OrderBy(s => s == day ? 0 : 1).ToArray();
        }

        internal static void Refresh(CameraSlot day)
        {
            var owner = day.GetComponentInParent<GHPC.Vehicle.Vehicle>(true);
            if (owner?.DesignatedCameraSlots != null)
            {
                var sorted = Prioritize(owner.DesignatedCameraSlots);
                Array.Copy(sorted, owner.DesignatedCameraSlots, sorted.Length);
            }

            var manager = CameraManager.Instance;
            if (manager == null)
                return;
            foreach (string name in new[]
            {
                "_allCamSlots",
                "_allFixedCamSlots"
            }

            )
            {
                var field = typeof(CameraManager).GetField(name, F);
                var slots = field?.GetValue(manager) as CameraSlot[];
                if (slots != null && slots.Contains(day))
                    field.SetValue(manager, Prioritize(slots));
            }
        }

        [HarmonyPatch(typeof(CameraManager), "RescanCamSlots")]
        internal static class Rescan
        {
            static void Prefix(ref CameraSlot[] cameraSlots)
            {
                cameraSlots = Prioritize(cameraSlots);
            }
        }

        [HarmonyPatch(typeof(CameraManager), "ToggleCameraSlotSet")]
        internal static class Enter
        {
            static void Prefix(CameraManager __instance)
            {
                if (!__instance.ExteriorMode)
                    return;
                var slots = typeof(CameraManager).GetField("_allFixedCamSlots", F).GetValue(__instance) as CameraSlot[];
                var sorted = Prioritize(slots);
                if (sorted == null || sorted.Length == 0 || sorted[0]?.GetComponentInParent<SosnaFireControl>(true)?.IsDaySlot(sorted[0]) != true)
                    return;
                typeof(CameraManager).GetField("_allFixedCamSlots", F).SetValue(__instance, sorted);
                typeof(CameraManager).GetField("_interiorSlotIndex", F).SetValue(__instance, 0);
            }
        }
    }
}

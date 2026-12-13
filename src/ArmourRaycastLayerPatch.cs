using System.Collections.Generic;
using GHPC;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    // The stock visual changes Renderer.gameObject.layer. On our shared renderer/collider objects
    // that also changes physical collision filtering. Keep their raycast-only layer at every AAR update.
    internal static class ArmourRaycastLayerPatch
    {
        internal static void Install()
        {
            new HarmonyLib.Harmony("B3AMod.RaycastLayerGuard").Patch(AccessTools.Method(typeof(AarVisual), "updateLayersTo"), new HarmonyMethod(typeof(ArmourRaycastLayerPatch), "Prefix"));
            ModLog.Info("[PHYSFIX] own armour collider layers protected; shell hiding uses forceRenderingOff");
        }

        static bool Prefix(List<Renderer> ____renderers, int layerNumber)
        {
            bool ours = false;
            foreach (var r in ____renderers)
                if (ArmourRaycastLayer.IsPhysicalArmour(r))
                {
                    ours = true;
                    break;
                }

            if (!ours)
                return true;
            foreach (var r in ____renderers)
                ArmourRaycastLayer.Apply(r, layerNumber);
            return false;
        }
    }
}

using System;
using GHPC;
using GHPC.Player;
using HarmonyLib;

namespace B3AMod
{
    // Only used by this mod's non-ammo display meshes. The native X-ray
    // flag and the game's replay/camera state remain untouched.
    internal static class B3AXrayDisplay
    {
        internal static bool Full => B3APlayerPreferences.FullXrayInterior || AarController.InAar;

        internal static void Register(HarmonyLib.Harmony harmony)
        {
            // Optional live-interior plugin. Its own update loop restores its
            // overlays when its local ShowXray helper returns false.
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!string.Equals(assembly.GetName().Name, "XrayInterior", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    var type = assembly.GetType("XrayInterior.XrayInteriorMod");
                    var query = type == null ? null : AccessTools.Method(type, "ShowXray", Type.EmptyTypes);
                    if (query == null || !query.IsStatic || query.ReturnType != typeof(bool))
                        throw new MissingMethodException();
                    harmony.Patch(query, postfix: new HarmonyMethod(typeof(B3AXrayDisplay), nameof(FilterPlugin)));
                    ModLog.Info("[B3A_VISUALS] XrayInterior display filter ready");
                }
                catch (Exception e)
                {
                    ModLog.Info("[B3A_VISUALS] XrayInterior integration unavailable: " + e.Message);
                }

                break;
            }
        }

        static void FilterPlugin(ref bool __result)
        {
            if (!__result || Full)
                return;
            var player = PlayerInput.Instance;
            var unit = player != null ? player.CurrentPlayerUnit : null;
            if (HideExtras(unit))
                __result = false;
        }

        internal static bool HideExtras(UnityEngine.Component unit) => !Full && unit != null && unit.TryGetComponent<B3AConversionInstalled>(out _);
    }
}

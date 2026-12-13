using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Prints the layer indices the game itself uses for the two-stage armour raycast, so our pieces can
    /// be put on the layer the group actually accepts (everything else is removed from childColliders at init).</summary>
    internal static class LayerProbe
    {
        static bool done;
        internal static void Run()
        {
            if (done)
                return;
            done = true;
            var t = AccessTools.TypeByName("GHPC.CodeUtils") ?? AccessTools.TypeByName("CodeUtils");
            if (t == null)
            {
                ModLog.Info("[LAYERS] CodeUtils not found");
                return;
            }

            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (!f.Name.ToLowerInvariant().Contains("layer"))
                    continue;
                object v = null;
                try
                {
                    v = f.GetValue(null);
                }
                catch
                {
                }

                if (v != null)
                    ModLog.Info("[LAYERS] " + f.Name + " = " + v);
            }

            ModLog.Info("[LAYERS] layer8 name=" + LayerMask.LayerToName(8) + " layer14=" + LayerMask.LayerToName(14));
        }
    }
}

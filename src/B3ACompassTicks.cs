using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using GHPC.UI.Hud;
using HarmonyLib;

namespace B3AMod
{
    // The HUD survives a change of camera and vehicle. When zooming in,
    // AdjustPooledObjects pushes every removed tick onto the ordinary stack.
    // TradeBetweenPools will eventually try to pop a fifth cardinal marker.
    internal static class B3ACompassTicks
    {
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                var resize = AccessTools.Method(typeof(Compass), "AdjustPooledObjects", new[] { typeof(int) });
                if (resize == null)
                    throw new MissingMethodException("Compass.AdjustPooledObjects");
                harmony.Patch(resize, transpiler: new HarmonyMethod(typeof(B3ACompassTicks), nameof(SeparatePools)));
            }
            catch (Exception ex)
            {
                ModLog.Info("[B3A_COMPASS] pool fix unavailable: " + ex.Message);
            }
        }

        static Stack<T> ReturnPool<T>(Stack<T> regular, Stack<T> directions, bool cardinal) => cardinal ? directions : regular;
        static IEnumerable<CodeInstruction> SeparatePools(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var pool = AccessTools.Field(typeof(Compass), "_pool");
            var directions = AccessTools.Field(typeof(Compass), "_cardinalDirectionPool");
            if (pool == null || directions?.FieldType != pool.FieldType || !pool.FieldType.IsGenericType || pool.FieldType.GetGenericTypeDefinition() != typeof(Stack<>))
                return code;
            var tick = pool.FieldType.GetGenericArguments()[0];
            var isCardinal = AccessTools.Field(tick, "IsCardinal");
            var push = pool.FieldType.GetMethod("Push", new[] { tick });
            if (isCardinal?.FieldType != typeof(bool) || push == null)
                return code;
            for (int i = 0; i + 2 < code.Count; i++)
            {
                if (!code[i].LoadsField(pool) || !code[i + 1].IsLdloc() || !code[i + 2].Calls(push))
                    continue;
                // Only redirect the existing Push. Retain native allocation,
                // activation, positioning, labels and all of the grow path.
                code.InsertRange(i + 1, new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, directions), new CodeInstruction(code[i + 1].opcode, code[i + 1].operand), new CodeInstruction(OpCodes.Ldfld, isCardinal), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(B3ACompassTicks), nameof(ReturnPool)).MakeGenericMethod(tick)) });
                return code;
            }

            ModLog.Info("[B3A_COMPASS] resize push not found, pool fix unavailable");
            return code;
        }
    }
}

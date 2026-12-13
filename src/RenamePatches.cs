using HarmonyLib;
using MelonLoader;

namespace B3AMod
{
    /// <summary>
    /// Renames the vehicle AT THE MOMENT a label is written, instead of scanning labels afterwards.
    ///
    /// The periodic scan caused a visible flash of "KPz T-72M1" (the label is drawn first, patched 0.5 s later) and
    /// a small stutter every tick. Hooking the text setter removes both: the string is corrected before it ever
    /// reaches the renderer, and nothing is scanned per frame.
    /// </summary>
    internal static class RenamePatches
    {
        private const string OldText = "T-72M1";
        private const string NewText = "T-72B3A";
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            TryPatch(harmony, typeof(TMPro.TMP_Text).GetProperty("text").GetSetMethod(), "TMP_Text.set_text");
            TryPatch(harmony, typeof(UnityEngine.UI.Text).GetProperty("text").GetSetMethod(), "UI.Text.set_text");
        }

        private static void TryPatch(HarmonyLib.Harmony harmony, System.Reflection.MethodInfo target, string label)
        {
            if (target == null)
            {
                ModLog.Info("[Rename] setter not found: " + label);
                return;
            }

            try
            {
                harmony.Patch(target, prefix: new HarmonyMethod(AccessTools.Method(typeof(RenamePatches), nameof(SanitizePrefix))));
                ModLog.Info("[Rename] hooked " + label);
            }
            catch (System.Exception e)
            {
                ModLog.Info("[Rename] hook failed " + label + ": " + e.Message);
            }
        }

        /// <summary>Rewrites the incoming string before the label stores it (works for every TMP/UI text).</summary>
        internal static void SanitizePrefix(ref string value)
        {
            if (value == null)
                return;
            if (value.IndexOf(OldText, System.StringComparison.Ordinal) < 0)
                return;
            value = value.Replace("KPz " + OldText, NewText).Replace("KPz " + NewText, NewText).Replace(OldText, NewText);
        }
    }
}

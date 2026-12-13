using System.Reflection;
using GHPC;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Read-only probe: prints what a penetrating round actually hit.</summary>
    internal static class RoundHitProbe
    {
        static int n;
        static int total;
        static int ourHits;
        static bool countedOnce;
        /// <summary>The four skin patches do NOT run under their asset names: the runtime objects are called
        /// "Hull floor array" / "Hull lower front array" / "Turret rear array" / "Turret roof array" (see [SKIN]
        /// lines). Filtering on "skin_" therefore found nothing and made genuine hits look like an absence.</summary>
        internal static bool IsSkinName(string name)
        {
            string l = name.ToLowerInvariant();
            return l.Contains("floor array") || l.Contains("lower front array") || l.Contains("turret rear array") || l.Contains("turret roof array");
        }

        internal static void Register(HarmonyLib.Harmony h)
        {
            var m = AccessTools.Method(AccessTools.TypeByName("GHPC.Weapons.LiveRound"), "penCheck");
            if (m == null)
                m = AccessTools.Method(AccessTools.TypeByName("GHPC.OldLiveRound"), "penCheck");
            if (m == null)
            {
                ModLog.Info("[ROUND] penCheck not found");
                return;
            }

            h.Patch(m, prefix: new HarmonyMethod(typeof(RoundHitProbe).GetMethod("Pre", BindingFlags.Static | BindingFlags.NonPublic)));
            ModLog.Info("[ROUND] patched " + m.DeclaringType.Name + ".penCheck");
            ArmorHitTelemetry.Register(h);
        }

        static void Pre(Collider cObject)
        {
            // Never inventory scene colliders or download mesh triangles on the
            // first combat hit. This probe is opt-in diagnostics only.
            if (!ModLog.Verbose)
                return;
            if (cObject == null || n > 4000)
                return;
            n++;
            var go = cObject.gameObject;
            string comp = "none";
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null)
                    continue;
                string tn = c.GetType().Name;
                if (tn.Contains("Armor") || tn.Contains("Armour"))
                {
                    comp = tn;
                    break;
                }
            }

            string low = go.name.ToLowerInvariant();
            bool ours = go.GetComponent<B3AArmourMarker>() != null || IsSkinName(go.name) || low.StartsWith("skin_") || low.StartsWith("composite_armor") || low.Contains("ex_era") || low.StartsWith("col_") || low.Contains("liner") || low.StartsWith("b3a_armo") || low.Contains("roof deck");
            total++;
            if (!countedOnce)
            {
                countedOnce = true;
                int identified = 0;
                foreach (var mc in Resources.FindObjectsOfTypeAll<MeshCollider>())
                {
                    if (mc == null)
                        continue;
                    string ln = mc.gameObject.name.ToLowerInvariant();
                    if (ln.StartsWith("skin_") || ln.StartsWith("composite_armor") || ln.Contains("ex_era") || ln.StartsWith("col_") || ln.Contains("liner") || ln.StartsWith("b3a_armo"))
                        identified++;
                }

                int skinSeen = 0, skinOk = 0;
                foreach (var mc in Resources.FindObjectsOfTypeAll<MeshCollider>())
                {
                    if (mc == null)
                        continue;
                    if (!IsSkinName(mc.gameObject.name))
                        continue;
                    skinSeen++;
                    bool hasShape = mc.sharedMesh != null && mc.sharedMesh.triangles != null && mc.sharedMesh.triangles.Length >= 3;
                    if (mc.enabled && mc.gameObject.activeInHierarchy && hasShape)
                        skinOk++;
                }

                int marked = 0;
                foreach (var mc in Resources.FindObjectsOfTypeAll<MeshCollider>())
                    if (mc != null && mc.GetComponent<B3AArmourMarker>() != null)
                        marked++;
                ModLog.Info("[OURS] marked=" + marked + " IsOurs identified=" + identified + " (expect 15 composite + 52 ERA + 4 skin + 11 regions when all installed)" + " skinSeen=" + skinSeen + " skinHitReady=" + skinOk);
                foreach (var mc in Resources.FindObjectsOfTypeAll<MeshCollider>())
                {
                    if (mc == null)
                        continue;
                    var sgo = mc.gameObject;
                    if (!IsSkinName(sgo.name))
                        continue;
                    string armorType = sgo.GetComponent<GHPC.UniformArmor>() != null ? "Uniform" : (sgo.GetComponent<GHPC.VariableArmor>() != null ? "Variable" : "NONE");
                    ModLog.Info("[SKINCHK] " + sgo.name + " armor=" + armorType + " tag=" + sgo.tag + " layer=" + sgo.layer + " collider=MeshCollider enabled=" + mc.enabled + " active=" + sgo.activeInHierarchy + " tris=" + (mc.sharedMesh != null && mc.sharedMesh.triangles != null ? mc.sharedMesh.triangles.Length / 3 : -1));
                }
            }

            if (ours)
            {
                ourHits++;
                ModLog.Info("[OURHIT] #" + ourHits + " " + go.name + " comp=" + comp + " layer=" + go.layer + " total=" + total);
            }
            else if (n <= 400)
            {
                ModLog.Info("[ROUND] hit " + go.name + " comp=" + comp + " layer=" + go.layer + " n=" + n);
            }

            if (total % 50 == 0)
                ModLog.Info("[HITSUM] total=" + total + " ours=" + ourHits);
        }
    }
}

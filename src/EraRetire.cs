using System.Collections.Generic;
using System.Reflection;
using GHPC;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>ERA bricks are split into real upper/lower meshes. Each half retires on its own; the brick's
    /// visible shell is only hidden once every half of that brick has been detonated.</summary>
    internal static class EraRetire
    {
        static readonly Dictionary<string, List<UniformArmorInfo>> halves = new Dictionary<string, List<UniformArmorInfo>>();
        static readonly Dictionary<string, List<Renderer>> shells = new Dictionary<string, List<Renderer>>();
        internal static string BaseOf(string n)
        {
            if (n.EndsWith("_up"))
                return n.Substring(0, n.Length - 3);
            if (n.EndsWith("_low"))
                return n.Substring(0, n.Length - 4);
            return n.Replace("_xray", "").Replace("_UP", "").Replace("_LOW", "");
        }

        internal static void RegisterHalf(UniformArmorInfo ui)
        {
            if (ui == null)
                return;
            string b = BaseOf(ui.gameObject.name);
            if (!halves.TryGetValue(b, out var l))
            {
                l = new List<UniformArmorInfo>();
                halves[b] = l;
            }

            if (!l.Contains(ui))
                l.Add(ui);
        }

        internal static void RegisterShell(string baseName, Renderer r)
        {
            if (r == null)
                return;
            if (!shells.TryGetValue(baseName, out var l))
            {
                l = new List<Renderer>();
                shells[baseName] = l;
            }

            if (!l.Contains(r))
                l.Add(r);
        }

        internal static void Register(HarmonyLib.Harmony h)
        {
            var mi = AccessTools.Method(typeof(UniformArmorInfo), "Detonate");
            if (mi != null)
            {
                h.Patch(mi, postfix: new HarmonyMethod(typeof(EraRetire).GetMethod("PostInfo", BindingFlags.Static | BindingFlags.NonPublic)));
                ModLog.Info("[ERARET] patched UniformArmorInfo.Detonate");
            }

            var ma = AccessTools.Method(typeof(UniformArmor), "Detonate");
            if (ma != null)
            {
                h.Patch(ma, postfix: new HarmonyMethod(typeof(EraRetire).GetMethod("PostArmor", BindingFlags.Static | BindingFlags.NonPublic)));
                ModLog.Info("[ERARET] patched UniformArmor.Detonate");
            }
        }

        static void PostArmor(UniformArmor __instance)
        {
            if (__instance == null)
                return;
            Retire(__instance.gameObject);
        }

        static void PostInfo(UniformArmorInfo __instance)
        {
            if (__instance == null)
                return;
            Retire(__instance.gameObject);
        }

        static readonly System.Collections.Generic.Dictionary<Material, Material> sootCache = new System.Collections.Generic.Dictionary<Material, Material>();
        static Material SootMat(Material src)
        {
            if (src == null)
                return null;
            if (sootCache.TryGetValue(src, out var cached))
                return cached;
            var m = new Material(src);
            var dark = new Color(0.08f, 0.07f, 0.06f, 1f);
            if (m.HasProperty("_Color"))
                m.SetColor("_Color", dark);
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", dark);
            m.color = dark;
            sootCache[src] = m;
            return m;
        }

        static void Retire(GameObject go)
        {
            var fine = go.GetComponent<FineEraModule>();
            if (fine != null)
            {
                fine.NotifyDetonated();
                return;
            }

            var ua = go.GetComponent<UniformArmor>();
            if (ua != null)
            {
                ua.PrimarySabotRha = 0f;
                ua.PrimaryHeatRha = 0f;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
            }

            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                if (c != null)
                {
                    c.enabled = false;
                    c.gameObject.SetActive(false);
                } // STATUS 99

            string b = BaseOf(go.name);
            bool allGone = true;
            if (halves.TryGetValue(b, out var l))
                foreach (var h in l)
                {
                    if (h == null)
                        continue;
                    var hc = h.GetComponent<Collider>();
                    if (hc != null && hc.enabled)
                    {
                        allGone = false;
                        break;
                    }
                }

            if (allGone && shells.TryGetValue(b, out var sl))
            {
                foreach (var r in sl)
                    if (r != null)
                        r.enabled = false;
                ModLog.Info("[ERARET] brick " + b + " fully spent, shell hidden");
            }

            ModLog.Info("[ERARET] retired on " + go.name);
        }
    }
}

using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Read-only dump of every vehicle's armour components. Called once from the mod's OnUpdate,
    /// which always runs, so it does not depend on coroutines or scene events.</summary>
    internal static class SceneArmourScan
    {
        static bool done;
        internal static void Tick()
        {
            if (!DiagnosticsConfig.Enabled)
                return;
            if (done)
                return;
            var vics = Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None);
            if (vics == null || vics.Length == 0)
                return;
            done = true;
            if (ModLog.DIAG_NOISE)
                if (ModLog.DIAG_NOISE)
                    ModLog.Info("[SCANV] vehicles=" + vics.Length);
            foreach (var v in vics)
            {
                if (v == null)
                    continue;
                if (ModLog.DIAG_NOISE)
                    if (ModLog.DIAG_NOISE)
                        ModLog.Info("[SCANV] === " + v.name + " ===");
                int n = 0;
                foreach (var mb in v.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null)
                        continue;
                    string tn = mb.GetType().Name;
                    if (tn != "UniformArmor" && tn != "UniformArmorInfo" && tn != "VariableArmor")
                        continue;
                    string nm = "";
                    float ke = 0f, ce = 0f;
                    bool era = false;
                    try
                    {
                        var t = mb.GetType();
                        var fn = t.GetField("_name", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        var fs = t.GetField("ArmorSectionName", BindingFlags.Instance | BindingFlags.Public);
                        if (fn != null)
                            nm = fn.GetValue(mb) as string;
                        if ((nm == null || nm == "") && fs != null)
                            nm = fs.GetValue(mb) as string;
                        var fk = t.GetField("PrimarySabotRha", BindingFlags.Instance | BindingFlags.Public);
                        var fc = t.GetField("PrimaryHeatRha", BindingFlags.Instance | BindingFlags.Public);
                        var fe = t.GetField("IsEra", BindingFlags.Instance | BindingFlags.Public) ?? t.GetField("_isEra", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (fk != null)
                            ke = (float)fk.GetValue(mb);
                        if (fc != null)
                            ce = (float)fc.GetValue(mb);
                        if (fe != null)
                            era = (bool)fe.GetValue(mb);
                    }
                    catch
                    {
                    }

                    var col = mb.GetComponent<Collider>();
                    string cs = col != null ? (col.bounds.size.x.ToString("0.00") + "/" + col.bounds.size.y.ToString("0.00") + "/" + col.bounds.size.z.ToString("0.00")) : "none";
                    if (ModLog.DIAG_NOISE)
                        if (ModLog.DIAG_NOISE)
                            ModLog.Info("[SCANV] " + tn + " name=" + nm + " ke=" + ke.ToString("0") + " ce=" + ce.ToString("0") + " era=" + era + " col=" + cs);
                    if (++n >= 60)
                        break;
                }
            }

            if (ModLog.DIAG_NOISE)
                if (ModLog.DIAG_NOISE)
                    ModLog.Info("[SCANV] done");
        }
    }
}

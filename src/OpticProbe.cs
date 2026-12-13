using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Read-only analysis for the gunner sight task.
    ///
    /// The game drives the sight through a UsableOptic component (GHPC.Equipment.Optics) whose Transform field is
    /// what it moves/rotates; that transform still sits at the vanilla T-72M1 sight position, so it ends up behind
    /// our new model. This dumps, once per vehicle, every optic component and every Transform field it holds, plus
    /// the candidate sight parts inside our own turret, so the relocation can be done from data.
    /// </summary>
    internal static class OpticProbe
    {
        private static readonly System.Collections.Generic.HashSet<int> done = new System.Collections.Generic.HashSet<int>();
        internal static void Run(Vehicle vic)
        {
            if (vic == null || !done.Add(vic.GetInstanceID()))
                return;
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (var comp in vic.GetComponentsInChildren<Component>(true))
            {
                if (comp == null)
                    continue;
                var ty = comp.GetType();
                if (ty.Name.IndexOf("Optic", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                ModLog.Info("[Sight] component " + ty.FullName + " on " + PathOf(comp.transform));
                foreach (var fi in ty.GetFields(flags))
                {
                    if (fi.FieldType != typeof(Transform))
                        continue;
                    var tr = fi.GetValue(comp) as Transform;
                    ModLog.Info("[Sight]   field " + fi.Name + " -> " + (tr != null ? PathOf(tr) + " world=" + tr.position.ToString("0.00") : "null"));
                }

                foreach (var pi in ty.GetProperties(flags))
                {
                    if (pi.PropertyType != typeof(Transform))
                        continue;
                    Transform tr = null;
                    try
                    {
                        tr = pi.GetValue(comp) as Transform;
                    }
                    catch
                    {
                        continue;
                    }

                    if (tr == null)
                        continue;
                    ModLog.Info("[Sight]   prop " + pi.Name + " -> " + PathOf(tr) + " world=" + tr.position.ToString("0.00"));
                }
            }

            // our own turret: list parts that look like the sight so the optic can be moved onto one of them
            int shown = 0;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("sight") || n.Contains("optic") || n.Contains("prism") || n.Contains("tpd") || n.Contains("sosna") || n.Contains("gunner")))
                    continue;
                if (!IsOurs(t, vic))
                    continue;
                if (shown++ >= 12)
                    break;
                ModLog.Info("[Sight] ours " + PathOf(t) + " world=" + t.position.ToString("0.00") + " renderer=" + (t.GetComponent<Renderer>() != null));
            }

            ModLog.Info("[Sight] probe done, ourCandidates=" + shown);
        }

        private static bool IsOurs(Transform t, Vehicle vic)
        {
            for (var p = t; p != null && p != vic.transform; p = p.parent)
            {
                string n = p.name.ToLowerInvariant();
                if (n.Contains("b3a") || n.Contains("b3a hull") || n.Contains("b3a turret"))
                    return true;
            }

            return false;
        }

        private static string PathOf(Transform t)
        {
            if (t == null)
                return "-";
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent)
                sb.Insert(0, p.name + "/");
            return sb.ToString();
        }
    }
}

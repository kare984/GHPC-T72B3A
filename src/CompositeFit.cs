using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Compares our armour pieces with the swapped-in model shell only. The previous version walked a bone
    /// named "hull" and picked up the whole map, so the deltas were meaningless. This one uses an explicit model root
    /// and ignores any mesh bigger than 50 m, which keeps terrain out of the union.</summary>
    internal static class CompositeFit
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            Transform model = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("b3a hull") || n.Contains("b3a_hull") || n == "hull (swap)")
                {
                    model = t;
                    break;
                }
            }

            if (model == null)
            {
                ModLog.Info("[FIT] model root not found");
                return;
            }

            bool has = false;
            Bounds shell = new Bounds();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var mb = mf.sharedMesh.bounds;
                if (mb.size.sqrMagnitude > 2500f)
                    continue; // >50 m: terrain or stray
                var w = mf.transform.TransformPoint(mb.center);
                var s = Vector3.Scale(mb.size, mf.transform.lossyScale);
                if (s.sqrMagnitude > 2500f)
                    continue;
                var b = new Bounds(w, s);
                if (!has)
                {
                    shell = b;
                    has = true;
                }
                else
                    shell.Encapsulate(b);
            }

            if (!has)
            {
                ModLog.Info("[FIT] model shell empty");
                return;
            }

            ModLog.Info("[FIT] shell center=" + Fmt(shell.center) + " size=" + Fmt(shell.size));
            foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc == null || mc.sharedMesh == null)
                    continue;
                string n = mc.gameObject.name.ToLowerInvariant();
                if (!(n.Contains("composite_armor") || n.Contains("nbc_liner")))
                    continue;
                var b = mc.bounds;
                ModLog.Info("[FIT] " + mc.gameObject.name + " center=" + Fmt(b.center) + " size=" + Fmt(b.size) + " d=" + Fmt(b.center - shell.center));
            }
        }

        static string Fmt(Vector3 v) => v.x.ToString("F2") + "/" + v.y.ToString("F2") + "/" + v.z.ToString("F2");
    }
}

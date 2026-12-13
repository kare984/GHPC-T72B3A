using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Measures our pieces against the model's own meshes, part by part. Two numbers matter: the piece size
    /// versus the model size (a 2.5x error would show here) and the centre offset in metres. Terrain is excluded by
    /// only accepting meshes whose own bounds are under 20 m.</summary>
    internal static class AlignProbe
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            Bounds hull = new Bounds();
            bool hasHull = false;
            Bounds turret = new Bounds();
            bool hasTurret = false;
            foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var mb = mf.sharedMesh.bounds;
                if (mb.size.sqrMagnitude > 400f)
                    continue; // >20 m: terrain or stray
                string n = mf.gameObject.name.ToLowerInvariant();
                string path = PathOf(mf.transform, vic.transform).ToLowerInvariant();
                if (path.Contains("turret") || n.Contains("turret"))
                {
                    var b = WorldBounds(mf);
                    if (!hasTurret)
                    {
                        turret = b;
                        hasTurret = true;
                    }
                    else
                        turret.Encapsulate(b);
                }
                else if (path.Contains("hull") || n.StartsWith("hul"))
                {
                    var b = WorldBounds(mf);
                    if (!hasHull)
                    {
                        hull = b;
                        hasHull = true;
                    }
                    else
                        hull.Encapsulate(b);
                }
            }

            if (hasHull)
                ModLog.Info("[ALIGN] model hull  center=" + Fmt(hull.center) + " size=" + Fmt(hull.size));
            if (hasTurret)
                ModLog.Info("[ALIGN] model turret center=" + Fmt(turret.center) + " size=" + Fmt(turret.size));
            foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc == null || mc.sharedMesh == null)
                    continue;
                string n = mc.gameObject.name.ToLowerInvariant();
                if (!(n.Contains("composite_armor") || n.Contains("nbc_liner")))
                    continue;
                bool isTurret = n.Contains("turret");
                var refB = isTurret ? turret : hull;
                bool ok = isTurret ? hasTurret : hasHull;
                var b = mc.bounds;
                string d = ok ? Fmt(b.center - refB.center) : "n/a";
                ModLog.Info("[ALIGN] " + mc.gameObject.name + " center=" + Fmt(b.center) + " size=" + Fmt(b.size) + " dCenter=" + d);
            }

            ModLog.Info("[ALIGN] done");
        }

        static Bounds WorldBounds(MeshFilter mf)
        {
            var mb = mf.sharedMesh.bounds;
            var c = mf.transform.TransformPoint(mb.center);
            var s = Vector3.Scale(mb.size, mf.transform.lossyScale);
            return new Bounds(c, s);
        }

        static string PathOf(Transform t, Transform root)
        {
            string p = t.name;
            var cur = t.parent;
            int g = 0;
            while (cur != null && cur != root && g++ < 8)
            {
                p = cur.name + "/" + p;
                cur = cur.parent;
            }

            return p;
        }

        static string Fmt(Vector3 v) => v.x.ToString("F2") + "/" + v.y.ToString("F2") + "/" + v.z.ToString("F2");
    }
}

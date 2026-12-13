using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Solves the turret skin's yaw offset from geometry instead of guessing.
    ///
    /// The shell meshes were fitted onto the model turret, so at the correct rotation every shell vertex lies within a few
    /// centimetres of the turret surface. This samples the model surface under the model root (skinned renderers, skipping
    /// our own B3A_ARMOR holders), builds a spatial hash, and scans yaw at 1 degree steps, then refines at 0.5 degrees.
    /// One run gives the number to bake in - no more 0/90/180/270 trial and error.</summary>
    internal static class SkinYawSolve
    {
        static bool done;
        static float next;
        static int attempts;
        const int MaxAttempts = 2;
        internal static void Tick()
        {
            if (!DiagnosticsConfig.Enabled)
                return;
            if (done)
                return;
            if (attempts >= MaxAttempts)
            {
                done = true;
                return;
            }

            if (Time.time < next)
                return;
            next = Time.time + 4f;
            attempts++;
            Transform modelRoot = null, shell = null;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null)
                    continue;
                string n = t.name;
                if (modelRoot == null && n.Contains("B3A HULL") && n.Contains("swap"))
                    modelRoot = t;
                if (shell == null && n == "B3A_ARMOR_TURRET_SIDE")
                    shell = t;
            }

            if (modelRoot == null || shell == null)
            {
                ModLog.Info("[YAWSOLVE] not ready: modelRoot=" + (modelRoot != null) + " shell=" + (shell != null));
                return;
            }

            var model = new List<Vector3>();
            int smrN = 0;
            foreach (var smr in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null)
                    continue;
                if (BelowOurs(smr.transform))
                    continue;
                smrN++;
                var vs = smr.sharedMesh.vertices;
                var tr = smr.transform;
                int step = Mathf.Max(1, vs.Length / 30);
                for (int i = 0; i < vs.Length; i += step)
                    model.Add(tr.TransformPoint(vs[i]));
                if (smrN >= 8)
                    break;
            }

            // the turret body is not always skinned, so top up from mesh filters when the skinned set is small
            if (model.Count < 500)
            {
                int mfN = 0;
                foreach (var mf in modelRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    if (BelowOurs(mf.transform))
                        continue;
                    mfN++;
                    var vs1 = mf.sharedMesh.vertices;
                    var tr1 = mf.transform;
                    int st1 = Mathf.Max(1, vs1.Length / 300);
                    for (int i = 0; i < vs1.Length; i += st1)
                        model.Add(tr1.TransformPoint(vs1[i]));
                    if (mfN >= 10)
                        break;
                }

                ModLog.Info("[YAWSOLVE] topped up from meshFilter=" + mfN);
            }

            ModLog.Info("[YAWSOLVE] sources smr=" + smrN + " points=" + model.Count);
            if (model.Count < 500)
            {
                ModLog.Info("[YAWSOLVE] model points too few: " + model.Count);
                done = true;
                return;
            }

            var shellPts = new List<Vector3>();
            foreach (var mf in shell.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var vs = mf.sharedMesh.vertices;
                var tr = mf.transform;
                int step = Mathf.Max(1, vs.Length / 400);
                for (int i = 0; i < vs.Length; i += step)
                {
                    if (shellPts.Count >= 2500)
                        break;
                    shellPts.Add(tr.TransformPoint(vs[i]));
                }
            }

            if (shellPts.Count < 200)
            {
                ModLog.Info("[YAWSOLVE] shell points too few: " + shellPts.Count);
                done = true;
                return;
            }

            Vector3 ringCentre = shell.position;
            var hash = new SpatialHash(model, 0.35f);
            float bestAngle = 0f;
            double bestScore = double.MaxValue;
            for (int a = 0; a < 360; a++)
            {
                double score = Score(hash, ringCentre, shellPts, a);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestAngle = a;
                }
            }

            ModLog.Info("[YAWSOLVE] bestYaw=" + bestAngle.ToString("F1") + " meanNearest=" + bestScore.ToString("F3") + " m");
            float fineBest = bestAngle;
            double fineScore = bestScore;
            for (float a = bestAngle - 1.5f; a <= bestAngle + 1.5f; a += 0.5f)
            {
                double score = Score(hash, ringCentre, shellPts, a);
                if (score < fineScore)
                {
                    fineScore = score;
                    fineBest = a;
                }
            }

            ModLog.Info("[YAWSOLVE] refined=" + fineBest.ToString("F1") + " meanNearest=" + fineScore.ToString("F3") + " m");
            done = true;
        }

        static double Score(SpatialHash hash, Vector3 centre, List<Vector3> pts, float deg)
        {
            var q = Quaternion.AngleAxis(deg, Vector3.up);
            double sum = 0;
            int n = 0;
            foreach (var p in pts)
            {
                sum += hash.Nearest(centre + q * (p - centre));
                if (++n >= 800)
                    break;
            }

            return sum / Mathf.Max(1, n);
        }

        static bool BelowOurs(Transform t)
        {
            for (var cur = t; cur != null; cur = cur.parent)
            {
                if (cur.name.StartsWith("B3A_"))
                    return true;
                if (cur.GetComponent<B3AArmourMarker>() != null)
                    return true;
            }

            return false;
        }

        sealed class SpatialHash
        {
            readonly Dictionary<long, List<Vector3>> cells = new Dictionary<long, List<Vector3>>();
            readonly float size;
            public SpatialHash(List<Vector3> pts, float cell)
            {
                size = cell;
                foreach (var p in pts)
                {
                    long k = Key(p);
                    if (!cells.TryGetValue(k, out var list))
                    {
                        list = new List<Vector3>();
                        cells[k] = list;
                    }

                    list.Add(p);
                }
            }

            long Key(Vector3 p)
            {
                long x = (long)Mathf.Floor(p.x / size), y = (long)Mathf.Floor(p.y / size), z = (long)Mathf.Floor(p.z / size);
                return ((x & 0x1FFFFF) << 42) | ((y & 0x1FFFFF) << 21) | (z & 0x1FFFFF);
            }

            public float Nearest(Vector3 p)
            {
                float best = float.MaxValue;
                long cx = (long)Mathf.Floor(p.x / size), cy = (long)Mathf.Floor(p.y / size), cz = (long)Mathf.Floor(p.z / size);
                for (long dx = -1; dx <= 1; dx++)
                    for (long dy = -1; dy <= 1; dy++)
                        for (long dz = -1; dz <= 1; dz++)
                        {
                            long k = (((cx + dx) & 0x1FFFFF) << 42) | (((cy + dy) & 0x1FFFFF) << 21) | ((cz + dz) & 0x1FFFFF);
                            if (!cells.TryGetValue(k, out var list))
                                continue;
                            foreach (var q in list)
                            {
                                float d = (q - p).sqrMagnitude;
                                if (d < best)
                                    best = d;
                            }
                        }

                return best == float.MaxValue ? 5f : Mathf.Sqrt(best);
            }
        }
    }
}

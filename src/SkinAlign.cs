using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    internal static class SkinAlign
    {
        public static float Solve(Transform holder, Transform modelRoot, int maxModelMeshes = 8)
        {
            if (holder == null || modelRoot == null)
                return 0f;
            var model = new List<Vector3>();
            int meshes = 0;
            foreach (var smr in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null)
                    continue;
                if (IsOurs(smr.transform))
                    continue;
                meshes++;
                var vs = smr.sharedMesh.vertices;
                var tr = smr.transform;
                int st = Mathf.Max(1, vs.Length / 40);
                for (int i = 0; i < vs.Length; i += st)
                    model.Add(tr.TransformPoint(vs[i]));
                if (meshes >= maxModelMeshes)
                    break;
            }

            if (model.Count < 400)
            {
                meshes = 0;
                foreach (var mf in modelRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    if (IsOurs(mf.transform))
                        continue;
                    meshes++;
                    var vs = mf.sharedMesh.vertices;
                    var tr = mf.transform;
                    int st = Mathf.Max(1, vs.Length / 40);
                    for (int i = 0; i < vs.Length; i += st)
                        model.Add(tr.TransformPoint(vs[i]));
                    if (meshes >= maxModelMeshes)
                        break;
                }
            }

            if (model.Count < 400)
            {
                ModLog.Info("[ALIGN] model points too few: " + model.Count);
                return 0f;
            }

            var pts = new List<Vector3>();
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var vs = mf.sharedMesh.vertices;
                var tr = mf.transform;
                int st = Mathf.Max(1, vs.Length / 300);
                for (int i = 0; i < vs.Length; i += st)
                {
                    if (pts.Count >= 1200)
                        break;
                    pts.Add(tr.TransformPoint(vs[i]));
                }
            }

            if (pts.Count < 100)
            {
                ModLog.Info("[ALIGN] holder points too few: " + pts.Count);
                return 0f;
            }

            var hash = new SkinAlignHash(model);
            Vector3 centre = holder.position;
            float best = 0f;
            double bestScore = double.MaxValue;
            foreach (var a in new[]
            {
                0f,
                90f,
                180f,
                270f
            }

            )
            {
                double s = Score(hash, centre, pts, a);
                if (s < bestScore)
                {
                    bestScore = s;
                    best = a;
                }
            }

            for (float a = best - 20f; a <= best + 20f; a += 5f)
            {
                double s = Score(hash, centre, pts, a);
                if (s < bestScore)
                {
                    bestScore = s;
                    best = a;
                }
            }

            ModLog.Info("[ALIGN] " + holder.name + " yaw=" + best.ToString("F0") + " residual=" + bestScore.ToString("F3") + " m");
            return best;
        }

        static double Score(SkinAlignHash hash, Vector3 centre, List<Vector3> pts, float deg)
        {
            var q = Quaternion.AngleAxis(deg, Vector3.up);
            double sum = 0;
            int n = 0;
            foreach (var p in pts)
            {
                sum += hash.Nearest(centre + q * (p - centre));
                if (++n >= 500)
                    break;
            }

            return sum / Mathf.Max(1, n);
        }

        static bool IsOurs(Transform t)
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

        sealed class SkinAlignHash
        {
            readonly Dictionary<long, List<Vector3>> cells = new Dictionary<long, List<Vector3>>();
            readonly float size = 0.4f;
            public SkinAlignHash(List<Vector3> pts)
            {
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

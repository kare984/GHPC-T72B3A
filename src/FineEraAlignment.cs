using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    // Recover the model-space pose from corresponding embedded shell centres.
    // Do not assume the vehicle root or the composite-armour frame is the hull-model origin.
    internal static class FineEraAlignment
    {
        internal static bool FitRobust(List<Vector3> source, List<Vector3> target, out Vector3 position, out Quaternion rotation, out float scale, out float error, out int inliers)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            scale = 1;
            error = float.PositiveInfinity;
            inliers = 0;
            if (source.Count < 6 || source.Count != target.Count)
                return false;
            var random = new System.Random(723);
            var best = new List<int>();
            for (int trial = 0; trial < 384; trial++)
            {
                int a = random.Next(source.Count), b = random.Next(source.Count), c = random.Next(source.Count);
                if (a == b || a == c || b == c)
                    continue;
                Vector3 p;
                Quaternion r;
                float s, e;
                if (!Fit(new List<Vector3> { source[a], source[b], source[c] }, new List<Vector3> { target[a], target[b], target[c] }, out p, out r, out s, out e))
                    continue;
                var agreeing = new List<int>();
                for (int i = 0; i < source.Count; i++)
                    if (Vector3.Distance(p + r * (source[i] * s), target[i]) < .03f)
                        agreeing.Add(i);
                if (agreeing.Count > best.Count)
                    best = agreeing;
            }

            inliers = best.Count;
            if (inliers < 6 || inliers * 2 < source.Count)
                return false;
            var src = new List<Vector3>();
            var dst = new List<Vector3>();
            foreach (int i in best)
            {
                src.Add(source[i]);
                dst.Add(target[i]);
            }

            return Fit(src, dst, out position, out rotation, out scale, out error);
        }

        internal static bool Fit(List<Vector3> source, List<Vector3> target, out Vector3 position, out Quaternion rotation, out float scale, out float error)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            scale = 1;
            error = float.PositiveInfinity;
            if (source.Count < 3 || source.Count != target.Count)
                return false;
            int a = 0, b = 1, c = -1;
            float longest = 0, area = 0;
            for (int i = 0; i < source.Count; i++)
                for (int j = i + 1; j < source.Count; j++)
                {
                    float d = (source[j] - source[i]).sqrMagnitude;
                    if (d > longest)
                    {
                        longest = d;
                        a = i;
                        b = j;
                    }
                }

            var ab = source[b] - source[a];
            for (int i = 0; i < source.Count; i++)
            {
                float d = Vector3.Cross(ab, source[i] - source[a]).sqrMagnitude;
                if (d > area)
                {
                    area = d;
                    c = i;
                }
            }

            if (c < 0 || area < 1e-8f)
                return false;
            var targetAb = target[b] - target[a];
            var srcZ = Vector3.Cross(ab, source[c] - source[a]).normalized;
            var dstZ = Vector3.Cross(targetAb, target[c] - target[a]).normalized;
            if (dstZ.sqrMagnitude < .5f)
                return false;
            rotation = Quaternion.LookRotation(dstZ, Vector3.Cross(dstZ, targetAb).normalized) * Quaternion.Inverse(Quaternion.LookRotation(srcZ, Vector3.Cross(srcZ, ab).normalized));
            scale = targetAb.magnitude / ab.magnitude;
            Vector3 srcMean = Vector3.zero, dstMean = Vector3.zero;
            for (int i = 0; i < source.Count; i++)
            {
                srcMean += source[i];
                dstMean += target[i];
            }

            position = dstMean / source.Count - rotation * (srcMean / source.Count * scale);
            error = 0;
            for (int i = 0; i < source.Count; i++)
                error = Mathf.Max(error, Vector3.Distance(position + rotation * (source[i] * scale), target[i]));
            return scale > .8f && scale < 1.2f && error < .05f;
        }
    }
}

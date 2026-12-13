using UnityEngine;

namespace B3AMod
{
    /// <summary>World-space union of every MeshFilter mesh under a transform. Renderer.bounds cannot be used:
    /// HideStock disables the stock renderers and a disabled renderer reports a zero-size bounds.</summary>
    internal static class MeshBounds
    {
        internal static Bounds World(Transform root)
        {
            bool has = false;
            Bounds acc = new Bounds();
            if (root == null)
                return acc;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                // skip scene geometry: only vehicle meshes belong here
                string nm = mf.gameObject.name.ToLowerInvariant();
                if (nm.Contains("terrain") || nm.Contains("tr0") || nm.Contains("road"))
                    continue;
                if (mf.sharedMesh.bounds.size.sqrMagnitude > 100000f)
                    continue; // 300 m+ meshes are terrain
                var mb = mf.sharedMesh.bounds;
                var t = mf.transform;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z);
                    var w = t.TransformPoint(c);
                    if (!has)
                    {
                        acc = new Bounds(w, Vector3.zero);
                        has = true;
                    }
                    else
                        acc.Encapsulate(w);
                }
            }

            return acc;
        }
    }
}

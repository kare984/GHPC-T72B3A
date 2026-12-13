using UnityEngine;

namespace B3AMod
{
    internal class SnapToModel : MonoBehaviour
    {
        public Transform vic;
        public Transform holder;
        public Transform modelRoot; // the vehicle subtree that contains the model's ex_era blocks
        bool done;
        float next;
        void LateUpdate()
        {
            if (done || vic == null || holder == null || Time.time < next)
                return;
            next = Time.time + 1f;
            Bounds mine;
            if (!TryBounds(holder, out mine))
                return;
            Bounds theirs;
            if (!TryBounds(modelRoot, out theirs))
                return;
            Vector3 delta = theirs.center - mine.center;
            if (delta.magnitude < 0.02f)
            {
                done = true;
                ModLog.Info("[SNAP] group already aligned");
                return;
            }

            Transform parent = holder.parent;
            float ps = parent != null ? Mathf.Max(Mathf.Abs(parent.lossyScale.x), 1e-6f) : 1f;
            Vector3 local = Quaternion.Inverse(parent != null ? parent.rotation : Quaternion.identity) * delta;
            holder.position += delta;
            done = true;
            ModLog.Info("[SNAP] group moved " + delta.ToString("F2") + " (ours " + mine.center.ToString("F2") + " vs model " + theirs.center.ToString("F2") + ")");
        }

        static bool TryBounds(Transform root, out Bounds b)
        {
            b = default(Bounds);
            if (root == null)
                return false;
            bool first = true;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                if (!mf.gameObject.name.ToLowerInvariant().Contains("ex_era"))
                    continue;
                if (mf.gameObject.name.ToLowerInvariant().Contains("xray"))
                    continue;
                var bb = mf.sharedMesh.bounds;
                Vector3 w = mf.transform.TransformPoint(bb.center);
                if (first)
                {
                    b = new Bounds(w, Vector3.zero);
                    first = false;
                }
                else
                    b.Encapsulate(w);
            }

            return !first;
        }
    }
}

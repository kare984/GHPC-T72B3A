using System.Collections.Generic;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class AutoFit
    {
        class Entry
        {
            public Transform holder;
            public Vector3 want; // model (hull) space, metres
            public bool done;
        }

        static readonly List<Entry> list = new List<Entry>();
        static float next;
        internal static void Register(Transform holder, Vector3 wantCentre)
        {
            if (holder == null)
                return;
            list.Add(new Entry { holder = holder, want = wantCentre });
            ModLog.Info("[FIT] registered " + holder.name + " want=" + wantCentre.ToString("F2"));
        }

        internal static void Tick(Vehicle vic)
        {
            if (vic == null || list.Count == 0 || Time.time < next)
                return;
            next = Time.time + 2f;
            foreach (var e in list)
            {
                if (e.done || e.holder == null)
                    continue;
                var rs = e.holder.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0)
                    continue;
                bool first = true;
                Bounds b = default(Bounds);
                foreach (var r in rs)
                {
                    if (r == null)
                        continue;
                    if (first)
                    {
                        b = r.bounds;
                        first = false;
                    }
                    else
                        b.Encapsulate(r.bounds);
                }

                if (first)
                    continue;
                Vector3 cur = vic.transform.InverseTransformPoint(b.center);
                Vector3 delta = e.want - cur;
                if (delta.magnitude < 0.02f)
                {
                    e.done = true;
                    ModLog.Info("[FIT] " + e.holder.name + " already at " + cur.ToString("F2"));
                    continue;
                }

                // convert metres to the holder's parent-local units
                Transform parent = e.holder.parent;
                float ps = parent != null ? Mathf.Max(Mathf.Abs(parent.lossyScale.x), 1e-6f) : 1f;
                Vector3 local = Quaternion.Inverse(parent != null ? parent.rotation : Quaternion.identity) * (vic.transform.rotation * delta);
                e.holder.localPosition += local / ps;
                e.done = true;
                ModLog.Info("[FIT] " + e.holder.name + " moved " + delta.ToString("F2") + " (from " + cur.ToString("F2") + ")");
            }
        }
    }
}

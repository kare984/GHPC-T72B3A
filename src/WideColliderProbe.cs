using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Measures every collider under the vehicle, not just ours, and flags anything that reaches past the
    /// hull envelope. A stock plate sized for the old, longer hull can stick out of our model and stop rounds in
    /// mid-air beside the tank.</summary>
    internal static class WideColliderProbe
    {
        static bool done;
        internal static void Run(Vehicle vic)
        {
            if (done || vic == null)
                return;
            done = true;
            // hull envelope from the vehicle's own renderer-free bounds is unreliable, so use fixed limits that
            // match our model: 2.4 m wide, 7.0 m long, 2.6 m tall, centred on the vehicle transform.
            Vector3 c = vic.transform.position;
            const float halfW = 1.45f, halfL = 3.65f, maxY = 3.0f;
            int total = 0, flagged = 0;
            foreach (var col in vic.GetComponentsInChildren<Collider>(true))
            {
                if (col == null)
                    continue;
                total++;
                var b = col.bounds;
                float dx = Mathf.Abs(b.center.x - c.x) - halfW;
                float dz = Mathf.Abs(b.center.z - c.z) - halfL;
                float dy = b.center.y - c.y;
                if (dx < 0.35f && dz < 0.6f && dy < maxY)
                    continue;
                flagged++;
                ModLog.Info("[WIDE2] " + col.gameObject.name + " " + col.GetType().Name + " layer=" + col.gameObject.layer + " en=" + col.enabled + " center=" + Fmt(b.center) + " size=" + Fmt(b.size) + " beyondX=" + dx.ToString("F2") + " beyondZ=" + dz.ToString("F2"));
            }

            ModLog.Info("[WIDE2] total=" + total + " flagged=" + flagged);
        }

        static string Fmt(Vector3 v) => v.x.ToString("F2") + "/" + v.y.ToString("F2") + "/" + v.z.ToString("F2");
    }
}

using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Places a game optic on one of our bones and pushes it clear of our own geometry.
    ///
    /// The modeller's window parts do not survive the export as named nodes, so the clearance is measured instead of
    /// guessed: every renderer of our vehicle whose bounds contain the anchor is tested with Bounds.IntersectRay
    /// along the line of sight, and the optic is moved past the furthest exit point. That is exactly the distance
    /// needed to stop the camera sitting inside the sight housing.
    /// </summary>
    public class SightRelocate : MonoBehaviour
    {
        public Transform optic;
        public Transform target;
        public Vector3 offset;
        public float forwardPush;
        public Transform vehicleRoot;
        public Vector3 worldOffset; // live tuning offset applied on top of the anchor
        private float nextScan;
        private bool logged;
        private void LateUpdate()
        {
            if (optic == null || target == null)
                return;
            if (vehicleRoot != null && Time.time > nextScan)
            {
                nextScan = Time.time + 1f;
                float needed = MeasurePush();
                if (needed > forwardPush + 0.001f)
                {
                    forwardPush = needed;
                    if (!logged)
                    {
                        logged = true;
                        ModLog.Info("[Sight] auto push=" + forwardPush.ToString("0.000") + "m");
                    }
                }
            }

            optic.position = target.position + offset + target.forward * forwardPush + worldOffset;
        }

        /// <summary>Distance along the sight line to leave every mesh that currently contains the anchor.</summary>
        private float MeasurePush()
        {
            Vector3 origin = target.position + offset;
            Vector3 dir = target.forward;
            float best = 0f;
            int hits = 0;
            foreach (var r in vehicleRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                var b = r.bounds;
                if (!b.Contains(origin))
                    continue;
                float dist;
                if (!b.IntersectRay(new Ray(origin, dir), out dist))
                    continue;
                hits++;
                if (dist > best)
                    best = dist;
            }

            if (hits == 0)
                return forwardPush;
            return best + 0.03f;
        }
    }
}

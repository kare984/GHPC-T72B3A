using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Seats the model on the vehicle root: XZ centred, floor at the vehicle origin height.</summary>
    public class AlignSelf : MonoBehaviour
    {
        public Transform vehicle;
        private float t;
        private bool done;
        private void Update()
        {
            if (done)
                return;
            t += Time.deltaTime;
            if (t < 1.5f)
                return;
            done = true;
            if (vehicle == null)
                return;
            // seat on the wheels, not on the hull: the wheels are what must touch the ground
            Bounds b = new Bounds();
            bool has = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                // whole model: the authored ground plane is the model's own lowest point
                if (!has)
                {
                    b = r.bounds;
                    has = true;
                }
                else
                    b.Encapsulate(r.bounds);
            }

            if (!has)
                return;
            // long downward probe: the vehicle root sits well above the ground and a short ray misses
            float groundY = float.NaN;
            RaycastHit[] hits = Physics.RaycastAll(vehicle.position + Vector3.up * 8f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider == null)
                    continue;
                if (h.collider.transform.IsChildOf(vehicle))
                    continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    groundY = h.point.y;
                }
            }

            if (float.IsNaN(groundY))
                groundY = vehicle.position.y;
            Vector3 shift = new Vector3(vehicle.position.x - b.center.x, groundY + 0.02f - b.min.y, vehicle.position.z - b.center.z);
            transform.position += shift;
            ModLog.Trace("[AlignSelf] shift=" + shift.ToString("0.00") + " size=" + b.size.ToString("0.00"));
        }
    }
}

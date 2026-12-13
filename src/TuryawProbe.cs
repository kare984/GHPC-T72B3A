using UnityEngine;

namespace B3AMod
{
    internal class TuryawProbe : MonoBehaviour
    {
        public Transform ring; // what we parent to (TurretPivot.Find)
        public Transform visual; // what the player sees (the swap turret we found for vsModel)
        float next = 0f;
        static float Yaw(Transform t)
        {
            if (t == null)
                return float.NaN;
            Vector3 f = t.forward;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (ring == null && visual == null)
                return;
            float now = Time.time;
            if (now < next)
                return;
            next = now + 1f;
            float ry = Yaw(ring), vy = Yaw(visual);
            float d = float.IsNaN(ry) || float.IsNaN(vy) ? float.NaN : Mathf.DeltaAngle(ry, vy);
            ModLog.Info("[TURYAW] ring=" + (ring == null ? "?" : ring.name) + " ringYaw=" + (float.IsNaN(ry) ? "?" : ry.ToString("F1")) + " visual=" + (visual == null ? "?" : visual.name) + " visualYaw=" + (float.IsNaN(vy) ? "?" : vy.ToString("F1")) + " delta=" + (float.IsNaN(d) ? "?" : d.ToString("F1")));
        }
    }
}

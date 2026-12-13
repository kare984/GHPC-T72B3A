using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    /// <summary>B3A 501: [TURFILL] only printed at install time, so there was no sample after the turret moved - and a
    /// single sample cannot show drift. This logs every fill piece in the TURRET RING frame once a second, with the ring
    /// yaw alongside, so two yaw groups can be compared for the same slot (the only hard test of "does it follow").
    ///
    /// Kept deliberately dumb: it only reads transforms, never writes them.</summary>
    internal class EraFillProbe : MonoBehaviour
    {
        public Transform ring;
        public readonly List<Transform> pieces = new List<Transform>();
        float next = 0f;
        void Update()
        {
            if (!ModLog.Verbose || ring == null || pieces.Count == 0)
                return;
            float now = Time.time;
            if (now < next)
                return;
            next = now + 1f;
            float yaw = ring.eulerAngles.y;
            int n = 0;
            foreach (var t in pieces)
            {
                if (t == null)
                    continue;
                Vector3 p = ring.InverseTransformPoint(t.position);
                ModLog.Info("[TURFILL] " + t.name + " ringLocal=" + p.x.ToString("F3") + "," + p.y.ToString("F3") + "," + p.z.ToString("F3") + " yaw=" + yaw.ToString("F1"));
                n++;
            }

            ModLog.Info("[TURFILL] tick pieces=" + n + " yaw=" + yaw.ToString("F1"));
        }
    }
}

using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class TurretYawDiag
    {
        static bool started;
        static float next;
        internal static void Tick(Vehicle vic)
        {
            if (vic == null)
                return;
            if (!started)
            {
                started = true;
                next = Time.time + 2f;
                return;
            }

            if (Time.time < next)
                return;
            next = Time.time + 1f;
            Transform swap = null, bone = null, pivot = null, gameT = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (swap == null && n.Contains("b3a turret") && n.Contains("swap"))
                    swap = t;
                if (bone == null && n == "bone_turret")
                    bone = t;
                if (pivot == null && t.name == "TurretPivotNode")
                    pivot = t;
            }

            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Name != "TurretYaw")
                    continue;
                var f = mb.GetType().GetField("gameTurret", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                gameT = f != null ? f.GetValue(mb) as Transform : null;
                if (pivot == null)
                {
                    var pf = mb.GetType().GetField("pivot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    pivot = pf != null ? pf.GetValue(mb) as Transform : null;
                }

                break;
            }

            ModLog.Trace("[YAWDIAG] swap=" + Y(swap) + " bone=" + Y(bone) + " pivot=" + Y(pivot) + " gameT=" + Y(gameT));
        }

        static string Y(Transform t) => t == null ? "null" : t.eulerAngles.y.ToString("0.0");
    }
}

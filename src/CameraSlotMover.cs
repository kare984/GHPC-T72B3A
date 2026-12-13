using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Option C: relocate the game's gunner CAMERA SLOT (the optic itself is never touched, so the reticle,
    /// stabilisation and ranging chain keep working).
    ///
    /// The position is recomputed from the hull every frame instead of being parented under the turret: the turret
    /// carries a 100x scale, and parenting through it both blew the marker cube up to metres and threw the anchor
    /// far away from the vehicle. The offset follows the turret yaw, so the sight still rides the turret.
    /// </summary>
    public class CameraSlotMove : MonoBehaviour
    {
        public Transform slot;
        public Transform hull;
        public Transform turret;
        public Vector3 localPoint; // prefab-local window position (metres)
        public Vector3 tuned; // baked fwd / right / up offset from the in-game tuning
        public Vector3 worldOffset; // live numpad tuning
        public Vector3 baked2; // second tuning pass, hull axes (fwd / right / up), baked in
        public Transform marker;
        private void LateUpdate()
        {
            if (slot == null || hull == null)
                return;
            Vector3 p = Compute() + worldOffset;
            slot.position = p;
            if (marker != null)
                marker.position = p;
        }

        public Vector3 Compute()
        {
            Vector3 p = hull.position + hull.rotation * localPoint + hull.forward * tuned.x + hull.right * tuned.y + hull.up * tuned.z;
            if (turret != null)
            {
                Vector3 center = hull.position + hull.rotation * new Vector3(localPoint.x, 0f, localPoint.z);
                Vector3 dir = p - center;
                float yaw = Mathf.DeltaAngle(0f, turret.eulerAngles.y - hull.eulerAngles.y);
                dir = Quaternion.AngleAxis(yaw, hull.up) * dir;
                p = center + dir;
            }

            return p;
        }
    }

    internal static class CameraSlotMover
    {
        private static readonly System.Collections.Generic.HashSet<int> done = new System.Collections.Generic.HashSet<int>();
        private static readonly Vector3 LocalPoint = new Vector3(-0.7646f, 2.1334f, 0.2170f);
        private static readonly Vector3 Tuned = new Vector3(2.489f, 0.884f, -0.319f);
        internal static void Run(Vehicle vic)
        {
            if (vic == null || !done.Add(vic.GetInstanceID()))
                return;
            Transform hull = null, turret = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (hull == null && n.Contains("b3a hull") && n.Contains("swap"))
                    hull = t;
                if (turret == null && n.Contains("turret") && n.Contains("swap"))
                    turret = t;
            }

            if (hull == null)
            {
                ModLog.Info("[CamSlot] hull root not found");
                return;
            }

            Transform slot = null;
            foreach (var c in vic.GetComponentsInChildren<Transform>(true))
            {
                if (c == null)
                    continue;
                string n = c.name.ToLowerInvariant();
                if (n.Contains("periscope") && n.Contains("camera"))
                {
                    slot = c;
                    break;
                }
            }

            if (slot == null)
            {
                ModLog.Info("[CamSlot] periscope camera slot not found");
                return;
            }

            var host = new GameObject("B3A_CamSlot");
            Object.DontDestroyOnLoad(host);
            var mv = host.AddComponent<CameraSlotMove>();
            mv.slot = slot;
            mv.hull = hull;
            mv.turret = turret;
            mv.localPoint = LocalPoint;
            mv.tuned = Tuned;
            // second pass, measured in game: fwd -2.480, right -0.715, up +0.258
            mv.baked2 = new Vector3(-2.480f, -0.715f, 0.258f);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "CAM_MARK";
            Object.Destroy(cube.GetComponent<Collider>());
            cube.transform.SetParent(host.transform, false);
            cube.transform.localScale = Vector3.one * 0.02f; // 2 cm, host scale is 1
            var sh = Shader.Find("Unlit/Color");
            var mat = new Material(sh != null ? sh : Shader.Find("Standard"));
            mat.color = Color.red;
            cube.GetComponent<Renderer>().material = mat;
            mv.marker = cube.transform;
            var labelHost = new GameObject("B3A_CamLabel");
            Object.DontDestroyOnLoad(labelHost);
            var lbl = labelHost.AddComponent<CamLabel>();
            lbl.point = cube.transform;
            var tuner = host.AddComponent<CamTuner>();
            tuner.mover = mv;
            tuner.axis = hull;
            ModLog.Info("[CamSlot] slot=" + slot.name + " start=" + slot.position.ToString("0.00") + " target=" + mv.Compute().ToString("0.00"));
        }
    }
}

using UnityEngine;

namespace B3AMod
{
    public class TurretPlacementPin : MonoBehaviour
    {
        public Transform hull;
        public Transform turret;
        public Vector3 hullOffset; // metres, hull frame: x = right, y = up, z = forward
        void LateUpdate()
        {
            if (hull == null || turret == null)
                return;
            transform.position = turret.position + hull.rotation * hullOffset;
        }
    }
}

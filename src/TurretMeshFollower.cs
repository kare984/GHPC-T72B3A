using UnityEngine;

namespace B3AMod
{
    /// <summary>Rigidly follows the turret around its own pivot, including the ring tilt. A yaw-only follower drifts off the
    /// hull silhouette once the turret turns to the side or rear, because the model's ring is not horizontal.</summary>
    internal class TurretMeshFollower : MonoBehaviour
    {
        public Transform vic;
        public Transform hullNode;
        public Transform turretNode;
        public Vector3 baseEuler = new Vector3(0f, 90f, 0f);
        public Vector3 localOffset;
        public Transform pivot; // adds only the rotation change of the real turret bone
        Vector3 restPivot;
        Quaternion restRot;
        bool captured;
        void LateUpdate()
        {
            if (vic == null || hullNode == null || turretNode == null)
                return;
            if (!captured)
            {
                restPivot = (pivot != null ? pivot : turretNode).position;
                restRot = (pivot != null ? pivot : turretNode).rotation;
                captured = true;
            }

            Transform spin = pivot != null ? pivot : turretNode;
            Quaternion delta = spin.rotation * Quaternion.Inverse(restRot);
            // rotate the holder about the turret pivot, not about the hull origin: that keeps the pieces on the ring plane
            Vector3 hullAtBind = hullNode.position;
            Vector3 rotated = restPivot + delta * (hullAtBind - restPivot);
            transform.position = rotated + delta * localOffset;
            transform.rotation = delta * (vic.rotation * Quaternion.Euler(baseEuler));
        }
    }
}

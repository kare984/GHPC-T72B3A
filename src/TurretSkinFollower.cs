using UnityEngine;

namespace B3AMod
{
    /// <summary>Follows the turret's yaw relative to the vehicle. The yaw source is the game's SlewableTurret object when it
    /// can be found, otherwise the model's turret swap node - both are expressed as a rotation relative to the vehicle, so
    /// the holder never falls back to its spawn pose (which looked like the plate turning to the left on its own).</summary>
    internal class TurretSkinFollower : MonoBehaviour
    {
        public Transform vic;
        public Transform hullNode;
        public Transform turretNode; // fallback yaw source
        public Vector3 baseEuler = new Vector3(0f, 90f, 0f);
        public Vector3 localOffset;
        public float verticalTrim;
        Transform pivot;
        Quaternion restRot = Quaternion.identity;
        bool restCaptured;
        void LateUpdate()
        {
            if (vic == null || hullNode == null)
                return;
            if (pivot == null)
                pivot = FindPivot();
            if (!restCaptured && pivot != null)
            {
                restRot = pivot.rotation;
                restCaptured = true;
            }

            Transform source = pivot != null ? pivot : turretNode;
            float yaw = 0f;
            if (source != null)
            {
                Quaternion rel = source.rotation * Quaternion.Inverse(vic.rotation);
                yaw = Mathf.DeltaAngle(0f, rel.eulerAngles.y);
            }

            // follow the FULL rotation delta of the turret, not just yaw: the ring is tilted, so a yaw-only follower
            // drifts away from the hull silhouette as the turret turns to the sides and rear
            Quaternion delta = Quaternion.identity;
            if (pivot != null && restCaptured)
                delta = pivot.rotation * Quaternion.Inverse(restRot);
            else if (turretNode != null)
            {
                if (!restCaptured)
                {
                    restRot = turretNode.rotation;
                    restCaptured = true;
                }

                delta = turretNode.rotation * Quaternion.Inverse(restRot);
            }

            Quaternion baseRot = vic.rotation * Quaternion.Euler(baseEuler);
            transform.rotation = delta * baseRot;
            transform.position = hullNode.position + hullNode.rotation * localOffset + Vector3.up * verticalTrim;
        }

        Transform FindPivot()
        {
            if (vic == null)
                return null;
            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                if (mb.GetType().Name != "SlewableTurret")
                    continue;
                var f = mb.GetType().GetField("Turret", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                var go = f != null ? f.GetValue(mb) as GameObject : null;
                if (go != null)
                    return go.transform;
            }

            return null;
        }
    }
}

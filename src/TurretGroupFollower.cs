using UnityEngine;

namespace B3AMod
{
    /// <summary>Follows the turret rotation for a group whose vertices are authored in hull/model space.
    ///
    /// Rotating such a group about its own origin makes the plates swing around the hull instead of the turret ring,
    /// which is why the composite set drifted off the turret once it turned. This rotates the group about the turret's
    /// actual centre: the hull position is carried around that centre by the same rotation delta.</summary>
    public class TurretGroupFollower : MonoBehaviour
    {
        public Transform hull; // model origin (position source)
        public Transform turret; // the transform that actually rotates
        public Vector3 eulerOffset;
        Vector3 restHullPos;
        Vector3 restTurretPos;
        Quaternion restTurretRot;
        bool captured;
        void LateUpdate()
        {
            if (hull == null || turret == null)
                return;
            if (!captured)
            {
                restHullPos = hull.position;
                restTurretPos = turret.position;
                restTurretRot = turret.rotation;
                captured = true;
            }

            Quaternion delta = turret.rotation * Quaternion.Inverse(restTurretRot);
            // carry the model origin around the turret centre, then apply the rotation to the group
            transform.position = turret.position + delta * (hull.position - restTurretPos);
            transform.rotation = delta * (hull.rotation * Quaternion.Euler(eulerOffset));
        }
    }
}

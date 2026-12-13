using UnityEngine;

namespace B3AMod
{
    internal class EraPivotFollow : MonoBehaviour
    {
        public Transform pivot; // turret node
        public Transform hull; // model root (for the rest pose)
        Quaternion restRot;
        Vector3 restPivotPos;
        Vector3 restPos;
        bool captured;
        void LateUpdate()
        {
            if (pivot == null || hull == null)
                return;
            if (!captured)
            {
                restRot = pivot.rotation;
                restPivotPos = pivot.position;
                restPos = transform.position;
                captured = true;
                return;
            }

            Quaternion delta = pivot.rotation * Quaternion.Inverse(restRot);
            transform.rotation = delta * transform.rotation;
            transform.position = restPivotPos + delta * (restPos - restPivotPos);
            // keep the captured pose for the next frame so the delta is applied incrementally
            restRot = pivot.rotation;
            restPivotPos = pivot.position;
            restPos = transform.position;
        }
    }
}

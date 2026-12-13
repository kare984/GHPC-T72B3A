using UnityEngine;

namespace B3AMod
{
    internal class SkinWorldOffset : MonoBehaviour
    {
        public Vector3 baseLocal; // the centred local position (units)
        public float forwardMetres; // push along the vehicle's forward axis
        public Transform vehicle; // used for the forward direction
        public float unitsPerMetre = 40f;
        void LateUpdate()
        {
            var p = transform.parent;
            if (p == null)
                return;
            Vector3 fwd = vehicle != null ? vehicle.forward : p.forward;
            Vector3 localPush = Quaternion.Inverse(p.rotation) * (fwd * (forwardMetres * unitsPerMetre));
            transform.localPosition = baseLocal + localPush;
        }
    }
}

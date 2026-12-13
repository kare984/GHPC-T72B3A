using UnityEngine;

namespace B3AMod
{
    internal class EraTurretFollow : MonoBehaviour
    {
        public Transform turret;
        public Vector3 eulerOffset = new Vector3(0f, 90f, 0f);
        void LateUpdate()
        {
            if (turret == null)
                return;
            transform.rotation = turret.rotation * Quaternion.Euler(eulerOffset);
        }
    }
}

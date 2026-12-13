using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(100)]
    internal sealed class FineEraPose : MonoBehaviour
    {
        internal Transform Anchor;
        internal Vector3 PositionOffset;
        internal Quaternion RotationOffset = Quaternion.identity;
        internal void Capture(Transform frame)
        {
            PositionOffset = Quaternion.Inverse(frame.rotation) * (transform.position - frame.position);
            RotationOffset = Quaternion.Inverse(frame.rotation) * transform.rotation;
            Anchor = frame;
        }

        internal void Apply()
        {
            if (Anchor == null)
                return;
            transform.position = Anchor.position + Anchor.rotation * PositionOffset;
            transform.rotation = Anchor.rotation * RotationOffset;
        }

        void LateUpdate()
        {
            Apply();
        }
    }
}

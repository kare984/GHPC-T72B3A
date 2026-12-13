using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(250)]
    internal sealed class HullCompositeFrameLock : MonoBehaviour
    {
        internal Transform Frame;
        internal void Apply()
        {
            if (Frame == null)
                return;
            transform.position = Frame.position;
            transform.rotation = Frame.rotation;
        }

        void LateUpdate()
        {
            Apply();
        }
    }
}

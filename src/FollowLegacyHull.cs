using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Mirrors the placement of the legacy hull instance, which the old code path already seats
    /// correctly on the vehicle. Copying its world transform every frame guarantees identical
    /// position, orientation and movement without any bounds guessing.
    /// </summary>
    public class FollowLegacyHull : MonoBehaviour
    {
        public Transform vehicle;
        private Transform source;
        private bool logged;
        private void LateUpdate()
        {
            if (source == null && vehicle != null)
            {
                foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && t.name.StartsWith("B3A HULL"))
                    {
                        source = t;
                        break;
                    }
                }
            }

            if (source == null)
                return;
            transform.position = source.position;
            transform.rotation = source.rotation;
            if (!logged)
            {
                logged = true;
                MelonLogger.Msg("[FollowHull] mirroring " + source.name + " at " + source.position.ToString("0.00"));
            }
        }
    }
}

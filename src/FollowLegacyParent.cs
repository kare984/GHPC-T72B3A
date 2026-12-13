using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// The legacy hull is parented to the transform the game actually moves, while the rigged model is
    /// attached to the static visual node. This copies the legacy parent so the model rides along.
    /// </summary>
    public class FollowLegacyParent : MonoBehaviour
    {
        public Transform vehicle;
        private float t;
        private bool done;
        private void Update()
        {
            if (done)
                return;
            t += Time.deltaTime;
            if (t < 1.5f)
                return;
            if (vehicle == null)
            {
                done = true;
                return;
            }

            Transform legacy = null;
            foreach (var tr in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (tr != null && tr.name.StartsWith("B3A HULL"))
                {
                    legacy = tr;
                    break;
                }
            }

            if (legacy == null)
                return; // wait for it to appear
            done = true;
            Vector3 pos = transform.position;
            Quaternion rot = transform.rotation;
            transform.SetParent(legacy.parent, true);
            transform.position = pos;
            transform.rotation = rot;
            MelonLogger.Msg("[FollowParent] reparented to " + (transform.parent == null ? "scene" : transform.parent.name));
        }
    }
}

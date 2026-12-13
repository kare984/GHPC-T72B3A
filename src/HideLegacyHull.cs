using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Disables the legacy hull instance that the old code path still spawns next to the rigged model.
    /// It is identified by its own name, so the rigged model is never touched.
    /// </summary>
    public class HideLegacyHull : MonoBehaviour
    {
        public Transform vehicle;
        private float t;
        private int total;
        private void Update()
        {
            t += Time.deltaTime;
            if (t < 0.5f)
                return;
            t = 0f;
            if (vehicle == null)
                return;
            int hidden = 0;
            foreach (var r in vehicle.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                if (!UnderLegacy(r.transform))
                    continue;
                r.enabled = false;
                hidden++;
            }

            if (hidden > 0)
            {
                total += hidden;
                ModLog.Trace("[HideLegacy] hidden=" + hidden + " total=" + total);
            }
        }

        private bool UnderLegacy(Transform t)
        {
            while (t != null)
            {
                if (t.name.StartsWith("B3A HULL"))
                    return true;
                t = t.parent;
            }

            return false;
        }
    }
}

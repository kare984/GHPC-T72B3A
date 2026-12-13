using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Forces skinned parts to update off-screen and reports whether the model is actually drawn.
    /// A wrong bounds on a skinned mesh makes the whole model culled, which looks exactly like
    /// "the material is not applied".
    /// </summary>
    public class ModelVisibility : MonoBehaviour
    {
        private float t;
        private bool reported;
        private void Start()
        {
            int smr = 0;
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s == null)
                    continue;
                s.updateWhenOffscreen = true;
                smr++;
            }

            MelonLogger.Msg("[Vis] skinned meshes forced on-screen update: " + smr);
        }

        private void Update()
        {
            if (reported)
                return;
            t += Time.deltaTime;
            if (t < 2f)
                return;
            reported = true;
            int total = 0, visible = 0, culled = 0;
            Bounds b = new Bounds();
            bool has = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                total++;
                if (r.isVisible)
                    visible++;
                else
                    culled++;
                if (!has)
                {
                    b = r.bounds;
                    has = true;
                }
                else
                    b.Encapsulate(r.bounds);
            }

            MelonLogger.Msg("[Vis] renderers=" + total + " visible=" + visible + " culled=" + culled + " bounds=" + (has ? b.size.ToString("0.00") + " centre=" + b.center.ToString("0.00") : "none"));
            var cam = Camera.main;
            MelonLogger.Msg("[Vis] main camera=" + (cam == null ? "null" : cam.name));
            int logged = 0;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.name.ToLowerInvariant().Contains("xray"))
                    continue;
                MelonLogger.Msg("[Vis] " + r.name + " enabled=" + r.enabled + " active=" + r.gameObject.activeInHierarchy + " visible=" + r.isVisible + " layer=" + r.gameObject.layer);
                if (++logged >= 3)
                    break;
            }
        }
    }
}

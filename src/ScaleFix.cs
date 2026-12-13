using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// FBX import bakes a 100x scale into the armature node, which makes the whole model 20x too
    /// large and puts it outside the camera frustum (visible=0). This normalises the scale chain so
    /// the model ends up tank-sized again.
    /// </summary>
    public class ScaleFix : MonoBehaviour
    {
        private void Start()
        {
            int fixedCount = 0;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == transform)
                    continue;
                Vector3 s = t.localScale;
                float m = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
                if (m > 8f || (m > 0.001f && m < 0.2f))
                {
                    t.localScale = Vector3.one;
                    fixedCount++;
                    MelonLogger.Msg("[ScaleFix] " + t.name + " " + s.ToString("0.00") + " -> 1");
                }
            }

            Bounds b = new Bounds();
            bool has = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (!has)
                {
                    b = r.bounds;
                    has = true;
                }
                else
                    b.Encapsulate(r.bounds);
            }

            MelonLogger.Msg("[ScaleFix] fixed=" + fixedCount + " bounds=" + (has ? b.size.ToString("0.00") + " centre=" + b.center.ToString("0.00") : "none"));
        }
    }
}

using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Searches for a sight position that is actually clear of our own geometry.
    ///
    /// Moving the optic to a bone or a guessed part still ended up inside the turret. This tries a small grid of
    /// offsets around the anchor (up / forward / right, up to 1.5 m) and keeps the FIRST spot where
    /// (a) no renderer of our vehicle encloses it and (b) a forward ray meets nothing of ours for 3 m.
    /// The chosen offset is logged, so the real sight window position is known from data.
    /// </summary>
    public class SightClearScan : MonoBehaviour
    {
        public Transform optic;
        public Transform anchor;
        public Transform vehicleRoot;
        public int samples = 0;
        private float next;
        private bool done;
        private Vector3 bestOffset;
        private void Update()
        {
            if (done || optic == null || anchor == null || vehicleRoot == null)
                return;
            if (Time.time < next)
                return;
            next = Time.time + 0.5f;
            // first frame after spawn: geometry may still be settling, give it a moment
            if (++samples < 4)
                return;
            done = true;
            Vector3 up = Vector3.up;
            Vector3 fwd = anchor.forward;
            Vector3 right = anchor.right;
            for (float f = 0f; f <= 1.2f; f += 0.1f)
            {
                for (float u = 0f; u <= 0.8f; u += 0.1f)
                {
                    for (float r = -0.4f; r <= 0.4f; r += 0.2f)
                    {
                        Vector3 p = anchor.position + fwd * f + up * u + right * r;
                        if (!Clear(p, fwd))
                            continue;
                        bestOffset = fwd * f + up * u + right * r;
                        optic.position = p;
                        ModLog.Info("[Sight] clear spot fwd=" + f.ToString("0.0") + " up=" + u.ToString("0.0") + " right=" + r.ToString("0.0") + " -> " + p.ToString("0.00"));
                        return;
                    }
                }
            }

            ModLog.Info("[Sight] no clear spot found within 1.2 m");
        }

        private bool Clear(Vector3 p, Vector3 fwd)
        {
            int ourHits = 0;
            foreach (var r in vehicleRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (r.bounds.Contains(p))
                    return false;
                if (ourHits > 60)
                    break;
                ourHits++;
            }

            var hits = Physics.RaycastAll(p, fwd, 3f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.collider == null)
                    continue;
                for (var q = h.collider.transform; q != null; q = q.parent)
                    if (q.name.ToLowerInvariant().Contains("b3a hull"))
                        return false;
            }

            return true;
        }
    }
}

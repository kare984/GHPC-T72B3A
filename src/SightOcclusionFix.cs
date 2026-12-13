using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Fixes the blocked gunner view WITHOUT moving any anchor.
    ///
    /// Both game anchors must stay where they are (moving UsableOptic.Transform kills the reticle, and
    /// CameraSlot.transform is rewritten every frame by the stabiliser). So instead the geometry that sits in front of
    /// the optic is hidden while the sight is being used, and restored afterwards: the optic, reticle, ranging and
    /// aiming chain all stay exactly as the game had them, and the model is untouched on disk.
    /// </summary>
    public class SightOcclusionFix : MonoBehaviour
    {
        public Transform optic; // the game's gunner optic transform (never moved)
        public Transform vehicleRoot;
        public float probeLength = 1.2f;
        public float hideTime;
        private readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
        private float next;
        private bool active;
        private void Update()
        {
            if (optic == null || vehicleRoot == null)
                return;
            if (Time.time < next)
                return;
            next = Time.time + 0.25f;
            // "in the sight" is detected from the optic simply being the camera's parent chain
            bool nowActive = IsCameraThrough(optic.position);
            if (nowActive == active && hidden.Count > 0)
                return;
            active = nowActive;
            if (active)
                HideBlockers();
            else
                Restore();
        }

        private bool IsCameraThrough(Vector3 opticPos)
        {
            var cam = Camera.main;
            if (cam == null)
                return false;
            return Vector3.Distance(cam.transform.position, opticPos) < 0.6f;
        }

        private void HideBlockers()
        {
            Restore();
            Vector3 dir = optic.forward;
            var hits = Physics.RaycastAll(optic.position, dir, probeLength, ~0, QueryTriggerInteraction.Ignore);
            int n = 0;
            foreach (var h in hits)
            {
                if (h.collider == null)
                    continue;
                var r = h.collider.GetComponent<Renderer>();
                if (r == null)
                    r = h.collider.GetComponentInParent<Renderer>();
                if (r == null)
                    continue;
                if (!IsOurs(r.transform))
                    continue;
                if (hidden.Contains(r))
                    continue;
                r.enabled = false;
                hidden.Add(r);
                n++;
                if (n > 8)
                    break;
            }

            if (n > 0)
                ModLog.Info("[SightFix] hid " + n + " blocker(s) for the sight view");
        }

        private void Restore()
        {
            for (int i = 0; i < hidden.Count; i++)
                if (hidden[i] != null)
                    hidden[i].enabled = true;
            hidden.Clear();
        }

        private bool IsOurs(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
            {
                string n = p.name.ToLowerInvariant();
                if (n.Contains("b3a hull") || n.Contains("b3a turret"))
                    return true;
            }

            return false;
        }

        private void OnDisable()
        {
            Restore();
        }

        private void OnDestroy()
        {
            Restore();
        }
    }
}

using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// The sight is blocked by the VANILLA T-72M1 interior, not by our exterior model.
    ///
    /// Only the exterior was swapped, so the original cockpit/interior geometry is still placed around the vanilla
    /// sight position - the gunner camera therefore looks through interior panels that belong to the old vehicle.
    /// While the sight is in use, interior renderers close to the optic are hidden (and restored immediately after),
    /// which is the same idea as ammo-hatch/interior culling the game itself does per crew position.
    /// </summary>
    public class SightInteriorFix : MonoBehaviour
    {
        public Transform optic;
        public float radius = 1.0f;
        public int maxHide = 40;
        private readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
        private float next;
        private bool active;
        private void Update()
        {
            if (optic == null)
                return;
            if (Time.time < next)
                return;
            next = Time.time + 0.2f;
            bool inSight = IsInSight();
            if (inSight == active)
                return;
            active = inSight;
            if (active)
                HideAround();
            else
                Restore();
        }

        private bool IsInSight()
        {
            var cam = Camera.main;
            if (cam == null)
                return false;
            return Vector3.Distance(cam.transform.position, optic.position) < 1.2f;
        }

        private void HideAround()
        {
            Restore();
            Vector3 p = optic.position;
            int n = 0;
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (r == null || !r.enabled)
                    continue;
                if (!r.gameObject.scene.IsValid())
                    continue;
                if (Vector3.Distance(r.bounds.ClosestPoint(p), p) > radius)
                    continue;
                // never hide our own model: that is the visible exterior
                if (IsOurs(r.transform))
                    continue;
                r.enabled = false;
                hidden.Add(r);
                if (++n >= maxHide)
                    break;
            }

            if (n > 0)
                ModLog.Info("[IntFix] hid " + n + " interior renderer(s) for the sight view");
        }

        private void Restore()
        {
            for (int i = 0; i < hidden.Count; i++)
                if (hidden[i] != null)
                    hidden[i].enabled = true;
            hidden.Clear();
        }

        private static bool IsOurs(Transform t)
        {
            if (t.GetComponentInParent<B3AInteriorVisibility>() != null)
                return true;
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

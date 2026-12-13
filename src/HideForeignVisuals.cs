using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Hides every renderer on the vehicle that is NOT part of the replacement model. Other mods
    /// (legacy fire control add-ons, extra optics, smoke launchers) attach their own visuals after the
    /// swap, so matching by name never catches them; owning the model subtree does.
    /// </summary>
    public class HideForeignVisuals : MonoBehaviour
    {
        public Transform vehicle;
        public Transform model;
        private float timer;
        private int hiddenTotal;
        private void Start()
        {
            Sweep();
        }

        private void Update()
        {
            timer += Time.deltaTime;
            if (timer < 0.5f)
                return;
            timer = 0f;
            Sweep();
        }

        private static bool UnderRigged(Transform t)
        {
            while (t != null)
            {
                if (t.name.StartsWith("B3A RIGGED"))
                    return true;
                t = t.parent;
            }

            return false;
        }

        private void Sweep()
        {
            if (vehicle == null || model == null)
                return;
            int hidden = 0;
            foreach (var r in vehicle.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;
                if (r.GetComponentInParent<B3AHullAccessoryVisual>() != null)
                    continue;
                if (r.transform.IsChildOf(model))
                    continue;
                if (UnderRigged(r.transform))
                    continue; // our rigged model is never a foreign visual
                r.enabled = false;
                hidden++;
            }

            if (hidden > 0)
            {
                hiddenTotal += hidden;
                MelonLogger.Msg("[HideForeign] hidden=" + hidden + " total=" + hiddenTotal);
            }
        }
    }
}

using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Makes the model's own composite-armour shells translucent so the interior stays visible.
    /// They are part of the vehicle mesh, not our added pieces, so GhostVisual has to be applied here.</summary>
    internal static class ModelArmourGhost
    {
        internal static void Run(Vehicle vic)
        {
            if (vic == null)
                return;
            int n = 0;
            foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string nm = r.gameObject.name.ToLowerInvariant();
                if (!(nm.Contains("composite_armor") || nm.Contains("nbc_liner")))
                    continue;
                // the visible armour and liner are model meshes, so the height trim has to move them here
                var lp = r.transform.localPosition;
                r.transform.localPosition = new Vector3(lp.x, lp.y - 0.06f, lp.z);
                GhostVisual.Apply(r.gameObject);
                n++;
            }

            ModLog.Info("[GHOST] model composite shells=" + n);
        }
    }
}

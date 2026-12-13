using UnityEngine;

namespace B3AMod
{
    /// <summary>Layer/tag helper for every armour holder we create ourselves.
    ///
    /// STATUS #28 (RaycastColliderGroup.cs:82) shows the group decides per collider GameObject whether a child belongs to
    /// it, so setting layer 8 on the holder alone leaves every piece on layer 0 - the colliders exist, read fine, and are
    /// never hit. Everything below the holder must be set, including nested children.</summary>
    internal static class ArmorLayers
    {
        internal const int ArmorLayer = 8;
        internal static void Apply(GameObject holder)
        {
            if (holder == null)
                return;
            int n = 0;
            foreach (var t in holder.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                t.gameObject.layer = ArmorLayer;
                if (t.GetComponent<Collider>() != null)
                {
                    t.gameObject.tag = "Penetrable";
                    if (t.gameObject.GetComponent<B3AArmourMarker>() == null)
                        t.gameObject.AddComponent<B3AArmourMarker>();
                }

                n++;
            }

            ModLog.Info("[LAYER] " + holder.name + " recursive=" + n);
        }
    }
}

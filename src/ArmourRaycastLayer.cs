using UnityEngine;

namespace B3AMod
{
    internal static class ArmourRaycastLayer
    {
        internal static bool IsPhysicalArmour(Renderer renderer)
        {
            return renderer != null && renderer.GetComponent<Collider>() != null && renderer.GetComponent<B3AArmourMarker>() != null;
        }

        internal static void Apply(Renderer renderer, int displayLayer)
        {
            if (renderer == null)
                return;
            renderer.gameObject.layer = IsPhysicalArmour(renderer) ? 8 : displayLayer;
        }
    }
}

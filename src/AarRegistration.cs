using GHPC;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Registers a renderer with the after-action (X-ray) view the way the vanilla armour does, so our pieces are
    /// always visible in the battle replay even when nothing hit them.
    /// </summary>
    internal static class AarRegistration
    {
        static Material cached;
        internal static void Attach(GameObject go)
        {
            if (go == null)
                return;
            var aar = go.GetComponent<AarVisual>();
            if (aar == null)
                aar = go.AddComponent<AarVisual>();
            aar.HideUntilAar = true;
            var mat = Material();
            if (mat != null)
            {
                aar.SwitchMaterials = true;
                aar.AarMaterial = mat;
            }

            try
            {
                aar.UpdateVisibility();
            }
            catch
            {
            }
        }

        static Material Material()
        {
            if (cached != null)
                return cached;
            foreach (var v in Resources.FindObjectsOfTypeAll<AarVisual>())
            {
                if (v == null)
                    continue;
                if (v.AarMaterial != null)
                {
                    cached = v.AarMaterial;
                    break;
                }
            }

            return cached;
        }
    }
}

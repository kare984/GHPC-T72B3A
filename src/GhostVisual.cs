using UnityEngine;

namespace B3AMod
{
    /// <summary>Translucent green overlay used to check armour region placement.</summary>
    internal static class GhostVisual
    {
        internal static bool Enabled = true; // translucent armour so the interior stays visible
        static Material mat;
        static Material Mat()
        {
            if (mat != null)
                return mat;
            var sh = Shader.Find("Legacy Shaders/Transparent/Diffuse");
            if (sh == null)
                sh = Shader.Find("Sprites/Default");
            if (sh == null)
                sh = Shader.Find("Standard");
            mat = new Material(sh);
            var col = new Color(0.95f, 0.90f, 0.15f, 0.45f); // translucent yellow: easier to read than green
            mat.color = col;
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", col);
            mat.SetInt("_Cull", 0);
            mat.renderQueue = 3000;
            return mat;
        }

        internal static void Apply(GameObject go)
        {
            if (!Enabled || go == null)
                return;
            // every renderer under the piece, not just the root one (the mesh usually sits on a child)
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                r.sharedMaterial = Mat();
                r.enabled = true;
            }
        }
    }
}

using GHPC;
using UnityEngine;

namespace B3AMod
{
    // Keep the ballistic mesh on layer 8. AarVisual changes its renderer's
    // GameObject layer, so it belongs on a separate, collider-free child.
    internal sealed class CompositeDisplay : MonoBehaviour
    {
        static readonly System.Collections.Generic.Dictionary<Color, Material> materialsByColor = new System.Collections.Generic.Dictionary<Color, Material>();
        Renderer display;
        Renderer physical;
        internal static void Attach(GameObject piece)
        {
            var filter = piece.GetComponent<MeshFilter>();
            var renderer = piece.GetComponent<Renderer>();
            if (filter == null || renderer == null || filter.sharedMesh == null)
                return;
            var visual = new GameObject("B3A_COMPOSITE_DISPLAY_" + piece.name);
            visual.transform.SetParent(piece.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var shown = visual.AddComponent<MeshRenderer>();
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : piece.name.ToLowerInvariant();
                var tint = RegionColor(name);
                tint.a = 0.50f;
                materials[i] = TransparentMaterial(tint);
            }

            shown.sharedMaterials = materials;
            visual.layer = 15;
            var aar = visual.AddComponent<AarVisual>();
            aar.RenderMode = AarVisual.AarVisualRenderMode.Always;
            aar.HideUntilAar = false;
            aar.SwitchMaterials = false;
            aar.UpdateVisibility();
            var gate = visual.AddComponent<CompositeDisplay>();
            gate.display = shown;
            gate.physical = renderer;
            gate.LateUpdate();
            ModLog.Trace("[COMPDISPLAY] " + piece.name + " colliderLayer=" + piece.layer + " displayLayer=" + visual.layer);
        }

        static Material TransparentMaterial(Color color)
        {
            if (materialsByColor.TryGetValue(color, out var existing) && existing != null)
                return existing;
            var shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (shader == null)
                throw new System.InvalidOperationException("Composite transparency shader unavailable");
            var material = new Material(shader);
            material.color = color;
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Mode", 2f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Glossiness", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.name = "B3A_Composite_Transparent_" + ColorUtility.ToHtmlStringRGB(color);
            materialsByColor[color] = material;
            return material;
        }

        static Color RegionColor(string name)
        {
            if (name.Contains("rubber"))
                return new Color(0.25f, 0.12f, 0.38f);
            if (name.Contains("air"))
                return new Color(0.20f, 0.75f, 0.85f);
            if (name.Contains("nera_alt"))
                return new Color(0.95f, 0.55f, 0.18f);
            if (name.Contains("nera"))
                return new Color(0.95f, 0.78f, 0.25f);
            if (name.Contains("liner"))
                return new Color(0.25f, 0.72f, 0.40f);
            if (name.Contains("back") || name.Contains("inner"))
                return new Color(0.52f, 0.65f, 0.78f);
            return new Color(0.30f, 0.48f, 0.68f);
        }

        void LateUpdate()
        {
            if (physical != null)
            {
                physical.enabled = false;
                physical.forceRenderingOff = true;
            }

            if (display == null)
                return;
            bool show = AarController.InAar || (AarController.ShowXray && B3AXrayDisplay.Full);
            display.forceRenderingOff = !show;
            display.enabled = show;
        }
    }
}

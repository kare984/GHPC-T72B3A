using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    internal static class DebugMaterial
    {
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();
        internal static Material Get(Color c)
        {
            if (cache.TryGetValue(c, out var m) && m != null)
                return m;
            Shader sh = Shader.Find("Unlit/Color");
            if (sh == null)
                sh = Shader.Find("Standard");
            if (sh == null)
                sh = Shader.Find("Sprites/Default");
            if (sh == null)
            {
                ModLog.Info("[MAT] no shader found for debug material");
                return null;
            }

            m = new Material(sh);
            m.color = c;
            if (m.HasProperty("_Color"))
                m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Cull"))
                m.SetInt("_Cull", 0);
            if (m.HasProperty("_CullMode"))
                m.SetInt("_CullMode", 0);
            m.name = "B3A_Debug_" + ColorUtility.ToHtmlStringRGB(c);
            cache[c] = m;
            return m;
        }

        internal static void Apply(Renderer r, Color c, bool visible)
        {
            if (r == null)
                return;
            r.enabled = false;
            if (visible && r.gameObject.GetComponent<XrayVisible>() == null)
                r.gameObject.AddComponent<XrayVisible>();
            if (!visible)
                return;
            var m = Get(c);
            if (m != null)
                r.sharedMaterial = m;
        }
    }
}

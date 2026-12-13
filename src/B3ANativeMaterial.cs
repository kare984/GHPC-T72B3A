using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace B3AMod
{
    internal static class B3ANativeMaterial
    {
        static readonly Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
        static bool NativePaint(Material m) => m != null && m.shader != null && m.shader.name == "GHPC/VehicleShader" && m.renderQueue < 2500 && m.HasProperty("_Albedo") && m.HasProperty("_Smoothness") && m.HasProperty("_Occlusion");
        static Material template;
        static Material Template()
        {
            if (template != null)
                return template;
            foreach (var b in AssetBundle.GetAllLoadedAssetBundles())
            {
                if (b.name.IndexOf("vehicles_assets_all", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                var prefab = b.LoadAsset<GameObject>("Assets/Units/1 - Tank - T-72/T72M1.prefab");
                if (prefab == null)
                    continue;
                var m = prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(NativePaint);
                if (m != null)
                {
                    template = new Material(m);
                    return template;
                }
            }

            return null;
        }

        internal static Material Convert(Material source, Transform owner)
        {
            if (source == null || source.shader.name == "GHPC/VehicleShader")
                return source;
            if (converted.TryGetValue(source, out var old) && old != null)
                return old;
            var donor = Template() ?? owner.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(NativePaint) ?? Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(NativePaint);
            if (donor == null)
                return source;
            var gloss = B3ASpecularMaps.For(source);
            var normal = source.GetTexture("_DetailNormalMap");
            if (gloss == null || normal == null)
                throw new InvalidOperationException("Missing native material maps: " + source.name);
            var m = new Material(donor)
            {
                name = source.name,
                enableInstancing = true
            };
            m.SetTexture("_Albedo", source.mainTexture);
            m.SetTexture("_CamoLayer", source.mainTexture);
            m.SetTexture("_Normal", normal);
            m.SetTexture("_Smoothness", gloss);
            m.SetTexture("_Occlusion", Texture2D.whiteTexture);
            m.SetTexture("_PaintMask", Texture2D.whiteTexture);
            foreach (string name in new[]
            {
                "_Albedo",
                "_CamoLayer",
                "_Normal",
                "_Smoothness",
                "_Occlusion",
                "_PaintMask"
            }

            )
            {
                m.SetTextureScale(name, source.mainTextureScale);
                m.SetTextureOffset(name, source.mainTextureOffset);
            }

            foreach (string name in new[]
            {
                "_CamoAmount",
                "_ScorchAmount",
                "_ScorchSmoothnessInfluence",
                "_snow",
                "_dirt",
                "_hackcamoUVs"
            }

            )
                if (m.HasProperty(name))
                    m.SetFloat(name, 0);
            if (m.HasProperty("_Cutoff"))
                m.SetFloat("_Cutoff", source.IsKeywordEnabled("_ALPHATEST_ON") ? .4f : 0);
            converted[source] = m;
            return m;
        }

        internal static bool Same(Material a, Material b)
        {
            string slot = b.shader.name == "GHPC/VehicleShader" ? "_Albedo" : "_MainTex";
            return a.shader == b.shader && a.GetTexture(slot) == b.GetTexture(slot) && (b.shader.name != "GHPC/VehicleShader" || a.GetTexture("_Smoothness") == b.GetTexture("_Smoothness") && a.GetTexture("_Normal") == b.GetTexture("_Normal"));
        }
    }
}

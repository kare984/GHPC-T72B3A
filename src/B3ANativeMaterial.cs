using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace B3AMod
{
    internal static class B3ANativeMaterial
    {
        const string Native = "GHPC/VehicleShader";
        static readonly string[] NativeMaps =
        {
            "_Albedo",
            "_CamoLayer",
            "_Normal",
            "_Smoothness",
            "_Occlusion",
            "_PaintMask"
        };
        static readonly string[] StandardMaps =
        {
            "_MainTex",
            "_BumpMap",
            "_MetallicGlossMap"
        };
        static readonly string[] ClearFloats =
        {
            "_CamoAmount",
            "_ScorchAmount",
            "_ScorchSmoothnessInfluence",
            "_snow",
            "_dirt",
            "_hackcamoUVs"
        };
        static readonly Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
        static Material template;
        static float nextSearch;
        internal static bool Usable(Shader shader) => shader != null && shader.isSupported && shader.name != "Hidden/InternalErrorShader";
        internal static Texture BaseMap(Material m)
        {
            if (m == null)
                return null;
            if (m.HasProperty("_Albedo"))
                return m.GetTexture("_Albedo");
            if (m.HasProperty("_BaseMap"))
                return m.GetTexture("_BaseMap");
            return m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
        }

        static bool NativePaint(Material m)
        {
            if (m == null || m.shader == null || m.shader.name != Native || !Usable(m.shader) || m.renderQueue >= 2500)
                return false;
            foreach (var slot in NativeMaps)
                if (!m.HasProperty(slot))
                    return false;
            return true;
        }

        internal static void SceneChanged()
        {
            template = null;
            nextSearch = 0;
            foreach (var pair in converted.ToArray())
                if (pair.Key == null || !Usable(pair.Key.shader) || !NativePaint(pair.Value))
                    converted.Remove(pair.Key);
        }

        internal static void ForgetSource(Material source)
        {
            if (!ReferenceEquals(source, null))
                converted.Remove(source);
        }

        static Material FindPaint(Transform root) => root == null ? null : root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(NativePaint);
        static Material Template(Transform owner)
        {
            if (NativePaint(template))
                return template;
            if (Time.realtimeSinceStartup < nextSearch)
                return null;
            nextSearch = Time.realtimeSinceStartup + 2f;
            foreach (var b in AssetBundle.GetAllLoadedAssetBundles())
            {
                if (b == null || b.name.IndexOf("vehicles_assets_all", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                var prefab = b.LoadAsset<GameObject>("Assets/Units/1 - Tank - T-72/T72M1.prefab");
                if (prefab != null && (template = FindPaint(prefab.transform)) != null)
                    return template;
            }

            template = FindPaint(owner);
            if (template == null)
                template = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(NativePaint);
            return template;
        }

        internal static Material Convert(Material source, Transform owner)
        {
            if (source == null || !Usable(source.shader) || source.shader.name == Native || !source.HasProperty("_MainTex"))
                return source;
            var color = BaseMap(source);
            var gloss = B3ASpecularMaps.For(source);
            var normal = source.HasProperty("_DetailNormalMap") ? source.GetTexture("_DetailNormalMap") : null;
            if (color == null || normal == null || gloss == null)
                return source;
            converted.TryGetValue(source, out var m);
            if (NativePaint(m) && SeasonFinish.Source(m) == color && m.GetTexture("_CamoLayer") == m.GetTexture("_Albedo") && m.GetTexture("_Normal") == normal && m.GetTexture("_Smoothness") == gloss && m.GetTexture("_PaintMask") != null && m.GetTexture("_Occlusion") != null)
                return m;
            var donor = Template(owner);
            if (donor == null)
                return source;
            // Refresh a shared clone in place without touching the original material.
            if (m == null)
                m = new Material(donor);
            else if (m != donor)
            {
                m.shader = donor.shader;
                m.CopyPropertiesFromMaterial(donor);
            }

            m.name = source.name;
            m.enableInstancing = true;
            m.SetTexture("_Albedo", color);
            m.SetTexture("_CamoLayer", color);
            m.SetTexture("_Normal", normal);
            m.SetTexture("_Smoothness", gloss);
            m.SetTexture("_Occlusion", Texture2D.whiteTexture);
            m.SetTexture("_PaintMask", Texture2D.blackTexture);
            SetUV(m, source.GetTextureOffset("_MainTex"), source.GetTextureScale("_MainTex"));
            foreach (var name in ClearFloats)
                if (m.HasProperty(name))
                    m.SetFloat(name, 0);
            if (m.HasProperty("_Cutoff"))
                m.SetFloat("_Cutoff", source.IsKeywordEnabled("_ALPHATEST_ON") ? .4f : 0);
            SeasonFinish.Track(m);
            converted[source] = m;
            return m;
        }

        static void SetUV(Material material, Vector2 offset, Vector2 scale)
        {
            foreach (var slot in material.shader.name == Native ? NativeMaps : StandardMaps)
            {
                if (!material.HasProperty(slot))
                    continue;
                material.SetTextureOffset(slot, offset);
                material.SetTextureScale(slot, scale);
            }
        }

        internal static void RestoreInstance(Material current, Material replacement)
        {
            var slot = current.HasProperty("_Albedo") ? "_Albedo" : "_MainTex";
            bool valid = current.HasProperty(slot);
            var offset = valid ? current.GetTextureOffset(slot) : Vector2.zero;
            var scale = valid ? current.GetTextureScale(slot) : Vector2.one;
            current.shader = replacement.shader;
            current.CopyPropertiesFromMaterial(replacement);
            SeasonFinish.Track(current, replacement);
            if (valid)
                SetUV(current, offset, scale);
        }

        internal static bool Same(Material a, Material b)
        {
            if (a == null || b == null || a.shader != b.shader || !Usable(b.shader) || BaseMap(a) != BaseMap(b))
                return false;
            return b.shader.name != Native || a.GetTexture("_Smoothness") == b.GetTexture("_Smoothness") && a.GetTexture("_Normal") == b.GetTexture("_Normal") && a.GetTexture("_CamoLayer") == b.GetTexture("_CamoLayer");
        }
    }
}

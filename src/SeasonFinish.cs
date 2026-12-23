using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using GHPC.World;
using MelonLoader;
using U = UnityEngine.Object;

#if B3A_DRESS
namespace B3AMod
#else
namespace T72B1985Mod
#endif
{
    // This file is compiled into each standalone mod. Never change the game's
    // global weather, donor material or shared source texture.
    internal static class SeasonFinish
    {
        sealed class Coat
        {
            public Texture original;
            public RenderTexture snow;
            public float variant;
            public bool used;
            public void Clear()
            {
                if (snow)
                {
                    snow.Release();
                    U.Destroy(snow);
                }

                snow = null;
            }
        }

        static readonly Dictionary<Texture, Coat> maps = new Dictionary<Texture, Coat>();
        static readonly Dictionary<Material, Coat> targets = new Dictionary<Material, Coat>();
        static readonly List<Material> removed = new List<Material>();
        static readonly List<Texture> unused = new List<Texture>();
        static readonly Material[] covers = new Material[2];
        static Material brush;
        static AssetBundle pack;
        static bool unavailable, paintFailed, paint, reported;
        static float next;
        internal static bool Winter { get; private set; }

        static bool Enabled
        {
            get
            {
#if B3A_DRESS
                return B3APlayerPreferences.WinterPaintEnabled;
#else
                return PairPreferences.WinterPaintEnabled;
#endif
            }
        }

        internal static T Asset<T>(string name)
            where T : U
        {
            if (unavailable)
                return null;
            try
            {
                if (!pack)
                {
                    using (var stream = typeof(SeasonFinish).Assembly.GetManifestResourceStream("Kare.Season"))
                    using (var rd = new BinaryReader(stream))
                        pack = AssetBundle.LoadFromMemory(rd.ReadBytes((int)stream.Length));
                    if (!pack)
                        throw new IOException("Cannot load season bundle");
                }

                var asset = pack.LoadAsset<T>("assets/season/" + name);
                if (!asset)
                    throw new IOException("Missing " + name);
                return asset;
            }
            catch (Exception e)
            {
                unavailable = true;
                MelonLogger.Warning("[T72 seasons] " + e.Message);
                return null;
            }
        }

        internal static Material Fabric(Material source, bool cloak)
        {
            if (!Winter || !source)
                return source;
            int k = cloak ? 1 : 0;
            if (!covers[k])
            {
                var leaf = Asset<Texture2D>("snowleaf.png");
                var baseMap = cloak ? Asset<Texture2D>("snowcloth.png") : leaf;
                if (!leaf || !baseMap)
                    return source;
                var m = new Material(source)
                {
                    name = source.name + " (Winter)",
                    hideFlags = HideFlags.HideAndDontSave
                };
                if (m.HasProperty("_Tint"))
                    m.SetColor("_Tint", new Color(.72f, .703f, .666f, 1f));
                m.SetTexture("_MainTex", baseMap);
                m.SetTexture("_NetTex", leaf);
                covers[k] = m;
            }

            return covers[k];
        }

        static void Bake(Coat c)
        {
            if (!brush)
            {
                var shader = Asset<Shader>("frost.shader");
                if (!shader || !shader.isSupported)
                    throw new InvalidOperationException("Winter paint shader unavailable");
                brush = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            var tex = c.original;
            if (!c.snow)
                c.snow = new RenderTexture(Mathf.Min(tex.width, 2048), Mathf.Min(tex.height, 2048), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = tex.name + " (Winter)",
                    useMipMap = true,
                    autoGenerateMips = false,
                    anisoLevel = 8,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = tex.wrapMode,
                    hideFlags = HideFlags.HideAndDontSave
                };
            if (!c.snow.Create())
                throw new InvalidOperationException("No texture memory for " + tex.name);
            var previous = RenderTexture.active;
            bool write = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                brush.SetFloat("_Variant", c.variant);
                brush.SetFloat("_Linear", QualitySettings.activeColorSpace == ColorSpace.Linear ? 1f : 0f);
                Graphics.Blit(tex, c.snow, brush);
                c.snow.GenerateMips();
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = write;
            }
        }

        static void Apply(Material m, Coat c)
        {
            if (!m || !c.original)
                return;
            Texture map = c.original;
            if (paint && !paintFailed)
            {
                try
                {
                    if (!c.snow || !c.snow.IsCreated())
                        Bake(c);
                    map = c.snow;
                }
                catch (Exception e)
                {
                    c.Clear();
                    paintFailed = true;
                    MelonLogger.Warning("[T72 seasons] Using original paint (" + e.Message + ")");
                }
            }

            // Retain the native vehicle shader for heat, damage, wet surfaces and shadows.
            if (m.GetTexture("_Albedo") != map)
                m.SetTexture("_Albedo", map);
            if (m.HasProperty("_CamoLayer") && m.GetTexture("_CamoLayer") != map)
                m.SetTexture("_CamoLayer", map);
        }

        internal static Texture Source(Material m)
        {
            return targets.TryGetValue(m, out var c) ? c.original : m.GetTexture("_Albedo");
        }

        internal static void Track(Material m, Material parent = null)
        {
            if (!m || !m.shader || m.shader.name != "GHPC/VehicleShader" || !m.HasProperty("_Albedo"))
                return;
            // GHPC's stock winter mask is opaque on imported, unmasked paint.
            m.SetFloat("_Global_SnowLevel", 0);
            if (m.HasProperty("_PaintMask"))
                m.SetTexture("_PaintMask", Texture2D.blackTexture);
            if (m.HasProperty("_forcenosnow"))
            {
                m.SetFloat("_forcenosnow", 1);
                m.EnableKeyword("_FORCENOSNOW_ON");
            }

            if (parent && targets.TryGetValue(parent, out var inherited))
            {
                targets[m] = inherited;
                Apply(m, inherited);
                return;
            }

            string n = m.name.ToLowerInvariant();
            bool coated = n.Contains("t_72b") || n.Contains("smooth_barrel") || n.Contains("_mount_");
#if B3A_DRESS
            // The B3A front kit and the optional cheek panels use these names.
            // Only private materials registered by this assembly reach Track.
            coated|=n.Contains("t_90m_body_ussr_camo")||n.Contains("t_90m_arena_m_body_ussr_camo")||
                    n.Contains("t_80bvm_turret_ussr_camo");
#endif
            if (!coated)
                return;
            if (n.Contains("track") || n.Contains("glass") || n.Contains("optic"))
                return;
            Texture source = m.GetTexture("_Albedo");
            if (!source)
                return;
            if (source is RenderTexture)
            {
                foreach (var candidate in maps.Values)
                    if (candidate.snow == source)
                    {
                        source = candidate.original;
                        break;
                    }

                if (!source || source is RenderTexture)
                    return;
            }

            if (!maps.TryGetValue(source, out var c))
            {
#if B3A_DRESS
                float seed=7.91f;
#else
                float seed = n.StartsWith("t72b1989") ? 4.52f : 1.13f;
#endif
                c = new Coat
                {
                    original = source,
                    variant = seed + (n.Contains("turret") ? .82f : n.Contains("gun") ? 1.42f : 0f)
                };
                maps.Add(source, c);
            }

            targets[m] = c;
            Apply(m, c);
        }

        internal static void Tick()
        {
            float time = Time.realtimeSinceStartup;
            if (time < next)
                return;
            next = time + .32f;
            var weather = Weather.Instance;
            float snow = Shader.GetGlobalFloat("_Global_SnowLevel");
            bool cold = (weather != null && weather.IsWinter) || snow > (Winter ? .18f : .38f);
            bool on = cold && Enabled;
            bool changed = Winter != cold || paint != on;
            Winter = cold;
            paint = on;
            if (changed)
                paintFailed = false;
            if (targets.Count == 0 && maps.Count == 0)
                return;
            foreach (var c in maps.Values)
                c.used = false;
            foreach (var item in targets)
            {
                var c = item.Value;
                if (!item.Key || !c.original)
                {
                    removed.Add(item.Key);
                    continue;
                }

                c.used = true;
                if (changed || (on && !paintFailed && (!c.snow || !c.snow.IsCreated())))
                    Apply(item.Key, c);
            }

            foreach (var m in removed)
                targets.Remove(m);
            removed.Clear();
            foreach (var pair in maps)
            {
                if (!pair.Value.used)
                    unused.Add(pair.Key);
                if (!pair.Value.used || !on)
                    pair.Value.Clear();
            }

            foreach (var t in unused)
                maps.Remove(t);
            unused.Clear();
            if (changed || !reported)
            {
                reported = true;
                MelonLogger.Msg("[T72 seasons] " + typeof(SeasonFinish).Assembly.GetName().Name + " winter=" + cold + " paint=" + (on && !paintFailed) + " maps=" + maps.Count + " materials=" + targets.Count);
            }
        }
    }
}

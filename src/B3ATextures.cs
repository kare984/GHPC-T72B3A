using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.Rendering;

namespace B3AMod
{
    [DefaultExecutionOrder(850)]
    internal sealed class B3ATextures : MonoBehaviour
    {
        static AssetBundle bundle, surfaceBundle;
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> surfaceMeshes = new Dictionary<string, Mesh>();
        static bool incomplete = true;
        static float retryLoadAt;
        static int version;
        float next, born;
        int failures, lastVersion;
        bool announced, rescan;
        readonly Bindings tracked = new Bindings();
        void Awake()
        {
            AarController.XrayChanged += OnXray;
            born = Time.realtimeSinceStartup;
            next = born + 2f;
        }

        void OnDestroy() => AarController.XrayChanged -= OnXray;
        void OnXray(bool on)
        {
            if (on)
                return;
            rescan = true;
            next = Time.realtimeSinceStartup + .7f;
        }

        static AssetBundle Open(string name)
        {
            foreach (var active in AssetBundle.GetAllLoadedAssetBundles())
                if (active != null && string.Equals(active.name, name, StringComparison.OrdinalIgnoreCase))
                    return active;
            return AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", name));
        }

        static void LoadSurfaces()
        {
            if (surfaceMeshes.Count > 0 && surfaceMeshes.Values.All(m => m != null))
                return;
            if (surfaceBundle == null)
                surfaceBundle = Open("b3a_surface_meshes");
            if (surfaceBundle == null)
                return;
            var aliases = new Dictionary<string, int>();
            foreach (var text in surfaceBundle.LoadAllAssets<TextAsset>())
            {
                if (text == null || text.name != "surface_aliases")
                    continue;
                foreach (var line in text.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var row = line.Split('=');
                    if (row.Length == 2 && int.TryParse(row[1], out var count))
                        aliases[row[0]] = count;
                }
            }

            foreach (var m in surfaceBundle.LoadAllAssets<Mesh>())
            {
                if (m == null)
                    continue;
                const string marker = " B3A sourceVertices=";
                int split = m.name.IndexOf(marker, StringComparison.Ordinal);
                string key = split < 0 ? m.name : m.name.Substring(0, split);
                int count = split < 0 ? (aliases.TryGetValue(key, out var sourceCount) ? sourceCount : m.vertexCount) : int.Parse(m.name.Substring(split + marker.Length));
                surfaceMeshes[key + "#" + count] = m;
            }
        }

        static string Key(string name) => name.Replace(" (Instance)", "").Replace("(Clone)", "").Trim();
        internal static Mesh PrepareSurface(Mesh mesh)
        {
            if (mesh == null || mesh.name.StartsWith("B3A cloth skin ", StringComparison.Ordinal))
                return mesh;
            var key = Key(mesh.name).Replace(" Instance", "").Trim() + "#" + mesh.vertexCount;
            return surfaceMeshes.TryGetValue(key, out var corrected) && corrected != null ? corrected : mesh;
        }

        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3ATextures>() == null)
                v.gameObject.AddComponent<B3ATextures>();
        }

        static bool Healthy(Material m) => m != null && B3ANativeMaterial.Usable(m.shader) && m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null && m.HasProperty("_DetailNormalMap") && m.GetTexture("_DetailNormalMap") != null && B3ASpecularMaps.For(m) != null;
        internal static void Load()
        {
            LoadSurfaces();
            LoadMaterials();
        }

        static void LoadMaterials()
        {
            if (!incomplete && materials.Count != 0 && materials.Values.All(Healthy))
                return;
            float now = Time.realtimeSinceStartup;
            if (now < retryLoadAt)
                return;
            incomplete = true;
            retryLoadAt = now + 4f;
            if (bundle == null)
                bundle = Open("b3a_textures");
            if (bundle == null)
                throw new IOException("b3a_textures bundle unavailable");
            B3ASpecularMaps.Load(bundle);
            var standard = Shader.Find("Standard");
            var sources = bundle.LoadAllAssets<Material>();
            int missing = 0;
            foreach (var source in sources)
            {
                if (source == null)
                {
                    missing++;
                    continue;
                }

                if (materials.TryGetValue(source.name, out var current) && Healthy(current))
                    continue;
                var shader = B3ANativeMaterial.Usable(standard) ? standard : source.shader;
                if (!B3ANativeMaterial.Usable(shader))
                {
                    missing++;
                    continue;
                }

                var copy = new Material(shader)
                {
                    name = source.name
                };
                copy.CopyPropertiesFromMaterial(source);
                if (!Healthy(copy))
                {
                    Destroy(copy);
                    missing++;
                    continue;
                }

                foreach (string slot in copy.GetTexturePropertyNames())
                {
                    if (!(copy.GetTexture(slot)is Texture2D tex) || tex == null)
                        continue;
                    if (tex.isReadable)
                        tex.ignoreMipmapLimit = true;
                    tex.anisoLevel = 16;
                    tex.filterMode = FilterMode.Trilinear;
                }

                B3ANativeMaterial.ForgetSource(current);
                materials[source.name] = copy;
                version++;
            }

            incomplete = missing > 0 || materials.Count == 0 || !materials.Values.All(Healthy);
            if (!incomplete)
                retryLoadAt = 0;
            if (materials.Count == 0)
                throw new IOException("No usable B3A materials");
        }

        internal static Material ModelMaterial(Material original, Transform owner)
        {
            if (original == null || !materials.TryGetValue(Key(original.name), out var source) || !Healthy(source))
                return original;
            return B3ANativeMaterial.Convert(source, owner);
        }

        void LateUpdate()
        {
            float now = Time.realtimeSinceStartup;
            if (now < next || AarController.ShowXray || AarController.InAar)
                return;
            next = now + 2.5f + (GetInstanceID() & 31) * .04f;
            try
            {
                // Only enumerate the hierarchy during setup or after a display transition.
                bool scan = rescan || tracked.Count == 0 || now - born < 20f || lastVersion != version;
                if (scan)
                    Load();
                else
                    LoadMaterials();
                int count = tracked.Apply(transform, scan || version != lastVersion);
                rescan = false;
                lastVersion = version;
                if (!announced && tracked.Count > 0)
                {
                    announced = true;
                    ModLog.Info("[B3A_TEXTURES] source model materials applied=" + count + " trackedRenderers=" + tracked.Count);
                }
                else if ((count > 0 && now - born >= 20f) || (failures > 0 && !incomplete))
                    ModLog.Info("[B3A_TEXTURES] restored slots=" + count + " trackedRenderers=" + tracked.Count);
                if (incomplete)
                    throw new IOException("Some B3A material maps are not ready");
                failures = 0;
            }
            catch (Exception e)
            {
                rescan = true;
                next = now + Mathf.Min(15f, 2f * ++failures);
                if (failures == 1 || failures % 20 == 0)
                    ModLog.Info("[B3A_TEXTURES] will retry: " + e.Message);
            }
        }

        internal static int Apply(Transform root) => new Bindings().Apply(root, true);
        // Ownership is the renderer + mesh + slot, not just the current material name.
        // Losing a slot entirely is recoverable. A replacement mesh needs fresh bindings.
        internal sealed class Bindings
        {
            sealed class Entry
            {
                internal Mesh Mesh;
                internal readonly Dictionary<int, string> Keys = new Dictionary<int, string>();
            }

            readonly Dictionary<Renderer, Entry> entries = new Dictionary<Renderer, Entry>();
            readonly List<Renderer> removed = new List<Renderer>();
            readonly List<Material> slots = new List<Material>();
            readonly Dictionary<string, Material> expected = new Dictionary<string, Material>();
            internal int Count => entries.Count;

            static Mesh MeshOf(Renderer r) => r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            void Remember(Transform root)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    var mesh = MeshOf(r);
                    if (mesh == null || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                        continue;
                    var surface = PrepareSurface(mesh);
                    if (surface != mesh)
                    {
                        if (r is SkinnedMeshRenderer skin)
                            skin.sharedMesh = surface;
                        else
                            r.GetComponent<MeshFilter>().sharedMesh = surface;
                        mesh = surface;
                    }

                    if (entries.TryGetValue(r, out var entry) && entry.Mesh != mesh)
                        entry = null;
                    r.GetSharedMaterials(slots);
                    for (int i = 0; i < slots.Count; i++)
                    {
                        if (slots[i] == null)
                            continue;
                        var key = Key(slots[i].name);
                        if (!materials.ContainsKey(key))
                            continue;
                        if (entry == null)
                            entries[r] = entry = new Entry
                            {
                                Mesh = mesh
                            };
                        entry.Keys[i] = key;
                    }
                }
            }

            internal int Apply(Transform root, bool scan)
            {
                if (scan)
                    Remember(root);
                int count = 0;
                expected.Clear();
                removed.Clear();
                foreach (var pair in entries)
                {
                    var renderer = pair.Key;
                    var entry = pair.Value;
                    if (renderer == null || entry.Mesh == null || MeshOf(renderer) != entry.Mesh || !renderer.transform.IsChildOf(root))
                    {
                        removed.Add(renderer);
                        continue;
                    }

                    renderer.GetSharedMaterials(slots);
                    bool changed = false;
                    foreach (var binding in entry.Keys)
                    {
                        int i = binding.Key;
                        if (i >= slots.Count)
                            continue;
                        if (!expected.TryGetValue(binding.Value, out var replacement))
                        {
                            if (!materials.TryGetValue(binding.Value, out var source) || !Healthy(source))
                                continue;
                            replacement = B3ANativeMaterial.Convert(source, root);
                            expected[binding.Value] = replacement;
                        }

                        var current = slots[i];
                        if (current == replacement || B3ANativeMaterial.Same(current, replacement))
                            continue;
                        // Leave unrelated effects, skins and temporary material overrides alone.
                        if (current != null && B3ANativeMaterial.Usable(current.shader) && Key(current.name) != binding.Value)
                            continue;
                        if (current != null && current.name.Contains("(Instance)") && Key(current.name) == binding.Value)
                            B3ANativeMaterial.RestoreInstance(current, replacement);
                        else
                        {
                            slots[i] = replacement;
                            changed = true;
                        }

                        count++;
                    }

                    if (changed)
                        renderer.SetSharedMaterials(slots);
                }

                slots.Clear();
                foreach (var dead in removed)
                    entries.Remove(dead);
                return count;
            }
        }
    }
}

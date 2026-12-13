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
        static AssetBundle bundle;
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        float next, born;
        int stablePasses;
        bool announced, failed;
        void Awake()
        {
            AarController.XrayChanged += OnXray;
        }

        void OnDestroy()
        {
            AarController.XrayChanged -= OnXray;
        }

        void OnXray(bool on)
        {
            if (!on && !failed)
            {
                stablePasses = 0;
                born = Time.time;
                next = Time.time + 1f;
                enabled = true;
            }
        }

        static AssetBundle surfaceBundle;
        static readonly Dictionary<string, Mesh> surfaceMeshes = new Dictionary<string, Mesh>();
        static void LoadSurfaces()
        {
            if (surfaceMeshes.Count > 0 && surfaceMeshes.Values.All(m => m != null))
                return;
            surfaceMeshes.Clear();
            if (surfaceBundle == null)
                surfaceBundle = AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_surface_meshes"));
            if (surfaceBundle != null)
            {
                var aliases = new Dictionary<string, int>();
                foreach (var text in surfaceBundle.LoadAllAssets<TextAsset>())
                    if (text.name == "surface_aliases")
                        foreach (var line in text.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var row = line.Split('=');
                            if (row.Length == 2 && int.TryParse(row[1], out var count))
                                aliases[row[0]] = count;
                        }

                foreach (var m in surfaceBundle.LoadAllAssets<Mesh>())
                {
                    const string marker = " B3A sourceVertices=";
                    int split = m.name.IndexOf(marker, StringComparison.Ordinal);
                    string key = split < 0 ? m.name : m.name.Substring(0, split);
                    int count = split < 0 ? (aliases.TryGetValue(key, out var sourceCount) ? sourceCount : m.vertexCount) : int.Parse(m.name.Substring(split + marker.Length));
                    surfaceMeshes[key + "#" + count] = m;
                }
            }
        }

        static string SurfaceKey(Mesh mesh)
        {
            string name = mesh.name.Replace(" (Instance)", "").Replace("(Clone)", "").Replace(" Instance", "").Trim();
            return name + "#" + mesh.vertexCount;
        }

        internal static Mesh PrepareSurface(Mesh mesh)
        {
            return mesh != null && !mesh.name.StartsWith("B3A cloth skin ", StringComparison.Ordinal) && surfaceMeshes.TryGetValue(SurfaceKey(mesh), out var corrected) ? corrected : mesh;
        }

        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3ATextures>() == null)
                v.gameObject.AddComponent<B3ATextures>().born = Time.time;
        }

        internal static void Load()
        {
            LoadSurfaces();
            if (materials.Count > 0 && materials.Values.All(m => m != null))
                return;
            materials.Clear();
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_textures"));
            if (bundle == null)
                throw new IOException("b3a_textures bundle unavailable");
            B3ASpecularMaps.Load(bundle);
            foreach (var source in bundle.LoadAllAssets<Material>())
            {
                var shader = Shader.Find(source.shader.name) ?? Shader.Find("Standard");
                var copy = new Material(shader);
                copy.CopyPropertiesFromMaterial(source);
                copy.name = source.name;
                foreach (string slot in copy.GetTexturePropertyNames())
                {
                    var tex = copy.GetTexture(slot) as Texture2D;
                    if (tex != null)
                    {
                        if (tex.isReadable)
                            tex.ignoreMipmapLimit = true;
                        tex.anisoLevel = 16;
                        tex.filterMode = FilterMode.Trilinear;
                    }
                }

                materials[source.name] = copy;
            }
        }

        internal static Material ModelMaterial(Material original, Transform owner)
        {
            if (original == null || !materials.TryGetValue(original.name, out var source))
                return original;
            return B3ANativeMaterial.Convert(source, owner);
        }

        void LateUpdate()
        {
            if (failed || Time.time - born < 2 || Time.time < next || AarController.ShowXray || AarController.InAar)
                return;
            next = Time.time + 2;
            try
            {
                Load();
                int count = Apply(transform);
                stablePasses = count == 0 ? stablePasses + 1 : 0;
                if (announced && Time.time - born >= 20f && stablePasses >= 3)
                    enabled = false;
                if (!announced && count > 0)
                {
                    announced = true;
                    ModLog.Info("[B3A_TEXTURES] source model materials applied=" + count + " nativeShaderSlots=" + transform.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Count(m => m != null && m.shader != null && m.shader.name == "GHPC/VehicleShader") + " areaWeightedHullAndTurret=1 bc5NormalsBC7Surface=1 xrayMaterialsPreserved=1");
                }
            }
            catch (Exception e)
            {
                failed = true;
                ModLog.Info("[B3A_TEXTURES] stopped: " + e);
            }
        }

        internal static int Apply(Transform root)
        {
            int count = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : filter != null ? filter.sharedMesh : null;
                if (mesh == null || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0))
                    continue;
                var surface = PrepareSurface(mesh);
                if (surface != mesh)
                {
                    if (renderer is SkinnedMeshRenderer skinned)
                        skinned.sharedMesh = surface;
                    else
                        filter.sharedMesh = surface;
                    mesh = surface;
                }

                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null)
                    {
                        var current = slots[i];
                        string key = current.name.Replace(" (Instance)", "").Replace("(Clone)", "").Trim();
                        if (materials.TryGetValue(key, out var replacement))
                        {
                            replacement = B3ANativeMaterial.Convert(replacement, root);
                            if (current == replacement)
                                continue;
                            // Native track animation keeps material references and UV offsets. Preserve
                            // its instance after binding instead of replacing it again every two seconds.
                            if (B3ANativeMaterial.Same(current, replacement))
                                continue;
                            if (current.name.Contains("(Instance)"))
                            {
                                string slot = current.shader.name == "GHPC/VehicleShader" ? "_Albedo" : "_MainTex";
                                var offset = current.GetTextureOffset(slot);
                                var scale = current.GetTextureScale(slot);
                                current.shader = replacement.shader;
                                current.CopyPropertiesFromMaterial(replacement);
                                foreach (string name in replacement.shader.name == "GHPC/VehicleShader" ? new[]
                                {
                                    "_Albedo",
                                    "_CamoLayer",
                                    "_Normal",
                                    "_Smoothness",
                                    "_Occlusion",
                                    "_PaintMask"
                                }

                                : new[]
                                {
                                    "_MainTex",
                                    "_BumpMap",
                                    "_MetallicGlossMap"
                                }

                                )
                                    if (current.HasProperty(name))
                                    {
                                        current.SetTextureOffset(name, offset);
                                        current.SetTextureScale(name, scale);
                                    }

                                count++;
                            }
                            else
                            {
                                slots[i] = replacement;
                                changed = true;
                                count++;
                            }
                        }
                    }

                if (changed)
                    renderer.sharedMaterials = slots;
            }

            return count;
        }
    }
}

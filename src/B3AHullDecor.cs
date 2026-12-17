using System;
using System.IO;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using MelonLoader.Utils;
using UnityEngine;

namespace B3AMod
{
    // Cosmetic parts deferred during ERA testing. Their source frame is identical
    // to the hull ERA frame; no armour or damage colliders are added here.
    [DefaultExecutionOrder(400)]
    internal sealed class B3AHullDecor : MonoBehaviour
    {
        static AssetBundle bundle;
        float born;
        bool done;
        internal static void Arm(Vehicle v)
        {
            if (v == null || v.GetComponent<B3AHullDecor>() != null)
                return;
            var installer = v.gameObject.AddComponent<B3AHullDecor>();
            installer.born = Time.time;
        }

        void LateUpdate()
        {
            if (done || Time.time - born < 2f)
                return;
            var frame = transform.Find("B3A_FINE_ERA_HULL");
            if (frame == null)
            {
                if (Time.time - born > 25f)
                {
                    done = true;
                    ModLog.Info("[HULLDECOR] hull source frame unavailable; accessories not installed");
                }

                return;
            }

            done = true;
            GameObject instance = null;
            try
            {
                // Resolve textured materials from the established tank model before
                // loading the FBX-derived fallback materials with identical names.
                var materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
                foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (material == null || !B3ANativeMaterial.Usable(material.shader))
                        continue;
                    var key = material.name.Replace(" (Instance)", "");
                    if (!key.StartsWith("t_72", StringComparison.OrdinalIgnoreCase) && key != "headlight_glass" && key != "dynamic_glass_chrome")
                        continue;
                    if (!materials.TryGetValue(key, out var prior) || B3ANativeMaterial.BaseMap(prior) == null && B3ANativeMaterial.BaseMap(material) != null)
                        materials[key] = material;
                }

                string path = Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_hull_decor");
                if (bundle == null)
                    bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                    throw new IOException("Missing b3a_hull_decor bundle");
                var prefab = bundle.LoadAsset<GameObject>("assets/hulldecor/hull_decor.prefab");
                if (prefab == null || prefab.GetComponentsInChildren<MeshFilter>(true).Length != 3 || prefab.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidDataException("Hull accessory prefab validation failed");
                instance = UnityEngine.Object.Instantiate(prefab);
                instance.name = "B3A HULL ACCESSORIES";
                instance.transform.SetParent(frame, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                int restored = 0;
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] == null)
                            continue;
                        var key = slots[i].name.Replace(" (Instance)", "");
                        if (materials.TryGetValue(key, out var original))
                        {
                            slots[i] = original;
                            restored++;
                        }
                        else if (key.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0)
                            slots[i] = Glass(slots[i]);
                    }

                    renderer.sharedMaterials = slots;
                    renderer.gameObject.layer = 0;
                    renderer.forceRenderingOff = false;
                }

                instance.AddComponent<B3AHullAccessoryVisual>();
                ModLog.Info("[HULLDECOR] installed headlamps=2 sideStowage=1 texturedMaterialSlots=" + restored + " frame=B3A_FINE_ERA_HULL colliders=0");
            }
            catch (Exception e)
            {
                if (instance != null)
                    UnityEngine.Object.Destroy(instance);
                ModLog.Info("[HULLDECOR] installation failed: " + e.Message);
            }
        }

        static Material Glass(Material source)
        {
            var material = new Material(source);
            material.name = "B3A headlamp glass";
            material.shader = Shader.Find("Standard");
            material.color = new Color(.65f, .75f, .8f, .45f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Mode", 2);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetFloat("_Glossiness", .8f);
            material.renderQueue = 3000;
            return material;
        }
    }

    [DefaultExecutionOrder(550)]
    internal sealed class B3AHullAccessoryVisual : MonoBehaviour
    {
        Renderer[] renderers;
        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            Apply();
        }

        void LateUpdate()
        {
            Apply();
        }

        void Apply()
        {
            if (renderers == null)
                return;
            bool show = !AarController.ShowXray;
            foreach (var r in renderers)
                if (r != null)
                {
                    r.forceRenderingOff = !show;
                    r.enabled = show;
                }
        }
    }
}

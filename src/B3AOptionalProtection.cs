using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using GHPC.Equipment;
using GHPC.PhysicsHelpers;
using UnityEngine;
using MelonLoader.Utils;

namespace B3AMod
{
    [DefaultExecutionOrder(700)]
    internal sealed class B3AOptionalProtection : MonoBehaviour
    {
        static AssetBundle bundle;
        bool done;
        float born;
        B3AVehicleSettings settings;
        internal bool TurretRelikt => settings != null && settings.turretRelikt;
        internal bool Ready => done;
        internal string FieldPreset => settings?.fieldKontakt;

        internal static void Arm(Vehicle v)
        {
            if (v == null || v.GetComponent<B3AOptionalProtection>() != null)
                return;
            var c = v.gameObject.AddComponent<B3AOptionalProtection>();
            c.settings = B3AVehicleSettings.Read();
            c.born = Time.time;
        }

        void LateUpdate()
        {
            if (done || Time.time - born < 6)
                return;
            var frame = transform.Find("B3A_FINE_ERA_HULL");
            if (frame == null)
                return;
            try
            {
                Install(GetComponent<Vehicle>(), frame, settings);
                B3AFieldKontakt.Install(GetComponent<Vehicle>(), settings);
                done = true;
            }
            catch (Exception e)
            {
                done = true;
                ModLog.Info("[B3A_OPTIONAL_ERA] failed: " + e);
            }
        }

        internal static void Install(Vehicle v, Transform frame, B3AVehicleSettings s)
        {
            if (!s.sideProtection && !s.frontProtection)
                return;
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_optional_kits"));
            if (bundle == null)
                throw new IOException("Optional protection bundle missing");
            var added = new List<GameObject>();
            try
            {
                B3ASpecularMaps.Load(bundle);
                foreach (string kit in new[]
                {
                    "side",
                    "front"
                }

                )
                {
                    if (kit == "side" ? !s.sideProtection : !s.frontProtection)
                        continue;
                    if (frame.Find("B3A_OPTIONAL_" + kit) != null)
                        continue;
                    var prefab = bundle.LoadAsset<GameObject>("assets/optionalkits/" + kit + ".prefab");
                    if (prefab == null)
                        throw new IOException("Missing kit prefab " + kit);
                    var root = Instantiate(prefab, frame, false);
                    root.name = "B3A_OPTIONAL_" + kit;
                    added.Add(root);
                    root.AddComponent<B3AOptionalPiece>();
                    var meshes = root.GetComponentsInChildren<MeshFilter>(true).ToDictionary(m => m.name);
                    int count = 0;
                    foreach (var mf in meshes.Values)
                    {
                        if (mf.name.EndsWith("_xray"))
                            continue;
                        var r = mf.GetComponent<Renderer>();
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                            if (mats[i] != null)
                            {
                                var source = B3ANativeMaterial.Convert(mats[i], v.transform);
                                var copy = new Material(source)
                                {
                                    name = source.name
                                };
                                SeasonFinish.Track(copy, source);
                                root.GetComponent<B3AOptionalPiece>().Materials.Add(copy);
                                mats[i] = copy;
                            }

                        r.sharedMaterials = mats;
                        MeshFilter inner;
                        if (mf.name.StartsWith("ex_era_hull_") && meshes.TryGetValue(mf.name + "_xray", out inner))
                        {
                            int n = int.Parse(mf.name.Substring("ex_era_hull_".Length));
                            bool soft = kit == "side", k1 = n >= 75;
                            Module(v, mf, inner, soft ? "Relikt soft add-on" : k1 ? "Kontakt-1" : "Relikt", soft ? 100 : k1 ? 20 : 200, soft ? 450 : k1 ? 400 : 650, soft ? .5f : k1 ? 3 : 18);
                            count++;
                        }
                        else
                        {
                            Steel(v, mf, 3);
                            var visual = new GameObject("B3A kit visual " + mf.name);
                            visual.transform.SetParent(mf.transform, false);
                            visual.layer = 0;
                            visual.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                            visual.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                            r.enabled = false;
                            r.forceRenderingOff = true;
                            visual.AddComponent<B3AKitVisual>();
                        }
                    }

                    foreach (var mf in meshes.Values.Where(m => m.name.EndsWith("_xray") && m.GetComponent<FineEraModule>() == null))
                    {
                        mf.GetComponent<Renderer>().forceRenderingOff = true;
                        mf.gameObject.layer = 15;
                        var a = mf.gameObject.AddComponent<AarVisual>();
                        a.RenderMode = AarVisual.AarVisualRenderMode.Always;
                        a.HideUntilAar = false;
                        a.SwitchMaterials = false;
                        a.UpdateVisibility();
                    }

                    if (kit == "front" && count != 15)
                        throw new InvalidDataException("Incomplete front kit");
                    ModLog.Info("[B3A_OPTIONAL_ERA] kit=" + kit + " reactiveModules=" + count + " exactMeshSlats=1");
                }
            }
            catch
            {
                foreach (var root in added)
                    if (root != null)
                    {
                        root.SetActive(false);
                        Destroy(root);
                    }

                throw;
            }

            // Base nodes are direct children. Nested kits reuse these names, and
            // GetComponentInParent without includeInactive misses sleeping vehicles.
            if (s.frontProtection && frame.Find("B3A_OPTIONAL_front") != null)
            {
                var originals = new List<FineEraModule>();
                for (int i = 7; i <= 14; i++)
                {
                    var node = frame.Find("ex_era_hull_" + i.ToString("D2") + "_xray");
                    if (node != null && node.TryGetComponent<FineEraModule>(out var m) && m.enabled)
                        originals.Add(m);
                }

                FineEraModule.RetireReplaced(v, originals);
                foreach (var t in frame.GetComponentsInChildren<Transform>(true))
                    if (t.GetComponentInParent<B3AOptionalPiece>(true) == null && (t.name == "B3A left headlamp" || t.name == "B3A right headlamp"))
                        t.gameObject.SetActive(false);
            }

            // ex_decor_02 from the authored B3A kit is the separately installed
            // side-skirt stowage accessory, not either rear-deck storage box.
            if (s.sideProtection && frame.Find("B3A_OPTIONAL_side") != null)
                foreach (var r in frame.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "B3A side stowage")
                        r.gameObject.SetActive(false);
            if (added.Count > 0)
                GroupRegister.Refresh(v.gameObject);
        }

        internal static UniformArmor Steel(Vehicle v, MeshFilter mf, float mm)
        {
            var go = mf.gameObject;
            go.layer = 8;
            go.tag = "Penetrable";
            go.AddComponent<B3AArmourMarker>();
            var c = go.AddComponent<MeshCollider>();
            c.sharedMesh = mf.sharedMesh;
            var a = go.AddComponent<UniformArmor>();
            a.Unit = v;
            a.PrimarySabotRha = mm;
            a.PrimaryHeatRha = mm;
            a.AngleMatters = true;
            a.SetName("Optional kit steel " + mf.name);
            return a;
        }

        internal static void Module(Vehicle v, MeshFilter shell, MeshFilter inner, string kind, float ke, float ce, float casing)
        {
            Steel(v, shell, casing);
            shell.gameObject.AddComponent<FineEraCasing>();
            var a = Steel(v, inner, 18);
            a.AngleMatters = false;
            a.SecondarySabotRha = 0;
            a.SecondaryHeatRha = 0;
            a.ThicknessListed = UniformArmor.ThicknessMode.ActualThickness;
            var codex = ScriptableObject.CreateInstance<ArmorCodexScriptable>();
            codex.ArmorType = new ArmorType
            {
                Name = kind + " reactive cassette (game calibration)",
                ThicknessSource = ArmorType.RhaSource.Multipliers,
                RhaeMultiplierKe = ke / 18,
                RhaeMultiplierCe = ce / 18,
                CanRicochet = false,
                CanShatterLongRods = false,
                NormalizesHits = false
            };
            typeof(UniformArmor).GetField("_armorType", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(a, codex);
            FineEraInstaller.EraFlag.SetValue(a, true);
            a.UndetonatedObjects = new GameObject[0];
            a.DetonatedObjects = new GameObject[0];
            a.SetName(kind + " add-on " + shell.name);
            var module = inner.gameObject.AddComponent<FineEraModule>();
            module.Armor = a;
            module.Shell = shell.GetComponent<Renderer>();
            module.InitVisuals(shell.gameObject, inner.gameObject);
        }
    }

    internal sealed class B3AOptionalPiece : MonoBehaviour
    {
        internal readonly List<Material> Materials = new List<Material>();
        void OnDestroy()
        {
            foreach (var m in Materials)
                if (m != null)
                    Destroy(m);
        }
    }

    internal sealed class B3AKitVisual : MonoBehaviour
    {
        Renderer visual;
        void Awake()
        {
            visual = GetComponent<Renderer>();
        }

        void LateUpdate()
        {
            if (visual != null)
                visual.enabled = !AarController.ShowXray && !AarController.InAar;
        }
    }
}

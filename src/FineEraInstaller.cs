using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using GHPC;
using GHPC.Equipment;
using GHPC.PhysicsHelpers;
using GHPC.Vehicle;
using UnityEngine;
using Object = UnityEngine.Object;

namespace B3AMod
{
    internal static class FineEraInstaller
    {
        static readonly HashSet<int> done = new HashSet<int>();
        static readonly HashSet<int> failed = new HashSet<int>();
        static AssetBundle bundle;
        internal static readonly FieldInfo EraFlag = typeof(UniformArmor).GetField("_isEra", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo ArmorMaterial = typeof(UniformArmor).GetField("_armorType", BindingFlags.Instance | BindingFlags.NonPublic);
        static float k5Ke = 140f, k5Ce = 550f, reliktKe = 200f, reliktCe = 650f;
        const float PhysicalMm = 18f;
        [Serializable]
        internal class ReferencePoint
        {
            public string name;
            public float[] point;
        }

        [Serializable]
        internal class ReferenceData
        {
            public ReferencePoint[] points;
        }

        internal static void Run(Vehicle vehicle, bool enabled)
        {
            if (vehicle == null || failed.Contains(vehicle.GetInstanceID()))
                return;
            try
            {
                RunCore(vehicle, enabled);
            }
            catch (Exception e)
            {
                failed.Add(vehicle.GetInstanceID());
                // Installation failure must never interrupt composite placement or other mount passes.
                foreach (string name in new[]
                {
                    "B3A_FINE_ERA_HULL",
                    "B3A_FINE_ERA_TURRET"
                }

                )
                {
                    var partial = vehicle.transform.Find(name);
                    if (partial != null)
                    {
                        partial.gameObject.SetActive(false);
                        Object.Destroy(partial.gameObject);
                    }
                }

                ModLog.Info("[FINEERA_ERROR] installation aborted; other vehicle initialization continues: " + e);
            }
        }

        static void RunCore(Vehicle vehicle, bool enabled)
        {
            if (!enabled || vehicle == null || done.Contains(vehicle.GetInstanceID()))
                return;
            string dir = Path.Combine(Path.GetDirectoryName(typeof(FineEraInstaller).Assembly.Location), "T72B3A");
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(Path.Combine(dir, "armor_era_fine"));
            if (bundle == null)
            {
                ModLog.Info("[FINEERA] missing armor_era_fine; not installing legacy ERA");
                return;
            }

            var hull = bundle.LoadAsset<GameObject>("assets/era/hull.prefab");
            var turret = bundle.LoadAsset<GameObject>("assets/era/turret.prefab");
            if (hull == null || turret == null || hull.GetComponentsInChildren<MeshFilter>(true).Length != 40 || turret.GetComponentsInChildren<MeshFilter>(true).Length != 34)
                throw new InvalidDataException("Fine ERA asset manifest must contain 40 hull and 34 turret meshes");
            Transform hullAnchor = null, turretAnchor = null;
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "B3A_ARMOR_HULL")
                    hullAnchor = t;
                if (t.name == "B3A_ARMOR_TURRET")
                    turretAnchor = t;
            }

            if (hullAnchor == null || turretAnchor == null)
            {
                ModLog.Info("[FINEERA] waiting for composite model anchors");
                return;
            }

            ReadTuning(Path.Combine(dir, "era_tuning.cfg"));
            bool hullOn = RegionEnabled("hull"), turretOn = RegionEnabled("turret");
            // The user's complete exterior model is a coordinate reference only.
            // Match its fixed hull landmarks to the currently visible hull, not to hidden ERA copies.
            var hullTargets = new Dictionary<string, Vector3>();
            Transform hullModel = null;
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
                if (t.name == "T72B3A_HULL" || t.name == "B3A HULL (swap)")
                {
                    hullModel = t;
                    break;
                }

            if (hullModel != null)
            {
                foreach (var mf in hullModel.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && mf.name.StartsWith("HUL_"))
                    {
                        var point = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
                        // The live hull also contains nested turret/retired renderers.
                        // Only fixed hull landmarks near this hull belong in the fit.
                        if (Vector3.Distance(point, hullModel.position) < 12f)
                            hullTargets[mf.name.Substring(4)] = point;
                    }

                foreach (var skin in hullModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!skin.name.StartsWith("HUL_"))
                        continue;
                    var baked = new Mesh();
                    skin.BakeMesh(baked);
                    var point = skin.transform.TransformPoint(baked.bounds.center);
                    if (Vector3.Distance(point, hullModel.position) < 12f)
                        hullTargets[skin.name.Substring(4)] = point;
                    Object.Destroy(baked);
                }
            }

            var hullSourcePoints = new List<Vector3>();
            var hullTargetPoints = new List<Vector3>();
            // Unity JsonUtility does not reliably reflect types from externally loaded mod assemblies.
            var reference = Newtonsoft.Json.JsonConvert.DeserializeObject<ReferenceData>(File.ReadAllText(Path.Combine(dir, "era_reference_points.json")));
            if (reference == null || reference.points == null || reference.points.Length < 3)
                throw new InvalidDataException("ERA reference coordinate array is missing or invalid");
            ModLog.Info("[FINEERAREFERENCE] parsedPoints=" + reference.points.Length + " parser=Newtonsoft");
            foreach (var p in reference.points)
                if (p != null && p.name != null && p.point != null && p.point.Length == 3 && !p.name.Contains("wheel") && !p.name.Contains("track") && !p.name.Contains("era") && hullTargets.TryGetValue(p.name, out var target))
                {
                    hullSourcePoints.Add(new Vector3(p.point[0], p.point[1], p.point[2]));
                    hullTargetPoints.Add(target);
                }

            Vector3 hullPosition;
            Quaternion hullRotation;
            float hullScale, hullFitError;
            int inliers;
            bool hullFitted = FineEraAlignment.FitRobust(hullSourcePoints, hullTargetPoints, out hullPosition, out hullRotation, out hullScale, out hullFitError, out inliers);
            ModLog.Info("[FINEERAFIT] matches=" + hullSourcePoints.Count + " inliers=" + inliers + " accepted=" + hullFitted + " maxErrorM=" + hullFitError.ToString("F4") + " scale=" + hullScale.ToString("F5"));
            if (hullOn && !hullFitted)
            {
                ModLog.Info("[FINEERA] hull alignment rejected; retaining original hull modules; turret installation continues");
                hullOn = false;
            }

            // Resolve original textured materials before retiring the embedded meshes.
            var materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
                if (m != null && m.name.StartsWith("t_72", StringComparison.OrdinalIgnoreCase))
                {
                    string key = m.name.Replace(" (Instance)", "");
                    if (B3ANativeMaterial.Usable(m.shader) && (!materials.ContainsKey(key) || B3ANativeMaterial.BaseMap(m) != null))
                        materials[key] = m;
                }

            int retired = 0;
            // Snapshot before spawning replacements: same-name new meshes must never
            // be caught by the delayed retirement pass.
            var legacyObjects = vehicle.GetComponentsInChildren<Transform>(true);
            Action retireLegacy = () =>
            {
                foreach (var t in legacyObjects)
                {
                    string n = t.name.ToLowerInvariant();
                    // Retire only replacement module meshes, not unrelated skirt supports.
                    bool replacement = false;
                    if (hullOn)
                        foreach (var mf in hull.GetComponentsInChildren<MeshFilter>(true))
                            if (n == mf.name.ToLowerInvariant())
                            {
                                replacement = true;
                                break;
                            }

                    if (!replacement && turretOn)
                        foreach (var mf in turret.GetComponentsInChildren<MeshFilter>(true))
                            if (n == mf.name.ToLowerInvariant())
                            {
                                replacement = true;
                                break;
                            }

                    if (!replacement)
                        continue;
                    foreach (var r in t.GetComponents<Renderer>())
                    {
                        r.enabled = false;
                        r.forceRenderingOff = true;
                    }

                    foreach (var c in t.GetComponents<Collider>())
                        c.enabled = false;
                    // RaycastColliderGroup can re-enable individual colliders on each shot.
                    // Inactive legacy objects stay outside raycasts even if that happens.
                    t.gameObject.SetActive(false);
                    ModLog.Info("[FINEERAREPLACE] disabled embedded/legacy ERA object=" + t.name);
                    retired++;
                }
            };
            int hullCount = hullOn ? Install(vehicle, hull, hullAnchor, false, materials) : 0;
            if (hullOn)
            {
                var fittedRoot = vehicle.transform.Find("B3A_FINE_ERA_HULL");
                var pose = fittedRoot.GetComponent<FineEraPose>();
                pose.Anchor = hullModel;
                pose.PositionOffset = Quaternion.Inverse(hullModel.rotation) * (hullPosition - hullModel.position);
                pose.RotationOffset = Quaternion.Inverse(hullModel.rotation) * hullRotation;
                fittedRoot.localScale = Vector3.one * (hullScale / Mathf.Abs(vehicle.transform.lossyScale.x));
                pose.Apply();
                var compositeMount = vehicle.GetComponent<HullCompositeNudge>() ?? vehicle.gameObject.AddComponent<HullCompositeNudge>();
                compositeMount.modelFrame = fittedRoot;
            }

            int turretCount = turretOn ? Install(vehicle, turret, turretAnchor, true, materials) : 0;
            if (turretOn)
            {
                var turretRoot = vehicle.transform.Find("B3A_FINE_ERA_TURRET");
                var bind = turretRoot.gameObject.AddComponent<FineEraTurretBind>();
                bind.Pivot = TurretPivot.Find(vehicle);
            }

            // Keep the old visual intact until both replacement regions have been prepared.
            retireLegacy();
            int ready = 0;
            foreach (var module in vehicle.GetComponentsInChildren<FineEraModule>(true))
                if (module.gameObject.activeInHierarchy && module.Shell != null && module.Shell.gameObject.activeInHierarchy)
                    ready++;
            ModLog.Info("[FINEERAVIS] activeModules=" + ready + " expected=" + (hullCount + turretCount) + " normalLayer=0 interiorLayer=15");
            if (ready != hullCount + turretCount)
                throw new InvalidOperationException("New ERA objects were unexpectedly deactivated during installation");
            var options = vehicle.GetComponent<B3AOptionalProtection>();
            if (turretOn && options != null && options.TurretRelikt)
                B3ATurretRelikt.Install(vehicle, vehicle.transform.Find("B3A_FINE_ERA_TURRET"));
            done.Add(vehicle.GetInstanceID());
            FineEraHitFilter.Register();
            GroupRegister.Run(vehicle.gameObject);
            ModLog.Info("[FINEERA] installed hullModules=" + hullCount + " turretModules=" + turretCount + " legacyRetired=" + retired + " K5=" + k5Ke + "/" + k5Ce + " Relikt=" + reliktKe + "/" + reliktCe + " tuning=provisional_game_RHAe angleMultiplier=off");
        }

        static bool RegionEnabled(string region)
        {
            return true;
        }

        static void ReadTuning(string path)
        { /* Accepted ERA budgets are fixed until the replaceable-component system is implemented. */
        }

        static int Install(Vehicle vehicle, GameObject prefab, Transform anchor, bool turret, Dictionary<string, Material> materials)
        {
            var root = Object.Instantiate(prefab);
            root.name = turret ? "B3A_FINE_ERA_TURRET" : "B3A_FINE_ERA_HULL";
            root.transform.SetParent(vehicle.transform, true);
            root.transform.position = anchor.position;
            root.transform.rotation = anchor.rotation;
            root.transform.localScale = Vector3.one / Mathf.Abs(vehicle.transform.lossyScale.x);
            var follower = root.AddComponent<FineEraPose>();
            follower.Anchor = anchor;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var meshes = new Dictionary<string, MeshFilter>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                meshes[mf.name] = mf;
            int count = 0;
            foreach (var item in meshes)
            {
                if (item.Key.EndsWith("_xray"))
                    continue;
                var shell = item.Value.gameObject;
                string digits = System.Text.RegularExpressions.Regex.Match(item.Key, @"\d+$").Value;
                int number = int.Parse(digits);
                string innerName = item.Key.StartsWith("ex_armor_body_") ? "ex_era_hull_" + (number + 6).ToString("D2") + "_xray" : item.Key + "_xray";
                if (!meshes.TryGetValue(innerName, out var innerFilter))
                    throw new InvalidDataException("ERA inner missing: " + innerName);
                bool relikt = !turret && number >= 39;
                string kind = relikt ? "Relikt" : "Kontakt-5";
                var shellRenderer = shell.GetComponent<Renderer>();
                var mats = shellRenderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string key = mats[i].name.Replace(" (Instance)", "");
                    if (materials.TryGetValue(key, out var original))
                        mats[i] = original;
                }

                shellRenderer.sharedMaterials = mats;
                SetupCollider(shell, item.Value.sharedMesh);
                var shellArmor = shell.AddComponent<UniformArmor>();
                shellArmor.Unit = vehicle;
                shell.AddComponent<FineEraCasing>();
                shellArmor.PrimarySabotRha = PhysicalMm;
                shellArmor.PrimaryHeatRha = PhysicalMm;
                shellArmor.AngleMatters = true;
                shellArmor.SetName(kind + " casing " + digits);
                var inner = innerFilter.gameObject;
                SetupCollider(inner, innerFilter.sharedMesh);
                var armor = inner.AddComponent<UniformArmor>();
                armor.Unit = vehicle;
                armor.AngleMatters = false;
                // Keep physical depth separate from effective RHAe so spall is not spawned half a metre past a thin cassette.
                armor.ThicknessListed = UniformArmor.ThicknessMode.ActualThickness;
                armor.PrimarySabotRha = PhysicalMm;
                armor.PrimaryHeatRha = PhysicalMm;
                armor.SecondarySabotRha = 0;
                armor.SecondaryHeatRha = 0;
                var codex = ScriptableObject.CreateInstance<ArmorCodexScriptable>();
                codex.name = "B3A_" + kind + "_game_tuning";
                codex.ArmorType = new ArmorType
                {
                    Name = kind + " reactive cassette",
                    ThicknessSource = ArmorType.RhaSource.Multipliers,
                    RhaeMultiplierKe = (relikt ? reliktKe : k5Ke) / PhysicalMm,
                    RhaeMultiplierCe = (relikt ? reliktCe : k5Ce) / PhysicalMm,
                    CanRicochet = false,
                    CanShatterLongRods = false,
                    NormalizesHits = false
                };
                ArmorMaterial.SetValue(armor, codex);
                EraFlag.SetValue(armor, true);
                armor.UndetonatedObjects = new GameObject[0];
                armor.DetonatedObjects = new GameObject[0];
                armor.SetName(kind + " ERA " + (turret ? "turret " : "hull ") + digits);
                var module = inner.AddComponent<FineEraModule>();
                module.Armor = armor;
                module.Shell = shellRenderer;
                module.InitVisuals(shell, inner);
                ModLog.Trace("[FINEERAMODULE] " + armor.Name + " shell=" + item.Key + " inner=" + innerName + " KE=" + armor.SabotRha + " CE=" + armor.HeatRha + " postDetonation=0/0 shellSeparate=18/18");
                count++;
            }

            return count;
        }

        internal static void ReliktPair(Vehicle vehicle, MeshFilter shell, MeshFilter inner)
        {
            B3AOptionalProtection.Module(vehicle, shell, inner, "Relikt", reliktKe, reliktCe, PhysicalMm);
            shell.GetComponent<UniformArmor>().SetName("Relikt turret casing " + shell.name);
        }

        static void SetupCollider(GameObject go, Mesh mesh)
        {
            go.layer = 8;
            go.tag = "Penetrable";
            if (go.GetComponent<B3AArmourMarker>() == null)
                go.AddComponent<B3AArmourMarker>();
            var c = go.GetComponent<MeshCollider>();
            if (c == null)
                c = go.AddComponent<MeshCollider>();
            c.sharedMesh = mesh;
            c.convex = false;
            c.isTrigger = false;
        }
    }

    internal sealed class FineEraCasing : MonoBehaviour
    {
    }

    internal sealed class FineEraModule : MonoBehaviour
    {
        internal UniformArmor Armor;
        internal Renderer Shell;
        Renderer physicalCasing;
        GameObject casing;
        Renderer innerXray;
        Material displayMaterial;
        bool notified;
        internal void InitVisuals(GameObject shell, GameObject inner)
        {
            B3AEraFlashPool.Prepare();
            casing = shell;
            physicalCasing = Shell;
            var normal = new GameObject("B3A_ERA_NORMAL_" + shell.name);
            normal.transform.SetParent(shell.transform, false);
            normal.layer = 0;
            normal.AddComponent<MeshFilter>().sharedMesh = shell.GetComponent<MeshFilter>().sharedMesh;
            Shell = normal.AddComponent<MeshRenderer>();
            Shell.sharedMaterials = physicalCasing.sharedMaterials;
            physicalCasing.enabled = false;
            physicalCasing.forceRenderingOff = true;
            innerXray = Display(inner, new Color(1f, .53f, .06f, .72f));
            displayMaterial = innerXray.sharedMaterial;
            inner.GetComponent<Renderer>().forceRenderingOff = true;
            LateUpdate();
        }

        static Renderer Display(GameObject source, Color tint)
        {
            var go = new GameObject("B3A_ERA_DISPLAY_" + source.name);
            go.transform.SetParent(source.transform, false);
            go.layer = 15;
            go.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            var material = new Material(Shader.Find("Standard"));
            material.color = tint;
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Mode", 2);
            material.SetInt("_SrcBlend", 5);
            material.SetInt("_DstBlend", 10);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_ALPHABLEND_ON");
            material.renderQueue = 3000;
            material.SetFloat("_Glossiness", 0);
            r.sharedMaterial = material;
            var av = go.AddComponent<AarVisual>();
            av.RenderMode = AarVisual.AarVisualRenderMode.Always;
            av.HideUntilAar = false;
            av.SwitchMaterials = false;
            av.UpdateVisibility();
            return r;
        }

        // Commit only after the replacement meshes are ready. Keep the original
        // MeshFilters as alignment landmarks. An inactive AarVisual is still
        // discoverable by viewers that activate parents during a live scan.
        internal static void RetireReplaced(Vehicle owner, List<FineEraModule> modules)
        {
            if (modules.Count == 0)
                return;
            var pieces = new HashSet<GameObject>();
            foreach (var m in modules)
            {
                pieces.Add(m.gameObject);
                var shell = m.Shell == null ? null : m.Shell.transform.parent;
                if (shell != null && shell.parent == m.transform.parent)
                    pieces.Add(shell.gameObject);
            }

            var groups = new HashSet<RaycastColliderGroup>();
            foreach (var root in VehicleArmourScope.Roots(owner.gameObject))
                foreach (var group in root.GetComponentsInChildren<RaycastColliderGroup>(true))
                    if (VanillaArmorKill.Owner(group.transform) == owner)
                        groups.Add(group);
            VanillaArmorKill.RetirePieces(groups, pieces);
            foreach (var m in modules)
            {
                m.enabled = false;
                if (m.innerXray == null)
                    continue;
                var display = m.innerXray.gameObject;
                var material = m.displayMaterial;
                m.displayMaterial = null;
                m.innerXray = null;
                display.SetActive(false);
                // Never destroy a shared model mesh or the source prefab.
                if (Application.isPlaying)
                {
                    Destroy(display);
                    Destroy(material);
                }
                else
                {
                    DestroyImmediate(display);
                    DestroyImmediate(material);
                }
            }
        }

        internal void NotifyDetonated()
        {
            if (notified || innerXray == null)
                return;
            notified = true;
            gameObject.layer = 15; // Keep the recorded AAR object, remove its spent live hit volume.
            var spent = GetComponent<Collider>();
            if (spent != null)
                spent.enabled = false;
            // Each cassette owns its state; names are never global keys shared by multiple tanks.
            innerXray.sharedMaterial.color = new Color(.35f, .24f, .12f, .55f);
            // The shell is a separate object: retiring it removes both its visual
            // and its residual steel collision, even if a collider group re-enables the collider.
            Shell.enabled = false;
            Shell.forceRenderingOff = true;
            casing.SetActive(false);
            Burst();
            ModLog.Info("[FINEERADETONATE] unit=" + Armor.Unit + " module=" + Armor.Name + " remainingKE=" + Armor.SabotRha + " remainingCE=" + Armor.HeatRha);
        }

        void Burst()
        {
            B3AEraFlashPool.Emit(transform.TransformPoint(GetComponent<MeshFilter>().sharedMesh.bounds.center));
        }

        void OnDestroy()
        {
            if (displayMaterial != null)
                Object.Destroy(displayMaterial);
            if (Armor != null && Armor.ArmorType != null)
                Object.Destroy(Armor.ArmorType);
        }

        void LateUpdate()
        {
            if (Armor == null || innerXray == null)
                return;
            if (notified)
            {
                var spent = GetComponent<Collider>();
                if (spent != null)
                    spent.enabled = false;
            }

            physicalCasing.enabled = false;
            physicalCasing.forceRenderingOff = true;
            bool xray = AarController.ShowXray || AarController.InAar;
            bool showShell = !xray && !Armor.IsDetonated;
            Shell.enabled = showShell;
            Shell.forceRenderingOff = !showShell;
            bool showInterior = xray && B3AXrayDisplay.Full;
            innerXray.enabled = showInterior;
            innerXray.forceRenderingOff = !showInterior;
        }
    }

    internal sealed class FineEraFlashCleanup : MonoBehaviour
    {
        internal Material Material;
        void OnDestroy()
        {
            if (Material != null)
                Object.Destroy(Material);
        }
    }
}

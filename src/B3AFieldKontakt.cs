using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;
using MelonLoader.Utils;

namespace B3AMod
{
    internal static class B3AFieldKontakt
    {
        static AssetBundle bundle;
        internal static void Install(Vehicle vehicle, B3AVehicleSettings settings)
        {
            string level = B3AVehicleSettings.NormalizeKontakt(settings.fieldKontakt);
            if (level == "Off")
                return;
            var frame = vehicle.transform.Find("B3A_FINE_ERA_TURRET");
            var hull = vehicle.transform.Find("B3A_FINE_ERA_HULL");
            if (frame == null || hull == null)
                throw new InvalidOperationException("Field Kontakt mounting frame missing");
            if (vehicle.transform.Find("B3A_FIELD_KONTAKT") != null)
                return;
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_field_kontakt"));
            if (bundle == null)
                throw new IOException("Field Kontakt bundle missing");
            var prefab = bundle.LoadAsset<GameObject>("assets/fieldkontakt/" + level.ToLowerInvariant() + ".prefab");
            if (prefab == null)
                throw new IOException("Field Kontakt preset missing " + level);
            GameObject root = null;
            Transform[] groups = null;
            try
            {
                B3ASpecularMaps.Load(bundle);
                root = UnityEngine.Object.Instantiate(prefab, vehicle.transform, false);
                root.name = "B3A_FIELD_KONTAKT";
                var owned = root.AddComponent<B3AOptionalPiece>();
                var materials = new Dictionary<Material, Material>();
                var meshes = root.GetComponentsInChildren<MeshFilter>(true).ToDictionary(m => m.name);
                groups = new[]
                {
                    root.transform.Find("Hull"),
                    root.transform.Find("Turret")
                };
                if (groups.Any(g => g == null))
                    throw new InvalidOperationException("Kontakt region groups missing");
                for (int i = 0; i < groups.Length; i++)
                {
                    groups[i].SetParent(i == 0 ? hull : frame, false);
                    groups[i].localRotation = Quaternion.Euler(0, -90, 0);
                    groups[i].name = "B3A_FIELD_KONTAKT_" + (i == 0 ? "HULL" : "TURRET");
                }

                root.AddComponent<B3AFieldKontaktOwner>().Groups = groups;
                foreach (var mf in meshes.Values)
                {
                    var r = mf.GetComponent<Renderer>();
                    r.sharedMaterials = r.sharedMaterials.Select(m =>
                    {
                        if (materials.TryGetValue(m, out var existing))
                            return existing;
                        var native = B3ANativeMaterial.Convert(m, vehicle.transform);
                        var copy = new Material(native)
                        {
                            name = native.name
                        };
                        SeasonFinish.Track(copy, native);
                        materials[m] = copy;
                        owned.Materials.Add(copy);
                        return copy;
                    }).ToArray();
                }

                int count = 0;
                foreach (var mf in meshes.Values)
                {
                    if (mf.name.EndsWith("_xray"))
                        continue;
                    if (mf.name.EndsWith("_bracket"))
                    {
                        B3AOptionalProtection.Steel(vehicle, mf, 3);
                        var source = mf.GetComponent<Renderer>();
                        var go = new GameObject("Field welded bracket visual");
                        go.transform.SetParent(mf.transform, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                        go.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
                        go.AddComponent<B3AKitVisual>();
                        source.enabled = false;
                        source.forceRenderingOff = true;
                    }
                    else if (meshes.TryGetValue(mf.name + "_xray", out var inner))
                    {
                        B3AOptionalProtection.Module(vehicle, mf, inner, "Kontakt-1 field reinforcement", 20, 400, 3);
                        count++;
                    }
                }

                foreach (var group in groups)
                    foreach (var collider in group.GetComponentsInChildren<Collider>(true))
                        GHPC.PhysicsHelpers.RaycastColliderGroup.AddNewColliderSetToParentGroup(collider.transform);
                GroupRegister.Run(vehicle.gameObject);
                ModLog.Info("[B3A_FIELD_KONTAKT] level=" + level + " independentModules=" + count + " originalTwoPlateInterior=1 sourceUV=1 weldedBrackets=1 existingKitsRetained=1");
            }
            catch
            {
                if (groups != null)
                    foreach (var group in groups)
                        if (group != null)
                        {
                            group.gameObject.SetActive(false);
                            UnityEngine.Object.Destroy(group.gameObject);
                        }

                if (root != null)
                {
                    root.SetActive(false);
                    UnityEngine.Object.Destroy(root);
                }

                throw;
            }
        }
    }

    internal sealed class B3AFieldKontaktOwner : MonoBehaviour
    {
        internal Transform[] Groups;
        void OnDestroy()
        {
            if (Groups != null)
                foreach (var group in Groups)
                    if (group != null)
                        Destroy(group.gameObject);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using GHPC.Vehicle;
using UnityEngine;
using Object = UnityEngine.Object;

namespace B3AMod
{
    internal static class B3ATurretRelikt
    {
        const string Name = "B3A_OPTIONAL_TURRET_RELIKT";
        static readonly int[] Front =
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            17,
            18
        };
        static AssetBundle bundle;
        // Only swap after all twenty meshes are ready. The inactive originals are
        // still alignment landmarks for FineEraTurretBind, including on mission clones.
        internal static bool Install(Vehicle owner, Transform frame)
        {
            if (frame == null)
                return false;
            if (frame.Find(Name) != null)
                return true;
            GameObject kit = null;
            var originals = new List<FineEraModule>();
            try
            {
                foreach (int id in Front)
                {
                    string key = "ex_era_turret_" + id.ToString("D2");
                    var inner = frame.Find(key + "_xray");
                    var shell = frame.Find(key);
                    var m = inner == null ? null : inner.GetComponent<FineEraModule>();
                    if (m == null || shell == null || m.Shell == null || m.Shell.transform.parent != shell || !shell.gameObject.activeSelf || !inner.gameObject.activeSelf || shell.GetComponent<MeshCollider>() == null || inner.GetComponent<MeshCollider>() == null)
                        throw new InvalidDataException("Missing base pair " + key);
                    originals.Add(m);
                }

                if (bundle == null)
                    bundle = AssetBundle.LoadFromFile(Path.Combine(Path.GetDirectoryName(typeof(FineEraInstaller).Assembly.Location), "T72B3A", "b3a_turret_relikt"));
                var prefab = bundle == null ? null : bundle.LoadAsset<GameObject>("assets/reliktfront/kit.prefab");
                if (prefab == null)
                    throw new IOException("b3a_turret_relikt missing");
                B3ASpecularMaps.Load(bundle);
                kit = Object.Instantiate(prefab, frame, false);
                kit.name = Name;
                var meshes = kit.GetComponentsInChildren<MeshFilter>(true).ToDictionary(x => x.name);
                var owned = kit.AddComponent<B3AOptionalPiece>();
                if (meshes.Count != 39 || meshes.Values.Any(x => x.sharedMesh == null || x.GetComponent<Renderer>() == null))
                    throw new InvalidDataException("Incomplete turret kit");
                var native = B3ANativeMaterial.Convert(meshes["B3A_Relikt_14"].GetComponent<Renderer>().sharedMaterial, owner.transform);
                var paint = new Material(native)
                {
                    name = native.name
                };
                SeasonFinish.Track(paint, native);
                owned.Materials.Add(paint);
                foreach (var mesh in meshes.Values)
                    mesh.GetComponent<Renderer>().sharedMaterial = paint;
                for (int i = 14; i <= 23; i++)
                {
                    string key = "B3A_Relikt_" + i;
                    FineEraInstaller.ReliktPair(owner, meshes[key], meshes[key + "_xray"]);
                }

                // Cosmetic gap fillers have no physics components. Parenting to the
                // casing also retires them with that particular visual when it is spent.
                foreach (var mesh in meshes.Values.Where(m => m.name.StartsWith("support_")))
                {
                    var shell = meshes["B3A_Relikt_" + mesh.name.Split('_')[1]];
                    mesh.transform.SetParent(shell.transform, false);
                    mesh.gameObject.AddComponent<B3AKitVisual>();
                }
            }
            catch (Exception e)
            {
                if (kit != null)
                {
                    kit.SetActive(false);
                    Object.Destroy(kit);
                }

                ModLog.Info("[B3A_TURRET_RELIKT] original front retained: " + e);
                return false;
            }

            FineEraModule.RetireReplaced(owner, originals);
            ModLog.Info("[B3A_TURRET_RELIKT] installed front=10 retainedRoof=7 owner=" + owner.GetInstanceID());
            return true;
        }
    }
}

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
    [DefaultExecutionOrder(680)]
    internal sealed class B3AFuelInterior : MonoBehaviour
    {
        static AssetBundle bundle;
        GameObject visual;
        bool done;
        float born, next;
        readonly List<Action> undo = new List<Action>();
        readonly List<Renderer> legacyFuel = new List<Renderer>();
        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3AFuelInterior>() == null)
                v.gameObject.AddComponent<B3AFuelInterior>().born = Time.time;
        }

        void LateUpdate()
        {
            if (done)
            {
                if (visual != null)
                    foreach (var r in legacyFuel)
                        if (r != null)
                        {
                            r.enabled = false;
                            r.forceRenderingOff = true;
                        }

                return;
            }

            if (Time.time - born < 8 || Time.time < next)
                return;
            next = Time.time + 1;
            var frame = transform.Find("B3A_FINE_ERA_HULL");
            if (frame == null)
                return;
            try
            {
                Install(GetComponent<Vehicle>(), frame);
                done = true;
            }
            catch (Exception e)
            {
                done = true;
                for (int i = undo.Count - 1; i >= 0; i--)
                    try
                    {
                        undo[i]();
                    }
                    catch
                    {
                    }

                undo.Clear();
                if (visual != null)
                {
                    if (Application.isPlaying)
                        Destroy(visual);
                    else
                        DestroyImmediate(visual);
                }

                ModLog.Info("[B3A_FUEL] install rolled back: " + e);
            }
        }

        internal void Install(Vehicle v, Transform frame)
        {
            if (visual != null)
                return;
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_fuel_interior"));
            if (bundle == null)
                throw new IOException("Fitted fuel bundle missing");
            var prefab = bundle.LoadAsset<GameObject>("assets/fuelinterior/fuel_interior.prefab");
            if (prefab == null || prefab.GetComponentsInChildren<MeshFilter>(true).Length != 5)
                throw new InvalidDataException("Fuel geometry incomplete");
            var targets = VehicleArmourScope.Components(v.gameObject, typeof(MeshCollider)).Cast<MeshCollider>().Where(c => c != null && c.transform.parent != null && c.transform.parent.name == "AAR").ToArray();
            var mappings = new List<Tuple<MeshFilter, MeshCollider>>();
            foreach (var source in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var target = targets.FirstOrDefault(c => c.name == source.name);
                if (target == null)
                    throw new InvalidDataException("Native fuel hit zone missing: " + source.name);
                mappings.Add(Tuple.Create(source, target));
            }

            var external = prefab.GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == "Fuel tanks");
            foreach (var c in VehicleArmourScope.Components(v.gameObject, typeof(MeshCollider)).Cast<MeshCollider>().Where(c => c != null && c.name == "Sponson Fuel Tank"))
                mappings.Add(Tuple.Create(external, c));
            var names = new HashSet<string>(prefab.GetComponentsInChildren<MeshFilter>(true).Select(m => m.name));
            foreach (var r in VehicleArmourScope.Components(v.gameObject, typeof(Renderer)).Cast<Renderer>().Where(r => r != null && (names.Contains(r.name) || r.name == "Sponson Fuel Tank")))
            {
                var saved = r;
                bool en = r.enabled, off = r.forceRenderingOff;
                undo.Add(() =>
                {
                    if (saved != null)
                    {
                        saved.enabled = en;
                        saved.forceRenderingOff = off;
                    }
                });
                legacyFuel.Add(r);
            }

            visual = Instantiate(prefab, frame, false);
            visual.name = "B3A FUEL INTERIOR";
            visual.AddComponent<B3AFuelVisual>();
            foreach (var pair in mappings)
            {
                var t = pair.Item2.transform;
                var parent = t.parent;
                var pos = t.localPosition;
                var rot = t.localRotation;
                var scale = t.localScale;
                var oldMesh = pair.Item2.sharedMesh;
                Mesh rollback = null;
                if (oldMesh != null && oldMesh.isReadable)
                {
                    rollback = new Mesh
                    {
                        name = oldMesh.name + " readable rollback",
                        indexFormat = oldMesh.indexFormat
                    };
                    rollback.vertices = oldMesh.vertices;
                    rollback.triangles = oldMesh.triangles;
                    rollback.RecalculateBounds();
                }

                var collider = pair.Item2;
                undo.Add(() =>
                {
                    if (collider != null)
                    {
                        t.SetParent(parent, false);
                        t.localPosition = pos;
                        t.localRotation = rot;
                        t.localScale = scale;
                        collider.sharedMesh = oldMesh;
                        if (collider.sharedMesh != oldMesh && rollback != null)
                            collider.sharedMesh = rollback;
                    }
                });
                t.SetParent(frame, false);
                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;
                collider.sharedMesh = pair.Item1.sharedMesh;
                var r = t.GetComponent<Renderer>();
                if (r != null)
                {
                    bool oldEnabled = r.enabled, oldOff = r.forceRenderingOff;
                    undo.Add(() =>
                    {
                        if (r != null)
                        {
                            r.enabled = oldEnabled;
                            r.forceRenderingOff = oldOff;
                        }
                    });
                    r.enabled = false;
                    r.forceRenderingOff = true;
                }
            }

            GroupRegister.Run(v.gameObject);
            ModLog.Info("[B3A_FUEL] fittedNativeHitZones=5 existingFlammableReferencesRetained=1 reserveAmmoClearances=1 xrayOnlyAmberYellow=1");
        }

        void OnDestroy()
        {
            for (int i = undo.Count - 1; i >= 0; i--)
                try
                {
                    undo[i]();
                }
                catch
                {
                }

            undo.Clear();
            if (visual != null)
            {
                if (Application.isPlaying)
                    Destroy(visual);
                else
                    DestroyImmediate(visual);
            }
        }
    }

    internal sealed class B3AFuelVisual : MonoBehaviour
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

        internal void Apply()
        {
            if (renderers == null)
                renderers = GetComponentsInChildren<Renderer>(true);
            bool show = AarController.ShowXray && B3AXrayDisplay.Full;
            foreach (var r in renderers)
                if (r != null)
                {
                    r.enabled = show;
                    r.forceRenderingOff = !show;
                }
        }
    }
}

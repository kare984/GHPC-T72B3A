using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Vehicle;
using GHPC.Equipment;
using NativeAmmoFeed = GHPC.Weapons.AmmoFeed;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(570)]
    internal sealed class B3ATurretUtilities : MonoBehaviour
    {
        static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly FieldInfo Slots = typeof(VehicleSmokeManager).GetField("_smokeSlots", F), Groups = typeof(VehicleSmokeManager).GetField("_smokeGroups", F);
        internal VehicleSmokeManager Smoke;
        internal Transform[] Mouths;
        VehicleSmokeManager.SmokeSlot[] loaded;
        bool shellsHidden;
        internal Transform Hatch, Ejection;
        internal const float SmokeRangeScale = .65f;
        float born, nextAttempt;
        bool done;
        internal static readonly Vector3 HatchPoint = new Vector3(.61813693f, 2.12418862f, -.22136333f);
        internal static readonly Vector3 HatchAxis = new Vector3(.9172162f, -.3962698f, -.0410451f).normalized;
        internal static readonly Vector3 ShellPoint = new Vector3(.47245512f, 2.00001221f, -.00986915f);
        internal static readonly Vector3 ShellAxis = new Vector3(.8012116f, .5983809f, -.0000002f).normalized;
        // Eight paired 80.7 mm open circular rims measured on bone_turret in
        // the source model. Axis is the line from each tube base to its mouth.
        internal static readonly Vector3[] TubeBack =
        {
            new Vector3(6.68406f, 51.70913f, 77.70219f),
            new Vector3(6.67817f, 56.61808f, 77.86491f),
            new Vector3(5.38646f, 61.90407f, 76.38064f),
            new Vector3(9.22259f, 52.72777f, 72.17939f),
            new Vector3(9.09666f, 57.57188f, 72.36790f),
            new Vector3(9.03296f, 62.49992f, 72.49351f),
            new Vector3(11.73713f, 56.72677f, 67.15393f),
            new Vector3(11.57724f, 61.53917f, 67.08227f)
        };
        internal static readonly Vector3[] TubeFront =
        {
            new Vector3(12.30481f, 51.28429f, 83.00836f),
            new Vector3(12.29713f, 56.67298f, 83.18947f),
            new Vector3(11.00808f, 61.80910f, 81.69912f),
            new Vector3(14.79178f, 52.66341f, 77.55480f),
            new Vector3(14.66648f, 57.50799f, 77.74330f),
            new Vector3(14.60278f, 62.43571f, 77.86918f),
            new Vector3(17.36354f, 56.99180f, 72.46436f),
            new Vector3(17.20426f, 61.80421f, 72.39215f)
        };
        internal static Vector3 Convert(Vector3 v)
        {
            return new Vector3(-v.x, v.z, -v.y) / 40f;
        }

        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3ATurretUtilities>() == null)
                v.gameObject.AddComponent<B3ATurretUtilities>().born = Time.time;
        }

        void LateUpdate()
        {
            bool hide = WorldScript.ShowingAllAarModels || GHPC.AarController.ShowXray || GHPC.AarController.InAar;
            if (loaded != null && shellsHidden != hide)
            {
                shellsHidden = hide;
                foreach (var slot in loaded)
                    if (slot.DisplayBone)
                        slot.DisplayBone.localScale = hide || slot.Rounds <= 0 ? Vector3.zero : Vector3.one;
            }

            if (done || Time.time - born < 4 || Time.time < nextAttempt)
                return;
            nextAttempt = Time.time + .5f;
            var frame = transform.Find("B3A_FINE_ERA_TURRET");
            var smoke = GetComponentInChildren<VehicleSmokeManager>(true);
            if (frame == null || smoke == null || !smoke.IsInitialized)
            {
                if (Time.time - born > 40)
                {
                    done = true;
                    ModLog.Info("[B3A_UTILITIES] native smoke manager/frame unavailable");
                }

                return;
            }

            try
            {
                Install(frame, smoke);
                done = true;
            }
            catch (Exception e)
            {
                done = true;
                ModLog.Info("[B3A_UTILITIES] installation stopped: " + e);
            }
        }

        internal void Install(Transform frame, VehicleSmokeManager smoke)
        {
            InstallSmoke(frame, smoke);
            InstallEjector(frame);
        }

        internal void InstallSmoke(Transform frame, VehicleSmokeManager smoke)
        {
            if (Mouths != null)
                return;
            var old = Slots.GetValue(smoke) as VehicleSmokeManager.SmokeSlot[];
            if (old == null || old.Length < TubeFront.Length || smoke.PoolObject == null)
                throw new InvalidOperationException("Native smoke slots/prefab unavailable");
            Smoke = smoke;
            Mouths = new Transform[TubeFront.Length];
            var slots = new VehicleSmokeManager.SmokeSlot[Mouths.Length];
            for (int i = 0; i < Mouths.Length; i++)
            {
                var axis = Convert(TubeFront[i] - TubeBack[i]).normalized;
                Mouths[i] = Anchor(frame, "B3A smoke tube mouth " + (i + 1), Convert(TubeFront[i]) + axis * .005f, Quaternion.LookRotation(axis));
                var display = CopyGrenadeVisual(smoke.PoolObject, Mouths[i]);
                slots[i] = new VehicleSmokeManager.SmokeSlot
                {
                    SpawnLocation = Mouths[i],
                    DisplayBone = display,
                    ScaleBoneToZero = true,
                    DisableVisualOnUse = false,
                    Rounds = old[i].Rounds,
                    Angle = i
                };
                if (slots[i].Rounds <= 0)
                    display.localScale = Vector3.zero;
            }

            // Original rack meshes are visuals only; the game's grenade prefab,
            // salvo timings, crew checks and pool remain the source of live rounds.
            foreach (var slot in old)
            {
                if (slot.DisplayMesh != null)
                    slot.DisplayMesh.forceRenderingOff = true;
                if (slot.DisplayBone != null)
                    foreach (var r in slot.DisplayBone.GetComponentsInChildren<Renderer>(true))
                        r.forceRenderingOff = true;
            }

            Slots.SetValue(smoke, slots);
            loaded = slots;
            var oldGroups = Groups.GetValue(smoke) as VehicleSmokeManager.SmokePattern[];
            if (oldGroups != null)
                Groups.SetValue(smoke, oldGroups.Select(g => new VehicleSmokeManager.SmokePattern { SmokePatternData = g.SmokePatternData.Where(p => p.SmokeSlotIndex < Mouths.Length).ToArray() }).Where(g => g.SmokePatternData.Length > 0).ToArray());
            ModLog.Info("[B3A_SMOKE] native grenade prefab loaded into eight measured model tubes; native salvo/crew/smoke retained");
        }

        static Transform CopyGrenadeVisual(GameObject prefab, Transform mouth)
        {
            var root = new GameObject("B3A loaded native smoke grenade").transform;
            root.SetParent(mouth, false);
            var inverse = prefab.transform.worldToLocalMatrix;
            foreach (var source in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = source.GetComponent<MeshRenderer>();
                if (source.sharedMesh == null || renderer == null || !renderer.enabled || renderer.forceRenderingOff)
                    continue;
                var child = new GameObject(source.name).transform;
                child.SetParent(root, false);
                var matrix = inverse * source.transform.localToWorldMatrix;
                child.localPosition = matrix.GetColumn(3);
                child.localRotation = matrix.rotation;
                child.localScale = matrix.lossyScale;
                child.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                child.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }

            var bounds = new Bounds();
            bool first = true;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                foreach (var corner in Corners(mf.sharedMesh.bounds))
                {
                    var point = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (first)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        first = false;
                    }
                    else
                        bounds.Encapsulate(point);
                }

            if (first)
                throw new InvalidOperationException("Native smoke grenade has no mesh");
            // Keep the native mesh dimensions. Seat its nose 3 mm below the rim;
            // loaded copies have no Rigidbody, Grenade, colliders or smoke emitters.
            root.localPosition = new Vector3(-bounds.center.x, -bounds.center.y, -bounds.max.z - .003f);
            return root;
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        internal static Transform Anchor(Transform parent, string name, Vector3 point, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = point;
            t.localRotation = rotation;
            return t;
        }

        internal void InstallEjector(Transform frame)
        {
            if (Hatch != null)
                return;
            var mesh = GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == "hatch_07");
            if (mesh == null)
                throw new InvalidOperationException("Model hatch_07 mesh unavailable");
            var parts = GetComponentsInChildren<AnimatedPart>(true).Where(p => p.name == "Ejector" || (p.StartTransform != null && p.StartTransform.parent != null && p.StartTransform.parent.name == "Ejector")).ToArray();
            if (parts.Length == 0)
                throw new InvalidOperationException("Native Ejector AnimatedPart unavailable");
            Hatch = Anchor(frame, "B3A hatch_07 source hinge", HatchPoint, Quaternion.identity);
            mesh.transform.SetParent(Hatch, true);
            var start = Anchor(frame, "B3A ejector closed", HatchPoint, Quaternion.identity);
            var end = Anchor(frame, "B3A ejector open", HatchPoint, Quaternion.AngleAxis(-100f, HatchAxis));
            foreach (var part in parts)
            {
                part.Transform = Hatch;
                part.StartTransform = start;
                part.EndTransform = end;
                part.Controller = null;
            }

            Ejection = Anchor(frame, "B3A emtr_shell", ShellPoint, Quaternion.LookRotation(ShellAxis));
            int stages = 0;
            foreach (var feed in GetComponentsInChildren<NativeAmmoFeed>(true))
                foreach (var stage in (feed.RoundCycleStages ?? new NativeAmmoFeed.ReloadStage[0]).Concat(feed.ClipReloadStages ?? new NativeAmmoFeed.ReloadStage[0]))
                {
                    if (stage.EjectedPrefab == null)
                        continue;
                    stage.EjectionForward = Ejection;
                    stage.SpinAxis = Anchor(frame, "B3A ejection torque", ShellPoint, Quaternion.LookRotation(Vector3.forward));
                    stages++;
                }

            ModLog.Info("[B3A_EJECTOR] hatch_07 authored hinge driven by native reload AnimatedPart; emtr_shell ejection stages=" + stages);
        }

        internal Vector3 Launch(int index, float distance)
        {
            var direction = Mouths[index].forward;
            float pitch = Mathf.Asin(Mathf.Clamp(direction.y, -.99f, .99f));
            // Shorten the selected native range without tilting the model's bores.
            // Range scales with velocity squared; scaling velocity directly would
            // overshoot the requested reduction.
            float speed = Mathf.Sqrt(Mathf.Abs(Physics.gravity.y * distance * SmokeRangeScale / Mathf.Max(.05f, Mathf.Sin(2 * pitch))));
            return direction * speed;
        }
    }

    [HarmonyPatch(typeof(VehicleSmokeManager), "CalculateLaunchImpulse", new Type[] { typeof(float), typeof(float), typeof(float) })]
    internal static class B3ASmokeDirection
    {
        static void Postfix(VehicleSmokeManager __instance, float angle, float distance, ref Vector3 __result)
        {
            var adapter = __instance.GetComponentInParent<B3ATurretUtilities>();
            if (adapter == null)
                adapter = __instance.transform.root.GetComponentInChildren<B3ATurretUtilities>();
            int index = Mathf.RoundToInt(angle);
            if (adapter != null && adapter.Smoke == __instance && adapter.Mouths != null && index >= 0 && index < adapter.Mouths.Length)
                __result = adapter.Launch(index, distance);
        }
    }
}

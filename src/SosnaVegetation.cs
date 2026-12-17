using System.Collections;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using Unity.Mathematics;
using GHPC.Camera;
using GHPC.Rendering;

namespace B3AMod
{
    // The native collector snapshots all cameras in LateUpdate, before the
    // stabilized pupil and turret have finished moving. Let its existing
    // on-demand path collect this one camera at the actual render boundary.
    internal static class SosnaVegetation
    {
        static object collector;
        static Camera capturedCamera;
        static int capturedFrame;
        static CamInfoCaptured snapshot;
        static EventWaitHandle registrationFence;
        static bool waitAttempted;
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            var type = AccessTools.TypeByName("GHPC.Rendering.Instancing.InstancedMeshRenderer");
            if (type == null)
            {
                ModLog.Info("[SOSNA_VEGETATION] renderer unavailable");
                return;
            }

            var cull = AccessTools.Method(type, "OnCameraPreCull");
            var prepare = AccessTools.Method(type, "PrepareAndScheduleCollection");
            if (cull == null || prepare == null || AccessTools.Field(type, "preCollectCameraList")?.FieldType != typeof(List<Camera>) || AccessTools.Field(type, "camInfosCaptured")?.FieldType != typeof(List<CamInfoCapturedSource>))
            {
                ModLog.Info("[SOSNA_VEGETATION] native collection boundary unavailable");
                return;
            }

            harmony.Patch(prepare, postfix: new HarmonyMethod(typeof(SosnaVegetation), nameof(Collected)));
            harmony.Patch(cull, prefix: new HarmonyMethod(typeof(SosnaVegetation), nameof(BeforeCull)));
            var submit = AccessTools.Method(type, "SubmitCollectedInstances");
            if (submit != null && AccessTools.Field(type, "procThreadHandleDeferredEnd")?.FieldType == typeof(EventWaitHandle) && IsCollection(type, "regLobbyIndivStatic") && IsCollection(type, "regLobbyGroupStatic") && IsCollection(type, "regLobbyIndivDynamic") && IsCollection(type, "instancesToRegisterBeforeNextCollection"))
            {
                harmony.Patch(prepare, prefix: new HarmonyMethod(typeof(SosnaVegetation), nameof(BeforePrepare)));
                harmony.Patch(submit, prefix: new HarmonyMethod(typeof(SosnaVegetation), nameof(BeforeSubmit)));
            }
            else
                ModLog.Info("[SOSNA_VEGETATION] registration guard unavailable");
            ModLog.Info("[SOSNA_VEGETATION] native camera snapshot matching installed");
        }

        static bool IsCollection(System.Type type, string name) => typeof(ICollection).IsAssignableFrom(AccessTools.Field(type, name)?.FieldType);
        static bool ActiveView(Camera camera)
        {
            if (camera == null || camera != CameraManager.MainCam)
                return false;
            var slot = CameraSlot.ActiveInstance;
            if (slot == null)
                return false;
            var owner = slot.GetComponentInParent<SosnaFireControl>(true);
            return owner != null && owner.IsInstalled && owner.IsScopeRendering;
        }

        static void BeforeCull(object __instance, Camera __0, List<Camera> ___preCollectCameraList)
        {
            if (ActiveView(__0) && NeedsCollection(__instance, __0))
                Invalidate(___preCollectCameraList, __0);
        }

        // Check the queues before the worker starts. If the previous batch is
        // still running, do not touch its queues. Only registration can add
        // keys to the mesh group dictionary, including during scene load.
        static void BeforePrepare(EventWaitHandle ___procThreadHandleDeferredEnd, ICollection ___regLobbyIndivStatic, ICollection ___regLobbyGroupStatic, ICollection ___regLobbyIndivDynamic, ICollection ___instancesToRegisterBeforeNextCollection)
        {
            bool pending = !___procThreadHandleDeferredEnd.WaitOne(0) || ___regLobbyIndivStatic.Count != 0 || ___regLobbyGroupStatic.Count != 0 || ___regLobbyIndivDynamic.Count != 0 || ___instancesToRegisterBeforeNextCollection.Count != 0;
            registrationFence = pending ? ___procThreadHandleDeferredEnd : null;
            waitAttempted = false;
        }

        // The native wait is inside the dictionary enumeration, too late for
        // deferred registrations. Bound any extra wait to once per collection.
        static bool BeforeSubmit(EventWaitHandle ___procThreadHandleDeferredEnd)
        {
            if (registrationFence != ___procThreadHandleDeferredEnd)
                return true;
            if (registrationFence.WaitOne(waitAttempted ? 0 : 100))
            {
                registrationFence = null;
                return true;
            }

            if (!waitAttempted)
                ModLog.Info("[SOSNA_VEGETATION] instance registration timed out, skipping this pass");
            waitAttempted = true;
            return false;
        }

        static void Collected(object __instance, Camera __0, List<CamInfoCapturedSource> ___camInfosCaptured)
        {
            var camera = CameraManager.MainCam;
            if (camera == null || (__0 != null && __0 != camera))
                return;
            // Read the actual collection snapshot. Callbacks can move the camera
            // between the capture and the return from PrepareAndScheduleCollection.
            capturedCamera = null;
            for (int i = 0; i < ___camInfosCaptured.Count; i++)
            {
                var item = ___camInfosCaptured[i];
                if (item.camera != camera)
                    continue;
                Remember(__instance, camera, item.camInfoCaptured);
                return;
            }
        }

        static void Remember(object instance, Camera camera, in CamInfoCaptured captured)
        {
            collector = instance;
            capturedCamera = camera;
            capturedFrame = Time.frameCount;
            snapshot = captured;
        }

        internal static void Capture(object instance, Camera camera) => Remember(instance, camera, new CamInfoCaptured(camera));
        internal static bool NeedsCollection(object instance, Camera camera)
        {
            if (collector != instance || capturedCamera != camera || capturedFrame != Time.frameCount)
                return true;
            if (camera.fieldOfView != snapshot.fieldOfView || camera.aspect != snapshot.aspect || camera.nearClipPlane != snapshot.nearClipPlane || camera.farClipPlane != snapshot.farClipPlane || camera.cullingMask != snapshot.cullingMask)
                return true;
            // InstanceCollectionParams uses L1 component deltas for both signs
            // of a quaternion. Quaternion.Angle rounds some small turns to zero.
            // Leave a small margin at the strict Burst floating point boundary.
            const float tolerance = .000999f;
            var t = camera.transform;
            float3 position = t.position;
            quaternion rotation = t.rotation;
            return !(math.csum(math.abs(position - snapshot.position)) < tolerance && (math.csum(math.abs(rotation.value - snapshot.rotation.value)) < tolerance || math.csum(math.abs(rotation.value + snapshot.rotation.value)) < tolerance));
        }

        internal static void Invalidate(IList captured, Camera camera)
        {
            if (captured != null)
                while (captured.Contains(camera))
                    captured.Remove(camera);
        }
    }
}

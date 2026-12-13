using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using GHPC.Camera;

namespace B3AMod
{
    // The native collector snapshots all cameras in LateUpdate, before the
    // stabilized pupil and turret have finished moving. Let its existing
    // on-demand path collect this one camera at the actual render boundary.
    internal static class SosnaVegetation
    {
        static FieldInfo cameras;
        static object collector;
        static Camera capturedCamera;
        static int capturedFrame;
        static Vector3 position;
        static Quaternion rotation;
        static float fov, aspect, near, far;
        static int mask;
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            var type = AccessTools.TypeByName("GHPC.Rendering.Instancing.InstancedMeshRenderer");
            var method = AccessTools.Method(type, "OnCameraPreCull");
            cameras = AccessTools.Field(type, "preCollectCameraList");
            if (method == null || cameras == null)
            {
                ModLog.Info("[SOSNA_VEGETATION] native collection boundary unavailable");
                return;
            }

            harmony.Patch(method, prefix: new HarmonyMethod(typeof(SosnaVegetation), "BeforeCull"));
            harmony.Patch(AccessTools.Method(type, "PrepareAndScheduleCollection"), postfix: new HarmonyMethod(typeof(SosnaVegetation), "Collected"));
            ModLog.Info("[SOSNA_VEGETATION] scoped on-demand native collection installed");
        }

        static void BeforeCull(object __instance, Camera cam)
        {
            var slot = CameraSlot.ActiveInstance;
            if (cam == null || cam != CameraManager.MainCam || slot == null)
                return;
            var owner = slot.GetComponentInParent<SosnaFireControl>();
            if (owner == null || !owner.IsInstalled || !owner.IsScopeRendering)
                return;
            if (!NeedsCollection(__instance, cam))
                return;
            Invalidate(cameras.GetValue(__instance) as IList, cam);
        }

        static void Collected(object __instance, Camera __0)
        {
            var camera = CameraManager.MainCam;
            if (camera != null && (__0 == null || __0 == camera))
                Capture(__instance, camera);
        }

        internal static void Capture(object instance, Camera camera)
        {
            collector = instance;
            capturedCamera = camera;
            capturedFrame = Time.frameCount;
            position = camera.transform.position;
            rotation = camera.transform.rotation;
            fov = camera.fieldOfView;
            aspect = camera.aspect;
            near = camera.nearClipPlane;
            far = camera.farClipPlane;
            mask = camera.cullingMask;
        }

        internal static bool NeedsCollection(object instance, Camera camera)
        {
            return collector != instance || capturedCamera != camera || capturedFrame != Time.frameCount || (camera.transform.position - position).sqrMagnitude > 1e-8f || Quaternion.Angle(camera.transform.rotation, rotation) > .001f || camera.fieldOfView != fov || camera.aspect != aspect || camera.nearClipPlane != near || camera.farClipPlane != far || camera.cullingMask != mask;
        }

        internal static void Invalidate(IList captured, Camera camera)
        {
            if (captured != null)
                while (captured.Contains(camera))
                    captured.Remove(camera);
        }
    }
}

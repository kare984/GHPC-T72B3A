using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Vehicle;
using GHPC.Utility;
using GHPC.Equipment;
using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(950)]
    internal sealed class B3ANativeEffects : MonoBehaviour
    {
        static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Transform port1, port2, anchor;
        bool done;
        float born, next;
        readonly List<Transform> emitters = new List<Transform>();
        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3ANativeEffects>() == null)
                v.gameObject.AddComponent<B3ANativeEffects>().born = Time.time;
        }

        void OnEnable()
        {
            if (anchor != null)
                anchor.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (anchor != null)
                anchor.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (anchor != null)
            {
                if (Application.isPlaying)
                    Destroy(anchor.gameObject);
                else
                    DestroyImmediate(anchor.gameObject);
            }
        }

        void LateUpdate()
        {
            if (done)
            {
                Sync();
                return;
            }

            if (Time.time - born < 6 || Time.time < next)
                return;
            next = Time.time + 1;
            try
            {
                Install(GetComponent<Vehicle>());
            }
            catch (Exception e)
            {
                done = true;
                ModLog.Info("[B3A_NATIVE_FX] failed: " + e);
            }
        }

        internal bool Install(Vehicle v)
        {
            var all = v.GetComponentsInChildren<Transform>(true);
            port1 = all.FirstOrDefault(t => t.name == "emtr_exhaust_01" && UnderHull(t));
            port2 = all.FirstOrDefault(t => t.name == "emtr_exhaust_02" && UnderHull(t));
            if (port1 == null || port2 == null)
                return false;
            if (anchor == null)
            {
                anchor = new GameObject("B3A native exhaust FX").transform;
                anchor.SetParent(null, false);
            }

            Sync();
            var roots = new HashSet<Transform>();
            var screens = new HashSet<Transform>();
            var vc = v.GetComponent<GHPC.NwhChassis>();
            var controller = vc != null ? vc.VehicleController : v.VehicleController;
            if (controller != null)
            {
                var effects = controller.effects;
                if (effects != null)
                    foreach (var field in effects.GetType().GetFields(F))
                    {
                        var smoke = field.GetValue(effects);
                        if (smoke == null || smoke.GetType().Name != "ExhaustSmoke")
                            continue;
                        var particles = smoke.GetType().GetField("particleSystems", F)?.GetValue(smoke) as IEnumerable;
                        if (particles != null)
                            foreach (ParticleSystem ps in particles)
                                if (ps != null)
                                    roots.Add(ParticleRoot(ps.transform));
                    }
            }

            // Also recover the built-in heat-distortion sibling, whose particle root
            // is serialized independently of NWH's smoke references.
            foreach (var ps in v.GetComponentsInChildren<ParticleSystem>(true))
                if (ps.name == "Exhaust T72")
                    roots.Add(ps.transform);
            foreach (var manager in v.GetComponentsInChildren<VehicleSmokeManager>(true))
            {
                var source = typeof(VehicleSmokeManager).GetField("_smokeScreenEmitterObject", F)?.GetValue(manager) as GameObject;
                if (source != null)
                {
                    roots.Add(source.transform);
                    screens.Add(source.transform);
                }

                var cached = typeof(VehicleSmokeManager).GetField("_smokeScreenEmitters", F)?.GetValue(manager) as ParticleSystem[];
                if (cached != null)
                    foreach (var ps in cached)
                        if (ps != null)
                        {
                            var particleRoot = ParticleRoot(ps.transform);
                            roots.Add(particleRoot);
                            screens.Add(particleRoot);
                        }
            }

            foreach (var t in roots)
            {
                if (t == anchor || t.IsChildOf(anchor))
                    continue;
                t.SetParent(anchor, true);
                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
                var size = anchor.lossyScale;
                t.localScale = new Vector3(1 / Mathf.Abs(size.x), 1 / Mathf.Abs(size.y), 1 / Mathf.Abs(size.z));
                foreach (var r in t.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    MuzzleBinder.RestoreParticleRenderer(r);
                }

                foreach (var follow in t.GetComponentsInChildren<LateFollow>(true))
                {
                    follow.FollowTarget = anchor;
                    typeof(LateFollow).GetField("_localPosShift", F)?.SetValue(follow, Vector3.zero);
                    typeof(LateFollow).GetField("_localRotShift", F)?.SetValue(follow, Quaternion.identity);
                }

                if (screens.Contains(t))
                    foreach (var ps in t.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var shape = ps.shape;
                        shape.position = Vector3.zero;
                    }

                emitters.Add(t);
            }

            foreach (var w in v.GetComponentsInChildren<GHPC.Weapons.WeaponSystem>(true))
            {
                if (w.MuzzleIdentity != null && MuzzleBinder.Ours.Contains(w))
                    MuzzleBinder.Reparent(w.MuzzleEffects, w.MuzzleIdentity);
            }

            done = roots.Count > 0;
            Sync();
            if (done)
                ModLog.Info("[B3A_NATIVE_FX] exhaustRoots=" + emitters.Count + " authoredExhaustBones=2 nativeSmokeControlsRetained=1 muzzleFlashAndBoreEvacNative=1 unitParticleScale=1");
            return done;
        }

        static Transform ParticleRoot(Transform t)
        {
            while (t.parent != null && t.parent.GetComponent<ParticleSystem>() != null)
                t = t.parent;
            return t;
        }

        static bool UnderHull(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name.IndexOf("B3A hull", StringComparison.OrdinalIgnoreCase) >= 0 || p.name.StartsWith("B3A RIGGED", StringComparison.Ordinal))
                    return true;
            return false;
        }

        internal void Sync()
        {
            if (anchor == null || port1 == null || port2 == null)
                return;
            var direction = (port1.up + port2.up).normalized;
            anchor.SetPositionAndRotation((port1.position + port2.position) * .5f, Quaternion.LookRotation(direction, transform.up));
        }
    }
}

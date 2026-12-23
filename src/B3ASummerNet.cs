using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using GHPC.Effects;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader.Utils;
using UnityEngine;

namespace B3AMod
{
    // Only the two cosmetic renderers are owned by this component. No cloth solver,
    // colliders, material instances or mutable mesh buffers are needed.
    [DefaultExecutionOrder(820)]
    internal sealed class B3ASummerNet : MonoBehaviour, IExplosionListener
    {
        const string Node = "B3A Summer Net";
        const string Folder = "assets/summernet/";
        const float Life = 1.8f;
        static readonly int Origin = Shader.PropertyToID("_Origin");
        static readonly int OriginB = Shader.PropertyToID("_OriginB");
        static readonly int GustB = Shader.PropertyToID("_GustB");
        static readonly int Gust = Shader.PropertyToID("_Gust");
        static readonly int Drift = Shader.PropertyToID("_Drift");
        static readonly int PrevDrift = Shader.PropertyToID("_PrevDrift");
        static readonly int PrevOrigin = Shader.PropertyToID("_PrevOrigin");
        static readonly int PrevOriginB = Shader.PropertyToID("_PrevOriginB");
        static readonly int PrevGust = Shader.PropertyToID("_PrevGust");
        static readonly int PrevGustB = Shader.PropertyToID("_PrevGustB");
        static readonly Vector4 Quiet = new Vector4(0, 0, 0, 2);
        struct Deformation
        {
            internal Vector4 drift, gust, source, gustB, sourceB;
            internal static Deformation Resting => new Deformation
            {
                gust = Quiet,
                gustB = Quiet
            };
        }

        Deformation hullHistory = Deformation.Resting, topHistory = Deformation.Resting;
        static readonly List<B3ASummerNet> NearbyNets = new List<B3ASummerNet>();
        static readonly Mesh[] Hulls = new Mesh[48], Tops = new Mesh[12];
        static readonly Mesh[] CloakHulls = new Mesh[48], CloakTops = new Mesh[12];
        static readonly Material[] Fabrics = new Material[2];
        static AssetBundle bundle;
        Material cloth;
        static bool unavailable;
        MeshRenderer hull, top;
        MaterialPropertyBlock properties;
        WeaponSystem[] systems;
        bool subscribed, near, shown, dirty, inertia, hasSample, cloak;
        int coverage;
        float checkAt, viewAt, sampleAt, pulseAt = -10, magnitude;
        Wave first, second, queued;
        Vector3 lastPosition, velocity, lag, springVelocity, target, forward;
        float twist, spin, turn, integratedAt;
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                if (B3APlayerPreferences.SummerNetEnabled || B3APlayerPreferences.WinterNetEnabled)
                    harmony.CreateClassProcessor(typeof(SummerNetImpact)).Patch();
            }
            catch (Exception e)
            {
                ModLog.Info("[B3A_NET] Impact effects unavailable: " + e.Message);
            }
        }

        internal static void Arm(Vehicle vehicle)
        {
            if (!vehicle || unavailable || (!B3APlayerPreferences.SummerNetEnabled && !B3APlayerPreferences.WinterNetEnabled) || vehicle.GetComponent<B3ASummerNet>())
                return;
            var net = vehicle.gameObject.AddComponent<B3ASummerNet>();
            net.cloak = IsCloak(B3APlayerPreferences.NetStyle);
            net.coverage = Level(B3APlayerPreferences.NetCoverage);
            net.inertia = B3APlayerPreferences.NetInertia;
        }

        static bool IsCloak(string value)
        {
            switch ((value ?? "").Trim().ToLowerInvariant())
            {
                case "cloak":
                case "nakidka":
                case "披风":
                case "斗篷":
                    return true;
                default:
                    return false;
            }
        }

        static int Level(string value)
        {
            switch ((value ?? "").Trim().ToLowerInvariant())
            {
                case "light":
                case "轻度":
                    return 0;
                case "standard":
                case "标准":
                    return 1;
                default:
                    return 2;
            }
        }

        static Mesh Load(Mesh[] cache, int index, string prefix)
        {
            if (!cache[index] && (cache == Tops || cache == CloakTops))
                cache[index] = SeasonFinish.Asset<Mesh>(prefix + index + ".asset");
            if (!cache[index])
                cache[index] = bundle.LoadAsset<Mesh>(Folder + prefix + index + ".asset");
            if (!cache[index])
                throw new InvalidDataException("Missing " + prefix + index);
            return cache[index];
        }

        MeshRenderer Attach(Transform frame, Mesh mesh)
        {
            Transform t = frame.Find(Node);
            if (!t)
            {
                t = new GameObject(Node, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                t.SetParent(frame, false);
                t.localRotation = Quaternion.Euler(0, -90, 0);
            }

            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.GetComponent<MeshRenderer>();
            r.sharedMaterial = cloth;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            r.SetPropertyBlock(null);
            return r;
        }

        static bool Present(Transform parent, string path)
        {
            var t = parent.Find(path);
            return t && t.gameObject.activeSelf;
        }

        void Fit(Transform h, Transform t, string preset)
        {
            if (!bundle)
                bundle = AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_summer_net"));
            if (!bundle)
                throw new IOException("Missing b3a_summer_net");
            int style = cloak ? 1 : 0;
            if (!Fabrics[style])
                Fabrics[style] = bundle.LoadAsset<Material>(Folder + (cloak ? "cloak.mat" : "leaf.mat"));
            cloth = SeasonFinish.Fabric(Fabrics[style], cloak);
            if (!cloth || !cloth.shader || !cloth.shader.isSupported)
                throw new IOException("Unsupported summer net material");
            int field = 0;
            if (Present(h, "B3A_FIELD_KONTAKT_HULL"))
            {
                switch (B3AVehicleSettings.NormalizeKontakt(preset))
                {
                    case "Light":
                        field = 1;
                        break;
                    case "Medium":
                        field = 2;
                        break;
                    case "Heavy":
                        field = 3;
                        break;
                }
            }

            int hi = coverage * 16 + field * 4 + (Present(h, "B3A_OPTIONAL_side") ? 1 : 0) + (Present(h, "B3A_OPTIONAL_front") ? 2 : 0);
            int ti = coverage * 4 + (Present(t, "B3A_FIELD_KONTAKT_TURRET") ? 2 : 0) + (Present(t, "B3A_OPTIONAL_TURRET_RELIKT") ? 1 : 0);
            Mesh a = cloak ? Load(CloakHulls, hi, "ch") : Load(Hulls, hi, "h");
            Mesh b = cloak ? Load(CloakTops, ti, "ct") : Load(Tops, ti, "t");
            hullHistory = topHistory = Deformation.Resting;
            hull = Attach(h, a);
            top = Attach(t, b);
            if (properties == null)
                properties = new MaterialPropertyBlock();
            shown = true;
            ModLog.Info("[B3A_NET] " + a.name + " " + b.name + " inertia=" + inertia + " shared material");
        }

        void Listen(bool active)
        {
            if (subscribed == active)
                return;
            subscribed = active;
            if (active)
            {
                if (systems == null || systems.Length == 0)
                    systems = GetComponentsInChildren<WeaponSystem>(true);
                foreach (var s in systems)
                    if (s)
                        s.Fired += OnFired;
                Explosions.AddListener(this);
                NearbyNets.Add(this);
            }
            else
            {
                if (systems != null)
                    foreach (var s in systems)
                        if (s)
                            s.Fired -= OnFired;
                Explosions.RemoveListener(this);
                NearbyNets.Remove(this);
            }
        }

        void OnFired(AmmoType ammo, LiveRound round)
        {
            if (top)
                Pulse(-top.transform.forward, ammo != null && ammo.Caliber < 20 ? .19f : 1f, Time.time, Vector3.zero, false);
        }

        public void OnExplosion(Vector3 worldPosition, float tntEquivalent)
        {
            Nearby(worldPosition, .94f, Time.time);
        }

        internal static void Impact(Vector3 at, bool small)
        {
            for (int i = 0; i < NearbyNets.Count; i++)
            {
                var net = NearbyNets[i];
                if (net)
                    net.Nearby(at, small ? .14f : .67f, Time.time);
            }
        }

        void Nearby(Vector3 point, float scale, float now)
        {
            if (!hull)
                return;
            Vector3 delta = hull.transform.position + Vector3.up - point;
            float square = delta.sqrMagnitude;
            if (!(square < 225))
                return;
            delta.y = 0;
            Pulse(delta.sqrMagnitude < .01f ? Vector3.up : delta.normalized, scale * (1 - square / 225f), now, point, true);
        }

        struct Wave
        {
            internal float amount, start, release;
            internal bool fading;
            internal Vector3 impulse, point;
            internal bool radial;
            internal float Weight(float time)
            {
                float age = time - start;
                if (amount <= 0 || age >= Life || age < 0)
                    return 0;
                return !fading ? 1 : 1 - Mathf.SmoothStep(0, 1, (time - release) / .075f);
            }

            internal float Remaining(float time)
            {
                return amount * Weight(time) * Mathf.Exp(-3.1f * Mathf.Max(0, time - start - .25f));
            }
        }

        // Preserve the outgoing arc when another event arrives. The third event in
        // a burst fades the weaker fold before reusing the slot. No per-event allocations.
        void Pulse(Vector3 direction, float amount, float now, Vector3 origin, bool radial)
        {
            if (!near || !(amount >= .04f))
                return;
            Wave incoming = new Wave
            {
                start = now,
                amount = amount,
                impulse = direction * amount,
                point = origin,
                radial = radial
            };
            if (first.Weight(now) == 0 && queued.amount == 0)
                first = incoming;
            else if (second.Weight(now) == 0 && queued.amount == 0)
                second = incoming;
            else
            {
                if (queued.amount != 0)
                {
                    if (amount >= queued.amount)
                        queued = incoming;
                    return;
                }

                bool fadeA = first.Remaining(now) < second.Remaining(now);
                if (amount < .65f * (fadeA ? first : second).Remaining(now))
                    return;
                if (fadeA)
                {
                    first.release = now;
                    first.fading = true;
                }
                else
                {
                    second.release = now;
                    second.fading = true;
                }

                queued = incoming;
            }

            magnitude = amount;
            pulseAt = now;
        }

        void Settle()
        {
            if (!dirty)
                return;
            hullHistory = topHistory = Deformation.Resting;
            if (hull)
                hull.SetPropertyBlock(null);
            if (top)
                top.SetPropertyBlock(null);
            dirty = false;
        }

        void Rest()
        {
            hasSample = false;
            velocity = lag = springVelocity = target = Vector3.zero;
            first = second = queued = default;
            twist = spin = turn = magnitude = 0;
            pulseAt = -10;
            Settle();
        }

        void Sample(float now, Vector3 position, Vector3 facing)
        {
            float dt = now - sampleAt;
            if (hasSample && dt < 1f / 30f - .0001f && dt >= 0)
                return;
            Vector3 travel = position - lastPosition;
            if (!hasSample || dt > .175f || dt <= 0 || travel.sqrMagnitude > 1600 * dt * dt)
            {
                lag = springVelocity = velocity = target = Vector3.zero;
                twist = spin = turn = 0;
                integratedAt = now;
            }
            else
            {
                Vector3 v = Vector3.Lerp(velocity, travel / dt, 1 - Mathf.Exp(-10 * dt));
                target = Vector3.ClampMagnitude((velocity - v) * (.0108f / dt) - v * .0024f, .126f);
                target.y *= .42f;
                turn = Mathf.Clamp(Vector3.Cross(forward, facing).y * .042f / dt, -.039f, .039f);
                velocity = v;
            }

            hasSample = true;
            sampleAt = now;
            lastPosition = position;
            forward = facing;
        }

        void Integrate(float now)
        {
            // A closed-form, underdamped spring between samples. Even a 144 Hz camera
            // receives a smooth trajectory; accelerations are still sampled at most 30 Hz.
            float dt = now - integratedAt;
            if (dt <= 0)
                return;
            integratedAt = now;
            float decay = cloak ? 6.0f : 5.1f, frequency = cloak ? 6.5f : 9.55f;
            float k = frequency * frequency + decay * decay;
            float exponent = Mathf.Exp(-decay * dt);
            float ec = exponent * Mathf.Cos(frequency * dt), es = exponent * Mathf.Sin(frequency * dt) / frequency;
            float a = ec + decay * es, b = ec - decay * es;
            Vector3 offset = lag - target;
            lag = target + offset * a + springVelocity * es;
            springVelocity = springVelocity * b - offset * (k * es);
            float previous = twist - turn;
            twist = turn + previous * a + spin * es;
            spin = spin * b - previous * (k * es);
        }

        static void ReadWave(Transform frame, Wave wave, float time, out Vector4 force, out Vector4 origin)
        {
            float weight = wave.Weight(time);
            if (weight <= 0)
            {
                force = Quiet;
                origin = Vector4.zero;
                return;
            }

            Vector3 v = frame.InverseTransformDirection(wave.impulse) * weight;
            Vector3 p = wave.radial ? frame.InverseTransformPoint(wave.point) : Vector3.zero;
            force = new Vector4(v.x, v.y, v.z, time - wave.start);
            origin = new Vector4(p.x, p.y, p.z, wave.radial ? 1 : 0);
        }

        // Keep the two renderers' last rendered poses separate. Reconstruct both
        // frames in the velocity pass without CPU vertex updates or extra cameras.
        void Send(MeshRenderer r, float now, ref Deformation previous)
        {
            Transform frame = r.transform;
            Vector3 d = frame.InverseTransformDirection(lag);
            Deformation current = new Deformation
            {
                drift = new Vector4(d.x, d.y, d.z, twist)
            };
            ReadWave(frame, first, now, out current.gust, out current.source);
            ReadWave(frame, second, now, out current.gustB, out current.sourceB);
            properties.SetVector(Drift, current.drift);
            properties.SetVector(Gust, current.gust);
            properties.SetVector(GustB, current.gustB);
            properties.SetVector(Origin, current.source);
            properties.SetVector(OriginB, current.sourceB);
            properties.SetVector(PrevDrift, previous.drift);
            properties.SetVector(PrevGust, previous.gust);
            properties.SetVector(PrevGustB, previous.gustB);
            properties.SetVector(PrevOrigin, previous.source);
            properties.SetVector(PrevOriginB, previous.sourceB);
            r.SetPropertyBlock(properties);
            previous = current;
        }

        void Step(float now)
        {
            if (inertia)
            {
                if (target.sqrMagnitude + lag.sqrMagnitude + springVelocity.sqrMagnitude > .00000001f || Mathf.Abs(turn) + Mathf.Abs(twist) + Mathf.Abs(spin) > .00005f)
                    Integrate(now);
                else
                    integratedAt = now;
                if (!hasSample || now < sampleAt || now - sampleAt >= 1f / 30f - .0001f)
                {
                    var frame = hull.transform;
                    Sample(now, frame.position, frame.forward);
                }
            }

            if (queued.amount > 0 && (first.Weight(now) == 0 || second.Weight(now) == 0))
            {
                queued.start = now;
                if (first.Weight(now) == 0)
                    first = queued;
                else
                    second = queued;
                queued = default;
            }

            if (first.Weight(now) == 0 && second.Weight(now) == 0)
            {
                magnitude = 0;
                if (lag.sqrMagnitude < .00000004f && Mathf.Abs(twist) < .00008f)
                {
                    Settle();
                    return;
                }
            }

            Send(hull, now, ref hullHistory);
            Send(top, now, ref topHistory);
            dirty = true;
        }

        void View(float square, bool inspecting)
        {
            bool selected = SeasonFinish.Winter ? B3APlayerPreferences.WinterNetEnabled : B3APlayerPreferences.SummerNetEnabled;
            var fabric = SeasonFinish.Fabric(Fabrics[cloak ? 1 : 0], cloak);
            if (fabric && cloth != fabric)
                hull.sharedMaterial = top.sharedMaterial = cloth = fabric;
            bool draw = selected && !inspecting && square < (shown ? 420f * 420f : 380f * 380f);
            if (shown != draw || hull.enabled != draw || top.enabled != draw)
            {
                hull.enabled = top.enabled = draw;
                hull.forceRenderingOff = top.forceRenderingOff = !draw;
                shown = draw;
            }

            bool animate = draw && square < (near ? 115f * 115f : 100f * 100f);
            if (!animate && near)
                Rest();
            near = animate;
            Listen(animate);
        }

        void LateUpdate()
        {
            float real = Time.unscaledTime;
            if (!hull || !top)
            {
                if (subscribed)
                {
                    Listen(false);
                    Rest();
                    near = false;
                }

                if (real < checkAt)
                    return;
                checkAt = real + .37f;
                var kit = GetComponent<B3AOptionalProtection>();
                if (!kit || !kit.Ready)
                    return;
                var h = transform.Find("B3A_FINE_ERA_HULL");
                var t = transform.Find("B3A_FINE_ERA_TURRET");
                if (!h || !t)
                    return;
                if (unavailable)
                {
                    enabled = false;
                    return;
                }

                try
                {
                    Fit(h, t, kit.FieldPreset);
                    viewAt = 0;
                }
                catch (Exception e)
                {
                    unavailable = true;
                    enabled = false;
                    ModLog.Info("[B3A_NET] Decorative net skipped: " + e.Message);
                    return;
                }
            }

            bool inspecting = WorldScript.ShowingAllAarModels || AarController.ShowXray || AarController.InAar;
            if (real >= viewAt || (inspecting && shown))
            {
                viewAt = real + .21f;
                var camera = GHPC.Camera.CameraManager.MainCam;
                View(camera ? (camera.transform.position - hull.transform.position).sqrMagnitude : 0, inspecting);
            }

            if (!near || (!inertia && magnitude == 0 && !dirty))
                return;
            if (Time.deltaTime <= 0)
            {
                // A paused simulation may still have a moving camera.
                if (dirty)
                {
                    Send(hull, Time.time, ref hullHistory);
                    Send(top, Time.time, ref topHistory);
                }

                return;
            }

            if (!hull.isVisible && !top.isVisible)
            {
                if (hasSample || dirty || magnitude > 0)
                    Rest();
                return;
            }

            Step(Time.time);
        }

        void OnEnable()
        {
            viewAt = checkAt = 0;
        }

        void OnDisable()
        {
            Listen(false);
            Rest();
            near = shown = false;
            if (hull)
                hull.enabled = false;
            if (top)
                top.enabled = false;
        }

        void OnDestroy()
        {
            if (hull)
                Destroy(hull.gameObject);
            if (top)
                Destroy(top.gameObject);
        }
    }

    [HarmonyPatch(typeof(ParticleEffectsManager), "CreateImpactEffectOfType")]
    internal static class SummerNetImpact
    {
        static void Postfix(AmmoType __0, Vector3 __4)
        {
            B3ASummerNet.Impact(__4, __0 != null && __0.Caliber < 20);
        }
    }
}

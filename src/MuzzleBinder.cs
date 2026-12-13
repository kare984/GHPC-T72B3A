using UnityEngine;
using System;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Weapons;

namespace B3AMod
{
    /// <summary>
    /// Puts the game's muzzle transforms on OUR gun meshes.
    ///
    /// The round direction is `MuzzleIdentity.forward` and the flash is instantiated at
    /// `MuzzleIdentity.position/rotation` (decompiled WeaponSystem), so both the position AND the orientation
    /// of that transform matter. The muzzle node therefore lives as a child of our barrel mesh at the bore
    /// centre, and its axes are re-aligned to the live barrel axis every frame - the barrel elevates after
    /// build time, and a stale orientation is what sent rounds into the ground in front of the tank.
    ///
    /// Binding covers both muzzle sources the game has: WeaponSystem._muzzleIdentity (private) and any other
    /// component exposing a MuzzleIdentity field.
    /// </summary>
    [DefaultExecutionOrder(650)]
    public class MuzzleBinder : MonoBehaviour
    {
        public Transform vehicleRoot;
        public Transform turret;
        private Transform mainMuzzle, coaxMuzzle;
        private Transform mainBarrel, coaxBarrel;
        private Vector3 mainTipL, mainRearL, coaxTipL, coaxRearL;
        private bool done;
        private float started;
        private float lastAimLog;
        /// <summary>weapons that belong to OUR vehicle (bound by this component). FireProbe uses it to avoid
        /// touching other vehicles' muzzles.</summary>
        public static bool FallbackScan = false;
        public static readonly System.Collections.Generic.HashSet<WeaponSystem> Ours = new System.Collections.Generic.HashSet<WeaponSystem>();
        /// <summary>clear the static registry on scene reload: the weapons belong to the destroyed scene</summary>
        public static void ResetStatics()
        {
            Ours.Clear();
        }

        private readonly List<WeaponSystem> boundWeapons = new List<WeaponSystem>();
        private readonly List<bool> weaponIsMain = new List<bool>();
        private readonly List<Transform> boundMuzzles = new List<Transform>();
        private void Start()
        {
            started = Time.time;
        }

        private void LateUpdate()
        {
            AimAlongBarrel(mainMuzzle, mainBarrel, mainTipL, mainRearL);
            AimAlongBarrel(coaxMuzzle, coaxBarrel, coaxTipL, coaxRearL);
            DriveWeaponMuzzles();
            if (done || vehicleRoot == null || turret == null)
                return;
            if (Time.time - started < 1.5f)
                return;
            var owner = vehicleRoot.GetComponent<GHPC.Vehicle.Vehicle>();
            var managers = vehicleRoot.GetComponentsInChildren<WeaponsManager>(true);
            WeaponsManager wm = null;
            foreach (var candidate in managers)
                if (candidate.GetComponentInParent<GHPC.Vehicle.Vehicle>(true) == owner)
                {
                    wm = candidate;
                    break;
                }

            if (owner == null || wm == null || wm.Weapons == null)
                return;
            done = true;
            mainMuzzle = BuildMuzzle("gun_barrel", "MainMuzzle", out mainBarrel, out mainTipL, out mainRearL);
            coaxMuzzle = BuildMuzzle("bone_mg_gun_twin", "CoaxMuzzle", out coaxBarrel, out coaxTipL, out coaxRearL);
            ModLog.Trace("[Muzzle] main=" + (mainMuzzle != null ? mainMuzzle.position.ToString("F2") : "null") + " coax=" + (coaxMuzzle != null ? coaxMuzzle.position.ToString("F2") : "null"));
            if (mainMuzzle == null || coaxMuzzle == null)
            {
                done = false;
                started = Time.time;
                return;
            }

            // several vehicles share the scene: bind the weapons manager nearest to OUR turret, otherwise
            // the muzzle gets written on another tank and ours keeps the stock (downward) transform
            ModLog.Trace("[Muzzle] weaponsManager=" + (wm != null ? wm.name : "null") + " ownerScoped=1");
            if (wm != null && wm.Weapons != null)
            {
                FieldInfo fi = typeof(WeaponSystem).GetField("_muzzleIdentity", BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var info in wm.Weapons)
                {
                    if (info == null || info.Weapon == null)
                        continue;
                    string role = info.Role.ToString();
                    Transform target = role.IndexOf("Coax", StringComparison.OrdinalIgnoreCase) >= 0 ? coaxMuzzle : role.IndexOf("Main", StringComparison.OrdinalIgnoreCase) >= 0 ? mainMuzzle : null;
                    if (target == null)
                    {
                        ModLog.Trace("[Muzzle] " + info.Name + " role=" + role + " skipped");
                        continue;
                    }

                    if (fi != null)
                        fi.SetValue(info.Weapon, target);
                    boundWeapons.Add(info.Weapon);
                    if (info.Weapon != null)
                        Ours.Add(info.Weapon);
                    weaponIsMain.Add(role.IndexOf("Coax", StringComparison.OrdinalIgnoreCase) < 0);
                    boundMuzzles.Add(target);
                    if (info.Weapon.MultiBarrels != null)
                    {
                        for (int bi = 0; bi < info.Weapon.MultiBarrels.Length; bi++)
                        {
                            var b = info.Weapon.MultiBarrels[bi];
                            if (ReferenceEquals(b, null))
                                continue;
                            b.MuzzleIdentity = target;
                            Reparent(b.MuzzleEffects, target);
                            info.Weapon.MultiBarrels[bi] = b;
                        }
                    }

                    Reparent(info.Weapon.MuzzleEffects, target);
                    ModLog.Trace("[Muzzle] WeaponSystem " + info.Name + " role=" + role + " -> " + target.name);
                }
            }

            int scanned = 0, bound = 0;
            Vector3 hullPos = vehicleRoot.position;
            // The WeaponsManager lookup above already binds main + coax. This whole-scene MonoBehaviour scan is a
            // FALLBACK for unregistered weapons, and it is what crashed the loader on a mission restart (the
            // enumeration itself throws while the previous scene is torn down). Off unless explicitly needed.
            if (FallbackScan)
                foreach (var mb in SceneGate.All<MonoBehaviour>())
                {
                    // during a mission restart the enumeration can hand back objects that are already being
                    // destroyed; reading gameObject on those throws and used to crash the loader
                    try
                    {
                        if (mb == null || mb.gameObject == null || !mb.gameObject.scene.IsValid())
                            continue;
                    }
                    catch
                    {
                        continue;
                    }

                    if (Vector3.Distance(mb.transform.position, hullPos) > 30f)
                        continue;
                    scanned++;
                    Type t = mb.GetType();
                    FieldInfo f = t.GetField("MuzzleIdentity", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (f == null || f.FieldType != typeof(Transform))
                        continue;
                    string label = (t.Name + " " + mb.name).ToLowerInvariant();
                    Transform target = (label.Contains("mg") || label.Contains("machine") || label.Contains("coax")) ? coaxMuzzle : mainMuzzle;
                    if (target == null)
                        continue;
                    f.SetValue(mb, target);
                    bound++;
                    ModLog.Trace("[Muzzle] " + t.Name + " '" + mb.name + "' -> " + target.name);
                }

            ModLog.Trace("[Muzzle] scanned=" + scanned + " fieldBound=" + bound);
        // removed probe: FireProbe.Apply();
        }

        private string WeaponInternals()
        {
            if (boundWeapons.Count == 0)
                return "none";
            var ws = boundWeapons[0];
            var t = typeof(WeaponSystem);
            var fiMulti = t.GetField("_isMultiBarrel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var fiIdx = t.GetField("_multiBarrelIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var fiMuz = t.GetField("_muzzleIdentity", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            bool multi = fiMulti != null && (bool)fiMulti.GetValue(ws);
            int idx = fiIdx != null ? (int)fiIdx.GetValue(ws) : -1;
            var single = fiMuz != null ? fiMuz.GetValue(ws) as Transform : null;
            var sb = new System.Text.StringBuilder("[Muzzle] internals multi=" + multi + " idx=" + idx);
            sb.Append(" field=").Append(single != null ? Pitch(single) : "null");
            if (ws.MultiBarrels != null)
                for (int i = 0; i < ws.MultiBarrels.Length; i++)
                {
                    var b = ws.MultiBarrels[i];
                    if (ReferenceEquals(b, null))
                    {
                        sb.Append(" B").Append(i).Append("=null");
                        continue;
                    }

                    var m = b.MuzzleIdentity;
                    sb.Append(" B").Append(i).Append("=").Append(m != null ? m.name + "/" + Pitch(m) : "null");
                }

            return sb.ToString();
        }

        private static string Pitch(Transform t)
        {
            return (Mathf.Asin(Mathf.Clamp(t.forward.y, -1f, 1f)) * Mathf.Rad2Deg).ToString("F1");
        }

        private void DriveWeaponMuzzles()
        {
            // use the ONE trusted barrel sample measured by GunBarrelFollow (its kCur matches target)
            var gun = GetComponent<GunBarrelFollow>();
            if (gun != null && gun.BarrelWorldDir.sqrMagnitude > 0.5f)
            {
                Vector3 b2 = gun.BarrelTipWorld;
                Vector3 d2 = gun.BarrelWorldDir;
                Vector3 f2 = Vector3.ProjectOnPlane(turret.forward, Vector3.up).normalized;
                if (Vector3.Dot(d2, f2) < 0f)
                    d2 = -d2;
                Quaternion r2 = Quaternion.LookRotation(d2, turret.up);
                // ONLY the main gun rides the main barrel; the coax keeps its own muzzle (it used to be
                // dragged to the main muzzle every frame, which is why coax rounds left the main gun)
                for (int i = 0; i < boundWeapons.Count; i++)
                {
                    if (!weaponIsMain[i])
                        continue;
                    Transform m = null;
                    try
                    {
                        m = boundWeapons[i].MuzzleIdentity;
                    }
                    catch
                    {
                    }

                    if (m == null)
                        m = i < boundMuzzles.Count ? boundMuzzles[i] : null;
                    if (m == null)
                        continue;
                    m.position = b2;
                    m.rotation = r2;
                }

                DriveCoaxMuzzle();
                return;
            }

            if (mainBarrel == null)
                return;
            Vector3 a = mainBarrel.TransformPoint(mainRearL);
            Vector3 b = mainBarrel.TransformPoint(mainTipL);
            Vector3 dir = b - a;
            if (dir.sqrMagnitude < 1e-6f)
                return;
            dir.Normalize();
            Vector3 fwdRef = Vector3.ProjectOnPlane(turret.forward, Vector3.up).normalized;
            if (Vector3.Dot(dir, fwdRef) < 0f)
                dir = -dir;
            Quaternion rot = Quaternion.LookRotation(dir, turret.up);
            for (int i = 0; i < boundWeapons.Count; i++)
            {
                if (!weaponIsMain[i])
                    continue;
                Transform m = null;
                try
                {
                    m = boundWeapons[i].MuzzleIdentity;
                }
                catch
                {
                }

                if (m == null)
                    m = i < boundMuzzles.Count ? boundMuzzles[i] : null;
                if (m == null)
                    continue;
                m.position = b; // bore centre, live barrel tip
                m.rotation = rot; // exactly along the barrel axis
            }

            DriveCoaxMuzzle();
        }

        /// <summary>the coax muzzle follows the coax mesh itself, never the main barrel</summary>
        private void DriveCoaxMuzzle()
        {
            if (coaxMuzzle == null || coaxBarrel == null)
                return;
            Vector3 a = coaxBarrel.TransformPoint(coaxRearL);
            Vector3 b = coaxBarrel.TransformPoint(coaxTipL);
            Vector3 dir = b - a;
            if (dir.sqrMagnitude < 1e-6f)
                return;
            dir.Normalize();
            Vector3 fwdRef = Vector3.ProjectOnPlane(turret.forward, Vector3.up).normalized;
            if (Vector3.Dot(dir, fwdRef) < 0f)
                dir = -dir;
            var sight = GetComponentInParent<SosnaFireControl>();
            for (int i = 0; i < boundWeapons.Count; i++)
            {
                if (weaponIsMain[i])
                    continue;
                Transform m = null;
                try
                {
                    m = boundWeapons[i].MuzzleIdentity;
                }
                catch
                {
                }

                if (m == null)
                    m = i < boundMuzzles.Count ? boundMuzzles[i] : null;
                if (m == null)
                    continue;
                if (sight != null && sight.CoaxSolution(boundWeapons[i], b, out var solution))
                    dir = solution;
                m.position = b;
                m.rotation = Quaternion.LookRotation(dir, turret.up);
            }
        }

        private void AimAlongBarrel(Transform muzzle, Transform barrel, Vector3 tipL, Vector3 rearL)
        {
            if (muzzle == null || barrel == null)
                return;
            Vector3 a = barrel.TransformPoint(rearL);
            Vector3 b = barrel.TransformPoint(tipL);
            Vector3 dir = b - a;
            if (dir.sqrMagnitude < 1e-6f)
                return;
            dir.Normalize();
            // must point along the turret's forward, otherwise rounds fly down or backwards
            Vector3 fwdRef = Vector3.ProjectOnPlane(turret.forward, Vector3.up).normalized;
            if (Vector3.Dot(dir, fwdRef) < 0f)
                dir = -dir;
            muzzle.rotation = Quaternion.LookRotation(dir, turret.up);
            if (Time.time > lastAimLog + 3f)
            {
                lastAimLog = Time.time;
                var wm = boundWeapons.Count > 0 ? boundWeapons[0].MuzzleIdentity : null;
                ModLog.Trace(WeaponInternals());
                ModLog.Trace("[Muzzle] weaponPitch=" + (wm != null ? (Mathf.Asin(Mathf.Clamp(wm.forward.y, -1f, 1f)) * Mathf.Rad2Deg).ToString("F1") : "-"));
                ModLog.Trace("[Muzzle] aim dir=" + dir.ToString("F2") + " pitch=" + (Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg).ToString("F1") + " dotFwd=" + Vector3.Dot(dir, fwdRef).ToString("F2") + " node=" + muzzle.name);
            }
        }

        private Transform BuildMuzzle(string rendererName, string nodeName, out Transform barrelOut, out Vector3 tipOut, out Vector3 rearOut)
        {
            barrelOut = null;
            tipOut = Vector3.zero;
            rearOut = Vector3.zero;
            // Binding runs before the periodic material pass. Load readable surfaces
            // now so an unreadable coax mesh cannot silently retain the stock muzzle.
            B3ATextures.Load();
            Transform barrel = null;
            foreach (var r in turret.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (r.name.ToLowerInvariant() == rendererName.ToLowerInvariant())
                {
                    barrel = r.transform;
                    break;
                }
            }

            if (barrel == null)
            {
                ModLog.Trace("[Muzzle] no renderer " + rendererName);
                return null;
            }

            Mesh m = null;
            var mf = barrel.GetComponent<MeshFilter>();
            if (mf != null)
                m = mf.sharedMesh;
            else
            {
                var smr = barrel.GetComponent<SkinnedMeshRenderer>();
                if (smr != null)
                    m = smr.sharedMesh;
            }

            if (m != null)
            {
                var prepared = B3ATextures.PrepareSurface(m);
                if (prepared != m)
                {
                    if (mf != null)
                        mf.sharedMesh = prepared;
                    else
                        barrel.GetComponent<SkinnedMeshRenderer>().sharedMesh = prepared;
                    m = prepared;
                }
            }

            if (m == null)
            {
                ModLog.Trace("[Muzzle] no mesh " + rendererName + "; native muzzle retained");
                return null;
            }

            float best = float.MinValue, worst = float.MaxValue;
            Vector3 tip = Vector3.zero, rear = Vector3.zero;
            foreach (var v in m.isReadable ? m.vertices : new Vector3[0])
            {
                Vector3 w = barrel.TransformPoint(v);
                Vector3 flat = w - turret.position;
                flat.y = 0f;
                float d = flat.magnitude;
                if (d > best)
                {
                    best = d;
                    tip = v;
                }

                if (d < worst)
                {
                    worst = d;
                    rear = v;
                }
            }

            // centre on the bore: average the vertices at the tip plane
            Vector3 axisProbe = (tip - rear).normalized;
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var v in m.isReadable ? m.vertices : new Vector3[0])
                if (Vector3.Dot(v - tip, axisProbe) > -0.02f)
                {
                    sum += v;
                    n++;
                }

            if (n > 0)
                tip = sum / n;
            if (!BoreGeometry.Sample(barrel, turret.forward, out tip, out rear))
                return null;
            Vector3 axisLocal = (tip - rear).normalized;
            Vector3 axisWorld = barrel.TransformDirection(axisLocal);
            // parent to the TURRET, not the barrel: a child of the barrel gets its world rotation
            // overwritten by the parent each frame, which is why the muzzle axes never matched
            var existing = turret.Find(nodeName);
            var go = existing != null ? existing.gameObject : new GameObject(nodeName);
            go.transform.SetParent(turret, false);
            go.transform.position = barrel.TransformPoint(tip);
            go.transform.rotation = Quaternion.LookRotation(axisWorld, turret.up);
            ModLog.Trace("[Muzzle] build " + nodeName + " renderer=" + barrel.name + " localTip=" + tip.ToString("F2"));
            barrelOut = barrel;
            tipOut = tip;
            rearOut = rear;
            return go.transform;
        }

        internal static void RestoreDistortionLayer(ParticleSystemRenderer r)
        {
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.StartsWith("Distort", StringComparison.OrdinalIgnoreCase))
                r.gameObject.layer = 26;
        }

        internal static bool SimulationOnly(ParticleSystemRenderer r)
        {
            return r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.IndexOf("The Visual Engine/Elements/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static void RestoreParticleRenderer(ParticleSystemRenderer r)
        {
            if (r == null)
                return;
            if (SimulationOnly(r))
            {
                r.enabled = false;
                r.forceRenderingOff = true;
                return;
            }

            RestoreDistortionLayer(r);
            r.enabled = true;
            r.forceRenderingOff = false;
        }

        internal static void DisableMuzzleDistortion(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null || r.sharedMaterial.shader == null || !r.sharedMaterial.shader.name.StartsWith("Distort", StringComparison.OrdinalIgnoreCase))
                    continue;
                var ps = r.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    var emission = ps.emission;
                    emission.enabled = false;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                r.enabled = false;
                r.forceRenderingOff = true;
                r.gameObject.SetActive(false);
            }
        }

        internal static void Reparent(ParticleSystem[] effects, Transform muzzle)
        {
            if (effects == null)
                return;
            // The barrel is imported at 1/40 scale. Particle effects use metres;
            // a unit-scale anchor avoids shrinking every native flash/smoke jet.
            var anchor = muzzle.Find("B3A native muzzle FX");
            if (anchor == null)
            {
                anchor = new GameObject("B3A native muzzle FX").transform;
                anchor.SetParent(muzzle, false);
            }

            anchor.localPosition = Vector3.zero;
            anchor.localRotation = Quaternion.identity;
            var scale = muzzle.lossyScale;
            anchor.localScale = new Vector3(1 / Mathf.Max(.0001f, Mathf.Abs(scale.x)), 1 / Mathf.Max(.0001f, Mathf.Abs(scale.y)), 1 / Mathf.Max(.0001f, Mathf.Abs(scale.z)));
            var roots = new HashSet<Transform>();
            foreach (var ps in effects)
            {
                if (ps == null)
                    continue;
                var root = ps.transform;
                while (root.parent != null && root.parent.GetComponent<ParticleSystem>() != null)
                    root = root.parent;
                roots.Add(root);
            }

            foreach (var root in roots)
            {
                var size = root.lossyScale;
                root.SetParent(anchor, false);
                root.localPosition = Vector3.zero;
                root.localRotation = Quaternion.identity;
                root.localScale = size;
                foreach (var r in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    RestoreParticleRenderer(r);
                }

                DisableMuzzleDistortion(root);
            }
        }

        internal void RefreshForShot()
        {
            if (!done)
                return;
            turret.GetComponent<GunBarrelFollow>()?.RefreshForShot();
            // Sample the live mesh transform now, including shots between LateUpdate calls.
            if (mainMuzzle != null && mainBarrel != null)
            {
                mainMuzzle.position = mainBarrel.TransformPoint(mainTipL);
                AimAlongBarrel(mainMuzzle, mainBarrel, mainTipL, mainRearL);
            }

            DriveCoaxMuzzle();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(WeaponSystem), "Fire")]
    internal static class B3AMuzzleBeforeFire
    {
        static void Postfix(WeaponSystem __instance, bool __result)
        {
            if (!MuzzleBinder.Ours.Contains(__instance))
                return;
            __instance.GetComponentInParent<GHPC.Vehicle.Vehicle>(true)?.GetComponent<SosnaFireControl>()?.TraceShot(__instance, __result);
        }

        static void Prefix(WeaponSystem __instance)
        {
            if (!MuzzleBinder.Ours.Contains(__instance))
                return;
            var owner = __instance.GetComponentInParent<GHPC.Vehicle.Vehicle>(true);
            if (owner == null)
                return;
            foreach (var binder in owner.GetComponentsInChildren<MuzzleBinder>(true))
                binder.RefreshForShot();
        }
    }
}

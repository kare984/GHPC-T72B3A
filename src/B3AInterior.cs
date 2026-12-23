using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using GHPC.Weaponry;
using GHPC.PhysicsHelpers;
using UnityEngine;

namespace B3AMod
{
    // A source-space interior: every mesh is exported from the isolated interior,
    // in the same metric frame as Fine ERA. No source .blend is modified.
    [DefaultExecutionOrder(450)]
    internal sealed class B3AInterior : MonoBehaviour
    {
        static AssetBundle bundle;
        Vehicle vehicle;
        Transform hullFrame, turretFrame, gunFrame, trunnion, hullGroup, turretGroup;
        readonly Dictionary<string, MeshFilter> parts = new Dictionary<string, MeshFilter>();
        readonly List<Renderer> legacy = new List<Renderer>();
        readonly List<AmmoLink> ammo = new List<AmmoLink>();
        readonly List<Action> undo = new List<Action>();
        float born, nextAmmo;
        bool installed, failed, kordReady;
        internal static void Arm(Vehicle v)
        {
            if (v == null || v.GetComponent<B3AInterior>() != null)
                return;
            var c = v.gameObject.AddComponent<B3AInterior>();
            c.vehicle = v;
            c.born = Time.time;
        }

        Transform Find(string suffix)
        {
            foreach (var root in VehicleArmourScope.Roots(vehicle.gameObject))
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (Path(t).EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        return t;
            return null;
        }

        static string Path(Transform t)
        {
            string s = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }

            return s;
        }

        void LateUpdate()
        {
            if (failed)
                return;
            if (!installed)
            {
                if (Time.time - born < 2f)
                    return;
                hullFrame = Find("B3A_FINE_ERA_HULL");
                turretFrame = Find("B3A_FINE_ERA_TURRET");
                trunnion = Find("GunTrunnion");
                if (hullFrame == null || turretFrame == null || trunnion == null)
                {
                    if (Time.time - born > 25)
                    {
                        failed = true;
                        ModLog.Info("[B3AINTERIOR] missing placement frame; stock interior retained");
                    }

                    return;
                }

                var pending = turretFrame.GetComponent<FineEraTurretBind>();
                if (pending != null && pending.enabled)
                    return;
                try
                {
                    Install();
                    installed = true;
                    undo.Clear();
                }
                catch (Exception e)
                {
                    failed = true;
                    for (int i = undo.Count - 1; i >= 0; i--)
                        try
                        {
                            undo[i]();
                        }
                        catch
                        {
                        }

                    undo.Clear();
                    ModLog.Info("[B3AINTERIOR] installation rolled back: " + e);
                }
            }

            if (!installed)
                return;
            if (hullFrame == null || turretFrame == null || trunnion == null || hullGroup == null || turretGroup == null)
            {
                enabled = false;
                return;
            }

            Attach(hullGroup, hullFrame);
            Attach(turretGroup, turretFrame);
            // Elevation is applied about the real, already corrected visual trunnion.
            var parentRotation = trunnion.parent.rotation;
            var delta = parentRotation * trunnion.localRotation * Quaternion.Inverse(parentRotation);
            gunFrame.SetPositionAndRotation(trunnion.position + delta * (turretFrame.position - trunnion.position), delta * turretFrame.rotation);
            if (Time.unscaledTime < nextAmmo)
                return;
            nextAmmo = Time.unscaledTime + .25f;
            if (!kordReady)
            {
                var joint = vehicle.GetComponentInChildren<RoofStation>(true);
                if (joint)
                {
                    KordInterior.Display(joint.transform, parts["gun_barrel_01_xray"].GetComponent<Renderer>().sharedMaterial);
                    kordReady = true;
                }
            }

            foreach (var r in legacy)
                if (r != null)
                {
                    r.forceRenderingOff = true;
                    r.enabled = false;
                }

            foreach (var a in ammo)
                a.Refresh();
        }

        void Install()
        {
            string path = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_interior");
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
                throw new IOException("Missing b3a_interior bundle");
            var prefab = bundle.LoadAsset<GameObject>("assets/interior/b3a_interior.prefab");
            if (prefab == null || prefab.GetComponentsInChildren<MeshFilter>(true).Length != 131)
                throw new InvalidDataException("Interior prefab is incomplete");
            // Validate the critical native bindings before hiding anything.
            string[] required =
            {
                "T-72 HULL COLLIDERS/AAR/Engine",
                "T-72 HULL COLLIDERS/AAR/Transmission",
                "T-72 GUN COLLIDERS/AAR/Breechblock",
                "T-72 HULL COLLIDERS/AAR/Driver",
                "T-72 TURRET COLLIDERS/AAR/Gunner",
                "T-72 TURRET COLLIDERS/AAR/Commander"
            };
            foreach (var n in required)
                if (Find(n) == null)
                    throw new InvalidDataException("Native functional node missing: " + n);
            var originals = VehicleArmourScope.Components(vehicle.gameObject, typeof(Renderer)).Cast<Renderer>().ToArray();
            var root = UnityEngine.Object.Instantiate(prefab);
            root.name = "B3A INTERIOR";
            root.transform.SetParent(vehicle.transform, false);
            undo.Add(() =>
            {
                if (root != null)
                    UnityEngine.Object.Destroy(root);
            });
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                parts.Add(mf.name, mf);
            B3AFuelAmmoSeats.Apply(root.transform);
            hullGroup = root.transform.Find("Hull");
            turretGroup = root.transform.Find("Turret");
            gunFrame = root.transform.Find("Gun");
            Attach(hullGroup, hullFrame);
            Attach(turretGroup, turretFrame);
            gunFrame.SetParent(root.transform, false);
            gunFrame.localScale = Vector3.one / Mathf.Abs(root.transform.lossyScale.x);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = 15;
                r.forceRenderingOff = false;
            }

            root.AddComponent<B3AInteriorVisibility>();
            // Reuse the original hit-zone GameObjects and backend references, replacing
            // the geometry only. Their ProxyColliders ancestry and unique IDs survive.
            Bind("T-72 HULL COLLIDERS/AAR/Engine", "engine_xray", "radiator_xray");
            Bind("T-72 HULL COLLIDERS/AAR/Transmission", "transmission_xray");
            Bind("T-72 GUN COLLIDERS/AAR/Breechblock", "cannon_breech_xray", "gun_trunnion_xray");
            Bind("T-72 GUN COLLIDERS/AAR/PKT", "gun_barrel_01_xray");
            Bind("T-72 TURRET COLLIDERS/AAR/Autoloader Arm", "autoloader_xray");
            SplitLoader();
            Bind("T-72 TURRET COLLIDERS/AAR/Gunner Sight", "optic_gun_xray");
            Bind("T-72 TURRET COLLIDERS/AAR/Gunner Sight/fire control system hit zone", "fire_control_system_xray");
            Bind("T-72 TURRET COLLIDERS/AAR/LRF hit zone", "optic_gun_xray");
            Bind("T-72 HULL COLLIDERS/AAR/Turret Ring", "drive_turret_h_xray");
            FitCrew("T-72 HULL COLLIDERS/AAR/Driver", "driver_xray");
            FitCrew("T-72 TURRET COLLIDERS/AAR/Gunner", "gunner_xray");
            FitCrew("T-72 TURRET COLLIDERS/AAR/Commander", "commander_xray");
            // Obsolete seat shells and display-only night sight shapes must not
            // remain as invisible plates behind the new geometry.
            foreach (var n in new[]
            {
                "T-72 TURRET COLLIDERS/AAR/SEAT",
                "T-72 TURRET COLLIDERS/AAR/SEAT.001",
                "T-72 TURRET COLLIDERS/AAR/Night Sight"
            }

            )
            {
                var old = Find(n);
                if (old != null)
                    foreach (var c in old.GetComponents<MeshCollider>())
                    {
                        Remember(c);
                        c.sharedMesh = null;
                    }
            }

            SetupAmmo();
            var ammoRenderers = new HashSet<Renderer>();
            foreach (var a in ammo)
                if (a.Slot != null)
                {
                    foreach (var r in a.Slot.GetComponentsInChildren<Renderer>(true))
                        ammoRenderers.Add(r);
                    var p = a.Slot.GetComponent<AmmoVisualPlaceholder>();
                    if (p != null && p.PairedChargeSlot != null)
                        foreach (var r in p.PairedChargeSlot.GetComponentsInChildren<Renderer>(true))
                            ammoRenderers.Add(r);
                }

            foreach (var r in originals)
            {
                if (ammoRenderers.Contains(r))
                    continue;
                string p = Path(r.transform);
                if (p.Contains("/AMMO/") || p.Contains("/AAR/") || p.Contains("TURRET FLOOR COLLIDERS/") || p.Contains("/SPARE AMMO RACK/"))
                {
                    if (r is ParticleSystemRenderer)
                        continue;
                    var previousOff = r.forceRenderingOff;
                    var previousEnabled = r.enabled;
                    undo.Add(() =>
                    {
                        if (r != null)
                        {
                            r.forceRenderingOff = previousOff;
                            r.enabled = previousEnabled;
                        }
                    });
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null)
                    {
                        var original = mf.sharedMesh;
                        undo.Add(() =>
                        {
                            if (mf != null)
                                mf.sharedMesh = original;
                        });
                        mf.sharedMesh = null;
                    }

                    r.forceRenderingOff = true;
                    r.enabled = false;
                    legacy.Add(r);
                }
            }

            ModLog.Info("[B3AINTERIOR] installed meshes=" + parts.Count + " stockRenderersHidden=" + legacy.Count + " ammoSlots=" + ammo.Count + " source=isolated-interior");
            ModLog.Info("[B3AINTERIOR] reused native internal fuel and current-hull external fuel handled by B3AFuelInterior; crew organ rig fitted to new body bounds");
        }

        static void Attach(Transform group, Transform frame)
        {
            group.SetPositionAndRotation(frame.position, frame.rotation);
            group.localScale = Vector3.one * (Mathf.Abs(frame.lossyScale.x) / Mathf.Abs(group.parent.lossyScale.x));
        }

        void Remember(Transform t)
        {
            var p = t.parent;
            var pos = t.localPosition;
            var rot = t.localRotation;
            var scale = t.localScale;
            var active = t.gameObject.activeSelf;
            undo.Add(() =>
            {
                if (t != null)
                {
                    t.SetParent(p, false);
                    t.localPosition = pos;
                    t.localRotation = rot;
                    t.localScale = scale;
                    t.gameObject.SetActive(active);
                }
            });
        }

        void Remember(MeshCollider c)
        {
            var mesh = c.sharedMesh;
            var convex = c.convex;
            undo.Add(() =>
            {
                if (c != null)
                {
                    c.convex = convex;
                    c.sharedMesh = mesh;
                }
            });
        }

        B3AInteriorHitPose AddPose(Transform t)
        {
            var pose = t.gameObject.AddComponent<B3AInteriorHitPose>();
            undo.Add(() =>
            {
                if (pose != null)
                {
                    pose.enabled = false;
                    UnityEngine.Object.Destroy(pose);
                }
            });
            return pose;
        }

        void SplitLoader()
        {
            var lower = Find("T-72 TURRET FLOOR COLLIDERS/Carosell assembly");
            var upper = Find("T-72 TURRET COLLIDERS/AAR/Autoloader Arm");
            if (lower == null || upper == null)
                return;
            var source = parts["autoloader_xray"];
            var vertices = source.sharedMesh.vertices;
            var triangles = source.sharedMesh.triangles;
            var lo = new List<int>();
            var hi = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var list = (vertices[triangles[i]].y + vertices[triangles[i + 1]].y + vertices[triangles[i + 2]].y) / 3 < 1.05f ? lo : hi;
                list.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
            }

            if (lo.Count == 0 || hi.Count == 0)
                return;
            var lm = UnityEngine.Object.Instantiate(source.sharedMesh);
            lm.name = "B3A lower autoloader hit zone";
            lm.triangles = lo.ToArray();
            lm.RecalculateBounds();
            var hm = UnityEngine.Object.Instantiate(source.sharedMesh);
            hm.name = "B3A upper autoloader hit zone";
            hm.triangles = hi.ToArray();
            hm.RecalculateBounds();
            var lc = lower.GetComponent<MeshCollider>();
            var uc = upper.GetComponent<MeshCollider>();
            if (lc == null || uc == null)
                return;
            Remember(lower);
            Remember(lc);
            lower.gameObject.SetActive(true);
            lc.sharedMesh = lm;
            uc.sharedMesh = hm;
            var pose = lower.gameObject.GetComponent<B3AInteriorHitPose>() ?? AddPose(lower);
            pose.Bind(source.transform, Vector3.zero);
            pose.Apply();
            var upose = upper.gameObject.GetComponent<B3AInteriorHitPose>();
            upose.Bind(source.transform, Vector3.zero);
            upose.Apply();
        }

        void Bind(string path, params string[] names)
        {
            var target = Find(path);
            if (target == null)
            {
                ModLog.Info("[B3AINTERIOR] optional binding missing: " + path);
                return;
            }

            Remember(target);
            target.gameObject.SetActive(true);
            var sources = names.Select(n => parts[n]).ToArray();
            var first = sources[0];
            var mesh = new Mesh
            {
                name = "B3A " + target.name,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            var combine = sources.Select(m => new CombineInstance { mesh = m.sharedMesh, transform = first.transform.worldToLocalMatrix * m.transform.localToWorldMatrix }).ToArray();
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateBounds();
            var center = mesh.bounds.center;
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] -= center;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            var colliders = target.GetComponents<Collider>();
            var mc = target.GetComponent<MeshCollider>();
            if (mc == null)
            {
                mc = target.gameObject.AddComponent<MeshCollider>();
                var added = mc;
                undo.Add(() =>
                {
                    if (added != null)
                    {
                        foreach (var group in VehicleArmourScope.Components(vehicle.gameObject, typeof(RaycastColliderGroup)))
                        {
                            var field = typeof(RaycastColliderGroup).GetField("childColliders", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                            var list = field?.GetValue(group) as List<Collider>;
                            list?.Remove(added);
                        }

                        UnityEngine.Object.Destroy(added);
                    }
                });
                mc.convex = false;
                RaycastColliderGroup.AddNewColliderSetToParentGroup(target);
            }
            else
                Remember(mc);
            foreach (var c in colliders)
                if (c != mc)
                {
                    var box = c as BoxCollider;
                    if (box != null)
                    {
                        var size = box.size;
                        undo.Add(() =>
                        {
                            if (box != null)
                                box.size = size;
                        });
                        box.size = Vector3.zero;
                    }
                    else
                        throw new InvalidOperationException("Unsupported native collider on " + path);
                }

            mc.convex = false;
            mc.sharedMesh = mesh;
            foreach (GHPC.Equipment.DestructibleComponent dc in VehicleArmourScope.Components(vehicle.gameObject, typeof(GHPC.Equipment.DestructibleComponent)))
                if (dc.ComponentCollision != null && dc.ComponentCollision != mc && Array.IndexOf(colliders, dc.ComponentCollision) >= 0)
                {
                    var old = dc.ComponentCollision;
                    undo.Add(() =>
                    {
                        if (dc != null)
                            dc.ComponentCollision = old;
                    });
                    dc.ComponentCollision = mc;
                }

            var follow = target.gameObject.GetComponent<B3AInteriorHitPose>() ?? AddPose(target);
            follow.Bind(first.transform, center);
            follow.Apply();
            ModLog.Info("[B3AINTERIORHIT] " + target.name + " <- " + string.Join(",", names));
        }

        void FitCrew(string path, string part)
        {
            var native = Find(path);
            var source = parts[part];
            var frame = source.transform;
            Remember(native);
            var points = new List<Vector3>();
            foreach (var smr in native.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = new Mesh();
                smr.BakeMesh(mesh);
                foreach (var v in mesh.vertices)
                    points.Add(frame.InverseTransformPoint(smr.transform.TransformPoint(v)));
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(mesh);
                else
                    UnityEngine.Object.DestroyImmediate(mesh);
            }

            if (points.Count == 0)
                throw new InvalidDataException("Crew body geometry missing: " + path);
            var old = new Bounds(points[0], Vector3.zero);
            foreach (var p in points)
                old.Encapsulate(p);
            var desired = source.sharedMesh.bounds;
            var wrapper = new GameObject("B3A crew functional rig " + part).transform;
            // Restore the crew before destroying its temporary parent on rollback.
            int restoreIndex = undo.Count - 1;
            undo.Insert(restoreIndex, () =>
            {
                if (wrapper != null)
                    UnityEngine.Object.Destroy(wrapper.gameObject);
            });
            wrapper.SetParent(native.parent, false);
            wrapper.SetPositionAndRotation(frame.TransformPoint(old.center), frame.rotation);
            wrapper.localScale = Vector3.one / Mathf.Abs(wrapper.parent.lossyScale.x);
            native.SetParent(wrapper, true);
            wrapper.localScale = Vector3.Scale(wrapper.localScale, new Vector3(desired.size.x / old.size.x, desired.size.y / old.size.y, desired.size.z / old.size.z));
            wrapper.position = frame.TransformPoint(desired.center);
            // The source frame supplies the corrected full hull/turret pose.
            var pose = AddPose(wrapper);
            pose.Capture(frame);
            pose.Apply();
        }

        void SetupAmmo()
        {
            var racks = VehicleArmourScope.Components(vehicle.gameObject, typeof(GHPC.Weapons.AmmoRack)).Cast<GHPC.Weapons.AmmoRack>().Where(r => r.UseVisibleRounds).OrderBy(r => Path(r.transform), StringComparer.Ordinal).ToList();
            var ready = new HashSet<GHPC.Weapons.AmmoRack>();
            // Use the actual feed/carousel references. Positions cannot identify a
            // rack: the old T-72M1 and replacement model have different layouts.
            foreach (var c in VehicleArmourScope.Components(vehicle.gameObject, typeof(GHPC.Weapons.AmmoFeed)))
            {
                var feed = (GHPC.Weapons.AmmoFeed)c;
                if (feed.Carousel == null || feed.ReadyRack == null)
                    continue;
                if (feed.Carousel.Rack != feed.ReadyRack)
                    throw new InvalidDataException("Main feed and carousel reference different ready racks");
                ready.Add(feed.ReadyRack);
            }

            foreach (var c in VehicleArmourScope.Components(vehicle.gameObject, typeof(GHPC.Weapons.AmmoCarousel)))
            {
                var carousel = (GHPC.Weapons.AmmoCarousel)c;
                if (carousel.Rack != null)
                    ready.Add(carousel.Rack);
            }

            if (ready.Count == 0)
                foreach (var r in racks)
                    if (r.name.Equals("CAROUSEL AMMO RACK", StringComparison.OrdinalIgnoreCase))
                        ready.Add(r);
            var main = VehicleArmourScope.Components(vehicle.gameObject, typeof(GHPC.Weapons.LoadoutManager)).Cast<GHPC.Weapons.LoadoutManager>().FirstOrDefault(m => m.RackLoadouts != null && m.RackLoadouts.Any(r => ready.Contains(r.Rack)));
            racks = racks.Where(r => ready.Contains(r) || (main != null ? main.RackLoadouts.Any(a => a.Rack == r) : r.name.Equals("SPARE AMMO RACK", StringComparison.OrdinalIgnoreCase) || r.ClipTypes?.Any(c => c?.MinimalPattern?.Any(a => a != null && a.AmmoType != null && a.AmmoType.Caliber >= 100) == true) == true)).ToList();
            if (ready.Count != 1 || !racks.Contains(ready.First()) || ready.First().VisualSlots.Count > 22 || ready.First().VisualSlots.Count == 0)
                throw new InvalidDataException("A single initialized carousel ready rack with up to 22 slots is required");
            // The model's first 22 same-number pairs are the upper/lower cassette
            // contents. Remaining pairs are reserve inventory, even when their two
            // components are stowed separately. Never match them by distance.
            for (int i = 1; i <= 45; i++)
                if (!parts.ContainsKey("ammo_turret_" + i.ToString("00") + "_xray") || !parts.ContainsKey("ammo_body_" + i.ToString("00") + "_xray"))
                    throw new InvalidDataException("Incomplete paired ammunition source at " + i);
            var used = new HashSet<MeshFilter>();
            var seen = new HashSet<Transform>();
            int reserveNumber = 23, carouselCount = 0, reserveCount = 0;
            foreach (var rack in racks.OrderBy(r => ready.Contains(r) ? 0 : 1))
            {
                bool carousel = ready.Contains(rack);
                for (int i = 0; i < rack.VisualSlots.Count; i++)
                {
                    var slot = rack.VisualSlots[i];
                    if (slot == null || !seen.Add(slot))
                        continue;
                    var loaded = slot.GetComponentInChildren<AmmoStoredVisual>();
                    if (loaded != null && loaded.AmmoType != null && loaded.AmmoType.Caliber < 100)
                        continue;
                    int number = carousel ? i + 1 : reserveNumber++;
                    if (number > 45)
                        throw new InvalidDataException("Native reserve capacity exceeds supplied model pairs");
                    var shot = parts["ammo_turret_" + number.ToString("00") + "_xray"];
                    var charge = parts["ammo_body_" + number.ToString("00") + "_xray"];
                    var link = new AmmoLink
                    {
                        Slot = slot,
                        Shot = shot,
                        Charge = charge
                    };
                    ammo.Add(link);
                    used.Add(shot);
                    used.Add(charge);
                    shot.gameObject.AddComponent<B3AInteriorAmmoState>().Link = link;
                    var state = charge.gameObject.AddComponent<B3AInteriorAmmoState>();
                    state.Link = link;
                    state.IsCharge = true;
                    if (carousel)
                        carouselCount++;
                    else
                        reserveCount++;
                    ModLog.Trace("[B3AAMMOPAIR] role=" + (carousel ? "carousel" : "reserve") + " rack=" + rack.name + " slot=" + i + " modelPair=" + number.ToString("00"));
                }
            }

            foreach (var p in parts.Values)
                if ((p.name.StartsWith("ammo_turret_") || p.name.StartsWith("ammo_body_")) && !used.Contains(p))
                    p.gameObject.SetActive(false);
            ModLog.Info("[B3AAMMOLAYOUT] carousel=" + carouselCount + " reserve=" + reserveCount + " pairing=same-number feedPriority=native-ready-rack capacityUnchanged=1");
        }

        internal sealed class AmmoLink
        {
            internal Transform Slot;
            internal MeshFilter Shot, Charge;
            internal bool Visible, HasCharge;
            internal void Refresh()
            {
                if (Slot == null)
                {
                    Visible = false;
                    return;
                }

                var stored = Slot.GetComponentInChildren<AmmoStoredVisual>();
                Visible = stored != null && !stored.Hidden && stored.gameObject.activeInHierarchy;
                HasCharge = stored != null && stored.ChargeVisual != null;
                if (!Visible)
                    return;
                Replace(stored.transform, Shot, stored.ChargeVisual, stored);
                if (stored.ChargeVisual != null && Charge != null)
                    Replace(stored.ChargeVisual, Charge, null, stored);
            }

            void Replace(Transform native, MeshFilter source, Transform excluded, AmmoStoredVisual stored)
            {
                var nodes = native.GetComponentsInChildren<Collider>(true).Where(c => excluded == null || !c.transform.IsChildOf(excluded)).Select(c => c.gameObject).Distinct().OrderByDescending(g => g.GetComponent<GHPC.Effects.FlammableItem>() != null).ThenByDescending(g => g.name.IndexOf("warhead", StringComparison.OrdinalIgnoreCase) >= 0 || g.name.IndexOf("projectile", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                for (int i = 0; i < nodes.Length; i++)
                {
                    var node = nodes[i];
                    var bind = node.GetComponent<B3AInteriorAmmoHit>();
                    if (bind == null)
                        bind = node.AddComponent<B3AInteriorAmmoHit>();
                    bind.Arm(source, Slot, i == 0, stored);
                }

                foreach (var r in native.GetComponentsInChildren<Renderer>(true))
                {
                    var mask = r.GetComponent<B3AInteriorAmmoMask>();
                    if (mask == null)
                        mask = r.gameObject.AddComponent<B3AInteriorAmmoMask>();
                    mask.Arm(r, Slot);
                }
            }
        }
    }

    [DefaultExecutionOrder(510)]
    internal sealed class B3AInteriorHitPose : MonoBehaviour
    {
        internal Transform Source;
        Vector3 offset;
        Quaternion rotation = Quaternion.identity;
        bool matchScale;
        internal void Bind(Transform t, Vector3 center)
        {
            Source = t;
            offset = center;
            rotation = Quaternion.identity;
            matchScale = true;
        }

        internal void Capture(Transform t)
        {
            offset = t.InverseTransformPoint(transform.position);
            rotation = Quaternion.Inverse(t.rotation) * transform.rotation;
            Source = t;
        }

        internal void Apply()
        {
            if (Source != null)
            {
                var parentPose = transform.parent != null ? transform.parent.GetComponent<B3AInteriorHitPose>() : null;
                if (parentPose != null)
                    parentPose.Apply();
                transform.SetPositionAndRotation(Source.TransformPoint(offset), Source.rotation * rotation);
                if (matchScale)
                {
                    var parent = transform.parent.lossyScale;
                    var source = Source.lossyScale;
                    transform.localScale = new Vector3(source.x / parent.x, source.y / parent.y, source.z / parent.z);
                }
            }
        }

        void LateUpdate()
        {
            Apply();
        }
    }

    [DefaultExecutionOrder(520)]
    internal sealed class B3AInteriorVisibility : MonoBehaviour
    {
        Renderer[] renderers;
        bool classified;
        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        void LateUpdate()
        {
            if (!classified)
            {
                renderers = renderers.Where(r => r != null && r.GetComponent<B3AInteriorAmmoState>() == null && r.GetComponent<B3AArenaRound>() == null).ToArray();
                classified = true;
            }

            bool show = AarController.ShowXray && B3AXrayDisplay.Full;
            foreach (var r in renderers)
                if (r != null)
                    r.enabled = show;
        }
    }

    [DefaultExecutionOrder(530)]
    internal sealed class B3AInteriorAmmoState : MonoBehaviour
    {
        internal B3AInterior.AmmoLink Link;
        internal bool IsCharge;
        Renderer r;
        void Awake()
        {
            r = GetComponent<Renderer>();
        }

        void LateUpdate()
        {
            if (r != null)
                r.enabled = AarController.ShowXray && Link != null && Link.Visible && (!IsCharge || Link.HasCharge);
        }
    }

    // Pooled ammunition must recover its original geometry before another vehicle
    // withdraws it. Never alter a shared mesh, ammo type or pool prefab.
    [DefaultExecutionOrder(510)]
    internal sealed class B3AInteriorAmmoHit : MonoBehaviour
    {
        static readonly Dictionary<Mesh, Mesh> centeredMeshes = new Dictionary<Mesh, Mesh>();
        MeshCollider collider;
        Mesh original, activeMesh;
        Transform source, slot;
        Vector3 position, scale, center;
        Quaternion rotation;
        bool armed;
        AmmoStoredVisual stored;
        readonly List<Action> restoreShapes = new List<Action>();
        bool addedMesh;
        internal void Arm(MeshFilter s, Transform owner, bool primary, AmmoStoredVisual ammunition)
        {
            if (armed)
                return;
            var c = GetComponent<MeshCollider>();
            if (c == null)
            {
                c = gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = null;
                c.convex = false;
                addedMesh = true;
                RaycastColliderGroup.AddNewColliderSetToParentGroup(transform);
            }

            collider = c;
            original = c.sharedMesh;
            position = transform.localPosition;
            rotation = transform.localRotation;
            scale = transform.localScale;
            foreach (var capsule in GetComponents<CapsuleCollider>())
            {
                var radius = capsule.radius;
                var height = capsule.height;
                restoreShapes.Add(() =>
                {
                    if (capsule != null)
                    {
                        capsule.radius = radius;
                        capsule.height = height;
                    }
                });
                capsule.radius = 0;
                capsule.height = 0;
            }

            foreach (var box in GetComponents<BoxCollider>())
            {
                var size = box.size;
                restoreShapes.Add(() =>
                {
                    if (box != null)
                        box.size = size;
                });
                box.size = Vector3.zero;
            }

            foreach (var sphere in GetComponents<SphereCollider>())
            {
                var radius = sphere.radius;
                restoreShapes.Add(() =>
                {
                    if (sphere != null)
                        sphere.radius = radius;
                });
                sphere.radius = 0;
            }

            var dc = GetComponent<GHPC.Equipment.DestructibleComponent>();
            if (dc != null)
            {
                var old = dc.ComponentCollision;
                restoreShapes.Add(() =>
                {
                    if (dc != null)
                        dc.ComponentCollision = old;
                });
                dc.ComponentCollision = c;
            }

            source = s.transform;
            slot = owner;
            stored = ammunition;
            center = s.sharedMesh.bounds.center;
            if (primary && !centeredMeshes.TryGetValue(s.sharedMesh, out activeMesh))
            {
                activeMesh = UnityEngine.Object.Instantiate(s.sharedMesh);
                var vertices = activeMesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] -= center;
                activeMesh.vertices = vertices;
                activeMesh.RecalculateBounds();
                centeredMeshes.Add(s.sharedMesh, activeMesh);
            }

            if (!primary)
                activeMesh = null;
            armed = true;
            c.sharedMesh = activeMesh;
            Apply();
        }

        void Apply()
        {
            if (source == null)
                return;
            transform.SetPositionAndRotation(source.TransformPoint(center), source.rotation);
            transform.localScale = Vector3.one / Mathf.Abs(transform.parent.lossyScale.x);
            var mesh = stored != null && !stored.Hidden && stored.gameObject.activeInHierarchy ? activeMesh : null;
            if (collider.sharedMesh != mesh)
                collider.sharedMesh = mesh;
        }

        void LateUpdate()
        {
            if (!armed)
                return;
            if (slot == null || !transform.IsChildOf(slot) && !IsCharge())
            {
                Restore();
                return;
            }

            Apply();
        }

        bool IsCharge()
        {
            var p = slot.GetComponent<AmmoVisualPlaceholder>();
            return p != null && p.PairedChargeSlot != null && transform.IsChildOf(p.PairedChargeSlot);
        }

        void OnDisable()
        {
            Restore();
        }

        void Restore()
        {
            if (!armed)
                return;
            armed = false;
            if (collider != null)
            {
                collider.sharedMesh = original;
                if (addedMesh)
                    collider.enabled = false;
            }

            foreach (var restore in restoreShapes)
                restore();
            restoreShapes.Clear();
            transform.localPosition = position;
            transform.localRotation = rotation;
            transform.localScale = scale;
            source = null;
            slot = null;
        }
    }

    internal sealed class B3AInteriorAmmoMask : MonoBehaviour
    {
        Renderer r;
        MeshFilter filter;
        Mesh originalMesh;
        Transform slot;
        bool prior;
        bool armed;
        internal void Arm(Renderer renderer, Transform owner)
        {
            if (!armed)
            {
                r = renderer;
                prior = r.forceRenderingOff;
                filter = r.GetComponent<MeshFilter>();
                if (filter != null)
                    originalMesh = filter.sharedMesh;
                armed = true;
            }

            slot = owner;
            r.forceRenderingOff = true;
            if (filter != null)
                filter.sharedMesh = null;
        }

        void OnDisable()
        {
            if (armed)
            {
                if (r != null)
                    r.forceRenderingOff = prior;
                if (filter != null)
                    filter.sharedMesh = originalMesh;
            }

            armed = false;
            slot = null;
        }
    }
}

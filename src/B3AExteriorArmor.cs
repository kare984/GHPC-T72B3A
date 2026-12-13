using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using GHPC.Weapons;
using GHPC.Equipment;
using UnityEngine;
using NativeDamage = GHPC.Equipment.DestructibleComponent;

namespace B3AMod
{
    internal sealed class B3AExteriorPiece : MonoBehaviour
    {
        internal string Source, Profile;
        internal float Millimeters;
    }

    [DefaultExecutionOrder(700)]
    internal sealed class B3AExteriorArmor : MonoBehaviour
    {
        static AssetBundle bundle;
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly HashSet<MeshFilter> installed = new HashSet<MeshFilter>();
        readonly Dictionary<string, Mesh> shapes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, ArmorCodexScriptable> materials = new Dictionary<string, ArmorCodexScriptable>();
        float born, nextScan;
        int stablePasses;
        bool loaded, failed, barrelBound;
        Vehicle owner;
        internal static void Arm(Vehicle vehicle)
        {
            if (vehicle != null && vehicle.GetComponent<B3AExteriorArmor>() == null)
            {
                var c = vehicle.gameObject.AddComponent<B3AExteriorArmor>();
                c.owner = vehicle;
                c.born = Time.time;
            }
        }

        void LateUpdate()
        {
            if (failed || Time.time - born < 4f || Time.time < nextScan)
                return;
            nextScan = Time.time + 2f;
            if (owner == null)
                owner = GetComponent<Vehicle>();
            try
            {
                if (!loaded)
                    Load();
                int before = installed.Count;
                Scan();
                stablePasses = installed.Count == before ? stablePasses + 1 : 0;
                if (Time.time - born >= 20f && stablePasses >= 3 && installed.Count > 0 && barrelBound)
                    enabled = false;
            }
            catch (Exception e)
            {
                failed = true;
                ModLog.Info("[EXTERIOR_ARMOR] stopped: " + e);
            }
        }

        void Load()
        {
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "Mods/T72B3A/b3a_external_armor"));
            if (bundle == null)
                throw new IOException("Missing exterior collision bundle");
            var prefab = bundle.LoadAsset<GameObject>("assets/b3aexterior/exterior.prefab");
            foreach (var part in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!part.sharedMesh.isReadable)
                    throw new InvalidDataException("Exterior collider mesh is not readable: " + part.name);
                shapes.Add(part.name, part.sharedMesh);
            }

            loaded = true;
        }

        internal void Scan()
        {
            int made = 0;
            foreach (var source in GetComponentsInChildren<MeshFilter>(true))
            {
                if (source == null || source.sharedMesh == null || source.GetComponentInParent<B3AExteriorPiece>(true) != null || installed.Contains(source))
                    continue;
                string n = source.name, id = null, profile = "Structural steel";
                float mm = 3f, ke = .6f, ce = .7f;
                if (n.StartsWith("HUL_ex_decor", StringComparison.Ordinal))
                {
                    if (n == "HUL_ex_decor_01")
                        continue; // Existing wood log, not steel.
                    id = "hull_" + n;
                    if (n.EndsWith("_06") || n.EndsWith("_21"))
                        mm = 2;
                }
                else if (n.StartsWith("ex_decor", StringComparison.Ordinal))
                {
                    if (n == "ex_decor_12")
                        continue; // Stowed fabric cover.
                    id = "turret_" + n;
                    mm = n == "ex_decor_03" ? 2f : 5f;
                }
                else if (n.StartsWith("B3A side stowage") || n.StartsWith("B3A left headlamp") || n.StartsWith("B3A right headlamp"))
                {
                    id = "decor_" + n;
                    mm = n.Contains("headlamp") ? 2f : 3f;
                }
                else if (n == "gun_barrel")
                {
                    id = "turret_" + n;
                    profile = "Gun steel";
                    mm = 25;
                    ke = .9f;
                    ce = .9f;
                }
                else if (n == "gun_trunnion_xray")
                {
                    id = "interior_" + n;
                    profile = "Cast gun shield steel";
                    mm = 250;
                    ke = .9f;
                    ce = .9f;
                }
                else
                    continue;
                var entries = shapes.Where(p => p.Key.StartsWith(id + "__s", StringComparison.Ordinal)).ToArray();
                if (entries.Length == 0)
                    continue;
                RetireLegacy(source);
                foreach (var entry in entries)
                {
                    int sub = int.Parse(entry.Key.Substring(entry.Key.LastIndexOf("__s", StringComparison.Ordinal) + 3));
                    var renderer = source.GetComponent<Renderer>();
                    var slots = renderer != null ? renderer.sharedMaterials : null;
                    bool glass = slots != null && sub < slots.Length && slots[sub] != null && slots[sub].name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0;
                    var piece = Make(source, entry.Value, glass ? "Lamp glass" : profile, glass ? 3f : mm, glass ? .1f : ke, glass ? .1f : ce);
                    if (n == "gun_barrel")
                        BindBarrel(piece);
                    made++;
                }

                installed.Add(source);
            }

            if (made > 0)
                GroupRegister.Run(owner.gameObject);
            if (made > 0)
                ModLog.Info("[EXTERIOR_ARMOR] new surfaces=" + made + " sourceParts=" + installed.Count + " barrelDamage=" + barrelBound + " thicknesses=gameEstimates hullAndTurretMainArraysUnchanged=1");
        }

        void RetireLegacy(MeshFilter source)
        {
            foreach (var armor in source.GetComponentsInChildren<UniformArmor>(true))
            {
                if (armor.GetComponent<B3AExteriorPiece>() != null)
                    continue;
                if (armor.Name != "External stowage box" && armor.Name != "Gun mantlet")
                    continue;
                foreach (var collider in armor.GetComponents<Collider>())
                    collider.enabled = false;
                armor.enabled = false;
            }
        }

        internal GameObject Make(MeshFilter source, Mesh mesh, string profile, float mm, float ke, float ce)
        {
            var go = new GameObject("B3A_EXT_" + source.name);
            go.SetActive(false);
            go.transform.SetParent(source.transform, false);
            var piece = go.AddComponent<B3AExteriorPiece>();
            piece.Source = source.name;
            piece.Profile = profile;
            piece.Millimeters = mm;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = false;
            collider.isTrigger = false;
            go.layer = 8;
            go.tag = "Penetrable";
            go.AddComponent<B3AArmourMarker>();
            var armor = go.AddComponent<UniformArmor>();
            armor.Unit = owner;
            armor.SetName("B3A " + profile + " / " + source.name);
            armor.ThicknessListed = UniformArmor.ThicknessMode.ActualThickness;
            armor.PrimarySabotRha = mm;
            armor.PrimaryHeatRha = mm;
            armor.AngleMatters = true;
            typeof(UniformArmor).GetField("_armorType", Private).SetValue(armor, Material(profile, ke, ce));
            var info = go.AddComponent<UniformArmorInfo>();
            info.ArmorSectionName = armor.Name;
            go.SetActive(true);
            ModLog.Trace("[EXTERIOR_PART] " + source.name + " material=" + profile + " physicalMm=" + mm + " KE=" + armor.SabotRha + " CE=" + armor.HeatRha);
            return go;
        }

        ArmorCodexScriptable Material(string profile, float ke, float ce)
        {
            if (materials.TryGetValue(profile, out var result))
                return result;
            result = ScriptableObject.CreateInstance<ArmorCodexScriptable>();
            result.name = "B3A estimated " + profile;
            result.ArmorType = new GHPC.Equipment.ArmorType
            {
                Name = profile,
                ThicknessSource = GHPC.Equipment.ArmorType.RhaSource.Multipliers,
                RhaeMultiplierKe = ke,
                RhaeMultiplierCe = ce,
                CanRicochet = profile != "Lamp glass",
                CanShatterLongRods = false,
                NormalizesHits = false
            };
            materials.Add(profile, result);
            return result;
        }

        internal void BindBarrel(GameObject piece)
        {
            var manager = owner.GetComponent<WeaponsManager>();
            var weapon = manager?.Weapons?.FirstOrDefault(w => w != null && w.Role == WeaponSystemRole.MainGun)?.Weapon;
            if (weapon == null)
                return;
            var existing = weapon.BarrelHitZone;
            var zone = piece.AddComponent<NativeDamage>();
            zone.SetName("B3A main gun barrel");
            typeof(NativeDamage).GetField("_children", Private).SetValue(zone, new List<NativeDamage>());
            if (existing != null)
            {
                // Keep the existing native health and its already-bound weapon
                // event. Native projectile processing follows this parent link.
                typeof(NativeDamage).GetField("_parent", Private).SetValue(zone, existing);
                zone.ComponentCollision = piece.GetComponent<Collider>();
            }
            else
            {
                // Health is native remaining-penetration damage units, not an
                // arbitrary number of hits. Heavy penetrators may break it once.
                typeof(NativeDamage).GetField("_health", Private).SetValue(zone, 60f);
                typeof(NativeDamage).GetField("_fullHealth", Private).SetValue(zone, 60f);
                typeof(NativeDamage).GetField("_damageThreshold", Private).SetValue(zone, 30f);
                weapon.BarrelHitZone = zone;
                var handler = (Action<IDestructible>)Delegate.CreateDelegate(typeof(Action<IDestructible>), weapon, typeof(WeaponSystem).GetMethod("SingleBarrelDestroyed", Private));
                zone.Destroyed += handler;
            }

            barrelBound = true;
            ModLog.Info("[BARREL_DAMAGE] bound main gun health=" + (existing != null ? existing.Health : zone.Health) + " threshold=" + (existing != null ? existing.DamageThreshold : zone.DamageThreshold) + " nativeExisting=" + (existing != null));
        }
    }
}

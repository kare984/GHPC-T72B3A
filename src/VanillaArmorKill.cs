using System;
using System.Collections.Generic;
using GHPC;
using GHPC.PhysicsHelpers;
using GHPC.Utility;
using GHPC.Vehicle;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    internal sealed class RetiredStockArmor : MonoBehaviour
    {
    }

    internal static class VanillaArmorKill
    {
        static readonly AccessTools.FieldRef<RaycastColliderGroup, List<Collider>> ChildColliders = AccessTools.FieldRefAccess<RaycastColliderGroup, List<Collider>>("childColliders");
        // Paths in the T72M1 donor. The thermal sight reuses the camera
        // controls, so leave the original camera slot and its input intact.
        static readonly string[] ObsoleteAccessories =
        {
            "---MESH---/HULL/TURRET/LUNA",
            "---MESH---/HULL/TURRET/night sight cover",
            "---TURRET SCRIPTS---/Luna anim",
            "---ELECTRICS SCRIPTS---/spotlight",
            "T72A_interior/T72/MESHES/HULL/TURRET/LUNA",
            "T72A_interior/T72/MESHES/HULL/TURRET/night sight cover",
            "T72M1_mesh (1)/HULL/TURRET/LUNA",
            "T72M1_mesh (1)/HULL/TURRET/night sight cover",
            "T-72 TURRET COLLIDERS/ARMOR/Night Sight Cover",
            "T-72 TURRET COLLIDERS/ARMOR/Night Sight Glass",
            "T-72 TURRET COLLIDERS/ARMOR/NightSight Housing",
            "T-72 TURRET COLLIDERS/AAR/Night Sight",
            "T72M_netting"
        };
        const string LunaColliderRoot = "T-72 LUNA COLLIDERS";
        const string HullColliderRoot = "T-72 HULL COLLIDERS";
        const string LowerFrontPath = "ARMOR/Lower Front Plate";
        internal static Vehicle Owner(Transform node)
        {
            for (var current = node; current != null; current = current.parent)
            {
                if (current.TryGetComponent<Vehicle>(out var vehicle))
                    return vehicle;
                if (current.TryGetComponent<LateFollow>(out var follower))
                {
                    if (follower.ParentUnit is Vehicle owner)
                        return owner;
                    var target = follower.FollowTarget;
                    if (target != null && target != current)
                        return target.GetComponentInParent<Vehicle>(true);
                }
            }

            return null;
        }

        const string TurretRoot = "T-72 TURRET COLLIDERS";
        static bool IsDonorTurret(Transform t)
        {
            if (t == null || (t.name != "Turret.002" && t.name != "T72M turret"))
                return false;
            var parent = t.parent;
            if (parent == null || parent.name != "ARMOR" || parent.parent == null)
                return false;
            return parent.parent.name == TurretRoot || parent.parent.name == TurretRoot + "(Clone)";
        }

        static void CollectDonorTurret(Transform root, Vehicle owner, HashSet<GameObject> retired)
        {
            if (root == null)
                return;
            var parent = root.Find("ARMOR");
            if (parent == null)
                return;
            foreach (Transform part in parent)
                if (IsDonorTurret(part) && Owner(part) == owner)
                    retired.Add(part.gameObject);
        }

        internal static int Run(Vehicle vehicle, bool late = false)
        {
            if (vehicle == null)
                return 0;
            var roots = VehicleArmourScope.Roots(vehicle.gameObject);
            var groups = new HashSet<RaycastColliderGroup>();
            var retired = new HashSet<GameObject>();
            var installed = vehicle.GetComponent<SkinPatchInstalled>();
            var lowerFront = installed?.LowerFrontPlate;
            bool turretReady = installed != null && installed.HasTurret;
            if (turretReady)
                CollectDonorTurret(vehicle.transform.Find(TurretRoot), vehicle, retired);
            bool hasReplacement = lowerFront != null && lowerFront.enabled && lowerFront.sharedMesh != null;
            if (hasReplacement)
            {
                var stock = vehicle.transform.Find(HullColliderRoot + "/" + LowerFrontPath);
                if (stock != null)
                    retired.Add(stock.gameObject);
            }

            var accessoryRoots = new HashSet<Transform>();
            foreach (var path in ObsoleteAccessories)
            {
                var node = vehicle.transform.Find(path);
                if (node != null)
                    accessoryRoots.Add(node);
            }

            var luna = vehicle.transform.Find(LunaColliderRoot);
            if (luna != null)
                accessoryRoots.Add(luna);
            foreach (var root in roots)
            {
                foreach (var group in root.GetComponentsInChildren<RaycastColliderGroup>(true))
                    if (Owner(group.transform) == vehicle)
                        groups.Add(group);
                if (hasReplacement && IsHullColliderRoot(root) && Owner(root) == vehicle)
                {
                    var stock = root.Find(LowerFrontPath);
                    if (stock != null)
                        retired.Add(stock.gameObject);
                }

                if (turretReady)
                    CollectDonorTurret(root, vehicle, retired);
                CollectDetachedAccessories(root, vehicle, accessoryRoots);
                foreach (var armor in root.GetComponentsInChildren<VariableArmor>(true))
                    Collect(armor, armor.Name, vehicle, late, hasReplacement, retired);
                foreach (var armor in root.GetComponentsInChildren<UniformArmor>(true))
                    Collect(armor, armor.Name, vehicle, late, hasReplacement, retired);
            }

            // The native group can retain a detached collider even after its hierarchy changes.
            foreach (var group in groups)
            {
                var members = ChildColliders(group);
                if (members == null)
                    continue;
                foreach (var collider in members)
                {
                    if (collider == null)
                        continue;
                    // Include descendants whose follower has already moved
                    // out of the original vehicle hierarchy this frame.
                    if (collider.name == "Luna" || collider.name == "Luna Cover")
                        CollectDetachedAccessories(collider.transform.parent, vehicle, accessoryRoots);
                    if (((hasReplacement && IsLowerFrontPlate(collider.transform)) || (turretReady && IsDonorTurret(collider.transform))) && Owner(collider.transform) == vehicle)
                        retired.Add(collider.gameObject);
                    if (collider.TryGetComponent<VariableArmor>(out var variable))
                        Collect(variable, variable.Name, vehicle, late, hasReplacement, retired);
                    if (collider.TryGetComponent<UniformArmor>(out var uniform))
                        Collect(uniform, uniform.Name, vehicle, late, hasReplacement, retired);
                }
            }

            foreach (var root in accessoryRoots)
            {
                foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                    retired.Add(collider.gameObject);
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    light.enabled = false;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    renderer.forceRenderingOff = true;
                root.gameObject.SetActive(false);
            }

            RetirePieces(groups, retired);
            if (retired.Count > 0 && !late)
                ModLog.Trace("[VAKILL] retired stock armor=" + retired.Count);
            return retired.Count;
        }

        internal static void RetirePieces(IEnumerable<RaycastColliderGroup> groups, HashSet<GameObject> retired)
        {
            foreach (var group in groups)
                ChildColliders(group)?.RemoveAll(collider => collider != null && retired.Contains(collider.gameObject));
            foreach (var piece in retired)
            {
                if (!piece.TryGetComponent<RetiredStockArmor>(out _))
                    piece.AddComponent<RetiredStockArmor>();
                // The native group initializer walks inactive nodes, too.
                // Keep a retired collider out of future group rebuilds.
                piece.layer = LayerMask.NameToLayer("Ignore Raycast");
                foreach (var collider in piece.GetComponents<Collider>())
                    collider.enabled = false;
                foreach (var renderer in piece.GetComponentsInChildren<Renderer>(true))
                    renderer.forceRenderingOff = true;
                piece.SetActive(false);
            }
        }

        static void CollectDetachedAccessories(Transform root, Vehicle vehicle, HashSet<Transform> accessories)
        {
            if (root == null || root == vehicle.transform)
                return;
            if (root.name == LunaColliderRoot || root.name == LunaColliderRoot + "(Clone)")
            {
                if (Owner(root) == vehicle)
                    accessories.Add(root);
                return;
            }

            if (root.name != "T-72 TURRET COLLIDERS" || Owner(root) != vehicle)
                return;
            const string prefix = "T-72 TURRET COLLIDERS/";
            foreach (var path in ObsoleteAccessories)
                if (path.StartsWith(prefix, StringComparison.Ordinal))
                {
                    var node = root.Find(path.Substring(prefix.Length));
                    if (node != null)
                        accessories.Add(node);
                }
        }

        static bool IsHullColliderRoot(Transform node) => node != null && (node.name == HullColliderRoot || node.name == HullColliderRoot + "(Clone)");
        static bool IsLowerFrontPlate(Transform node) => string.Equals(node.name, "Lower Front Plate", StringComparison.OrdinalIgnoreCase) && node.parent != null && node.parent.name == "ARMOR" && IsHullColliderRoot(node.parent.parent);
        static void Collect(Component armor, string label, Vehicle vehicle, bool late, bool hasReplacement, HashSet<GameObject> retired)
        {
            if (armor == null || Owner(armor.transform) != vehicle)
                return;
            if (armor.TryGetComponent<RetiredStockArmor>(out _))
            {
                retired.Add(armor.gameObject);
                return;
            }

            for (var node = armor.transform; node != null && node != vehicle.transform; node = node.parent)
            {
                if (node.TryGetComponent<B3AArmourMarker>(out _) || node.TryGetComponent<B3AExteriorPiece>(out _) || node.TryGetComponent<B3AInteriorHitPose>(out _) || node.TryGetComponent<B3AInteriorAmmoHit>(out _) || node.TryGetComponent<GHPC.Weaponry.AmmoStoredVisual>(out _))
                    return;
                string name = node.name;
                if (name == "AAR" || name == "AMMO" || name == "SPARE AMMO RACK" || name.StartsWith("PROPELLANT PLACEHOLDER", StringComparison.Ordinal) || name.StartsWith("B3A_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("B3A ", StringComparison.OrdinalIgnoreCase))
                    return;
            }

            // The exact stock shell paths are handled only once all five replacement meshes exist.
            if (IsDonorTurret(armor.transform))
                return;
            if (IsLowerFrontPlate(armor.transform) || string.Equals(label, "lower front plate", StringComparison.OrdinalIgnoreCase))
            {
                if (hasReplacement)
                    retired.Add(armor.gameObject);
                return;
            }

            bool composite = IsStockComposite(armor.name) || IsStockComposite(label);
            if (!composite && (late || armor.GetComponentInParent<LateFollow>(true)?.ParentUnit != vehicle))
                return;
            retired.Add(armor.gameObject);
        }

        static bool IsStockComposite(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            return name.IndexOf("composite armor array", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("composite armour array", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("textolite", StringComparison.OrdinalIgnoreCase) >= 0 || name.StartsWith("backing plate armor", StringComparison.OrdinalIgnoreCase) || name.Equals("upper plate add-on", StringComparison.OrdinalIgnoreCase) || name.Equals("upper glacis", StringComparison.OrdinalIgnoreCase) || name.Equals("upper glacis backing plate", StringComparison.OrdinalIgnoreCase) || name.Equals("turret cheek composite insert", StringComparison.OrdinalIgnoreCase);
        }
    }
}

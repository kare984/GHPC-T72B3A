using GHPC;
using GHPC.Vehicle;
using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Adds armour to pieces that exist only as model meshes (log, dozer blade, stowage boxes, hatches). A separate
    /// holder object carries the collider - kinematic, raycast layer, trigger, never colliding with the tank - so the model
    /// mesh itself is untouched and keeps its normal appearance.</summary>
    internal static class MeshPieceArmour
    {
        static readonly HashSet<int> doneVehicles = new HashSet<int>();
        static Vehicle tracked;
        static readonly HashSet<int> donePieces = new HashSet<int>();
        static readonly (string key, string label, float ke, float ce)[] Items =
        {
            ("ex_armor_01", "Hull dozer blade", 20f, 20f),
            ("ex_decor_01", "Hull log", 10f, 15f), // must precede the generic ex_decor entry
            ("ex_decor", "External stowage box", 10f, 12f), // structural steel boxes, APS launchers, racks
            ("aps_kit", "Arena APS launcher", 10f, 12f), // APS_KIT mesh lives in its own prefab (units are metres, not 40/m)
            ("hatch_01", "Driver hatch", 60f, 75f), // driver hatch on the glacis: slightly thicker than the turret hatches
            ("hatch_02", "Turret commander hatch", 40f, 50f),
            ("hatch_03", "Turret loader hatch", 40f, 50f),
            ("hatch_06", "Engine deck hatch", 20f, 25f), // rear deck covers
            ("hatch_07", "Engine deck hatch", 20f, 25f),
            ("hatch_09", "Engine deck hatch", 20f, 25f), // third deck cover under the engine hatch
            ("bone_mg_aa_h_01", "Turret commander cupola", 40f, 50f), // same thickness as the hatch: they form one cupola
            ("vehicle#bone_gun", "Gun mantlet", 250f, 300f),
            ("bone_gun", "Gun mantlet", 250f, 300f), // cast mantlet block
        // bone_turret is the visual parent, not a separate shell. SkinPatchArmour owns its regions.
        };
        internal static void Run(Vehicle vic)
        {
            if (vic == null)
                return;
            tracked = vic; // the rescan loop reuses this vehicle
            if (!doneVehicles.Add(vic.GetInstanceID()))
                return;
            Scan(vic);
        }

        /// <summary>Re-scans for new meshes: the turret swap happens after spawn, so a single pass at spawn missed every
        /// hatch and APS box.</summary>
        internal static void Rescan(Vehicle vic)
        {
            if (vic != null)
                Scan(vic);
        }

        /// <summary>Scans the vehicle captured at mount time. Searching the scene for the player vehicle never worked, which
        /// is why the turret pieces were never picked up.</summary>
        internal static Vehicle TrackedVehicle()
        {
            return tracked;
        }

        internal static void RescanTracked()
        {
            if (tracked != null)
                Scan(tracked);
        }

        /// <summary>Called by the swap code the moment the turret hierarchy exists. Works directly on the tree it is given:
        /// no scene search, no waiting for a later pass, so the turret pieces are guaranteed to be seen.</summary>
        internal static void AttachTurretRoot(Transform root)
        {
            if (root == null)
                return;
            int made = AttachFrom(root, "turret");
            ModLog.Info("[MESHARM] turret pass made=" + made);
        }

        static int unreadable;
        static int AttachFrom(Transform root, string kind)
        {
            int made = 0;
            var owner = root.GetComponentInParent<Vehicle>(true);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.GetComponentInParent<B3AExteriorPiece>(true) != null)
                    continue;
                if (t.GetComponentInParent<Vehicle>(true) != owner)
                    continue;
                string n = t.name.ToLowerInvariant();
                (string key, string label, float ke, float ce) hit = default;
                bool found = false;
                foreach (var it in Items)
                {
                    if (!n.Contains(it.key))
                        continue;
                    hit = it;
                    found = true;
                    break;
                }

                if (!found)
                    continue;
                // the piece object itself often carries an empty MeshFilter (the geometry sits on a skinned child or on
                // a bone), so look for a usable mesh here first and then downwards.
                Mesh mesh = null;
                Transform anchor = t;
                Transform source = t;
                var mf = t.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                    mesh = mf.sharedMesh;
                if (mesh == null)
                {
                    var smr = t.GetComponent<SkinnedMeshRenderer>();
                    if (smr == null)
                        smr = t.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (smr != null && smr.sharedMesh != null)
                    {
                        mesh = smr.sharedMesh;
                        source = smr.transform;
                        anchor = smr.rootBone != null ? smr.rootBone : smr.transform;
                    }
                }

                if (mesh == null)
                {
                    var childMf = t.GetComponentInChildren<MeshFilter>(true);
                    if (childMf != null && childMf.sharedMesh != null && childMf.gameObject != t.gameObject)
                    {
                        mesh = childMf.sharedMesh;
                        source = anchor = childMf.transform;
                    }
                }

                if (mesh == null)
                {
                    ModLog.Info("[MESHARM] no mesh for " + t.name);
                    continue;
                }

                if (source.GetComponentInParent<Vehicle>(true) != owner || anchor.GetComponentInParent<Vehicle>(true) != owner || !donePieces.Add(source.gameObject.GetInstanceID()))
                    continue;
                makeHolder(source, mesh, hit, kind);
                made++;
            }

            return made;
        }

        static void Scan(Vehicle vic)
        {
            for (int l = 0; l < 32; l++)
                Physics.IgnoreLayerCollision(8, l, true);
            // Both replacement roots are children of this vehicle by the first scan.
            int made = 0;
            foreach (var smr in vic.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || smr.GetComponentInParent<B3AExteriorPiece>(true) != null)
                    continue;
                if (smr.GetComponentInParent<Vehicle>(true) != vic)
                    continue;
                string sn = smr.gameObject.name.ToLowerInvariant();
                (string key, string label, float ke, float ce) match = default;
                bool sfound = false;
                foreach (var it in Items)
                {
                    if (!sn.Contains(it.key))
                        continue;
                    match = it;
                    sfound = true;
                    break;
                }

                if (!sfound || !donePieces.Add(smr.gameObject.GetInstanceID()))
                    continue;
                makeHolder(smr.transform, smr.sharedMesh, match, "skinned");
                made++;
            }

            foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null || mf.GetComponentInParent<B3AExteriorPiece>(true) != null)
                    continue;
                if (mf.GetComponentInParent<Vehicle>(true) != vic)
                    continue;
                string n = mf.gameObject.name.ToLowerInvariant();
                (string key, string label, float ke, float ce) hit = default;
                bool found = false;
                foreach (var it in Items)
                {
                    if (!n.Contains(it.key))
                        continue;
                    hit = it;
                    found = true;
                    break;
                }

                if (!found)
                    continue;
                // only pieces that actually ride this vehicle
                if ((mf.transform.position - vic.transform.position).sqrMagnitude > 400f || !donePieces.Add(mf.gameObject.GetInstanceID()))
                    continue;
                if (!mf.sharedMesh.isReadable)
                {
                    unreadable++;
                    continue;
                }

                var holder = new GameObject(hit.label);
                holder.transform.SetParent(mf.transform, false);
                holder.transform.localPosition = Vector3.zero;
                holder.transform.localRotation = Quaternion.identity;
                holder.transform.localScale = Vector3.one;
                var rb = holder.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                var mc = holder.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                mc.isTrigger = false;
                var ua = holder.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = hit.ke;
                ua.PrimaryHeatRha = hit.ce;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                SetArmorName(ua, hit.label);
                var ui = holder.AddComponent<UniformArmorInfo>();
                try
                {
                    ui.ArmorSectionName = hit.label;
                }
                catch
                {
                }

                holder.layer = 8;
                ArmorLayers.Apply(holder);
                made++;
                ModLog.Info("[MESHARM] " + mf.gameObject.name + " -> " + hit.label + " ke=" + hit.ke + " ce=" + hit.ce);
            }

            if (made > 0)
                ModLog.Info("[MESHARM] added=" + made + " total=" + donePieces.Count);
        }

        static void SetArmorName(UniformArmor ua, string label)
        {
            if (ua == null)
                return;
            var fi = typeof(UniformArmor).GetField("_name", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(ua, label);
                return;
            }

            try
            {
                typeof(UniformArmor).GetMethod("SetName")?.Invoke(ua, new object[] { label });
            }
            catch
            {
            }
        }

        static void makeHolder(Transform anchor, Mesh mesh, (string key, string label, float ke, float ce) hit, string kind)
        {
            if (!mesh.isReadable)
            {
                unreadable++;
                return;
            }

            // Vertices are in model space. Keep each piece on its own nearest
            // swap root even while the next vehicle is being initialized.
            Transform modelRoot = anchor;
            for (var t = anchor; t != null; t = t.parent)
            {
                if (t.name == "B3A TURRET (swap)" || t.name == "B3A HULL (swap)")
                {
                    modelRoot = t;
                    break;
                }

                if (t.GetComponent<Vehicle>() != null)
                    break;
            }

            var holder = new GameObject(hit.label);
            holder.transform.SetParent(modelRoot, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one * 0.025f; // 40 units per metre -> metres
            var rb = holder.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var mc = holder.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;
            mc.isTrigger = false;
            var ua = holder.AddComponent<UniformArmor>();
            ua.PrimarySabotRha = hit.ke;
            ua.PrimaryHeatRha = hit.ce;
            ua.SecondarySabotRha = 0f;
            ua.SecondaryHeatRha = 0f;
            ua.AngleMatters = true;
            SetArmorName(ua, hit.label);
            var ui = holder.AddComponent<UniformArmorInfo>();
            try
            {
                ui.ArmorSectionName = hit.label;
            }
            catch
            {
            }

            holder.layer = 8;
            ArmorLayers.Apply(holder);
            ModLog.Info("[MESHARM] " + kind + " " + anchor.name + " -> " + hit.label + " ke=" + hit.ke + " ce=" + hit.ce);
        }
    }
}

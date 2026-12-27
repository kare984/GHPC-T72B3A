using System;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    // The export keeps its armature on the hull and the visible parts as
    // flattened siblings on the swapped turret. Rebuild the two working
    // pivots in that turret's frame, retaining each mesh's bind pose.
    internal static class KordMount
    {
        static Transform Pivot(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.position = position;
            pivot.rotation = rotation;
            return pivot;
        }

        static void ParentParts(Transform turret, Transform pivot, params string[] names)
        {
            foreach (var name in names)
            {
                var part = turret.Find(name);
                if (part)
                    part.SetParent(pivot, true);
            }
        }

        internal static void Attach(Transform turret, Transform hull, Transform ring)
        {
            var owner = hull.GetComponentInParent<Vehicle>(true);
            if (!owner || turret.Find("6P50 cradle"))
                return;
            var h = ring.Find("bone_mg_aa_h_01");
            var v = h ? h.Find("bone_mg_aa_v_01") : null;
            var e = v ? v.Find("emtr_mg_aa_flame_01") : null;
            if (!e || !turret.Find("bone_mg_aa_h_01") || !turret.Find("bone_mg_aa_v_01") || !turret.Find("gun_barrel_02"))
            {
                MelonLoader.MelonLogger.Warning("[T72B3A] Incomplete 6P50 rig, leaving the original turret intact");
                return;
            }

            Vector3 origin = hull.InverseTransformPoint(ring.position);
            Vector3 Point(Transform bone) => turret.TransformPoint(hull.InverseTransformPoint(bone.position) - origin);
            var frame = Pivot(turret, "6P50 cradle", turret.position, turret.rotation);
            frame.localScale = Vector3.one / turret.lossyScale.x;
            var yaw = Pivot(frame, h.name, Point(h), frame.rotation);
            // The longitudinal axis in the Blender armature is local +Y.
            Vector3 bore = turret.TransformDirection(hull.InverseTransformDirection(v.up));
            var pitch = Pivot(yaw, v.name, Point(v), Quaternion.LookRotation(bore, frame.up));
            var emitter = turret.Find(e.name);
            if (!emitter)
                emitter = new GameObject(e.name).transform;
            emitter.SetParent(pitch, false);
            emitter.localScale = Vector3.one;
            emitter.position = Point(e);
            emitter.localRotation = Quaternion.identity;
            // Commander IR lamp: ex_decor_10 and roll_01 are its bracket
            // and link. The lamp itself is the separate roll_02 mesh.
            ParentParts(turret, yaw, h.name, "hatch_02", "ex_decor_10", "roll_01", "roll_02");
            ParentParts(turret, pitch, v.name, "gun_barrel_02");
            // Each telescoping support has one pin on the gun and the other
            // on the rotating cradle. The flat mesh origins aren't the pins.
            void Pin(Transform parent, Transform original, string name)
            {
                var bone = original.Find(name);
                var mesh = turret.Find(name);
                if (bone && mesh)
                    mesh.SetParent(Pivot(parent, name, Point(bone), parent.rotation), true);
            }

            Pin(pitch, v, "roll_03");
            Pin(pitch, v, "roll_05");
            Pin(yaw, h, "roll_04");
            Pin(yaw, h, "roll_06");
            B3AExteriorArmor.TrackCupola(owner, yaw);
            RoofStation.Attach(owner, yaw, pitch, emitter, "6P50 Kord", "roll_03", "roll_04");
        }
    }
}

using System;
using System.IO;
using DC = GHPC.Equipment.DestructibleComponent;
using GHPC.Utility;
using UnityEngine;

namespace B3AMod
{
    // The isolated interior prefab only contains the PKT. This mesh is from
    // gun_barrel_02_xray in the full B3A file, in the 6P50 pitch frame.
    internal static class KordInterior
    {
        static Mesh mesh;
        static Mesh Load()
        {
            if (mesh)
                return mesh;
            using (var stream = typeof(KordInterior).Assembly.GetManifestResourceStream("B3A.KordInterior"))
            using (var input = new BinaryReader(stream))
            {
                if (input.ReadUInt32() != 0x31524f4b || input.ReadInt32() != 1815 || input.ReadInt32() != 4119)
                    throw new InvalidDataException("Unexpected Kord interior data");
                var vertices = new Vector3[1815];
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                var triangles = new int[4119];
                for (int i = 0; i < triangles.Length; i++)
                    triangles[i] = input.ReadUInt16();
                var result = new Mesh
                {
                    name = "B3A Kord interior",
                    vertices = vertices,
                    triangles = triangles
                };
                result.RecalculateBounds();
                result.RecalculateNormals();
                mesh = result;
                return result;
            }
        }

        // Both objects stay at the bind pose of the same joint. A separate
        // kinematic body keeps the ray mesh out of the chassis physics.
        internal static DC Hit(Transform joint)
        {
            var go = new GameObject("B3A Kord hit")
            {
                layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY,
                tag = "Penetrable"
            };
            go.transform.SetParent(joint, false);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = Load();
            var health = go.AddComponent<DC>();
            health.SetName("6P50 Kord");
            return health;
        }

        internal static void Display(Transform joint, Material material)
        {
            if (!joint || !material || joint.Find("gun_barrel_02_xray"))
                return;
            var go = new GameObject("gun_barrel_02_xray")
            {
                layer = 15
            };
            go.transform.SetParent(joint, false);
            go.AddComponent<MeshFilter>().sharedMesh = Load();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.AddComponent<B3AInteriorVisibility>();
            ModLog.Info("[B3AINTERIOR] Kord fitted to " + joint.name);
        }
    }
}

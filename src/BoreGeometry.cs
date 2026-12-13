using UnityEngine;
using System;
using System.IO;
using MelonLoader.Utils;

namespace B3AMod
{
    internal static class BoreGeometry
    {
        [Serializable]
        internal sealed class Anchor
        {
            public string mesh;
            public int vertexCount;
            public Vector3 boundsCenter, boundsSize, tip, rear;
        }

        [Serializable]
        internal sealed class AnchorFile
        {
            public Anchor[] anchors;
        }

        static AnchorFile saved;
        static bool tried;
        static bool Saved(Mesh mesh, out Vector3 tip, out Vector3 rear)
        {
            tip = rear = Vector3.zero;
            if (!tried)
            {
                tried = true;
                string path = Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "Sights", "muzzle_anchors.json");
                if (File.Exists(path))
                    saved = Newtonsoft.Json.JsonConvert.DeserializeObject<AnchorFile>(File.ReadAllText(path));
            }

            if (saved == null || saved.anchors == null)
                return false;
            foreach (var anchor in saved.anchors)
                if (anchor.mesh == mesh.name && anchor.vertexCount == mesh.vertexCount && (anchor.boundsCenter - mesh.bounds.center).sqrMagnitude < .000001f && (anchor.boundsSize - mesh.bounds.size).sqrMagnitude < .000001f)
                {
                    tip = anchor.tip;
                    rear = anchor.rear;
                    return true;
                }

            return false;
        }

        // The front annulus is perpendicular to the bore. Its plane supplies
        // the axis and its circular extents supply the centre. Do not use the
        // breech, thermal sleeve fittings, or one highest rim vertex as an axis.
        internal static bool Sample(Transform barrel, Vector3 forward, out Vector3 tip, out Vector3 rear)
        {
            tip = rear = Vector3.zero;
            if (barrel == null)
                return false;
            var mf = barrel.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            bool baked = false;
            if (mesh == null)
            {
                var skin = barrel.GetComponent<SkinnedMeshRenderer>();
                if (skin == null)
                    return false;
                mesh = new Mesh();
                skin.BakeMesh(mesh);
                baked = true;
            }

            if (!mesh.isReadable)
                return Saved(mesh, out tip, out rear);
            try
            {
                var vertices = mesh.vertices;
                var points = new Vector3[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                    points[i] = barrel.TransformPoint(vertices[i]);
                var indices = mesh.triangles;
                Vector3 axis = Vector3.zero, planePoint = Vector3.zero;
                float best = float.MinValue;
                forward.Normalize();
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = points[indices[i]];
                    var b = points[indices[i + 1]];
                    var c = points[indices[i + 2]];
                    var normal = Vector3.Cross(b - a, c - a);
                    if (normal.sqrMagnitude < 1e-14f)
                        continue;
                    normal.Normalize();
                    if (Vector3.Dot(normal, forward) < 0)
                        normal = -normal;
                    if (Vector3.Dot(normal, forward) < .98f)
                        continue;
                    var centre = (a + b + c) / 3;
                    float score = Vector3.Dot(centre, forward);
                    if (score > best)
                    {
                        best = score;
                        axis = normal;
                        planePoint = centre;
                    }
                }

                if (axis.sqrMagnitude < .5f)
                    return false;
                Vector3 sum = Vector3.zero;
                float cap = Vector3.Dot(planePoint, axis);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = points[indices[i]];
                    var b = points[indices[i + 1]];
                    var c = points[indices[i + 2]];
                    var normal = Vector3.Cross(b - a, c - a);
                    if (normal.sqrMagnitude < 1e-14f)
                        continue;
                    if (Vector3.Dot(normal, axis) < 0)
                        normal = -normal;
                    if (Vector3.Dot(normal.normalized, axis) > .999f && Mathf.Abs(Vector3.Dot((a + b + c) / 3, axis) - cap) < .0002f)
                        sum += normal;
                }

                if (sum.sqrMagnitude > .00000001f)
                    axis = sum.normalized;
                cap = Vector3.Dot(planePoint, axis);
                var right = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized;
                var up = Vector3.Cross(right, axis).normalized;
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                int count = 0;
                foreach (var p in points)
                    if (Mathf.Abs(Vector3.Dot(p, axis) - cap) < .0005f)
                    {
                        float x = Vector3.Dot(p, right), y = Vector3.Dot(p, up);
                        minX = Mathf.Min(minX, x);
                        maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                        count++;
                    }

                if (count < 6)
                    return false;
                var front = axis * cap + right * ((minX + maxX) * .5f) + up * ((minY + maxY) * .5f);
                tip = barrel.InverseTransformPoint(front);
                rear = barrel.InverseTransformPoint(front - axis * .35f);
                return true;
            }
            finally
            {
                if (baked)
                    UnityEngine.Object.Destroy(mesh);
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace B3AMod
{
    /// <summary>Skins the authored track mesh to the GAME suspension nodes ("Driven node for wheel_l_N" plus
    /// idler and sprocket). This is exactly how the stock track works: the game animates those nodes, so the
    /// belt follows the suspension with zero runtime bone math. Weights use the ARC-LENGTH position along the
    /// loop (3D proximity bound the upper and lower runs to different nodes and produced a bow-tie).</summary>
    public class TrackSkinGameNodes : MonoBehaviour
    {
        public Transform vehicle;
        public bool isLeft;
        public float wheelRadius = 0.37f;
        private void Start()
        {
            var srcSmr = GetComponent<SkinnedMeshRenderer>();
            Mesh mesh = srcSmr != null ? srcSmr.sharedMesh : null;
            if (mesh == null)
            {
                var mf = GetComponent<MeshFilter>();
                mesh = mf != null ? mf.sharedMesh : null;
            }

            if (mesh == null)
            {
                MelonLogger.Warning("[NodeSkin] no mesh");
                enabled = false;
                return;
            }

            var verts = mesh.vertices;
            if (verts.Length == 0)
            {
                MelonLogger.Warning("[NodeSkin] mesh not readable");
                enabled = false;
                return;
            }

            string tag = isLeft ? "_l_" : "_r_";
            var nodes = new List<Transform>();
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("driven node for wheel") && n.Contains(tag))
                    nodes.Add(t);
            }

            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant().Trim();
                if (isLeft && (n == "idler_l" || n == "sprocket_l"))
                    nodes.Add(t);
                if (!isLeft && (n == "idler_r" || n == "sprocket_r"))
                    nodes.Add(t);
            }

            if (nodes.Count < 3)
            {
                MelonLogger.Warning("[NodeSkin] nodes=" + nodes.Count);
                enabled = false;
                return;
            }

            var pts = new List<Vector3>();
            foreach (var t in nodes)
            {
                var r = t.GetComponent<Renderer>();
                pts.Add(r != null ? r.bounds.center : t.position);
            }

            pts.Sort((a, b) => a.z.CompareTo(b.z));
            var loop = new List<Vector3>();
            foreach (var p in pts)
                loop.Add(new Vector3(p.x, p.y - wheelRadius, p.z));
            for (int k = 1; k <= 8; k++)
            {
                float a = Mathf.PI * k / 8f;
                var last = pts[pts.Count - 1];
                loop.Add(new Vector3(last.x, last.y - wheelRadius * Mathf.Cos(a), last.z + wheelRadius * Mathf.Sin(a)));
            }

            for (int i = pts.Count - 1; i >= 0; i--)
                loop.Add(new Vector3(pts[i].x, pts[i].y + wheelRadius, pts[i].z));
            for (int k = 1; k <= 8; k++)
            {
                float a = Mathf.PI * k / 8f;
                var first = pts[0];
                loop.Add(new Vector3(first.x, first.y + wheelRadius * Mathf.Cos(a), first.z - wheelRadius * Mathf.Sin(a)));
            }

            var cum = new List<float>
            {
                0f
            };
            for (int i = 1; i < loop.Count; i++)
                cum.Add(cum[i - 1] + (loop[i] - loop[i - 1]).magnitude);
            float total = cum[cum.Count - 1] + (loop[0] - loop[loop.Count - 1]).magnitude;
            System.Func<Vector3, float> arcOf = (pos) =>
            {
                float best = float.MaxValue, bestS = 0f;
                for (int i = 1; i < loop.Count; i++)
                {
                    Vector3 a = loop[i - 1], b = loop[i], ab = b - a;
                    float t = Mathf.Clamp01(Vector3.Dot(pos - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    float d = (a + ab * t - pos).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        bestS = cum[i - 1] + ab.magnitude * t;
                    }
                }

                return bestS / Mathf.Max(0.0001f, total);
            };
            var sorted = new List<Transform>(nodes);
            sorted.Sort((a, b) => arcOf(a.position).CompareTo(arcOf(b.position)));
            var nodeArc = new float[sorted.Count];
            for (int i = 0; i < sorted.Count; i++)
                nodeArc[i] = arcOf(sorted[i].position);
            var bw = new BoneWeight[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                float a = arcOf(transform.TransformPoint(verts[i]));
                int b0 = 0, b1 = nodeArc.Length - 1;
                for (int k = 0; k < nodeArc.Length - 1; k++)
                    if (a >= nodeArc[k] && a <= nodeArc[k + 1])
                    {
                        b0 = k;
                        b1 = k + 1;
                        break;
                    }

                var w = new BoneWeight();
                w.boneIndex0 = b0;
                w.boneIndex1 = b1;
                w.weight0 = 1f;
                w.weight1 = 0f;
                bw[i] = w;
            }

            var skinned = Object.Instantiate(mesh);
            skinned.name = mesh.name + "_nodes";
            skinned.boneWeights = bw;
            var bp = new Matrix4x4[sorted.Count];
            for (int i = 0; i < sorted.Count; i++)
                bp[i] = sorted[i].worldToLocalMatrix * transform.localToWorldMatrix;
            skinned.bindposes = bp;
            var go = new GameObject(name + "_nodeskin");
            go.transform.SetParent(transform.parent, false);
            go.transform.position = transform.position;
            go.transform.rotation = transform.rotation;
            go.transform.localScale = transform.localScale;
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = skinned;
            smr.bones = sorted.ToArray();
            smr.rootBone = sorted[0];
            var r0 = GetComponent<Renderer>();
            if (r0 != null)
            {
                smr.sharedMaterial = r0.sharedMaterial;
                r0.enabled = false;
            }

            MelonLogger.Msg("[NodeSkin] side=" + (isLeft ? "L" : "R") + " nodes=" + sorted.Count + " verts=" + verts.Length);
        }
    }
}

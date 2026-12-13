using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace B3AMod
{
    /// <summary>Generates a lightweight belt (80 stations x 4 verts = 320) that follows the road wheels every
    /// frame. Deforming a 16k authored mesh was impossible on the CPU; a generated belt is a few hundred
    /// vertices, so this is cheap and stays continuous.</summary>
    public class ProceduralTrack : MonoBehaviour
    {
        public Transform vehicle;
        public Transform hull;
        public bool isLeft;
        public float radius = 0.37f;
        public float width = 0.52f;
        public float thickness = 0.09f;
        public int stations = 80;
        private readonly List<Vector3> loop = new List<Vector3>();
        private readonly List<Transform> wheels = new List<Transform>();
        private Mesh mesh;
        private Vector3[] verts;
        private Vector3[] normals;
        private float length;
        private float offset;
        private Vector3 lastWorld;
        private float lastLength;
        private void Start()
        {
            if (hull == null)
                hull = transform.parent;
            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.GetComponent<Renderer>() == null)
                    continue;
                string nm = t.name.ToLowerInvariant();
                if (nm.StartsWith("hul_"))
                    nm = nm.Substring(4);
                // road wheels AND the front idler / rear drive sprocket define the loop ends
                bool isRoad = System.Text.RegularExpressions.Regex.IsMatch(nm, @"^wheel_([lr])_\d+$");
                bool isEnd = nm.Contains("_front") || nm.Contains("_drive");
                if (!isRoad && !isEnd)
                    continue;
                if (nm.Contains("_l_") != isLeft)
                    continue;
                if (Mathf.Abs(t.position.y - vehicle.position.y) > 5f)
                    continue;
                wheels.Add(t);
            }

            wheels.Sort((a, b) => hull.InverseTransformPoint(a.position).z.CompareTo(hull.InverseTransformPoint(b.position).z));
            if (wheels.Count < 2)
            {
                MelonLogger.Warning("[ProcTrack] wheels=" + wheels.Count);
                enabled = false;
                return;
            }

            var go = new GameObject("B3A_BELT_" + (isLeft ? "L" : "R"));
            go.transform.SetParent(hull, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one; // the mesh is built in hull-local units instead
            mesh = new Mesh();
            mesh.name = "belt_" + (isLeft ? "L" : "R");
            int vcount = (stations + 1) * 4;
            verts = new Vector3[vcount];
            normals = new Vector3[vcount];
            mesh.vertices = verts;
            mesh.normals = normals;
            var tris = new List<int>();
            for (int i = 0; i < stations; i++)
            {
                int a = i * 4, b = (i + 1) * 4;
                // four quad faces: outer, inner, left edge, right edge
                AddQuad(tris, a + 0, b + 0, b + 1, a + 1);
                AddQuad(tris, a + 3, b + 3, b + 2, a + 2);
                AddQuad(tris, a + 2, b + 2, b + 0, a + 0);
                AddQuad(tris, a + 1, b + 1, b + 3, a + 3);
            }

            mesh.triangles = tris.ToArray();
            mesh.MarkDynamic();
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            // reuse the authored track material so it looks right
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterial == null)
                    continue;
                string rn = r.name.ToLowerInvariant();
                if (!rn.Contains("track"))
                    continue;
                mr.sharedMaterial = r.sharedMaterial;
                break;
            }

            mr.enabled = true;
            // hide the authored loop: the generated belt replaces it
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (!r.name.ToLowerInvariant().Contains("track"))
                    continue;
                r.enabled = false;
            }

            MelonLogger.Msg("[ProcTrack] side=" + (isLeft ? "L" : "R") + " wheels=" + wheels.Count + " verts=" + vcount + " mat=" + (mr.sharedMaterial != null));
        }

        private static void AddQuad(List<int> t, int a, int b, int c, int d)
        {
            t.Add(a);
            t.Add(b);
            t.Add(c);
            t.Add(a);
            t.Add(c);
            t.Add(d);
        }

        private void BuildLoop()
        {
            loop.Clear();
            float hs2 = Mathf.Abs(hull.lossyScale.x);
            if (hs2 < 0.0001f)
                hs2 = 1f;
            float rLocal = radius / hs2; // radius is authored in metres, the loop lives in hull units
            var bottom = new List<Vector3>();
            var top = new List<Vector3>();
            foreach (var w in wheels)
            {
                var r = w.GetComponent<Renderer>();
                Vector3 c = r != null ? hull.InverseTransformPoint(r.bounds.center) : hull.InverseTransformPoint(w.position);
                bottom.Add(new Vector3(c.x, c.y - rLocal, c.z));
                top.Add(new Vector3(c.x, c.y + rLocal, c.z));
            }

            loop.AddRange(bottom);
            Vector3 rb = bottom[bottom.Count - 1], rt = top[top.Count - 1];
            for (int k = 1; k <= 8; k++)
            {
                float a = Mathf.PI * k / 8f;
                loop.Add(new Vector3(rb.x, rb.y + Mathf.Sin(a) * rLocal, rb.z + (1f - Mathf.Cos(a)) * rLocal));
            }

            for (int i = top.Count - 1; i >= 0; i--)
                loop.Add(top[i]);
            Vector3 bt = bottom[0];
            for (int k = 1; k <= 8; k++)
            {
                float a = Mathf.PI * k / 8f;
                loop.Add(new Vector3(bt.x, bt.y + Mathf.Sin(a) * rLocal, bt.z - (1f - Mathf.Cos(a)) * rLocal));
            }

            length = 0f;
            for (int i = 1; i < loop.Count; i++)
                length += Vector3.Distance(loop[i - 1], loop[i]);
            length += Vector3.Distance(loop[loop.Count - 1], loop[0]);
        }

        private Vector3 PointAt(float s)
        {
            s = Mathf.Repeat(s, Mathf.Max(0.01f, length));
            for (int i = 1; i < loop.Count; i++)
            {
                float d = Vector3.Distance(loop[i - 1], loop[i]);
                if (s <= d)
                    return Vector3.Lerp(loop[i - 1], loop[i], s / Mathf.Max(d, 0.0001f));
                s -= d;
            }

            return loop[0];
        }

        private void LateUpdate()
        {
            if (mesh == null)
                return;
            BuildLoop();
            if (length < 0.01f)
                return;
            if (lastLength <= 0f)
                lastLength = length;
            float moved = Vector3.Dot(vehicle.position - lastWorld, vehicle.forward);
            if (lastWorld == Vector3.zero)
                moved = 0f;
            lastWorld = vehicle.position;
            offset += moved;
            // convert metres to hull-local units: the hull root carries a 0.025 scale
            float hs = Mathf.Abs(hull.lossyScale.x);
            if (hs < 0.0001f)
                hs = 1f;
            float halfW = (width * 0.5f) / hs;
            float halfT = (thickness * 0.5f) / hs;
            for (int i = 0; i <= stations; i++)
            {
                float s = offset + (float)i / stations * length;
                Vector3 p = PointAt(s);
                Vector3 pNext = PointAt(s + length * 0.01f);
                Vector3 dir = (pNext - p).normalized;
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized * halfW;
                Vector3 upv = Vector3.Cross(side.normalized, dir).normalized * halfT;
                int b = i * 4;
                verts[b + 0] = p - side + upv;
                verts[b + 1] = p + side + upv;
                verts[b + 2] = p - side - upv;
                verts[b + 3] = p + side - upv;
            }

            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}

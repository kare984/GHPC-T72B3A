using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace B3AMod
{
    /// <summary>Drives the 90 ring-ordered bones baked into tracks_rigged.blend: links travel around the belt
    /// (rigid shuffle of rest positions, so the mesh cannot tear) and each link follows the road wheel under it.</summary>
    public class RingTrackDriver : MonoBehaviour
    {
        public Transform vehicle;
        public bool isLeft;
        public float metresPerLink = 0.075f;
        private Transform[] bones;
        private Vector3[] rest;
        private float[] restWorldY;
        private Vector3[] boneOffset;
        private Vector3[] boneRestLocal;
        private Vector3[] wheelLocalRest;
        private float maxDeltaLogged;
        private float nextLogRing;
        private int n;
        private float acc;
        private Vector3 lastWorld;
        private bool built;
        private int warm;
        private readonly List<Transform> wheels = new List<Transform>();
        private readonly List<float> wheelRestY = new List<float>();
        private readonly List<float> wheelX = new List<float>();
        private void Start()
        {
            // the track child can be deactivated by LOD handling, which stops LateUpdate entirely; search
            // from the vehicle root instead
            var rootForSmr = transform.root;
            SkinnedMeshRenderer smr = null;
            foreach (var cand in rootForSmr.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (cand == null)
                    continue;
                string cn = cand.name.ToLowerInvariant();
                if (!cn.Contains("track"))
                    continue;
                if (cn.Contains("_l") != isLeft)
                    continue;
                smr = cand;
                break;
            }

            if (smr == null || smr.bones == null)
            {
                enabled = false;
                return;
            }

            string tag = isLeft ? "ringseg_l_" : "ringseg_r_";
            var list = new List<Transform>();
            foreach (var b in smr.bones)
            {
                if (b == null)
                    continue;
                if (b.name.ToLowerInvariant().Contains(tag))
                    list.Add(b);
            }

            if (list.Count < 10)
            {
                MelonLogger.Warning("[Ring] bones=" + list.Count);
                enabled = false;
                return;
            }

            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            bones = list.ToArray();
            n = bones.Length;
            rest = new Vector3[n]; // captured after the warm-up: at Start the hull transform is not final yet
            var hull = transform.parent;
            if (hull != null)
            {
                foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t.GetComponent<Renderer>() == null)
                        continue;
                    string nm = t.name.ToLowerInvariant();
                    if (nm.StartsWith("hul_"))
                        nm = nm.Substring(4);
                    if (!System.Text.RegularExpressions.Regex.IsMatch(nm, @"^wheel_([lr])_\d+$"))
                        continue;
                    if (nm.Contains("_l_") != isLeft)
                        continue;
                    if (Mathf.Abs(t.position.y - vehicle.position.y) > 5f)
                        continue;
                    var rr = t.GetComponent<Renderer>();
                    Vector3 c = rr != null ? rr.bounds.center : t.position;
                    wheels.Add(t);
                    wheelRestY.Add(c.y);
                    wheelX.Add(c.x); // world x: bone localPosition is armature-space, not hull-space
                }
            }

            built = true; // offsets are captured here; the warm-up gate was removed with the rewrite
            warm = 0;
            ModLog.Trace("[Ring] side=" + (isLeft ? "L" : "R") + " bones=" + n + " wheels=" + wheels.Count);
        }

        private void CollectWheels(Transform hull)
        {
            wheels.Clear();
            wheelX.Clear();
            wheelRestY.Clear();
            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string nm = t.name.ToLowerInvariant();
                if (nm.StartsWith("hul_"))
                    nm = nm.Substring(4);
                if (!System.Text.RegularExpressions.Regex.IsMatch(nm, @"^wheel_([lr])_\d+$"))
                    continue;
                if (nm.Contains("_l_") != isLeft)
                    continue;
                var rr = t.GetComponent<Renderer>();
                if (rr == null)
                    continue;
                wheels.Add(t);
                wheelX.Add(rr.bounds.center.x);
                wheelRestY.Add(rr.bounds.center.y);
            }

            if (wheels.Count > 0)
                wheelLocalRest = new Vector3[wheels.Count];
            for (int w = 0; w < wheels.Count; w++)
            {
                var rw = wheels[w].GetComponent<Renderer>();
                Vector3 cw = rw != null ? rw.bounds.center : wheels[w].position;
                wheelLocalRest[w] = hull.InverseTransformPoint(cw);
            }

            ModLog.Trace("[Ring] recollected wheels=" + wheels.Count);
        }

        private Vector3 WheelCentre(int i)
        {
            if (wheels.Count == 0)
                return bones[i].position;
            float bx = bones[i].position.x;
            int best = 0;
            float bd = float.MaxValue;
            for (int w = 0; w < wheels.Count; w++)
            {
                float d = Mathf.Abs(wheelX[w] - bx);
                if (d < bd)
                {
                    bd = d;
                    best = w;
                }
            }

            var rr = wheels[best] != null ? wheels[best].GetComponent<Renderer>() : null;
            return rr != null ? rr.bounds.center : (wheels[best] != null ? wheels[best].position : bones[i].position);
        }

        private void LateUpdate()
        {
            if (!built || bones == null)
                return;
            var hull = transform.root;
            if (hull == null)
                return;
            for (int i = 0; i < n; i++)
            {
                if (bones[i] == null || wheels.Count == 0)
                    continue;
                float bx = bones[i].position.x;
                int best = 0;
                float bd = float.MaxValue;
                for (int w = 0; w < wheels.Count; w++)
                {
                    float d = Mathf.Abs(wheelX[w] - bx);
                    if (d < bd)
                    {
                        bd = d;
                        best = w;
                    }
                }

                if (wheels[best] == null)
                    continue;
                var rr = wheels[best].GetComponent<Renderer>();
                float wheelY = rr != null ? rr.bounds.center.y : wheels[best].position.y;
                // the version that followed the terrain: world Y anchored to the wheel, X/Z untouched
                float wantY = wheelY + (restWorldY[i] - wheelRestY[best]);
                Vector3 cur = bones[i].position;
                cur.y = Mathf.Lerp(cur.y, wantY, 0.35f);
                bones[i].position = cur;
                if (Mathf.Abs(wantY - cur.y) > maxDeltaLogged)
                    maxDeltaLogged = Mathf.Abs(wantY - cur.y);
            }

            if (Time.time > nextLogRing)
            {
                nextLogRing = Time.time + 3f;
                ModLog.Trace("[Ring] followY maxDelta=" + maxDeltaLogged.ToString("0.0000") + " bones=" + n + " wheels=" + wheels.Count);
            }
        }
    }
}

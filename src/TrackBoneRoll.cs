using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace B3AMod
{
    /// <summary>Rolls the ring-ordered track bones (links travel around the belt) AND offsets each bone by the
    /// vertical travel of its nearest road wheel, so the belt follows the suspension per station instead of
    /// hanging rigidly in the hull.</summary>
    public class TrackBoneRoll : MonoBehaviour
    {
        public Transform vehicle;
        public bool isLeft;
        public float metresPerLink = 0.075f;
        private Transform[] bones;
        private Vector3[] rest;
        private int n;
        private float acc;
        private Vector3 lastWorld;
        private bool built;
        private readonly List<Transform> wheels = new List<Transform>();
        private readonly List<float> wheelRestY = new List<float>();
        private readonly List<float> wheelLocalX = new List<float>();
        private void Start()
        {
            var smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null || smr.bones == null)
            {
                enabled = false;
                return;
            }

            string tag = isLeft ? "trackseg_l" : "trackseg_r";
            var list = new List<Transform>();
            foreach (var b in smr.bones)
            {
                if (b == null)
                    continue;
                if (b.name.ToLowerInvariant().Contains(tag))
                    list.Add(b);
            }

            if (list.Count == 0)
            {
                MelonLogger.Warning("[TrackRoll] no bones");
                enabled = false;
                return;
            }

            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            bones = list.ToArray();
            n = bones.Length;
            rest = new Vector3[n];
            for (int i = 0; i < n; i++)
                rest[i] = bones[i].localPosition;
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
                    var r = t.GetComponent<Renderer>();
                    wheels.Add(t);
                    wheelRestY.Add(r != null ? r.bounds.center.y : t.position.y);
                    wheelLocalX.Add(hull.InverseTransformPoint(r != null ? r.bounds.center : t.position).x);
                }
            }

            built = true;
            ModLog.Trace("[TrackRoll] side=" + (isLeft ? "L" : "R") + " bones=" + n + " wheels=" + wheels.Count);
        }

        private void LateUpdate()
        {
            if (!built)
                return;
            float moved = Vector3.Dot(vehicle.position - lastWorld, vehicle.forward);
            if (lastWorld == Vector3.zero)
                moved = 0f;
            lastWorld = vehicle.position;
            acc += moved;
            int shift = Mathf.FloorToInt(acc / Mathf.Max(0.005f, metresPerLink));
            var hull = transform.parent;
            float scale = hull != null ? Mathf.Abs(hull.lossyScale.y) : 1f;
            if (scale < 0.0001f)
                scale = 1f;
            for (int i = 0; i < n; i++)
            {
                if (bones[i] == null)
                    continue;
                int j = ((i + shift) % n + n) % n;
                Vector3 lp = rest[j];
                // vertical follow: use the travel of the road wheel nearest to this bone
                if (wheels.Count > 0)
                {
                    float bx = rest[i].x;
                    int best = 0;
                    float bd = float.MaxValue;
                    for (int w = 0; w < wheels.Count; w++)
                    {
                        float d = Mathf.Abs(wheelLocalX[w] - bx);
                        if (d < bd)
                        {
                            bd = d;
                            best = w;
                        }
                    }

                    var wr = wheels[best] != null ? wheels[best].GetComponent<Renderer>() : null;
                    float curY = wr != null ? wr.bounds.center.y : (wheels[best] != null ? wheels[best].position.y : wheelRestY[best]);
                    lp.y += (curY - wheelRestY[best]) / scale;
                }

                bones[i].localPosition = lp;
            }
        }
    }
}

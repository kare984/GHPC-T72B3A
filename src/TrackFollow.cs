using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Makes the model's own skinned tracks follow the road wheels' vertical travel.
    ///
    /// The track keeps its own bones and bind pose (that is what makes the belt hug the wheels), and this component
    /// only applies each wheel's DELTA to the track bones sitting above that wheel. Unlike rebinding to the game
    /// bones, the authored rest pose is preserved, so the shape stays correct while the belt still moves with the
    /// suspension.
    /// </summary>
    public class TrackFollow : MonoBehaviour
    {
        public Transform vehicle;
        public GameObject hull;
        public List<Transform> trackRoots = new List<Transform>();
        private class Wheel
        {
            public Transform t;
            public float restY;
            public float x;
        }

        private class Bone
        {
            public Transform t;
            public Vector3 restPos;
            public int wheel;
        }

        private readonly List<Wheel> wheels = new List<Wheel>();
        private readonly List<Bone> bones = new List<Bone>();
        private bool built;
        private void Build()
        {
            built = true;
            if (hull == null)
                return;
            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (!(n.StartsWith("wheel_l_") || n.StartsWith("wheel_r_")))
                    continue;
                if (t.GetComponent<Renderer>() == null)
                    continue;
                if (!char.IsDigit(n[n.Length - 1]))
                    continue; // road wheels only
                wheels.Add(new Wheel { t = t, restY = t.position.y, x = t.position.x });
            }

            if (wheels.Count == 0)
            {
                ModLog.Trace("[TF] no road wheels found");
                return;
            }

            foreach (var root in trackRoots)
            {
                if (root == null)
                    continue;
                foreach (var b in root.GetComponentsInChildren<Transform>(true))
                {
                    if (b == null)
                        continue;
                    int best = -1;
                    float bestD = float.MaxValue;
                    for (int i = 0; i < wheels.Count; i++)
                    {
                        float d = Mathf.Abs(b.position.x - wheels[i].x);
                        if (d < bestD)
                        {
                            bestD = d;
                            best = i;
                        }
                    }

                    if (best < 0)
                        continue;
                    bones.Add(new Bone { t = b, restPos = b.position, wheel = best });
                }
            }

            ModLog.Trace("[TF] wheels=" + wheels.Count + " bones=" + bones.Count);
        }

        private void LateUpdate()
        {
            if (!built)
            {
                Build();
                return;
            }

            if (bones.Count == 0 || wheels.Count == 0)
                return;
            // per-wheel vertical delta relative to the authored rest pose
            var delta = new float[wheels.Count];
            bool any = false;
            for (int i = 0; i < wheels.Count; i++)
            {
                if (wheels[i].t == null)
                    continue;
                delta[i] = wheels[i].t.position.y - wheels[i].restY;
                if (Mathf.Abs(delta[i]) > 0.0005f)
                    any = true;
            }

            if (!any)
                return;
            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                if (b.t == null)
                    continue;
                b.t.position = b.restPos + new Vector3(0f, delta[b.wheel], 0f);
            }
        }
    }
}

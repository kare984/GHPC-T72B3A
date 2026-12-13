using System.Collections.Generic;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Drives the stock track chain bones so the skinned track loop wraps the model running gear.
    ///
    /// The game chain is a skinned mesh; its bones are the loop, not a spline. To make it fit the
    /// model wheels every link bone is placed on a model wheel:
    ///   idler_l / idler_r          -> model idler   (front end of the loop)
    ///   sprocket_l / sprocket_r    -> model sprocket (rear end of the loop)
    ///   track_l_1..6 / track_r_1..6 -> road wheel contact points (lowest point of each wheel)
    /// The model wheels are themselves driven by the game suspension bones, so the loop keeps the
    /// game's motion and terrain reaction.
    /// </summary>
    public class TrackBinder : MonoBehaviour
    {
        public Vehicle vic;
        public GameObject hull;
        private readonly List<Transform> bones = new List<Transform>();
        private readonly List<Transform> targets = new List<Transform>();
        private readonly List<float> drop = new List<float>();
        private bool ready;
        private void Start()
        {
            Build();
        }

        private void Build()
        {
            if (vic == null || hull == null)
                return;
            var pivots = new List<WheelFollow>();
            foreach (var pv in hull.GetComponentsInChildren<WheelFollow>(true))
                if (pv.target != null)
                    pivots.Add(pv);
            string[] ends =
            {
                "idler_l",
                "idler_r",
                "sprocket_l",
                "sprocket_r"
            };
            foreach (var name in ends)
                AddPair(name, name, pivots, 0f);
            for (int i = 1; i <= 6; i++)
            {
                AddPair("track_l_" + i, "wheel_l_" + i, pivots, 0.38f);
                AddPair("track_r_" + i, "wheel_r_" + i, pivots, 0.38f);
            }

            ready = bones.Count > 0;
            MelonLogger.Msg("[TrackBinder] pairs=" + bones.Count + " of 16");
        }

        private void AddPair(string boneName, string targetName, List<WheelFollow> pivots, float yDrop)
        {
            Transform bone = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (t.name.ToLowerInvariant() == boneName)
                {
                    bone = t;
                    break;
                }
            }

            if (bone == null)
                return;
            Transform target = null;
            foreach (var pv in pivots)
                if (pv.target.name.ToLowerInvariant() == targetName)
                {
                    target = pv.transform;
                    break;
                }

            if (target == null)
                return;
            bones.Add(bone);
            targets.Add(target);
            drop.Add(yDrop);
        }

        // live tuning: the values are readable in the log while the game runs, so the chain can
        // be dialled in without restarting
        private Vector3 idlerShift;
        private Vector3 sprocketShift;
        private float wheelDrop = 0.38f;
        private void Update()
        {
            bool changed = false;
            float step = 0.05f;
            if (Input.GetKeyDown(KeyCode.Keypad8))
            {
                idlerShift += Vector3.forward * step;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad2))
            {
                idlerShift -= Vector3.forward * step;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad9))
            {
                sprocketShift += Vector3.forward * step;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad3))
            {
                sprocketShift -= Vector3.forward * step;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad7))
            {
                wheelDrop += step;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad1))
            {
                wheelDrop -= step;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad6))
            {
                idlerShift += Vector3.right * step;
                sprocketShift += Vector3.right * step;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad4))
            {
                idlerShift -= Vector3.right * step;
                sprocketShift -= Vector3.right * step;
                changed = true;
            }

            if (changed)
                MelonLogger.Msg("[TrackBinder] idler=" + idlerShift.ToString("0.00") + " sprocket=" + sprocketShift.ToString("0.00") + " drop=" + wheelDrop.ToString("0.00"));
        }

        private void LateUpdate()
        {
            if (!ready)
                return;
            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                var t = targets[i];
                if (b == null || t == null)
                    continue;
                Vector3 shift = Vector3.zero;
                if (i == 0 || i == 1)
                    shift = idlerShift;
                else if (i == 2 || i == 3)
                    shift = sprocketShift;
                b.position = t.position + shift + Vector3.down * (drop[i] > 0f ? wheelDrop : 0f);
                b.rotation = t.rotation;
            }
        }
    }
}

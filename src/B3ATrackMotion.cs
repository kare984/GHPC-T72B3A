using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace B3AMod
{
    // One signed belt velocity per side. Native physics supplies slip and pivot
    // steering; every visual wheel converts this velocity using its own radius.
    internal sealed class B3ATrackMotion : MonoBehaviour
    {
        sealed class Input
        {
            internal Component Controller;
            internal FieldInfo Wheel, Rpm, Radius;
            internal bool Left;
        }

        readonly List<Input> inputs = new List<Input>();
        float retry;
        internal static float Speed(Transform vehicle, bool left)
        {
            if (vehicle == null)
                return 0;
            var c = vehicle.GetComponent<B3ATrackMotion>() ?? vehicle.gameObject.AddComponent<B3ATrackMotion>();
            return c.Read(left);
        }

        static readonly Regex WheelStationPattern = new Regex(@"wheel[ _]*([lr])[ _]*0*([1-6])$", RegexOptions.IgnoreCase);
        internal static Match WheelStation(string visualName, string controllerName)
        {
            var match = WheelStationPattern.Match(visualName ?? "");
            return match.Success ? match : WheelStationPattern.Match(controllerName ?? "");
        }

        void Bind()
        {
            inputs.Clear();
            var seen = new HashSet<string>();
            foreach (var c in GetComponentsInChildren<NWH.WheelController3D.WheelController>(true))
            {
                var t = c.GetType();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var visual = t.GetField("visualTrans", flags)?.GetValue(c) as Transform;
                var match = WheelStation(visual != null ? visual.name : null, c.name);
                if (!match.Success)
                    continue;
                string side = match.Groups[1].Value.ToLowerInvariant();
                var wheel = t.GetField("wheel", flags);
                var rpm = wheel?.FieldType.GetField("rpm", flags);
                var radius = wheel?.FieldType.GetField("tireRadius", flags);
                if (rpm != null && radius != null && seen.Add(side + match.Groups[2].Value))
                    inputs.Add(new Input { Controller = c, Wheel = wheel, Rpm = rpm, Radius = radius, Left = side == "l" });
            }
        }

        internal float Read(bool left)
        {
            if (inputs.Count == 0 && Time.time >= retry)
            {
                Bind();
                retry = Time.time + 1;
            }

            float sum = 0;
            int n = 0;
            foreach (var i in inputs)
            {
                if (i.Left != left || i.Controller == null)
                    continue;
                var w = i.Wheel.GetValue(i.Controller);
                if (w == null)
                    continue;
                float rpm = (float)i.Rpm.GetValue(w), r = (float)i.Radius.GetValue(w);
                float speed = rpm * (2 * Mathf.PI / 60) * r;
                if (r > 0 && !float.IsNaN(speed) && !float.IsInfinity(speed))
                {
                    sum += speed;
                    n++;
                }
            }

            return n > 0 ? sum / n : 0;
        }

        internal static float WheelRadius(Transform mesh, Transform vehicle)
        {
            var mf = mesh.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                return .38f;
            var b = mf.sharedMesh.bounds;
            float r = 0;
            for (int i = 0; i < 8; i++)
            {
                var p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var d = vehicle.InverseTransformDirection(mesh.TransformVector(p - b.center));
                r = Mathf.Max(r, Mathf.Abs(d.y), Mathf.Abs(d.z));
            }

            return Mathf.Max(.01f, r);
        }

        internal static float Degrees(float speed, float radius, float dt) => speed * dt / Mathf.Max(.01f, radius) * Mathf.Rad2Deg;
    }
}

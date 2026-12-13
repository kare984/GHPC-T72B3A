using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace B3AMod
{
    // Visual kinematics driven by the game's existing suspension physics.
    // Positions are metric hull-space points; FBX scale and world pitch/roll
    // never enter the linkage equations. No changes to vehicle force/damage.
    [DefaultExecutionOrder(-50)]
    public sealed class ArticulatedSuspension : MonoBehaviour
    {
        class Input
        {
            internal MonoBehaviour Controller;
            internal FieldInfo Spring, Wheel, Length, Rpm;
            internal float Rest;
            internal bool Captured;
            internal bool Geometry(out Vector3 centre, out float radius)
            {
                centre = default(Vector3);
                radius = 0;
                if (Controller == null)
                    return false;
                var w = Wheel.GetValue(Controller);
                if (w == null)
                    return false;
                var p = w.GetType().GetField("worldPosition");
                var r = w.GetType().GetField("tireRadius");
                if (p == null || r == null)
                    return false;
                centre = (Vector3)p.GetValue(w);
                radius = (float)r.GetValue(w);
                return radius > .05f && radius < 1 && Vector3.Distance(centre, Controller.transform.position) < 3;
            }

            internal bool Read(out float travel, out float rpm)
            {
                travel = rpm = 0;
                if (Controller == null)
                    return false;
                var s = Spring.GetValue(Controller);
                var w = Wheel.GetValue(Controller);
                if (s == null || w == null)
                    return false;
                float length = (float)Length.GetValue(s);
                rpm = (float)Rpm.GetValue(w);
                if (float.IsNaN(length) || float.IsInfinity(length) || float.IsNaN(rpm) || float.IsInfinity(rpm))
                    return false;
                if (!Captured)
                {
                    Rest = length;
                    Captured = true;
                }

                travel = Rest - length;
                return true;
            }
        }

        class Station
        {
            internal string Key;
            internal Vector3 Pivot, Axle, WheelCentre, A, B;
            internal Transform WheelMesh, ArmMesh, BodyMesh, RodMesh, WheelCarrier, ArmCarrier, BodyCarrier, RodCarrier;
            internal Input Physics;
            internal float Min, Max, Angle, Spin, Radius, BeltDrop;
            internal bool Damper;
        }

        readonly List<Station> stations = new List<Station>();
        readonly HashSet<Transform> owned = new HashSet<Transform>();
        Transform frame, vehicleRoot;
        float nextLog;
        internal bool Owns(Transform t) => owned.Contains(t);
        internal bool TryRestContact(Transform wheel, out Vector3 point, out float radius)
        {
            foreach (var s in stations)
            {
                if (s.WheelMesh != wheel)
                    continue;
                point = World(s.WheelCentre);
                // The lower guides support the outside of the tread. Match the
                // contact surface used by LateUpdate even if the wheel has spun
                // by the time the delayed track binding runs.
                radius = s.Radius + s.BeltDrop;
                return true;
            }

            point = default(Vector3);
            radius = 0f;
            return false;
        }

        Vector3 Point(Vector3 p) => Quaternion.Inverse(frame.rotation) * (p - frame.position);
        Vector3 World(Vector3 p) => frame.position + frame.rotation * p;
        static string Name(string n) => n.ToLowerInvariant().Replace("hul_", "").Replace("_tb_", "_");
        internal bool Initialize(Transform vehicle, Transform hull)
        {
            frame = hull;
            vehicleRoot = vehicle;
            var nodes = new Dictionary<string, Transform>();
            var parts = new Dictionary<string, Transform>();
            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                string n = Name(t.name);
                if (!nodes.ContainsKey(n))
                    nodes[n] = t;
                var mf = t.GetComponent<MeshFilter>();
                var r = t.GetComponent<Renderer>();
                if (mf == null || mf.sharedMesh == null || r == null || !r.enabled || !t.gameObject.activeInHierarchy)
                    continue;
                var m = Regex.Match(n, @"^wheel_([lr])_0*(\d+)$");
                if (m.Success)
                    n = "wheel_" + m.Groups[1] + "_" + int.Parse(m.Groups[2].Value).ToString("D2");
                parts[n] = t;
            }

            var inputs = new Dictionary<string, Input>();
            foreach (var mb in vehicle.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "WheelController")
                    continue;
                var type = mb.GetType();
                var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var visual = type.GetField("visualTrans", flags)?.GetValue(mb) as Transform;
                var m = B3ATrackMotion.WheelStation(visual != null ? visual.name : null, mb.name);
                if (!m.Success)
                    continue;
                var sf = type.GetField("spring", flags);
                var wf = type.GetField("wheel", flags);
                if (sf == null || wf == null)
                    continue;
                var lf = sf.FieldType.GetField("length", flags);
                var rf = wf.FieldType.GetField("rpm", flags);
                if (lf == null || rf == null)
                    continue;
                inputs[m.Groups[1].Value.ToLowerInvariant() + "_" + int.Parse(m.Groups[2].Value).ToString("D2")] = new Input
                {
                    Controller = mb,
                    Spring = sf,
                    Wheel = wf,
                    Length = lf,
                    Rpm = rf
                };
            }

            // Validate every station before reparenting anything. An incomplete
            // rig retains the prior driver intact rather than half-binding it.
            foreach (string side in new[]
            {
                "l",
                "r"
            }

            )
                for (int i = 1; i <= 6; i++)
                {
                    string key = side + "_" + i.ToString("D2");
                    Transform p, c, w, arm;
                    if (!nodes.TryGetValue("bone_suspension_" + key, out p) || !nodes.TryGetValue("bone_wheel_" + key, out c) || !parts.TryGetValue("wheel_" + key, out w) || !parts.TryGetValue("suspension_" + key, out arm) || !inputs.ContainsKey(key))
                    {
                        ModLog.Info("[SUSPENSION] incomplete station=" + key + "; previous driver retained");
                        stations.Clear();
                        return false;
                    }

                    var s = new Station
                    {
                        Key = key,
                        Pivot = Point(p.position),
                        Axle = Point(c.position),
                        WheelMesh = w,
                        ArmMesh = arm,
                        Physics = inputs[key],
                        Radius = B3ATrackMotion.WheelRadius(w, vehicle)
                    };
                    var mf = w.GetComponent<MeshFilter>();
                    s.WheelCentre = Point(w.TransformPoint(mf.sharedMesh.bounds.center));
                    if (i == 1 || i == 2 || i == 6)
                    {
                        Transform a, b, body, rod;
                        if (!nodes.TryGetValue("bone_suspension_" + key + "_02", out a) || !nodes.TryGetValue("bone_suspension_" + key + "_01", out b) || !parts.TryGetValue("suspension_" + key + "_02", out body) || !parts.TryGetValue("suspension_" + key + "_01", out rod))
                        {
                            ModLog.Info("[SUSPENSION] missing damper=" + key + "; previous driver retained");
                            stations.Clear();
                            return false;
                        }

                        s.Damper = true;
                        s.A = Point(a.position);
                        s.B = Point(b.position);
                        s.BodyMesh = body;
                        s.RodMesh = rod;
                    }

                    Vector3 rest = s.Axle - s.Pivot;
                    float angle = SuspensionGeometry.Angle(rest);
                    s.Angle = angle;
                    s.Min = angle;
                    s.Max = angle;
                    // Physical stops come from the connected branch of the authored
                    // four-bar linkage, not from stretching rods or changing length.
                    for (float q = angle - .25f; q >= -80f; q -= .25f)
                    {
                        if (!Reach(s, q))
                            break;
                        s.Min = q;
                    }

                    for (float q = angle + .25f; q <= 35f; q += .25f)
                    {
                        if (!Reach(s, q))
                            break;
                        s.Max = q;
                    }

                    stations.Add(s);
                }

            // Measure each side once, before any wheel is reparented.
            foreach (var skin in hull.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.name != "track_l" && skin.name != "track_r")
                    continue;
                var baked = new Mesh();
                try
                {
                    skin.BakeMesh(baked, true);
                    var points = baked.vertices;
                    var toFrame = Matrix4x4.TRS(frame.position, frame.rotation, Vector3.one).inverse * skin.transform.localToWorldMatrix;
                    for (int i = 0; i < points.Length; i++)
                        points[i] = toFrame.MultiplyPoint3x4(points[i]);
                    foreach (var s in stations)
                    {
                        if (s.Key[0] != skin.name[6])
                            continue;
                        float bottom = float.MaxValue;
                        foreach (var p in points)
                            if (Mathf.Abs(p.z - s.WheelCentre.z) < .15f)
                                bottom = Mathf.Min(bottom, p.y);
                        float drop = s.WheelCentre.y - s.Radius - bottom;
                        if (drop >= 0 && drop < .15f)
                            s.BeltDrop = drop;
                    }
                }
                finally
                {
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(baked);
                    else
                        UnityEngine.Object.DestroyImmediate(baked);
                }
            }

            foreach (var s in stations)
            {
                s.WheelCarrier = Carrier(s.WheelMesh, s.WheelCentre);
                s.ArmCarrier = Carrier(s.ArmMesh, s.Pivot);
                if (s.Damper)
                {
                    s.BodyCarrier = Carrier(s.BodyMesh, s.A);
                    s.RodCarrier = Carrier(s.RodMesh, s.B);
                }

                ModLog.Info("[SUSPENSIONBIND] " + s.Key + " armM=" + (s.Axle - s.Pivot).magnitude.ToString("F4") + " stopDeg=" + s.Min.ToString("F2") + "/" + s.Max.ToString("F2") + " damper=" + s.Damper);
            }

            ModLog.Info("[SUSPENSION] stations=12 articulatedArms=12 damperLinks=12 nativeSpring=1 nativeRpm=1");
            return true;
        }

        bool Reach(Station s, float angle)
        {
            Vector3 b;
            return !s.Damper || SuspensionGeometry.Elbow(s.A, s.B, s.Axle, s.Pivot + SuspensionGeometry.Arm(s.Axle - s.Pivot, angle), out b);
        }

        Transform Carrier(Transform part, Vector3 pivot)
        {
            var go = new GameObject("ART_" + part.name);
            var t = go.transform;
            t.SetParent(frame, false);
            t.SetPositionAndRotation(World(pivot), frame.rotation);
            part.SetParent(t, true);
            owned.Add(part);
            return t;
        }

        internal void ApplyTravel(int index, float travel, float rpm, float dt)
        {
            var s = stations[index];
            Vector3 rest = s.Axle - s.Pivot;
            float length = Mathf.Sqrt(rest.y * rest.y + rest.z * rest.z);
            float angle = Mathf.Asin(Mathf.Clamp((rest.y + travel) / length, -1, 1)) * Mathf.Rad2Deg;
            s.Angle = Mathf.Clamp(angle, s.Min, s.Max);
            Vector3 offset = SuspensionGeometry.Arm(rest, s.Angle), axle = s.Pivot + offset;
            Quaternion turn = SuspensionGeometry.Turn(rest, offset);
            s.Spin = Mathf.Repeat(s.Spin + rpm * 6f * dt, 360f);
            s.WheelCarrier.SetPositionAndRotation(World(s.WheelCentre + axle - s.Axle), frame.rotation * Quaternion.AngleAxis(s.Spin, Vector3.right));
            s.ArmCarrier.SetPositionAndRotation(World(s.Pivot), frame.rotation * turn);
            if (s.Damper)
            {
                Vector3 b;
                if (!SuspensionGeometry.Elbow(s.A, s.B, s.Axle, axle, out b))
                    return;
                s.BodyCarrier.SetPositionAndRotation(World(s.A), frame.rotation * SuspensionGeometry.Turn(s.B - s.A, b - s.A));
                s.RodCarrier.SetPositionAndRotation(World(b), frame.rotation * SuspensionGeometry.Turn(s.Axle - s.B, axle - b));
            }
        }

        void LateUpdate()
        {
            float maxTravel = 0;
            for (int i = 0; i < stations.Count; i++)
            {
                float travel, rpm;
                if (!stations[i].Physics.Read(out travel, out rpm))
                    continue;
                Vector3 nativeCentre;
                float nativeRadius;
                if (stations[i].Physics.Geometry(out nativeCentre, out nativeRadius))
                    travel = Point(nativeCentre).y + stations[i].Radius - nativeRadius + stations[i].BeltDrop - stations[i].WheelCentre.y;
                rpm = B3ATrackMotion.Speed(vehicleRoot, stations[i].Key.StartsWith("l_")) / stations[i].Radius * 60 / (2 * Mathf.PI);
                ApplyTravel(i, travel, rpm, Time.deltaTime);
                maxTravel = Mathf.Max(maxTravel, Mathf.Abs(travel));
            }

            if (stations.Count > 0 && Time.time > nextLog)
            {
                nextLog = Time.time + 10;
                ModLog.Trace("[SUSPENSIONRUN] stations=12 springTravelMaxM=" + maxTravel.ToString("F4"));
            }
        }
    }
}

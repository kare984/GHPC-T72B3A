using System;
using System.Linq;
using UnityEngine;

namespace B3AMod
{
    // Translation-only guides for the lower run. Wheel spin and imported bone
    // scale never enter the belt deformation; suspension physics stays native.
    [DefaultExecutionOrder(150)]
    internal sealed class B3ATrackGuides : MonoBehaviour
    {
        internal Transform Frame, Root;
        internal Transform[] Guides;
        internal Renderer[] Wheels;
        internal Vector3[] Rest;
        internal float[] Radii, Z, Base;
        internal bool Ready;
        internal Transform FrontWrap;
        internal int IdlerIndex;
        internal Vector3 IdlerBindCentre;
        internal int[] RoadContacts;
        Vector3[] current, previous;
        Vector3[] wheelMeshCenters;
        float[] restHeights;
        readonly System.Collections.Generic.List<(Vector2 Start, Vector2 End)> tangents = new System.Collections.Generic.List<(Vector2, Vector2)>();
        static void FindTangents(Vector3[] centres, float[] radii, System.Collections.Generic.List<(Vector2 Start, Vector2 End)> result)
        {
            result.Clear();
            for (int i = 0; i < centres.Length - 1; i++)
                for (int j = i + 1; j < centres.Length; j++)
                {
                    var a = new Vector2(centres[i].z, centres[i].y);
                    var b = new Vector2(centres[j].z, centres[j].y);
                    var d = b - a;
                    float length = d.magnitude;
                    if (length < .001f)
                        continue;
                    float k = (radii[i] - radii[j]) / length;
                    if (Mathf.Abs(k) >= 1)
                        continue;
                    var normal = d / length * k + new Vector2(d.y, -d.x) / length * Mathf.Sqrt(1 - k * k);
                    if (normal.y >= 0)
                        continue;
                    float plane = Vector2.Dot(a, normal) + radii[i];
                    bool supported = true;
                    for (int q = 0; q < centres.Length; q++)
                    {
                        if (Vector2.Dot(new Vector2(centres[q].z, centres[q].y), normal) + radii[q] <= plane + .0001f)
                            continue;
                        supported = false;
                        break;
                    }

                    var start = a + normal * radii[i];
                    var end = b + normal * radii[j];
                    if (supported && end.x - start.x >= .001f)
                        result.Add((start, end));
                }
        }

        internal static float Height(float z, Vector3[] centres, float[] radii)
        {
            var spans = new System.Collections.Generic.List<(Vector2, Vector2)>();
            FindTangents(centres, radii, spans);
            return HeightOnRun(z, centres, radii, spans);
        }

        static float HeightOnRun(float z, Vector3[] centres, float[] radii, System.Collections.Generic.List<(Vector2 Start, Vector2 End)> spans)
        {
            float best = float.MaxValue;
            int nearest = 0;
            for (int i = 0; i < centres.Length; i++)
            {
                float dx = Mathf.Abs(z - centres[i].z);
                if (dx < Mathf.Abs(z - centres[nearest].z))
                    nearest = i;
                if (dx <= radii[i])
                    best = Mathf.Min(best, centres[i].y - Mathf.Sqrt(Mathf.Max(0, radii[i] * radii[i] - dx * dx)));
            }

            foreach (var span in spans)
            {
                if (z < span.Start.x || z > span.End.x)
                    continue;
                best = Mathf.Min(best, Mathf.Lerp(span.Start.y, span.End.y, (z - span.Start.x) / (span.End.x - span.Start.x)));
            }

            return best < float.MaxValue ? best : centres[nearest].y - radii[nearest];
        }

        internal static Vector3 Centre(Renderer wheel)
        {
            var mesh = wheel.GetComponent<MeshFilter>()?.sharedMesh;
            return mesh != null ? wheel.transform.TransformPoint(mesh.bounds.center) : wheel.bounds.center;
        }

        internal void Apply()
        {
            if (!Ready)
                return;
            bool dirty = current == null;
            if (dirty)
            {
                current = new Vector3[Wheels.Length];
                previous = new Vector3[Wheels.Length];
                wheelMeshCenters = Wheels.Select(w => w.transform.InverseTransformPoint(Centre(w))).ToArray();
                FindTangents(Rest, Radii, tangents);
                restHeights = Z.Select(z => HeightOnRun(z, Rest, Radii, tangents)).ToArray();
                // The imported tread is slightly uneven. A taut tangent skips the
                // higher authored contacts and leaves a hump after the rig settles.
                // Only the rest profile between the road wheels needs this adjustment.
                if (RoadContacts != null)
                {
                    for (int j = 1; j < RoadContacts.Length; j++)
                    {
                        int a = RoadContacts[j - 1], b = RoadContacts[j];
                        for (int i = 0; i < Z.Length; i++)
                        {
                            if (Z[i] < Rest[a].z || Z[i] > Rest[b].z)
                                continue;
                            float t = Mathf.InverseLerp(Rest[a].z, Rest[b].z, Z[i]);
                            restHeights[i] = Mathf.Lerp(Rest[a].y - Radii[a], Rest[b].y - Radii[b], t);
                        }
                    }
                }
            }

            for (int i = 0; i < Wheels.Length; i++)
            {
                if (Wheels[i] == null)
                    return;
                var wheel = Wheels[i].transform;
                current[i] = Frame.InverseTransformPoint(wheel.TransformPoint(wheelMeshCenters[i]));
                var change = current[i] - previous[i];
                dirty |= change.y * change.y + change.z * change.z > .00000025f;
            }

            if (FrontWrap != null)
            {
                var offset = current[IdlerIndex] - IdlerBindCentre;
                if ((FrontWrap.localPosition - offset).sqrMagnitude > 1e-10f)
                    FrontWrap.localPosition = offset;
            }

            if (!dirty)
                return;
            Array.Copy(current, previous, current.Length);
            FindTangents(current, Radii, tangents);
            for (int i = 0; i < Guides.Length; i++)
            {
                var point = Guides[i].localPosition;
                point.y = Base[i] + HeightOnRun(Z[i], current, Radii, tangents) - restHeights[i];
                Guides[i].localPosition = point;
            }
        }

        void LateUpdate()
        {
            Apply();
        }

        void OnDestroy()
        {
            if (Root != null)
                Destroy(Root.gameObject);
        }
    }
}

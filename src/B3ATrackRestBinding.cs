using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    internal static class B3ATrackRestBinding
    {
        internal static Mesh Bind(SkinnedMeshRenderer renderer, Transform vehicle, bool left)
        {
            var existing = renderer.GetComponent<B3ATrackGuides>();
            if (existing != null && existing.Ready)
                return renderer.sharedMesh;
            B3ATextures.Load();
            var readable = B3ATextures.PrepareSurface(renderer.sharedMesh);
            if (readable == null || !readable.isReadable)
                throw new InvalidOperationException("Readable authored track missing");
            string side = left ? "l" : "r";
            var model = renderer.transform;
            while (model.parent != null && model.parent != vehicle && model.name != "B3A HULL (swap)")
                model = model.parent;
            var modelWheels = model.GetComponentsInChildren<MeshRenderer>(true);
            var idler = modelWheels.FirstOrDefault(r => r.name.Equals("HUL_wheel_" + side + "_front", StringComparison.OrdinalIgnoreCase));
            if (idler == null)
                throw new InvalidOperationException("Front idler mesh missing");
            var wheels = modelWheels.Where(r => System.Text.RegularExpressions.Regex.IsMatch(r.name, "^(HUL_)?wheel_" + side + "_0*[1-6]$")).GroupBy(r => int.Parse(System.Text.RegularExpressions.Regex.Match(r.name, @"(\d+)$").Value)).Select(g => (Renderer)g.First()).ToArray();
            if (wheels.Length != 6)
                throw new InvalidOperationException("Six actual road wheels required for track guides");
            // Imported bind poses compensate for the runtime scale reset. Preserve the
            // rendered loop, rather than interpreting the tiny raw importer vertices.
            var posed = new Mesh();
            renderer.BakeMesh(posed, true);
            var mesh = UnityEngine.Object.Instantiate(readable);
            mesh.name = "B3A rest-bound " + renderer.name;
            mesh.vertices = posed.vertices;
            mesh.normals = posed.normals;
            if (posed.tangents.Length == mesh.vertexCount)
                mesh.tangents = posed.tangents;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(posed);
            else
                UnityEngine.Object.DestroyImmediate(posed);
            var weights = mesh.boneWeights;
            var vertices = mesh.vertices;
            var bones = renderer.bones;
            var poses = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                poses[i] = bones[i].worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            var centre = vehicle.InverseTransformPoint(B3ATrackGuides.Centre(idler));
            float idlerRadius = FitIdler(vertices, mesh.triangles, renderer.transform, idler, vehicle, centre);
            var sprocket = modelWheels.FirstOrDefault(r => r.name.Equals("HUL_wheel_" + side + "_drive_01", StringComparison.OrdinalIgnoreCase));
            wheels = (sprocket == null ? wheels.Append(idler) : wheels.Concat(new Renderer[] { idler, sprocket })).OrderBy(r => vehicle.InverseTransformPoint(B3ATrackGuides.Centre(r)).z).ToArray();
            var rest = wheels.Select(r => vehicle.InverseTransformPoint(B3ATrackGuides.Centre(r))).ToArray();
            var radii = wheels.Select(r => B3ATrackMotion.WheelRadius(r.transform, vehicle)).ToArray();
            var linkage = model.GetComponentInParent<ArticulatedSuspension>(true);
            var roadContacts = new List<int>(6);
            if (linkage != null)
            {
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (!linkage.TryRestContact(wheels[i].transform, out var authored, out var radius))
                        continue;
                    rest[i] = vehicle.InverseTransformPoint(authored);
                    radii[i] = radius;
                    roadContacts.Add(i);
                }
            }

            var owner = renderer.gameObject.AddComponent<B3ATrackGuides>();
            owner.Frame = vehicle;
            owner.Wheels = wheels;
            owner.Rest = rest;
            owner.Radii = radii;
            owner.Root = new GameObject("B3A_TRACK_GUIDES_" + side).transform;
            owner.Root.SetParent(vehicle, false);
            if (roadContacts.Count == 6)
                owner.RoadContacts = roadContacts.ToArray();
            int guideCount = Mathf.CeilToInt((rest[rest.Length - 1].z - rest[0].z + .20f) / .10f) + 1;
            owner.Guides = new Transform[guideCount];
            owner.Z = new float[guideCount];
            owner.Base = new float[guideCount];
            var newBones = new List<Transform>(bones);
            var newPoses = new List<Matrix4x4>(poses);
            int returnRun = newBones.Count;
            newBones.Add(owner.Root);
            newPoses.Add(owner.Root.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
            int frontWrap = newBones.Count;
            owner.FrontWrap = new GameObject("track_idler_wrap_" + side).transform;
            owner.FrontWrap.SetParent(owner.Root, false);
            owner.IdlerIndex = Array.IndexOf(wheels, idler);
            owner.IdlerBindCentre = centre;
            owner.Radii[owner.IdlerIndex] = idlerRadius;
            newBones.Add(owner.FrontWrap);
            newPoses.Add(owner.FrontWrap.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
            var lowerGuideStart = newBones.Count;
            for (int i = 0; i < guideCount; i++)
            {
                float z = Mathf.Lerp(rest[0].z - .10f, rest[rest.Length - 1].z + .10f, (float)i / (guideCount - 1));
                var node = new GameObject("track_lower_" + side + "_" + i).transform;
                node.SetParent(owner.Root, false);
                node.localPosition = new Vector3(rest[0].x, 0, z);
                owner.Guides[i] = node;
                owner.Z[i] = z;
                owner.Base[i] = 0;
                newBones.Add(node);
                newPoses.Add(node.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
            }

            float lowerRun = rest.Min(c => c.y) - .06f;
            int lowerCount = 0, frontCount = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                var point = vehicle.InverseTransformPoint(renderer.transform.TransformPoint(vertices[i]));
                // Every point near the wheel follows its centre, with no spin or
                // suspension input from the road wheels. Blend only aft of its envelope.
                float wrap = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(centre.z - idlerRadius - .22f, centre.z - idlerRadius - .04f, point.z));
                if (wrap >= 1f)
                {
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = frontWrap,
                        weight0 = 1f
                    };
                    frontCount++;
                    continue;
                }

                // Pin the belt above the return rollers to the same frame as the fender.
                // The authored upper links otherwise inherit road-wheel compression.
                if (point.y >= centre.y + .10f || (wrap > 0f && point.y > lowerRun))
                {
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = returnRun,
                        boneIndex1 = frontWrap,
                        weight0 = 1f - wrap,
                        weight1 = wrap
                    };
                    continue;
                }

                if (point.y > lowerRun || point.z < owner.Z[0] || point.z > owner.Z[guideCount - 1])
                    continue;
                float t = Mathf.Clamp((point.z - owner.Z[0]) / (owner.Z[guideCount - 1] - owner.Z[0]) * (guideCount - 1), 0, guideCount - 1);
                int a = Mathf.Min(guideCount - 2, Mathf.FloorToInt(t));
                weights[i] = new BoneWeight
                {
                    boneIndex0 = lowerGuideStart + a,
                    boneIndex1 = lowerGuideStart + a + 1,
                    boneIndex2 = frontWrap,
                    weight0 = (1 - (t - a)) * (1 - wrap),
                    weight1 = (t - a) * (1 - wrap),
                    weight2 = wrap
                };
                lowerCount++;
            }

            renderer.bones = newBones.ToArray();
            poses = newPoses.ToArray();
            owner.Ready = true;
            ModLog.Info("[B3A_TRACK_LOWER] side=" + side + " guides=" + guideCount + " reweightedVertices=" + lowerCount + " authoredWheelBaseline=1 nativeSuspensionUnchanged=1");
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.boneWeights = weights;
            mesh.bindposes = poses;
            mesh.RecalculateBounds();
            renderer.sharedMesh = mesh;
            // localBounds is evaluated in rootBone space. The imported armature has
            // scale 100 relative to this renderer after FullSwap, so using mesh-local
            // bounds with that root produced a distant, enormous culling box.
            renderer.rootBone = renderer.transform;
            renderer.updateWhenOffscreen = true;
            renderer.allowOcclusionWhenDynamic = false;
            var bounds = mesh.bounds;
            var scale = renderer.transform.lossyScale;
            bounds.Expand(new Vector3(.2f / Mathf.Abs(scale.x), .7f / Mathf.Abs(scale.y), .3f / Mathf.Abs(scale.z)));
            renderer.localBounds = bounds;
            owner.Apply();
            ModLog.Info("[B3A_TRACK_BIND] side=" + side + " frontWrapVertices=" + frontCount + " idlerRadius=" + idlerRadius.ToString("F4"));
            return mesh;
        }

        static float FitIdler(Vector3[] vertices, int[] triangles, Transform renderer, Renderer idler, Transform frame, Vector3 centre)
        {
            var wheel = B3ATextures.PrepareSurface(idler.GetComponent<MeshFilter>().sharedMesh);
            var wheelToFrame = frame.worldToLocalMatrix * idler.transform.localToWorldMatrix;
            if (wheel == null || !wheel.isReadable)
                throw new InvalidOperationException("Readable idler mesh missing");
            // Use the wheel's swept radius over a full spin. A ray against the bind
            // pose misses parts of the rim that rotate under the same link later.
            float radius = 0f;
            foreach (var vertex in wheel.vertices)
            {
                var offset = wheelToFrame.MultiplyPoint3x4(vertex) - centre;
                radius = Mathf.Max(radius, offset.y * offset.y + offset.z * offset.z);
            }

            radius = Mathf.Sqrt(radius);
            // The straight edges of the track triangles dip slightly below the
            // sampled curve. Leave room for that chord error at the wheel.
            const float skinClearance = .0075f;
            var localToFrame = frame.worldToLocalMatrix * renderer.localToWorldMatrix;
            var frameToLocal = localToFrame.inverse;
            var offsets = vertices.Select(v => localToFrame.MultiplyPoint3x4(v) - centre).ToArray();
            // The two wheel rims run on flat bands straddling the track guide teeth.
            // Measure at the centre of each band so the teeth retain their authored height.
            const float bandOffset = .11f;
            var contact = new List<(Vector2 A, Vector2 B)>();
            foreach (float plane in new[]
            {
                -bandOffset,
                bandOffset
            }

            )
            {
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = offsets[triangles[i]];
                    var b = offsets[triangles[i + 1]];
                    var c = offsets[triangles[i + 2]];
                    if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < -.25f)
                        continue;
                    bool ab = Slice(a, b, plane, out var first);
                    bool bc = Slice(b, c, plane, out var second);
                    bool ca = Slice(c, a, plane, out var third);
                    if (ab && bc)
                        contact.Add((first, second));
                    else if (ab && ca)
                        contact.Add((first, third));
                    else if (bc && ca)
                        contact.Add((second, third));
                }
            }

            const int angleLimit = 120;
            const int step = 2;
            var shifts = new float[2 * angleLimit / step + 1];
            for (int i = 0; i < shifts.Length; i++)
            {
                float angle = (i * step - angleLimit) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                float nearest = float.PositiveInfinity;
                foreach (var segment in contact)
                {
                    var edge = segment.B - segment.A;
                    float denominator = Cross(direction, edge);
                    if (Mathf.Abs(denominator) < 1e-8f)
                        continue;
                    float alongEdge = Cross(segment.A, direction) / denominator;
                    if (alongEdge < 0f || alongEdge > 1f)
                        continue;
                    float alongRay = Cross(segment.A, edge) / denominator;
                    if (alongRay > 0f)
                        nearest = Mathf.Min(nearest, alongRay);
                }

                if (nearest < .65f)
                    shifts[i] = (radius + skinClearance - nearest) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(88f, angleLimit, Mathf.Abs(i * step - angleLimit)));
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                var offset = offsets[i];
                var radial = new Vector3(0f, offset.y, offset.z);
                float length = radial.magnitude;
                if (length <= .001f || length >= radius + .30f)
                    continue;
                float angle = Mathf.Atan2(radial.y, radial.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(angle) >= angleLimit)
                    continue;
                float index = (angle + angleLimit) / step;
                int sample = Mathf.Min(shifts.Length - 2, Mathf.FloorToInt(index));
                float displacement = Mathf.Lerp(shifts[sample], shifts[sample + 1], index - sample);
                displacement *= Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(radius + .20f, radius + .30f, length));
                vertices[i] = frameToLocal.MultiplyPoint3x4(centre + offset + radial * (displacement / length));
            }

            return radius;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static bool Slice(Vector3 a, Vector3 b, float x, out Vector2 point)
        {
            if ((a.x < x) == (b.x < x))
            {
                point = default;
                return false;
            }

            float t = (x - a.x) / (b.x - a.x);
            point = new Vector2(Mathf.Lerp(a.y, b.y, t), Mathf.Lerp(a.z, b.z, t));
            return true;
        }
    }
}

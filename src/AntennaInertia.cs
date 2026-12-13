using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Vehicle;
using MelonLoader.Utils;
using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(750)]
    internal sealed class AntennaInertia : MonoBehaviour
    {
        internal Transform Hull;
        internal Vehicle Owner;
        Transform mount, tip;
        Vector3 tipRest;
        Quaternion tipRotation;
        Vector3 previousPosition, previousVelocity, filteredAcceleration, previousAxis;
        bool havePosition, haveVelocity;
        Vector2 bend, rate;
        Mesh privateMesh;
        static Material antennaMaterial;
        internal static Mesh ReadableAntenna;
        static Mesh cachedSource, cachedSkin;
        static Matrix4x4 cachedLocalToTurret, cachedMeshToRoot, cachedMeshToTip;
        void Start()
        {
            if (Hull == null)
                return;
            try
            {
                if (ReadableAntenna == null)
                {
                    var bundle = AssetBundle.LoadFromFile(Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "b3a_antenna_mesh"));
                    if (bundle != null)
                        ReadableAntenna = bundle.LoadAsset<Mesh>("assets/b3asurfaces/antenna_01.asset");
                }

                if (!Bind(Hull, transform))
                    ModLog.Info("[B3A_ANTENNA] authored rig or readable mesh unavailable");
                else
                    ModLog.Info("[B3A_ANTENNA] textured rig installed");
            }
            catch (System.Exception error)
            {
                ModLog.Info("[B3A_ANTENNA] binding failed: " + error.Message);
            }
        }

        internal bool Bind(Transform hull, Transform turret)
        {
            var filters = turret.GetComponentsInChildren<MeshFilter>(true);
            var antenna = filters.FirstOrDefault(f => f.name == "antenna_01");
            var sourceBone = hull.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "bone_antenna_01" && t.Find("bone_phx_antenna_01") != null);
            if (antenna == null || sourceBone == null)
                return false;
            var sourceTip = sourceBone.Find("bone_phx_antenna_01");
            var sourceMesh = sourceBone.Find("antenna_01");
            if (sourceMesh == null)
                return false;
            var surface = ReadableAntenna;
            var original = antenna.GetComponent<MeshRenderer>();
            if (original == null || surface == null || !surface.isReadable || surface.name != "B3A authored antenna" || surface.subMeshCount != 1)
                return false;
            // The standalone turret export baked the visible mesh. Use its
            // endpoints to transfer the hull armature's authored heel and tip.
            var authored = sourceTip.localPosition - sourceMesh.localPosition;
            if (authored.sqrMagnitude < .001f)
                return false;
            float separation = sourceMesh.localPosition.magnitude / authored.magnitude;
            var localToTurret = Matrix4x4.identity;
            for (var part = antenna.transform; part != turret; part = part.parent)
                localToTurret = Matrix4x4.TRS(part.localPosition, part.localRotation, part.localScale) * localToTurret;
            bool sameGeometry = cachedSource == surface && cachedSkin != null && Near(cachedLocalToTurret, localToTurret);
            if (!sameGeometry)
            {
                var points = surface.vertices.Select(localToTurret.MultiplyPoint3x4).ToArray();
                float bottom = points.Min(v => v.y), top = points.Max(v => v.y);
                float band = (top - bottom) * .025f;
                cachedHeel = Mean(points.Where(v => v.y <= bottom + band));
                cachedHead = Mean(points.Where(v => v.y >= top - band));
            }

            var heel = cachedHeel;
            var head = cachedHead;
            var shaft = head - heel;
            mount = new GameObject(sourceBone.name).transform;
            mount.SetParent(turret, false);
            mount.localPosition = heel - shaft * separation;
            mount.localRotation = Quaternion.FromToRotation(Vector3.up, shaft);
            tip = new GameObject(sourceTip.name).transform;
            tip.SetParent(mount, false);
            tip.localPosition = Quaternion.Inverse(mount.localRotation) * (head - mount.localPosition);
            tipRest = tip.localPosition;
            tipRotation = tip.localRotation;
            var renderNode = new GameObject("B3A antenna skin");
            renderNode.layer = antenna.gameObject.layer;
            renderNode.transform.SetParent(antenna.transform, false);
            var skin = renderNode.AddComponent<SkinnedMeshRenderer>();
            // Calculate in turret space so vehicles at distant map coordinates
            // get identical bind matrices without subtracting world positions.
            var rootToTurret = Matrix4x4.TRS(mount.localPosition, mount.localRotation, Vector3.one);
            var tipToRoot = Matrix4x4.Translate(tipRest);
            var meshToRoot = rootToTurret.inverse * localToTurret;
            var meshToTip = tipToRoot.inverse * meshToRoot;
            if (!sameGeometry)
            {
                cachedSource = surface;
                cachedLocalToTurret = localToTurret;
                cachedMeshToRoot = meshToRoot;
                cachedMeshToTip = meshToTip;
                cachedSkin = BuildSkin(surface, localToTurret, meshToRoot, meshToTip);
            }

            var mesh = cachedSkin;
            if (!Near(cachedMeshToRoot, meshToRoot) || !Near(cachedMeshToTip, meshToTip))
            {
                privateMesh = Instantiate(cachedSkin);
                privateMesh.bindposes = new[]
                {
                    meshToRoot,
                    meshToTip
                };
                mesh = privateMesh;
            }

            skin.bones = new[]
            {
                mount,
                tip
            };
            skin.rootBone = renderNode.transform;
            skin.sharedMesh = mesh;
            if (antennaMaterial == null)
            {
                B3ATextures.Load();
                antennaMaterial = B3ATextures.ModelMaterial(original.sharedMaterial, turret);
            }

            skin.sharedMaterial = antennaMaterial;
            skin.quality = SkinQuality.Bone2;
            var bounds = mesh.bounds;
            bounds.Expand(bounds.size.magnitude * .25f);
            skin.localBounds = bounds;
            original.enabled = false;
            original.forceRenderingOff = true;
            return true;
        }

        static Vector3 cachedHeel, cachedHead;
        static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
                if (Mathf.Abs(a[i] - b[i]) > .0005f)
                    return false;
            return true;
        }

        static Mesh BuildSkin(Mesh surface, Matrix4x4 localToTurret, Matrix4x4 meshToRoot, Matrix4x4 meshToTip)
        {
            var vertices = surface.vertices;
            var positions = vertices.Select(localToTurret.MultiplyPoint3x4).ToArray();
            float bottom = positions.Min(v => v.y), top = positions.Max(v => v.y);
            // Build a conventional vertex layout before adding blend weights.
            // The imported packed stream is suitable for a static renderer.
            var mesh = new Mesh
            {
                name = "B3A antenna skin",
                vertices = vertices,
                normals = surface.normals,
                tangents = surface.tangents,
                uv = surface.uv,
                triangles = surface.triangles
            };
            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                float height = Mathf.InverseLerp(bottom, top, positions[i].y);
                float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, 1f, height));
                weights[i] = new BoneWeight
                {
                    boneIndex0 = 0,
                    boneIndex1 = 1,
                    weight0 = 1f - weight,
                    weight1 = weight
                };
            }

            mesh.boneWeights = weights;
            mesh.bindposes = new[]
            {
                meshToRoot,
                meshToTip
            };
            return mesh;
        }

        static Vector3 Mean(IEnumerable<Vector3> points)
        {
            var sum = Vector3.zero;
            int count = 0;
            foreach (var point in points)
            {
                sum += point;
                count++;
            }

            return sum / count;
        }

        void LateUpdate() => StepMotion(Time.deltaTime);
        internal void StepMotion(float frameTime)
        {
            if (tip == null || frameTime <= 0f)
                return;
            var position = mount.position;
            var axis = mount.up;
            var movement = position - previousPosition;
            bool continuous = havePosition && movement.magnitude <= Mathf.Max(1f, frameTime * 60f);
            var body = Owner != null ? Owner.Chassis?.Rigidbody : null;
            var velocity = continuous ? movement / frameTime : Vector3.zero;
            if (body != null && !body.isKinematic)
                velocity = Vector3.Lerp(velocity, body.GetPointVelocity(position), .65f);
            Vector3 acceleration = continuous && haveVelocity ? (velocity - previousVelocity) / frameTime : Vector3.zero;
            var rotationRate = continuous ? (axis - previousAxis) / frameTime : Vector3.zero;
            previousPosition = position;
            previousVelocity = velocity;
            previousAxis = axis;
            havePosition = true;
            haveVelocity = continuous;
            if (velocity.sqrMagnitude < .0001f && acceleration.sqrMagnitude < .001f && rotationRate.sqrMagnitude < .0001f && filteredAcceleration.sqrMagnitude < .001f && bend.sqrMagnitude < .0001f && rate.sqrMagnitude < .0001f)
            {
                if (bend != Vector2.zero)
                {
                    tip.localPosition = tipRest;
                    tip.localRotation = tipRotation;
                }

                bend = rate = Vector2.zero;
                filteredAcceleration = Vector3.zero;
                return;
            }

            float dt = Mathf.Min(frameTime, .05f);
            filteredAcceleration = Vector3.Lerp(filteredAcceleration, Vector3.ClampMagnitude(acceleration, 36f), 1f - Mathf.Exp(-18f * dt));
            var local = mount.InverseTransformDirection(filteredAcceleration * .29f + Vector3.ClampMagnitude(rotationRate, 2f) * 6f + velocity * .12f);
            var force = Vector2.ClampMagnitude(-new Vector2(local.x, local.z), 9f);
            rate += ((force - bend) * 62f - rate * 6.4f) * dt;
            bend = Vector2.ClampMagnitude(bend + rate * dt, 10f);
            var flex = Quaternion.Euler(bend.y, 0f, -bend.x);
            tip.localPosition = flex * tipRest;
            tip.localRotation = flex * tipRotation;
        }

        void OnDestroy()
        {
            if (privateMesh != null)
                Destroy(privateMesh);
        }
    }
}

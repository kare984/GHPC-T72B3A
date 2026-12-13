using System;
using System.Linq;
using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(675)]
    public class CanvasCoverDeform : MonoBehaviour
    {
        public Transform turret;
        public string coverName = "ex_decor_12";
        public float followDistance = 22;
        public float maxFollow = 1;
        static AssetBundle coverBundle;
        static Mesh readableCover;
        static bool searched;
        Mesh owned;
        SkinnedMeshRenderer skin;
        internal static void InstallAtRest(Transform turret, Transform gun, Vector3 axis)
        {
            var filter = turret.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == "ex_decor_12" && m.sharedMesh != null);
            if (filter == null || gun == null || filter.GetComponent<SkinnedMeshRenderer>() != null)
                return;
            var original = filter.sharedMesh;
            if (!original.isReadable)
            {
                var surface = B3ATextures.PrepareSurface(original);
                if (surface == null || !surface.isReadable)
                    surface = ReadableCover();
                if (surface == null)
                {
                    // Keep the cover attached on the first frame even if optional skinning data is missing.
                    filter.transform.SetParent(gun, true);
                    ModLog.Info("[B3A_CANVAS] readable cover unavailable; rigid attachment used");
                    return;
                }

                filter.sharedMesh = surface;
            }

            var cover = turret.gameObject.AddComponent<CanvasCoverDeform>();
            cover.turret = turret;
            try
            {
                cover.Bind(filter, turret, gun, axis);
            }
            catch (Exception e)
            {
                filter.transform.SetParent(gun, true);
                ModLog.Info("[B3A_CANVAS] skin binding failed; rigid attachment used: " + e.Message);
            }
        }

        static Mesh ReadableCover()
        {
            if (searched)
                return readableCover;
            searched = true;
            var dir = System.IO.Path.GetDirectoryName(typeof(CanvasCoverDeform).Assembly.Location);
            if (dir == null)
                return null;
            foreach (var folder in new[]
            {
                dir,
                System.IO.Path.Combine(dir, "T72B3A")
            }

            )
            {
                var path = System.IO.Path.Combine(folder, "t72b3a_shield_rw");
                if (!System.IO.File.Exists(path))
                    continue;
                coverBundle = AssetBundle.LoadFromFile(path);
                if (coverBundle == null)
                    continue;
                readableCover = coverBundle.LoadAllAssets<Mesh>().FirstOrDefault(m => m.isReadable && m.vertexCount > 0);
                if (readableCover != null)
                    break;
            }

            return readableCover;
        }

        void LateUpdate()
        {
            if (skin != null)
                skin.enabled = !GHPC.AarController.ShowXray;
        }

        internal void Bind(MeshFilter filter, Transform fixedBone, Transform movingBone, Vector3 worldAxis)
        {
            if (skin != null)
                return;
            var old = filter.GetComponent<MeshRenderer>();
            if (old == null || !filter.sharedMesh.isReadable)
                throw new InvalidOperationException("Readable cloth geometry required");
            owned = Instantiate(filter.sharedMesh);
            owned.name = "B3A cloth skin " + filter.sharedMesh.name;
            var vertices = owned.vertices;
            var axis = worldAxis.normalized;
            var projections = vertices.Select(v => Vector3.Dot(filter.transform.TransformPoint(v), axis)).ToArray();
            float lo = projections.Min(), hi = projections.Max();
            if (hi - lo < .001f)
                throw new InvalidOperationException("Cloth has no longitudinal span");
            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                float t = Mathf.InverseLerp(lo + (hi - lo) * .05f, lo + (hi - lo) * .70f, projections[i]);
                float w = Mathf.SmoothStep(0, 1, t);
                weights[i] = new BoneWeight
                {
                    boneIndex0 = 0,
                    boneIndex1 = 1,
                    weight0 = 1 - w,
                    weight1 = w
                };
            }

            owned.boneWeights = weights;
            owned.bindposes = new[]
            {
                fixedBone.worldToLocalMatrix * filter.transform.localToWorldMatrix,
                movingBone.worldToLocalMatrix * filter.transform.localToWorldMatrix
            };
            var materials = old.sharedMaterials;
            var shadows = old.shadowCastingMode;
            bool receives = old.receiveShadows;
            old.enabled = false;
            skin = filter.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = owned;
            skin.sharedMaterials = materials;
            skin.bones = new[]
            {
                fixedBone,
                movingBone
            };
            skin.rootBone = fixedBone;
            skin.quality = SkinQuality.Bone2;
            skin.updateWhenOffscreen = true;
            var bounds = owned.bounds;
            bounds.Expand(Mathf.Max(bounds.size.magnitude * .6f, .1f));
            skin.localBounds = bounds;
            skin.shadowCastingMode = shadows;
            skin.receiveShadows = receives;
            ModLog.Info("[B3A_CANVAS] existingTurretAndGunBones=2 anchoredRearAndFollowingFront=1 vertices=" + vertices.Length);
        }

        void OnDestroy()
        {
            if (owned != null)
            {
                if (Application.isPlaying)
                    Destroy(owned);
                else
                    DestroyImmediate(owned);
            }
        }
    }
}

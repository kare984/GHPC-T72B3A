using UnityEngine;
using System.Collections.Generic;

namespace B3AMod
{
    [DefaultExecutionOrder(200)]
    internal sealed class FineEraTurretBind : MonoBehaviour
    {
        internal Transform Pivot;
        void LateUpdate()
        {
            if (Pivot == null)
                return;
            // Match the original embedded casings, including inactive retired ones.
            // Their transforms already include the corrected bearing pose and yaw.
            var targets = new Dictionary<string, Vector3>();
            foreach (var mf in Pivot.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.name.StartsWith("ex_era_turret_") && !mf.name.EndsWith("_xray"))
                    targets[mf.name] = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
            var source = new List<Vector3>();
            var target = new List<Vector3>();
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && targets.TryGetValue(mf.name, out var point))
                {
                    source.Add(transform.InverseTransformPoint(mf.transform.TransformPoint(mf.sharedMesh.bounds.center)));
                    target.Add(point);
                }

            Vector3 position;
            Quaternion rotation;
            float scale, error;
            int inliers;
            bool fitted = FineEraAlignment.FitRobust(source, target, out position, out rotation, out scale, out error, out inliers);
            ModLog.Info("[FINEERATURRETFIT] matches=" + source.Count + " inliers=" + inliers + " accepted=" + fitted + " maxErrorM=" + error.ToString("F5"));
            if (!fitted)
            {
                ModLog.Info("[FINEERATURRETFIT] preserving prior pose; embedded reference fit failed");
                enabled = false;
                return;
            }

            transform.position = position;
            transform.rotation = rotation;
            transform.localScale = Vector3.one * (scale / Mathf.Abs(transform.parent.lossyScale.x));
            var pose = GetComponent<FineEraPose>();
            pose.Capture(Pivot);
            pose.Apply();
            // Turret composites use the same authored coordinate frame as the new
            // ERA. Stop the old hull-position/turret-rotation mixed follower.
            foreach (var t in transform.parent.GetComponentsInChildren<Transform>(true))
                if (t.name == "B3A_ARMOR_TURRET")
                {
                    var old = t.GetComponent<ArmorFollower>();
                    if (old != null)
                        old.enabled = false;
                    var follow = t.GetComponent<HullCompositeFrameLock>() ?? t.gameObject.AddComponent<HullCompositeFrameLock>();
                    follow.Frame = transform;
                    follow.Apply();
                    break;
                }

            ModLog.Info("[FINEERATURRETBIND] frame=" + Pivot.name + " offsetM=" + pose.PositionOffset.ToString("F4") + " fullPose=1");
            enabled = false;
        }
    }
}

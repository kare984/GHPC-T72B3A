using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using MelonLoader;

namespace B3AMod
{
    /// <summary>Drives the model's own track corner bones (emtr_track_*_top/bottom) by the SUSPENSION travel
    /// only. Everything is computed in the HULL LOCAL space: the wheel's local Y is read each frame and its
    /// delta from the rest baseline is added to the bone's local Y. Hull bobbing over slopes cancels out.</summary>
    [DefaultExecutionOrder(100)]
    public class EmtrTrackDriver : MonoBehaviour
    {
        public Transform vehicle;
        public bool isLeft;
        internal SkinnedMeshRenderer Track;
        float nextBind;
        private Transform ft, fb, bt, bb;
        private readonly List<Transform> midBones = new List<Transform>();
        private readonly List<Transform> midWheels = new List<Transform>();
        private readonly List<float> midBoneRestLocal = new List<float>();
        private readonly List<float> midWheelRestLocal = new List<float>();
        private Transform frontWheel, backWheel;
        private readonly List<Transform> skinWheelBones = new List<Transform>();
        private readonly List<Transform> skinWheelMeshes = new List<Transform>();
        private readonly List<Vector3> meshRest = new List<Vector3>();
        private readonly List<Vector3> boneRest = new List<Vector3>();
        private bool mirrorCaptured;
        private float frontRestLocalY, backRestLocalY;
        private float ftRestLocalY, fbRestLocalY, btRestLocalY, bbRestLocalY;
        private bool captured;
        private Mesh restBoundMesh;
        private int warmFrames;
        private Vector3[] cornerRest;
        private readonly List<Vector3> midRestMetric = new List<Vector3>();
        private void Start()
        {
            if (Track != null)
                return;
            var hull = vehicle;
            string side = isLeft ? "l" : "r";
            // take the bones from the SkinnedMeshRenderer that actually skins the belt: name searches in the
            // hull found duplicate copies that the renderer does not use
            // skip anything that belongs to the separate turret prefab: it carries its own copy of the
            // armature (including emtr_track_* bones) and would drag the tracks around
            bool UnderTurret(Transform t)
            {
                for (var q = t; q != null; q = q.parent)
                    if (q.name.ToLowerInvariant().Contains("b3a turret"))
                        return true;
                return false;
            }

            foreach (var smr in hull.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.bones == null)
                    continue;
                if (UnderTurret(smr.transform))
                    continue;
                string mn = (smr.gameObject.name + "|" + (smr.sharedMesh != null ? smr.sharedMesh.name : "")).ToLowerInvariant();
                if (!mn.Contains("track"))
                    continue;
                if (mn.Contains("_l") != isLeft)
                    continue;
                foreach (var b in smr.bones)
                {
                    if (b == null)
                        continue;
                    if (UnderTurret(b))
                        continue;
                    string n = b.name.ToLowerInvariant();
                    if (n == "emtr_track_" + side + "_front_top")
                        ft = b;
                    else if (n == "emtr_track_" + side + "_front_bottom")
                        fb = b;
                    else if (n == "emtr_track_" + side + "_back_top")
                        bt = b;
                    else if (n == "emtr_track_" + side + "_back_bottom")
                        bb = b;
                }

                if (ft != null && fb != null && bt != null && bb != null)
                    break;
            }

            var ws = new List<Transform>();
            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.GetComponent<Renderer>() == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (n.StartsWith("hul_"))
                    n = n.Substring(4);
                // ONLY the renamed convention wheel_l_1..6: the old zero-padded wheel_l_01..06 set is a
                // leftover duplicate that sits 1.5 m off and drags the track with it
                if (!System.Text.RegularExpressions.Regex.IsMatch(n, @"^wheel_([lr])_\d+$"))
                    continue;
                if (n.Contains("_l_") != isLeft)
                    continue;
                if (Mathf.Abs(t.position.y - vehicle.position.y) > 5f)
                    continue;
                ws.Add(t);
            }

            {
                var sb = new System.Text.StringBuilder("[Emtr] wheels(" + ws.Count + "):");
                foreach (var w in ws)
                    sb.Append(" ").Append(w.name).Append("@").Append(Vector3.Distance(w.position, vehicle.position).ToString("0.0"));
                ModLog.Trace(sb.ToString());
                // also list REJECTED candidates to see what the ghosts look like
                int rej = 0;
                foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t.GetComponent<Renderer>() == null)
                        continue;
                    string n2 = t.name.ToLowerInvariant();
                    if (n2.StartsWith("hul_"))
                        n2 = n2.Substring(4);
                    if (!System.Text.RegularExpressions.Regex.IsMatch(n2, @"^wheel_([lr])_\d+$"))
                        continue;
                    if (n2.Contains("_l_") != isLeft)
                        continue;
                    if (Vector3.Distance(t.position, vehicle.position) <= 8f)
                        continue;
                    if (rej < 6)
                        ModLog.Trace("[Emtr] ghost " + t.name + " dist=" + Vector3.Distance(t.position, vehicle.position).ToString("0.0"));
                    rej++;
                }

                if (rej > 0)
                    ModLog.Trace("[Emtr] ghostsRejected=" + rej);
            }

            ws.Sort((a, b) => hull.InverseTransformPoint(a.position).z.CompareTo(hull.InverseTransformPoint(b.position).z));
            // the loop corners must sit on the IDLER (front) and SPROCKET (rear), not on road wheels 1/6,
            // otherwise the belt ends wobble and clip through those wheels
            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.GetComponent<Renderer>() == null)
                    continue;
                if (t.name.Equals("HUL_wheel_" + side + "_front", System.StringComparison.OrdinalIgnoreCase))
                    frontWheel = t;
                if (t.name.Equals("HUL_wheel_" + side + "_drive_01", System.StringComparison.OrdinalIgnoreCase))
                    backWheel = t;
            }

            if (frontWheel == null && ws.Count > 0)
                frontWheel = ws[0];
            if (backWheel == null && ws.Count > 0)
                backWheel = ws[ws.Count - 1];
            // bottom run: the skin bones simply MIRROR the wheel mesh positions (the meshes already carry
            // the suspension travel), which removes every coordinate conversion from the loop
            foreach (var smrB in hull.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smrB == null || smrB.bones == null)
                    continue;
                string mnb = (smrB.gameObject.name + "|" + (smrB.sharedMesh != null ? smrB.sharedMesh.name : "")).ToLowerInvariant();
                if (!mnb.Contains("track"))
                    continue;
                if (mnb.Contains("_l") != isLeft)
                    continue;
                foreach (var b in smrB.bones)
                {
                    if (b == null)
                        continue;
                    string bn = b.name.ToLowerInvariant();
                    // drive BOTH bone chains (bone_wheel_* and wheel_*): vertices are weighted to both
                    string stripped = bn.StartsWith("bone_") ? bn.Substring(5) : bn;
                    if (!stripped.StartsWith("wheel_"))
                        continue;
                    var m = System.Text.RegularExpressions.Regex.Match(stripped, @"^wheel_([lr])_0*(\d+)$");
                    if (!m.Success)
                        continue;
                    if (m.Groups[1].Value != side)
                        continue;
                    Transform meshT = null;
                    // prefer the SINGLE-DIGIT mesh (wheel_l_N, the set that actually moves with the
                    // suspension); only fall back to a zero-padded mesh if none exists
                    foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == null || t.GetComponent<Renderer>() == null)
                            continue;
                        string tn = t.name.ToLowerInvariant();
                        if (tn.StartsWith("hul_"))
                            tn = tn.Substring(4);
                        var m2 = System.Text.RegularExpressions.Regex.Match(tn, @"^wheel_([lr])_([0-9]+)$");
                        if (!m2.Success)
                            continue;
                        if (m2.Groups[1].Value != side)
                            continue;
                        if (m2.Groups[2].Value != m.Groups[2].Value)
                            continue;
                        if (m2.Groups[2].Value.StartsWith("0"))
                        {
                            if (meshT == null)
                                meshT = t;
                            continue;
                        }

                        meshT = t;
                        break;
                    }

                    if (meshT == null)
                        continue;
                    if (Vector3.Distance(meshT.position, vehicle.position) > 8f)
                        continue; // ghost mesh copy
                    skinWheelBones.Add(b);
                    skinWheelMeshes.Add(meshT);
                }

                break;
            }

            ModLog.Trace("[Emtr] mirror pairs=" + skinWheelBones.Count);
            // top rollers follow the middle road wheels so the upper run keeps its shape
            for (int k = 1; k <= 4; k++)
            {
                foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    if (UnderTurret(t))
                        continue;
                    if (t.name.ToLowerInvariant() == "bone_phx_track_" + side + "_top_0" + k)
                    {
                        midBones.Add(t);
                        if (k < ws.Count)
                            midWheels.Add(ws[k]);
                        else if (ws.Count > 0)
                            midWheels.Add(ws[ws.Count - 1]);
                        break;
                    }
                }
            }

            ModLog.Trace("[Emtr] side=" + side + " corners=" + (ft != null && fb != null && bt != null && bb != null) + " wheels=" + ws.Count + " midBones=" + midBones.Count + " midWheels=" + midWheels.Count);
        }

        private void LateUpdate()
        {
            if (Track != null)
            {
                if (captured || ++warmFrames < 90 || Time.unscaledTime < nextBind)
                    return;
                nextBind = Time.unscaledTime + 1f;
                try
                {
                    restBoundMesh = B3ATrackRestBinding.Bind(Track, vehicle, isLeft);
                    captured = restBoundMesh != null;
                }
                catch (System.Exception error)
                {
                    ModLog.Trace("[Emtr] track bind pending: " + error.Message);
                }

                return;
            }

            if (ft == null || frontWheel == null)
                return;
            var hull = vehicle;
            if (hull == null)
                return;
            if (!captured)
            {
                if (++warmFrames < 90)
                    return;
                var fr = frontWheel.GetComponent<Renderer>();
                var br = backWheel.GetComponent<Renderer>();
                frontRestLocalY = hull.InverseTransformPoint(fr != null ? fr.bounds.center : frontWheel.position).y;
                backRestLocalY = hull.InverseTransformPoint(br != null ? br.bounds.center : backWheel.position).y;
                for (int k = 0; k < midBones.Count; k++)
                {
                    midBoneRestLocal.Add(midBones[k].localPosition.y);
                    var mr = midWheels[k].GetComponent<Renderer>();
                    midWheelRestLocal.Add(hull.InverseTransformPoint(mr != null ? mr.bounds.center : midWheels[k].position).y);
                }

                cornerRest = new[]
                {
                    ft,
                    fb,
                    bt,
                    bb
                }.Select(b => hull.InverseTransformPoint(b.position)).ToArray();
                foreach (var b in midBones)
                    midRestMetric.Add(hull.InverseTransformPoint(b.position));
                ftRestLocalY = ft.localPosition.y;
                fbRestLocalY = fb.localPosition.y;
                btRestLocalY = bt.localPosition.y;
                bbRestLocalY = bb.localPosition.y;
                for (int k = 0; k < skinWheelBones.Count; k++)
                {
                    var mrk = skinWheelMeshes[k].GetComponent<Renderer>();
                    Vector3 meshW = mrk != null ? mrk.bounds.center : skinWheelMeshes[k].position;
                    meshRest.Add(hull.InverseTransformPoint(meshW)); // LOCAL space: offsets must
                    boneRest.Add(hull.InverseTransformPoint(skinWheelBones[k].position)); // rotate with the hull
                }

                foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.name == (isLeft ? "track_l" : "track_r"))
                    {
                        restBoundMesh = B3ATrackRestBinding.Bind(skin, vehicle, isLeft);
                        break;
                    }

                mirrorCaptured = true;
                captured = true;
                ModLog.Trace("[Emtr] baseline captured mirror=" + meshRest.Count);
                return;
            }

            for (int k = 0; k < skinWheelBones.Count && mirrorCaptured && k < meshRest.Count; k++)
            {
                if (skinWheelBones[k] == null || skinWheelMeshes[k] == null)
                    continue;
                var mr = skinWheelMeshes[k].GetComponent<Renderer>();
                Vector3 meshNow = mr != null ? mr.bounds.center : skinWheelMeshes[k].position;
                Vector3 meshLocalNow = hull.InverseTransformPoint(meshNow);
                skinWheelBones[k].position = hull.TransformPoint(meshLocalNow + (boneRest[k] - meshRest[k]));
            }

            var fr2 = frontWheel.GetComponent<Renderer>();
            var br2 = backWheel.GetComponent<Renderer>();
            float frontLocalY = hull.InverseTransformPoint(fr2 != null ? fr2.bounds.center : frontWheel.position).y;
            float backLocalY = hull.InverseTransformPoint(br2 != null ? br2.bounds.center : backWheel.position).y;
            float dFront = frontLocalY - frontRestLocalY; // local units, suspension only
            float dBack = backLocalY - backRestLocalY;
            var corners = new[]
            {
                ft,
                fb,
                bt,
                bb
            };
            for (int i = 0; i < 4; i++)
                corners[i].position = hull.TransformPoint(cornerRest[i] + Vector3.up * (i < 2 ? dFront : dBack));
            for (int k = 0; k < midBones.Count; k++)
            {
                var mr3 = midWheels[k].GetComponent<Renderer>();
                float localY = hull.InverseTransformPoint(mr3 != null ? mr3.bounds.center : midWheels[k].position).y;
                float dMid = localY - midWheelRestLocal[k];
                midBones[k].position = hull.TransformPoint(midRestMetric[k] + Vector3.up * dMid);
            }
        }
    }
}

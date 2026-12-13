using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    public class DmBoneDriver : MonoBehaviour
    {
        public Transform vehicle;
        private readonly List<Transform> bones = new List<Transform>();
        private readonly List<Transform> sources = new List<Transform>();
        private readonly List<Vector3> restLocal = new List<Vector3>();
        private readonly List<Quaternion> restRot = new List<Quaternion>();
        private readonly List<Vector3> srcRestLocal = new List<Vector3>();
        private readonly List<float> angle = new List<float>();
        private float speed;
        private Vector3 lastPos;
        private void Start()
        {
            if (vehicle == null)
                return;
            var gameByKey = new Dictionary<string, Transform>();
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string k = Canon(t.name);
                if (!gameByKey.ContainsKey(k))
                    gameByKey[k] = t;
            }

            int miss = 0;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string low = t.name.ToLowerInvariant();
                string clean = low;
                if (clean.StartsWith("hul_"))
                    clean = clean.Substring(4);
                else if (clean.StartsWith("tur_"))
                    clean = clean.Substring(4);
                else if (clean.StartsWith("gun_"))
                    clean = clean.Substring(4);
                low = clean;
                bool gear = low.StartsWith("wheel_") || low.StartsWith("bone_wheel") || low.StartsWith("bone_phx_track") || low.StartsWith("bone_suspension");
                if (!gear)
                    continue;
                if (low.EndsWith("_end") || low.EndsWith("_end_end"))
                    continue; // leaf bones, not deform
                string k = Canon(t.name);
                Transform src;
                if (!gameByKey.TryGetValue(k, out src) || src == null)
                {
                    miss++;
                    continue;
                }

                bones.Add(t);
                sources.Add(src);
                restLocal.Add(t.localPosition);
                restRot.Add(t.localRotation);
                srcRestLocal.Add(vehicle.InverseTransformPoint(src.position));
                angle.Add(0f);
            }

            MelonLogger.Msg("[DmBone] bones=" + bones.Count + " unmatched=" + miss);
            // diagnostics: the first few names on both sides, so a wrong mapping is visible at once
            string mine = "", theirs = "";
            int shown = 0;
            foreach (var t2 in GetComponentsInChildren<Transform>(true))
            {
                if (t2 == null || !t2.name.ToLowerInvariant().StartsWith("wheel_"))
                    continue;
                if (shown++ >= 6)
                    break;
                mine += t2.name + " | ";
            }

            shown = 0;
            foreach (var kv in gameByKey)
            {
                if (!kv.Key.StartsWith("wheel_") && !kv.Key.StartsWith("idler") && !kv.Key.StartsWith("sprocket"))
                    continue;
                if (shown++ >= 6)
                    break;
                theirs += kv.Key + " | ";
            }

            MelonLogger.Msg("[DmBone] modelNames: " + mine);
            MelonLogger.Msg("[DmBone] gameNames : " + theirs);
        }

        /// <summary>wheel_l_01_dm -> wheel_l_1 ; wheel_l_front_dm -> idler_l ; wheel_l_drive_01_dm -> sprocket_l</summary>
        private static string Canon(string name)
        {
            string n = name.ToLowerInvariant().Replace("vehicle#", "");
            n = System.Text.RegularExpressions.Regex.Replace(n, "^bone_", "");
            n = System.Text.RegularExpressions.Regex.Replace(n, "^phx_track_", "");
            n = System.Text.RegularExpressions.Regex.Replace(n, "^emtr_", "");
            n = System.Text.RegularExpressions.Regex.Replace(n, "(_dm)+$", "");
            if (n.Contains("front"))
                return "idler_" + Side(n);
            if (n.Contains("drive") || n.Contains("sprocket"))
                return "sprocket_" + Side(n);
            var m = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_0*(\d+)");
            if (m.Success)
                return "wheel_" + m.Groups[1].Value + "_" + int.Parse(m.Groups[2].Value);
            return n;
        }

        private static string Side(string n)
        {
            if (n.Contains("_l_") || n.Contains("_left"))
                return "l";
            if (n.Contains("_r_") || n.Contains("_right"))
                return "r";
            return n.Contains("l") ? "l" : "r";
        }

        private void Update()
        {
            if (vehicle == null)
                return;
            Vector3 p = vehicle.position;
            if (lastPos != Vector3.zero && Time.deltaTime > 0.0001f)
                speed = Vector3.Dot((p - lastPos) / Time.deltaTime, vehicle.forward);
            lastPos = p;
        }

        private void LateUpdate()
        {
            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                var s = sources[i];
                if (b == null || s == null)
                    continue;
                Vector3 now = vehicle.InverseTransformPoint(s.position);
                float dy = now.y - srcRestLocal[i].y;
                b.localPosition = restLocal[i] + new Vector3(0f, dy, 0f);
                angle[i] += speed * Time.deltaTime / 0.38f * Mathf.Rad2Deg;
                b.localRotation = restRot[i] * Quaternion.AngleAxis(angle[i], Vector3.right);
            }
        }
    }
}

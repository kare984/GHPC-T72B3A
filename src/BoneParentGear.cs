using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    public class BoneParentGear : MonoBehaviour
    {
        public Transform vehicle;
        public GameObject hull;
        private void Start()
        {
            if (vehicle == null || hull == null)
                return;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (n.StartsWith("wheel_") || n.StartsWith("idler_") || n.StartsWith("sprocket_") || n.StartsWith("roller_") || n.StartsWith("arm_"))
                {
                    if (!bones.ContainsKey(n))
                        bones[n] = t;
                }
            }

            int attached = 0, missing = 0;
            foreach (var t in hull.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("wheel_") || n.Contains("suspension_")))
                    continue;
                string key = Canon(n);
                Transform bone;
                if (key == null || !bones.TryGetValue(key, out bone) || bone == null)
                {
                    missing++;
                    continue;
                }

                t.SetParent(bone, true); // keeps the world pose, then rides the bone
                attached++;
            }

            MelonLogger.Msg("[BoneGear] attached=" + attached + " missing=" + missing);
        }

        private static string Canon(string n)
        {
            n = n.Replace("vehicle#", "");
            var top = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_top_(\d{2})");
            if (top.Success)
                return "roller_" + top.Groups[1].Value + "_" + int.Parse(top.Groups[2].Value);
            if (n.Contains("drive") || n.Contains("sprocket"))
                return "sprocket_" + Side(n);
            if (n.Contains("front") || n.Contains("idler"))
                return "idler_" + Side(n);
            var m = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_(\d{2})");
            if (m.Success)
                return "wheel_" + m.Groups[1].Value + "_" + int.Parse(m.Groups[2].Value);
            var s = System.Text.RegularExpressions.Regex.Match(n, @"suspension_([lr])_(\d{2})");
            if (s.Success)
                return "arm_" + s.Groups[1].Value + "_" + int.Parse(s.Groups[2].Value);
            return null;
        }

        private static string Side(string n)
        {
            if (n.Contains("_l"))
                return "l";
            if (n.Contains("_r"))
                return "r";
            return "l";
        }
    }
}

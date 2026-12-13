using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Places the model's track chain bones along a loop built from the current wheel positions,
    /// so the skinned track follows the suspension instead of hanging in its authored pose.
    /// </summary>
    public class TrackChainDriver : MonoBehaviour
    {
        public Transform vehicle;
        public GameObject hull;
        private readonly Dictionary<string, Transform> wheels = new Dictionary<string, Transform>();
        private readonly Dictionary<string, List<Transform>> chains = new Dictionary<string, List<Transform>>();
        private void Start()
        {
            if (hull == null)
                return;
            // the chain bones are guaranteed to be inside the skinned track renderers, so they are
            // read from there instead of by scanning transform names
            foreach (var smr in hull.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.bones == null)
                    continue;
                if (!smr.name.ToLowerInvariant().Contains("track"))
                    continue;
                string side0 = smr.name.ToLowerInvariant().Contains("_r") ? "r" : "l";
                if (!chains.ContainsKey(side0))
                    chains[side0] = new List<Transform>();
                foreach (var b in smr.bones)
                {
                    if (b == null)
                        continue;
                    string bn = b.name.ToLowerInvariant();
                    if (!bn.Contains("track_"))
                        continue;
                    if (bn.EndsWith("_end"))
                        continue;
                    if (!chains[side0].Contains(b))
                        chains[side0].Add(b);
                }
            }

            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                var w = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_0*(\d+)_");
                if (w.Success)
                {
                    wheels[w.Groups[1].Value + int.Parse(w.Groups[2].Value)] = t;
                    continue;
                }
            }

            foreach (var kv in chains)
                kv.Value.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            MelonLogger.Msg("[TrackChain] wheels=" + wheels.Count + " chains=" + (chains.ContainsKey("l") ? chains["l"].Count : 0) + "/" + (chains.ContainsKey("r") ? chains["r"].Count : 0));
        }

        private void LateUpdate()
        {
            Drive("l");
            Drive("r");
        }

        private void Drive(string side)
        {
            List<Transform> chain;
            if (!chains.TryGetValue(side, out chain) || chain.Count < 4)
                return;
            var pts = new List<Vector3>();
            for (int i = 1; i <= 6; i++)
            {
                Transform w;
                if (wheels.TryGetValue(side + i, out w) && w != null)
                    pts.Add(w.position);
            }

            if (pts.Count < 4)
                return;
            pts.Sort((a, b) => Vector3.Dot(a, vehicle.forward).CompareTo(Vector3.Dot(b, vehicle.forward)));
            float lowY = float.MaxValue, topY = float.MinValue;
            foreach (var p in pts)
            {
                lowY = Mathf.Min(lowY, p.y);
                topY = Mathf.Max(topY, p.y);
            }

            lowY -= 0.38f;
            topY += 0.45f;
            // bottom run -> rear turn -> top run -> front turn
            var loop = new List<Vector3>();
            int half = chain.Count / 2;
            for (int i = 0; i < half; i++)
            {
                float t = half <= 1 ? 0f : i / (float)(half - 1);
                loop.Add(Vector3.Lerp(pts[0], pts[pts.Count - 1], t) + Vector3.down * 0.38f);
            }

            for (int i = 0; i < chain.Count - half; i++)
            {
                float t = (chain.Count - half) <= 1 ? 0f : i / (float)(chain.Count - half - 1);
                loop.Add(Vector3.Lerp(pts[pts.Count - 1], pts[0], t) + Vector3.up * 0.45f);
            }

            for (int i = 0; i < chain.Count && i < loop.Count; i++)
            {
                var bone = chain[i];
                if (bone == null)
                    continue;
                bone.position = loop[i];
            }
        }
    }
}

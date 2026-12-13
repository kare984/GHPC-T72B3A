using UnityEngine;
using MelonLoader;

namespace B3AMod
{
    /// <summary>Mirrors the game skeleton onto our rig: for every bone of ours that has a same-named
    /// game bone, copy the game bone's local position and rotation every frame. No axis guessing - the
    /// game already knows how each bone moves.</summary>
    public class BoneMirror : MonoBehaviour
    {
        public Transform vehicle;
        public GameObject hull;
        private readonly System.Collections.Generic.List<Transform> ours = new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.List<Transform> theirs = new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.List<Quaternion> restA = new System.Collections.Generic.List<Quaternion>();
        private readonly System.Collections.Generic.List<Quaternion> restB = new System.Collections.Generic.List<Quaternion>();
        private readonly System.Collections.Generic.List<Vector3> restAp = new System.Collections.Generic.List<Vector3>();
        private readonly System.Collections.Generic.List<Vector3> restBp = new System.Collections.Generic.List<Vector3>();
        private bool built;
        private void LateUpdate()
        {
            if (!built)
                Build();
            for (int i = 0; i < ours.Count; i++)
            {
                var a = ours[i];
                var b = theirs[i];
                if (a == null || b == null)
                    continue;
                // inherit only the game rotation DELTA: our authored rest orientation is preserved, so the
                // wheel keeps its own axis (absolute copy rotated it 90 degrees)
                a.rotation = b.rotation * Quaternion.Inverse(restB[i]) * restA[i];
                a.position = restAp[i] + (b.position - restBp[i]);
            }
        }

        /// <summary>canonical bone name: strips our prefixes and zero padding, so wheel_l_01 and
        /// wheel_l_1 resolve to the same key.</summary>
        private static string Canon(string raw)
        {
            string n = raw.ToLowerInvariant();
            if (n.StartsWith("hul_"))
                n = n.Substring(4);
            if (n.StartsWith("tur_"))
                n = n.Substring(4);
            if (n.StartsWith("gun_"))
                n = n.Substring(4);
            if (n.StartsWith("bone_"))
                n = n.Substring(5);
            var m = System.Text.RegularExpressions.Regex.Match(n, @"^(wheel|arm|roller|idler|sprocket|track)_([lr])_0*(\d+)$");
            if (m.Success)
                return m.Groups[1].Value + "_" + m.Groups[2].Value + "_" + int.Parse(m.Groups[3].Value);
            return n;
        }

        private static string PathOf(Transform t)
        {
            string s = t.name;
            for (var p = t.parent; p != null; p = p.parent)
                s = p.name + "/" + s;
            return s;
        }

        private void Build()
        {
            if (vehicle == null || hull == null)
                return;
            built = true;
            var game = new System.Collections.Generic.Dictionary<string, Transform>();
            foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                // skip our own swapped objects, otherwise every pair matches itself and nothing moves
                if (hull != null && t.IsChildOf(hull.transform))
                    continue;
                string n = Canon(t.name);
                if (!game.ContainsKey(n))
                    game[n] = t;
            }

            foreach (var t in hull.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = Canon(t.name);
                Transform b;
                if (!game.TryGetValue(n, out b) || b == null)
                    continue;
                if (b == t)
                    continue;
                ours.Add(t);
                theirs.Add(b);
                restA.Add(t.rotation);
                restB.Add(b.rotation);
                restAp.Add(t.position);
                restBp.Add(b.position);
            }

            MelonLogger.Msg("[BoneMirror] pairs=" + ours.Count);
            for (int i = 0; i < ours.Count && i < 14; i++)
                MelonLogger.Msg("[BoneMirror] " + PathOf(ours[i]) + "  <-  " + PathOf(theirs[i]) + "  self=" + (ours[i].GetComponent<Renderer>() != null));
        }
    }
}

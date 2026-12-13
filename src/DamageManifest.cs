using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace B3AMod
{
    [Serializable]
    public class DmgBlock
    {
        public string node;
        public float[] center;
        public float[] size;
        public bool compartment;
        public bool crew;
    }

    internal static class DamageManifest
    {
        static bool done;
        internal static void Run(Transform vic)
        {
            if (done || vic == null)
                return;
            done = true;
            string path = Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(DamageManifest).Assembly.Location) ?? "", "T72B3A"), "damage_manifest.json");
            if (!File.Exists(path))
            {
                ModLog.Info("[DMG] manifest missing: " + path);
                return;
            }

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                ModLog.Info("[DMG] read failed: " + e.Message);
                return;
            }

            var blocks = new List<DmgBlock>();
            foreach (Match mm in Regex.Matches(text, "\"node\"\\s*:\\s*\"([^\"]+)\""))
            {
                int start = mm.Index;
                int next = text.IndexOf("\"node\"", start + 1, StringComparison.Ordinal);
                string seg = next > start ? text.Substring(start, next - start) : text.Substring(start);
                var b = new DmgBlock
                {
                    node = mm.Groups[1].Value
                };
                b.center = ParseVec(seg, "center");
                b.size = ParseVec(seg, "size");
                b.compartment = seg.Contains("\"compartment\": true");
                b.crew = seg.Contains("\"crew\": true");
                blocks.Add(b);
            }

            if (blocks.Count == 0)
            {
                ModLog.Info("[DMG] no blocks parsed (bytes=" + text.Length + ")");
                return;
            }

            Bounds hull = new Bounds(vic.position, Vector3.zero);
            bool haveHull = false;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (!t.name.ToLowerInvariant().Contains("b3a hull"))
                    continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled)
                        continue;
                    if (!haveHull)
                    {
                        hull = r.bounds;
                        haveHull = true;
                    }
                    else
                        hull.Encapsulate(r.bounds);
                }
            }

            ModLog.Info("[DMG] hullBounds=" + (haveHull ? hull.center.ToString("F2") + " size=" + hull.size.ToString("F2") : "none"));
            int ok = 0;
            foreach (var b in blocks)
            {
                if (b.center == null || b.center.Length < 3)
                    continue;
                Vector3 local = new Vector3(b.center[0], b.center[1], b.center[2]);
                Vector3 size = (b.size != null && b.size.Length >= 3) ? new Vector3(b.size[0], b.size[1], b.size[2]) : Vector3.one;
                Vector3 world = vic.position + vic.rotation * local;
                bool inside = haveHull && hull.Contains(world);
                ModLog.Info("[DMG] " + b.node + " local=" + local.ToString("F2") + " size=" + size.ToString("F2") + " world=" + world.ToString("F2") + " insideHull=" + inside + " compartment=" + b.compartment + " crew=" + b.crew);
                ok++;
            }

            ModLog.Info("[DMG] blocks=" + ok + " (read-only pass; nothing was added to the vehicle)");
        }

        static float[] ParseVec(string seg, string key)
        {
            var m = Regex.Match(seg, "\"" + key + "\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (!m.Success)
                return null;
            var parts = m.Groups[1].Value.Split(',');
            var outp = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                float v;
                float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
                outp[i] = v;
            }

            return outp;
        }
    }
}

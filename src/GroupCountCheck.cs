using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    internal static class GroupCountCheck
    {
        static readonly string[, ] Expected =
        {
            {
                "B3A_ARMOR_SIDEBASE",
                "2"
            },
            {
                "B3A_ARMOR_REARBASE",
                "1"
            },
            {
                "B3A_ARMOR_GLACIS",
                "1"
            },
            {
                "B3A_ARMOR_ROOF",
                "5"
            },
            {
                "B3A_ARMOR_ROOFFILL",
                "1"
            },
            {
                "B3A_ARMOR_TURRETFILL",
                "0"
            },
            {
                "B3A_ARMOR_SKIN_HULL",
                "7"
            },
            {
                "B3A_ARMOR_SKIN_TURRET",
                "5"
            },
        };
        internal static void Run(GHPC.Vehicle.Vehicle vic = null)
        {
            // Stable-pose positions first: an ArmorFollower-driven piece has no meaningful position before its first
            // LateUpdate, so this line is the only "where is it" reading that can be compared across runs.
            if (vic != null)
            {
                foreach (var nm in new[]
                {
                    "B3A_ARMOR_REARBASE",
                    "B3A_ARMOR_GLACIS",
                    "B3A_ARMOR_SIDEBASE",
                    "B3A_ARMOR_ROOFFILL",
                    "B3A_ARMOR_TURRETFILL"
                }

                )
                {
                    int holdersSeen = 0;
                    Vector3 sum = Vector3.zero;
                    int n = 0;
                    foreach (var go in Object.FindObjectsOfType<GameObject>())
                    {
                        if (go == null || go.name != nm)
                            continue;
                        holdersSeen++;
                        foreach (var mc in go.GetComponentsInChildren<MeshCollider>(true))
                        {
                            if (mc == null)
                                continue;
                            sum += mc.bounds.center;
                            n++;
                        }
                    }

                    if (holdersSeen == 0 || n == 0)
                    {
                        AppendBaseline(nm, "missing");
                        ModLog.Info("[COORDS] " + nm + " missing");
                        continue;
                    }

                    Vector3 c = sum / n - vic.transform.position;
                    var vf = vic.transform.forward;
                    var vr = vic.transform.right;
                    var vu = vic.transform.up;
                    AppendBaseline(nm, Vector3.Dot(c, vf).ToString("F3") + "," + Vector3.Dot(c, vr).ToString("F3") + "," + Vector3.Dot(c, vu).ToString("F3"));
                    ModLog.Info("[COORDS] " + nm + " n=" + n + " fwd=" + Vector3.Dot(c, vf).ToString("F2") + " lat=" + Vector3.Dot(c, vr).ToString("F2") + " up=" + Vector3.Dot(c, vu).ToString("F2"));
                }
            }

            // B3A 478-A: X-ray visibility is a layer question in this game. Print the whole layer table once, plus the
            // indices of the names the assembly itself exposes (_xrayLayer / XrayOnlyLayer / mainBodyLayer).
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < 32; i++)
                {
                    string nm = LayerMask.LayerToName(i);
                    if (!string.IsNullOrEmpty(nm))
                        sb.Append(i).Append('=').Append(nm).Append("; ");
                }

                ModLog.Info("[LAYERS] " + sb.ToString());
                foreach (var nm in new[]
                {
                    "Xray Only",
                    "Xray",
                    "Main Body",
                    "Raycast Only",
                    "Projectiles Only",
                    "Backfaces",
                    "Visibility Only"
                }

                )
                    ModLog.Info("[LAYERS] NameToLayer(" + nm + ")=" + LayerMask.NameToLayer(nm));
            }

            // B3A handover (ALL-372): compare OUR filler against a NATIVE twin on every property that can gate X-ray,
            // including the XrayVisible component's own enabled state - that is the one we never read back.
            {
                int ours = 0, theirs = 0;
                foreach (var r in Object.FindObjectsOfType<Renderer>())
                {
                    if (r == null)
                        continue;
                    string nm = r.gameObject.name.ToLowerInvariant();
                    bool isX = nm.Contains("xray") || nm.Contains("fill");
                    if (!isX)
                        continue;
                    var xv = r.gameObject.GetComponent<XrayVisible>();
                    bool mine = r.gameObject.GetComponent<B3AArmourMarker>() != null;
                    if (mine && ours < 2)
                    {
                        ours++;
                        ModLog.Info("[XRAYOWN] OURS " + r.gameObject.name + " layer=" + r.gameObject.layer + " rend=" + r.enabled + " vis=" + r.isVisible + " xv=" + (xv != null ? xv.enabled.ToString() : "none") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
                    }
                    else if (!mine && theirs < 2)
                    {
                        theirs++;
                        ModLog.Info("[XRAYOWN] NATIVE " + r.gameObject.name + " layer=" + r.gameObject.layer + " rend=" + r.enabled + " vis=" + r.isVisible + " xv=" + (xv != null ? xv.enabled.ToString() : "none") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
                    }
                }

                if (ours == 0)
                    ModLog.Info("[XRAYOWN] no B3AArmourMarker filler renderer found");
            }

            {
                int shown = 0;
                foreach (var r in Object.FindObjectsOfType<Renderer>())
                {
                    if (r == null || shown >= 3)
                        continue;
                    string nm = r.gameObject.name.ToLowerInvariant();
                    if (!nm.Contains("ex_era") || !nm.Contains("xray"))
                        continue;
                    var comps = new System.Text.StringBuilder();
                    foreach (var c in r.gameObject.GetComponents<Component>())
                        if (c != null)
                            comps.Append(c.GetType().Name).Append(",");
                    ModLog.Info("[XRAYREF] " + r.gameObject.name + " layer=" + r.gameObject.layer + " (" + LayerMask.LayerToName(r.gameObject.layer) + ")" + " comps=" + comps.ToString().TrimEnd(',') + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + " renderer=" + r.enabled + "/" + r.isVisible);
                    shown++;
                }

                if (shown == 0)
                    ModLog.Info("[XRAYREF] no native ex_era*xray renderer found");
            }

            int era = 0;
            foreach (var mc in Object.FindObjectsOfType<MeshCollider>())
            {
                if (mc == null || mc.GetComponent<B3AArmourMarker>() == null)
                    continue;
                string nm = mc.gameObject.name.ToLowerInvariant();
                if (!nm.Contains("ex_era"))
                    continue;
                if (nm.Contains("_xray") || nm.Contains("xray"))
                    continue;
                era++;
            }

            ModLog.Info("[GROUPS] ERA bricks(ruler=colliders,no-xray) got=" + era + " expected=26" + (era == 26 ? "  OK" : " MISMATCH"));
            var live = new Dictionary<string, int>();
            foreach (var go in Object.FindObjectsOfType<GameObject>())
            {
                if (go == null)
                    continue;
                string nm = go.name;
                if (!nm.StartsWith("B3A_ARMOR") && !nm.StartsWith("B3A_ARMOUR"))
                    continue;
                int c = go.GetComponentsInChildren<MeshCollider>(true).Length;
                if (live.ContainsKey(nm))
                    live[nm] = live[nm] + c;
                else
                    live[nm] = c;
            }

            for (int i = 0; i < Expected.GetLength(0); i++)
            {
                string name = Expected[i, 0];
                int want = int.Parse(Expected[i, 1]);
                int got;
                if (!live.TryGetValue(name, out got))
                {
                    ModLog.Info("[GROUPS] " + name + (want == 0 ? " absent=OK (expected 0)" : " MISSING (expected " + want + ")"));
                    continue;
                }

                ModLog.Info("[GROUPS] " + name + " got=" + got + " expected=" + want + (got == want ? " OK" : " MISMATCH"));
            }

            foreach (var kv in live)
            {
                bool known = false;
                for (int i = 0; i < Expected.GetLength(0); i++)
                    if (Expected[i, 0] == kv.Key)
                    {
                        known = true;
                        break;
                    }

                if (!known)
                    ModLog.Info("[GROUPS] " + kv.Key + " got=" + kv.Value + " (no expectation)");
            }

            static void AppendBaseline(string name, string values)
            {
                try
                {
                    string dir = System.IO.Path.GetDirectoryName(typeof(GroupCountCheck).Assembly.Location);
                    string path = System.IO.Path.Combine(dir, "T72B3A", "POSITIONS.csv");
                    if (!System.IO.File.Exists(path))
                        System.IO.File.WriteAllText(path, "time,name,fwd,lat,up" + System.Environment.NewLine);
                    System.IO.File.AppendAllText(path, System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "," + name + "," + values + System.Environment.NewLine);
                }
                catch
                {
                }
            }
        }
    }
}

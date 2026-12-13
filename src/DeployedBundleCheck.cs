using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace B3AMod
{
    internal static class DeployedBundleCheck
    {
        static bool done;
        const string CountsRev = "rev=28";
        static readonly string[, ] Expect =
        {
            {
                "armor_full",
                "B393FC17836087E7"
            },
            {
                "armor_era",
                "891C607DFE0C1CA5"
            },
            {
                "armor_skins",
                "4A32774C7FF381FC"
            },
            {
                "armor_roof",
                "80F1C80C3ECC44E7"
            },
            {
                "armor_sidebase",
                "382646019DB2DDBD"
            },
            {
                "armor_rearbase",
                "681EF7429A7BCF08"
            },
            {
                "armor_glacis",
                "43158E0CDC463163"
            },
            {
                "armor_rooffill",
                "A101744DDEBF7B91"
            },
            {
                "armor_turretfill",
                "D43CA5AD18514337"
            },
        };
        internal static void Tick()
        {
            if (done)
                return;
            done = true;
            try
            {
                string asmPath = typeof(DeployedBundleCheck).Assembly.Location;
                var dllTime = File.GetLastWriteTime(asmPath);
                var startTime = System.Diagnostics.Process.GetCurrentProcess().StartTime;
                bool stale = dllTime > startTime.AddSeconds(5);
                ModLog.Info("[BUILD] dll=" + dllTime.ToString("HH:mm:ss") + " processStart=" + startTime.ToString("HH:mm:ss") + " stale=" + (stale ? "TRUE (this session runs an OLD dll - restart the game)" : "false"));
            }
            catch
            {
            }

            string mods = Path.Combine(Path.GetDirectoryName(typeof(DeployedBundleCheck).Assembly.Location), "T72B3A");
            ModLog.Info("[DEPLOY] countsRev=" + CountsRev + " (compiled into the DLL)");
            try
            {
                string decl = null;
                string[] candidates =
                {
                    Path.Combine(mods, "B3A_ARMOUR_counts.txt"),
                    Path.Combine(Path.GetDirectoryName(typeof(DeployedBundleCheck).Assembly.Location), "B3A_ARMOUR_counts.txt"),
                };
                // Prefer the packaged revision. Older deployments placed it next to the DLL.
                foreach (var c in candidates)
                {
                    if (!File.Exists(c))
                        continue;
                    foreach (var raw in File.ReadAllLines(c))
                    {
                        if (raw.IndexOf("counts-rev", System.StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        if (System.Text.RegularExpressions.Regex.IsMatch(raw, @"rev\s*=\s*\d+"))
                        {
                            decl = c;
                            break;
                        }
                    }

                    if (decl != null)
                        break;
                }

                if (decl == null)
                    ModLog.Info("[DEPLOY] declaration file not found on any path (or none has rev=N)");
                else
                {
                    string fileRev = null;
                    foreach (var raw in File.ReadAllLines(decl))
                    {
                        if (raw.IndexOf("counts-rev", System.StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        var m = System.Text.RegularExpressions.Regex.Match(raw, @"rev\s*=\s*(\d+)");
                        if (m.Success)
                        {
                            fileRev = "rev=" + m.Groups[1].Value;
                            break;
                        }
                    }

                    string verdict = fileRev == null ? " UNPARSED (declaration has no 'rev=N' - treat as unchecked)" : fileRev == CountsRev ? " OK" : " STALE-DLL (declaration is newer, rebuild the mod)";
                    ModLog.Info("[DEPLOY] counts file=" + decl + " sha16=" + Hash(decl) + " countsRev=" + CountsRev + " fileRev=" + (fileRev ?? "?") + verdict);
                }
            }
            catch
            {
            }

            for (int i = 0; i < Expect.GetLength(0); i++)
            {
                string n = Expect[i, 0], expect = Expect[i, 1];
                string path = Path.Combine(mods, n);
                if (!File.Exists(path))
                {
                    ModLog.Info("[DEPLOY] " + n + " MISSING");
                    continue;
                }

                string live = Hash(path);
                ModLog.Info("[DEPLOY] " + n + " live=" + live + " expect=" + expect + (live == expect ? " OK" : " MISMATCH"));
            }
        }

        static string Hash(string path)
        {
            try
            {
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(path))
                {
                    var h = sha.ComputeHash(fs);
                    var s = "";
                    for (int i = 0; i < 8; i++)
                        s += h[i].ToString("X2");
                    return s;
                }
            }
            catch
            {
                return "err";
            }
        }
    }
}

using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    internal static class ArmourCountCheck
    {
        static bool done;
        static bool verboseOnce = true;
        static bool saidNull;
        static float next;
        internal static void Tick(GameObject vehicleRoot)
        {
            if (done)
                return;
            if (vehicleRoot == null)
            {
                if (!saidNull)
                {
                    saidNull = true;
                    ModLog.Info("[COUNT] waiting: vehicleForRegister is still null");
                }

                return;
            }

            if (Time.time < next)
                return;
            next = Time.time + 3f;
            string dir = Path.Combine(Path.GetDirectoryName(typeof(ArmourCountCheck).Assembly.Location), "T72B3A");
            string file = Path.Combine(dir, "B3A_ARMOUR_counts.txt");
            if (!File.Exists(file))
            {
                ModLog.Info("[COUNT] counts file missing");
                done = true;
                return;
            }

            int expectHull = 0, expectTurret = 0;
            foreach (var line in File.ReadAllLines(file))
            {
                var p = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 3)
                    continue;
                int n = -1;
                for (int i = p.Length - 1; i >= 0; i--)
                {
                    if (int.TryParse(p[i], out n) && n >= 0)
                        break;
                }

                if (n < 0)
                    continue;
                for (int i = 0; i < p.Length - 1; i++)
                {
                    string tag = p[i].ToLowerInvariant();
                    if (tag == "hull")
                        expectHull += n;
                    else if (tag == "turret")
                        expectTurret += n;
                }
            }

            if (expectHull + expectTurret == 0)
            {
                ModLog.Info("[COUNT] parsed 0, check format");
                done = true;
                return;
            }

            int actual = 0;
            int nEra = 0, nComp = 0, nSkin = 0, nRoof = 0, nTurret = 0, nSide = 0, nOther = 0;
            foreach (var mc in vehicleRoot.GetComponentsInChildren<MeshCollider>(true))
                if (mc != null && mc.GetComponent<B3AArmourMarker>() != null)
                {
                    actual++;
                    string nm = mc.gameObject.name.ToLowerInvariant();
                    if (nm.Contains("ex_era"))
                        nEra++;
                    else if (nm.Contains("composite_armor"))
                        nComp++;
                    else if (nm.Contains("hull side base"))
                        nSide++;
                    else if (nm.Contains("roof deck"))
                        nRoof++;
                    else if (nm.Contains("turret side array") || nm.Contains("turret shell"))
                        nTurret++;
                    else if (nm.Contains("array") || nm.Contains("skin"))
                        nSkin++;
                    else
                        nOther++;
                }

            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t == null || t.gameObject == null)
                    continue;
                if (!t.name.StartsWith("B3A_ARMOR"))
                    continue;
                foreach (var mc in t.GetComponentsInChildren<MeshCollider>(true))
                    if (mc != null && mc.GetComponent<B3AArmourMarker>() != null)
                    {
                        actual++;
                        string nm = mc.gameObject.name.ToLowerInvariant();
                        if (nm.Contains("ex_era"))
                            nEra++;
                        else if (nm.Contains("composite_armor"))
                            nComp++;
                        else if (nm.Contains("hull side base"))
                            nSide++;
                        else if (nm.Contains("roof deck"))
                            nRoof++;
                        else if (nm.Contains("turret side array") || nm.Contains("turret shell"))
                            nTurret++;
                        else if (nm.Contains("array") || nm.Contains("skin"))
                            nSkin++;
                        else
                            nOther++;
                    }
            }

            ModLog.Info("[COUNT] expected hull=" + expectHull + " turret=" + expectTurret + " total=" + (expectHull + expectTurret) + " | actual=" + actual + (actual == expectHull + expectTurret ? " OK" : " MISMATCH"));
            done = true;
        }
    }
}

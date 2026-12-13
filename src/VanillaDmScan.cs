using System.Collections.Generic;
using System.Linq;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Read-only scan: where do the vanilla armour volumes (UniformArmorInfo) actually live?</summary>
    public class VanillaDmScan : MonoBehaviour
    {
        public Vehicle vehicle;
        void Start()
        {
            if (vehicle == null)
                return;
            StartCoroutine(Loop());
            var infos = Resources.FindObjectsOfTypeAll<UniformArmorInfo>().Where(i => i != null && i.gameObject.scene.IsValid()).ToList();
            ModLog.Info("[SCAN] total UniformArmorInfo in scene=" + infos.Count);
            Vector3 p = vehicle.transform.position;
            var near = new List<UniformArmorInfo>();
            foreach (var i in infos)
            {
                if (i.name.StartsWith("T72B3A"))
                    continue;
                float d = Vector3.Distance(i.transform.position, p);
                if (d < 12f)
                    near.Add(i);
            }

            ModLog.Info("[SCAN] near(<12m)=" + near.Count);
            var byRoot = new Dictionary<string, int>();
            var samples = new System.Text.StringBuilder();
            foreach (var i in near)
            {
                Transform t = i.transform;
                Transform top = t;
                while (top.parent != null)
                    top = top.parent;
                string key = top.name;
                byRoot[key] = byRoot.ContainsKey(key) ? byRoot[key] + 1 : 1;
                if (samples.Length < 900)
                    samples.Append(i.ArmorSectionName).Append('@').Append(t.name).Append("@d=").Append(Vector3.Distance(t.position, p).ToString("0.0")).Append(';');
            }

            foreach (var kv in byRoot)
                ModLog.Info("[SCAN] root=" + kv.Key + " count=" + kv.Value);
            ModLog.Info("[SCAN] names=" + samples.ToString());
        }

        // The vanilla damage model is not present at mission start (the first scan found only our 11 pieces), so it is
        // almost certainly created lazily. Poll for 30 s and log only when the count changes, then dump the owners.
        System.Collections.IEnumerator Loop()
        {
            int last = -1;
            for (int i = 0; i < 20; i++)
            {
                yield return new WaitForSeconds(1.5f);
                var all = Resources.FindObjectsOfTypeAll<UniformArmorInfo>();
                int count = 0;
                var sb = new System.Text.StringBuilder();
                foreach (var a in all)
                {
                    if (a == null || !a.gameObject.scene.IsValid())
                        continue;
                    count++;
                    if (sb.Length < 500)
                    {
                        Transform t = a.transform;
                        Transform top = t;
                        while (top.parent != null)
                            top = top.parent;
                        sb.Append(a.ArmorSectionName).Append("<-").Append(top.name).Append(";");
                    }
                }

                if (count != last)
                {
                    last = count;
                    ModLog.Info("[SCAN2] t=" + (i * 1.5f).ToString("0.0") + "s count=" + count + " " + sb.ToString());
                }
            }
        }
    }

    internal static class VanillaDmScanInstaller
    {
        internal static void Run(Vehicle vic)
        {
            var host = new GameObject("B3A_DM_SCAN");
            Object.DontDestroyOnLoad(host);
            var s = host.AddComponent<VanillaDmScan>();
            s.vehicle = vic;
        }
    }
}

using System.Collections.Generic;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Keeps one driver transform per chain slot: each driver sits on a model wheel and carries the
    /// suspension travel of the stock wheel it replaced. The game's chain job follows these drivers,
    /// so the skinned track loop wraps the model running gear while still moving with the terrain.
    /// </summary>
    public class ChainFollowDriver : MonoBehaviour
    {
        private Transform vehicle;
        private Transform[] drivers;
        private Transform[] sources; // stock wheel node for the same slot
        private Vector3[] sourceRest;
        private Vector3[] driverBase;
        private Vector3[] driverTarget;
        public void build(Vehicle vic, GameObject hull, Transform[] slots)
        {
            if (vic == null || hull == null || slots == null)
                return;
            vehicle = vic != null ? vic.transform : null;
            drivers = slots;
            sources = new Transform[slots.Length];
            sourceRest = new Vector3[slots.Length];
            driverBase = new Vector3[slots.Length];
            driverTarget = new Vector3[slots.Length];
            // model wheel centres keyed by the same names the stock rig uses
            var keyed = new Dictionary<string, Vector3>();
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                var m = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_(\d{2})");
                if (m.Success)
                {
                    string k = "wheel_" + m.Groups[1].Value + "_" + int.Parse(m.Groups[2].Value);
                    if (!keyed.ContainsKey(k))
                        keyed[k] = r.bounds.center;
                    continue;
                }

                var f = System.Text.RegularExpressions.Regex.Match(n, @"wheel_([lr])_(front|drive)");
                if (f.Success)
                {
                    string k = f.Groups[2].Value == "front" ? "idler_" + f.Groups[1].Value : "sprocket_" + f.Groups[1].Value;
                    if (!keyed.ContainsKey(k))
                        keyed[k] = r.bounds.center;
                }
            }

            int named = 0;
            // model wheel centres in vehicle space, ordered by nearest slot
            var modelWheels = new List<Vector3>();
            foreach (var r in hull.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                string n = r.name.ToLowerInvariant();
                if (!(n.Contains("wheel_") || n.Contains("suspension_")))
                    continue;
                modelWheels.Add(r.bounds.center);
            }

            var stock = new List<Transform>();
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (n.StartsWith("wheel_") || n.StartsWith("idler") || n.StartsWith("sprocket"))
                    stock.Add(t);
            }

            for (int i = 0; i < slots.Length; i++)
            {
                Vector3 slotPos = slots[i] != null ? slots[i].position : Vector3.zero;
                float bestD = float.MaxValue;
                Vector3 best = slotPos;
                // explicit mapping first: wheel_l_3 -> wheel_l_03, idler -> idler_l, ...
                if (sources == null)
                {
                }

                string slotName = null;
                foreach (var s in stock)
                {
                    float d = Vector3.Distance(s.position, slotPos);
                    if (d < bestD)
                    {
                        bestD = d;
                        slotName = s.name.ToLowerInvariant();
                    }
                }

                if (slotName != null)
                {
                    string k = slotName;
                    var wm = System.Text.RegularExpressions.Regex.Match(slotName, @"wheel_([lr])_(\d+)");
                    if (wm.Success)
                        k = "wheel_" + wm.Groups[1].Value + "_" + int.Parse(wm.Groups[2].Value);
                    Vector3 mapped;
                    if (keyed.TryGetValue(k, out mapped))
                    {
                        best = mapped;
                        named++;
                    }
                }
                else
                {
                    foreach (var m in modelWheels)
                    {
                        float d = Vector3.Distance(m, slotPos);
                        if (d < bestD)
                        {
                            bestD = d;
                            best = m;
                        }
                    }
                }

                // keep the chain at its ORIGINAL height: only X/Z move to the model wheel, the
                // vertical position must stay where the chain used to run, otherwise the loop
                // floats above or sinks into the wheels
                Vector3 shaped = new Vector3(best.x, slotPos.y, best.z);
                driverTarget[i] = vehicle != null ? vehicle.InverseTransformPoint(shaped) : shaped;
                // the source must be on the SAME side as the slot, otherwise one side samples the
                // other side's travel and the two sides drift apart (one floats, one sinks)
                bool left = slots[i] != null && slots[i].name.ToLowerInvariant().Contains("_l");
                float bestS = float.MaxValue;
                Transform src = null;
                foreach (var s in stock)
                {
                    string sn = s.name.ToLowerInvariant();
                    bool sLeft = sn.Contains("_l");
                    if (sLeft != left)
                        continue;
                    float d = Vector3.Distance(s.position, slotPos);
                    if (d < bestS)
                    {
                        bestS = d;
                        src = s;
                    }
                }

                if (src == null)
                {
                    foreach (var s in stock)
                    {
                        float d = Vector3.Distance(s.position, slotPos);
                        if (d < bestS)
                        {
                            bestS = d;
                            src = s;
                        }
                    }
                }

                sources[i] = src;
                sourceRest[i] = src != null ? src.position : slotPos;
                driverBase[i] = driverTarget[i];
            }

            MelonLogger.Msg("[ChainDriver] slots=" + slots.Length + " named=" + named + " keyed=" + keyed.Count);
        }

        private void LateUpdate()
        {
            if (drivers == null)
                return;
            for (int i = 0; i < drivers.Length; i++)
            {
                var d = drivers[i];
                if (d == null)
                    continue;
                Vector3 travel = Vector3.zero;
                if (sources[i] != null)
                    travel = sources[i].position - sourceRest[i];
                Vector3 anchor = vehicle != null ? vehicle.TransformPoint(driverBase[i]) : driverBase[i];
                d.position = anchor + travel;
            }
        }
    }
}

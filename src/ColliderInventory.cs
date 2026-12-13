using System.Text;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Read-only inventory of every collider on our vehicle: that is where the vanilla damage model must live.</summary>
    public class ColliderInventory : MonoBehaviour
    {
        public Vehicle vehicle;
        void Start()
        {
            if (vehicle == null)
                return;
            var sb = new StringBuilder();
            int n = 0, layer8 = 0;
            foreach (var c in vehicle.GetComponentsInChildren<Collider>(true))
            {
                if (c == null)
                    continue;
                n++;
                if (c.gameObject.layer == 8)
                    layer8++;
                if (sb.Length > 3000)
                    continue;
                string comps = "";
                foreach (var comp in c.GetComponents<Component>())
                {
                    if (comp == null)
                        continue;
                    if (comp is Collider)
                        continue;
                    comps += comp.GetType().Name + "+";
                }

                Transform t = c.transform;
                Transform top = t;
                while (top.parent != null)
                    top = top.parent;
                sb.Append(t.name).Append("|L").Append(c.gameObject.layer).Append('|').Append(c.GetType().Name).Append('|').Append(comps).Append("|top=").Append(top.name).Append("|d=").Append(Vector3.Distance(t.position, vehicle.transform.position).ToString("0.0")).Append('\n');
            }

            ModLog.Info("[INV] colliders=" + n + " layer8=" + layer8);
            foreach (var line in sb.ToString().Split('\n'))
                if (line.Length > 1)
                    ModLog.Info("[INV] " + line);
        }
    }

    internal static class ColliderInventoryInstaller
    {
        internal static void Run(Vehicle vic)
        {
            var host = new GameObject("B3A_COL_INV");
            Object.DontDestroyOnLoad(host);
            var s = host.AddComponent<ColliderInventory>();
            s.vehicle = vic;
        }
    }
}

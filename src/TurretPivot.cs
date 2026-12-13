using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class TurretPivot
    {
        internal static Transform Find(Vehicle vic)
        {
            if (vic == null)
                return null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("b3a turret") && n.Contains("swap"))
                    return t;
            }

            return null;
        }
    }
}

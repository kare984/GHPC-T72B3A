using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    // Completion belongs to the vehicle instance, not an instance-ID cache.
    // Delayed installers already have their own components and update loops.
    internal sealed class B3AConversionInstalled : MonoBehaviour
    {
        internal static bool NeedsPass(Vehicle vehicle)
        {
            return vehicle != null && vehicle.GetComponent<B3AConversionInstalled>() == null;
        }

        internal static void Complete(Vehicle vehicle)
        {
            if (NeedsPass(vehicle))
                vehicle.gameObject.AddComponent<B3AConversionInstalled>();
        }
    }
}

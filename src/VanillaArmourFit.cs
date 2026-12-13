using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Fits the vanilla armour volumes into OUR hull outline.
    ///
    /// The vanilla "hull front lower" volume still sits where the T-72M1 hull was, so on our model it sticks out in front
    /// and gets hit before our own armour. Instead of disabling it (that removed our pieces too), the volume is MOVED
    /// and SCALED so its bounds stay inside our hull bounds - same volume, same name, but the right shape.
    /// </summary>
    public class VanillaArmourFit : MonoBehaviour
    {
        public Vehicle vehicle;
        void Start()
        {
            Fit();
        }

        void Fit()
        {
            if (vehicle == null)
                return;
            Bounds model = default(Bounds);
            bool haveModel = false;
            foreach (var r in vehicle.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (r.name.ToLowerInvariant().Contains("b3a") || r.name.ToLowerInvariant().StartsWith("col_"))
                    continue;
                if (haveModel)
                    model.Encapsulate(r.bounds);
                else
                {
                    model = r.bounds;
                    haveModel = true;
                }
            }

            if (!haveModel)
            {
                ModLog.Info("[AF] no model bounds");
                return;
            }

            int moved = 0;
            foreach (var a in vehicle.GetComponentsInChildren<UniformArmor>(true))
            {
                if (a == null)
                    continue;
                var go = a.gameObject;
                if (go.name.ToLowerInvariant().Contains("b3a"))
                    continue;
                var r = go.GetComponent<Renderer>();
                if (r == null)
                    continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f)
                    continue;
                Vector3 over = Vector3.zero;
                for (int i = 0; i < 3; i++)
                {
                    float minOver = model.min[i] - b.min[i];
                    float maxOver = b.max[i] - model.max[i];
                    if (minOver > 0f)
                        over[i] = minOver;
                    else if (maxOver > 0f)
                        over[i] = -maxOver;
                }

                if (over.sqrMagnitude < 1e-6f)
                    continue;
                go.transform.position += over * 0.9f;
                moved++;
                if (moved <= 6)
                    ModLog.Info("[AF] " + go.name + " moved by " + over.ToString("0.000"));
            }

            ModLog.Info("[AF] adjusted=" + moved + " modelBounds=" + model.size.ToString("0.00"));
        }
    }

    internal static class VanillaArmourFitInstaller
    {
        static readonly System.Collections.Generic.HashSet<int> done = new System.Collections.Generic.HashSet<int>();
        internal static void Run(Vehicle vic, bool enabled)
        {
            if (!enabled || vic == null || !done.Add(vic.GetInstanceID()))
                return;
            var host = new GameObject("B3A_ArmourFit");
            Object.DontDestroyOnLoad(host);
            var f = host.AddComponent<VanillaArmourFit>();
            f.vehicle = vic;
            ModLog.Info("[AF] installed");
        }
    }
}

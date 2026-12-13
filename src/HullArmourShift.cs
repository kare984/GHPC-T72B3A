using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Fits the stock hull armour onto our hull shell. Names come from the runtime [HULLLIST] dump:
    /// the stock plates are called "Upper Front Plate", "Lower Front Plate", "Hull Side", "Hull rear" etc.
    /// Offsets are in vehicle-local space (X right, Y up, Z forward, metres).</summary>
    internal static class HullArmourShift
    {
        const float DownY = -0.04f; // the plates sat slightly high on the new hull
        struct Rule
        {
            public string frag;
            public float dz;
            public float stretch;
        }

        static readonly Rule[] Rules =
        {
            new Rule
            {
                frag = "hull rear",
                dz = 0.416f,
                stretch = 1f
            },
            new Rule
            {
                frag = "hull side",
                dz = 0.406f,
                stretch = 1f
            },
            new Rule
            {
                frag = "upper front plate",
                dz = 0f,
                stretch = 1.45f
            },
            new Rule
            {
                frag = "lower front plate",
                dz = 0f,
                stretch = 1.45f
            },
        };
        static List<Component> AllArmour()
        {
            var l = new List<Component>();
            foreach (var a in Resources.FindObjectsOfTypeAll<UniformArmor>())
                if (a != null)
                    l.Add(a);
            foreach (var a in Resources.FindObjectsOfTypeAll<VariableArmor>())
                if (a != null)
                    l.Add(a);
            return l;
        }

        internal static void Run(Vehicle vic)
        {
            if (vic == null)
                return;
            int moved = 0, stretched = 0;
            foreach (var a in AllArmour())
            {
                string n = a.gameObject.name.ToLowerInvariant();
                if (n.Contains("ex_era") || n.Contains("composite_armor") || n.Contains("track"))
                    continue;
                var c = a.GetComponent<Collider>();
                if (c == null)
                    continue;
                foreach (var r in Rules)
                {
                    if (!n.Contains(r.frag))
                        continue;
                    var t = c.transform;
                    if (r.dz != 0f)
                    {
                        t.localPosition += new Vector3(0f, 0f, r.dz);
                        moved++;
                    }

                    if (r.stretch != 1f)
                    {
                        var s = t.localScale;
                        t.localScale = new Vector3(s.x, s.y, s.z * r.stretch);
                        stretched++;
                    }

                    t.localPosition += new Vector3(0f, DownY, 0f);
                    break;
                }
            }

            ModLog.Info("[HULLSHIFT] moved=" + moved + " stretched=" + stretched + " downY=" + DownY);
        }
    }
}

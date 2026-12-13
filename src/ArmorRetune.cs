using System.Collections.Generic;
using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Retunes the vanilla armour that the hit pipeline actually uses.
    ///
    /// Inspecting the game showed UniformArmor / VariableArmor (IArmor) are what penetration reads - UniformArmorInfo
    /// belongs to a different code path. The vanilla volumes on our vehicle are the ARM_* objects, so their values and
    /// displayed section names are rewritten here instead of trying to add new armour volumes.
    /// </summary>
    internal static class ArmorRetune
    {
        static readonly HashSet<int> done = new HashSet<int>();
        static readonly FieldInfo FName = typeof(UniformArmor).GetField("_name", BindingFlags.Instance | BindingFlags.NonPublic);
        struct Val
        {
            public float ke, ce, thickness;
        }

        static readonly Dictionary<string, Val> Table = new Dictionary<string, Val>
        {
            {
                "front_upper",
                new Val
                {
                    ke = 80f,
                    ce = 450f,
                    thickness = 80f
                }
            },
            {
                "front_lower",
                new Val
                {
                    ke = 80f,
                    ce = 450f,
                    thickness = 80f
                }
            },
            {
                "side_left",
                new Val
                {
                    ke = 80f,
                    ce = 450f,
                    thickness = 80f
                }
            },
            {
                "side_right",
                new Val
                {
                    ke = 80f,
                    ce = 450f,
                    thickness = 80f
                }
            },
            {
                "rear",
                new Val
                {
                    ke = 45f,
                    ce = 300f,
                    thickness = 45f
                }
            },
            {
                "roof",
                new Val
                {
                    ke = 20f,
                    ce = 250f,
                    thickness = 20f
                }
            },
            {
                "floor",
                new Val
                {
                    ke = 20f,
                    ce = 250f,
                    thickness = 20f
                }
            },
            {
                "turret_front",
                new Val
                {
                    ke = 200f,
                    ce = 700f,
                    thickness = 200f
                }
            },
            {
                "turret_side",
                new Val
                {
                    ke = 90f,
                    ce = 480f,
                    thickness = 90f
                }
            },
            {
                "turret_rear",
                new Val
                {
                    ke = 65f,
                    ce = 380f,
                    thickness = 65f
                }
            },
            {
                "turret_roof",
                new Val
                {
                    ke = 30f,
                    ce = 280f,
                    thickness = 30f
                }
            },
        };
        internal static void Run(Vehicle vic)
        {
            if (vic == null || !done.Add(vic.GetInstanceID()))
                return;
            int changed = 0;
            var log = new System.Text.StringBuilder();
            foreach (var a in vic.GetComponentsInChildren<UniformArmor>(true))
            {
                if (a == null)
                    continue;
                var go = a.gameObject;
                if (go.GetComponent<B3AArmourMarker>() != null || go.GetComponent<RetiredStockArmor>() != null || a.IsEra)
                    continue;
                if (go.name.ToLowerInvariant().Contains("b3a"))
                    continue;
                if (go.GetComponent<UniformArmorInfo>() != null)
                    continue; // our own pieces
                string key = KeyFor(go.name, a);
                if (key == null)
                    continue;
                var v = Table[key];
                a.PrimarySabotRha = v.ke;
                a.PrimaryHeatRha = v.ce;
                if (FName != null)
                    FName.SetValue(a, key);
                changed++;
                if (log.Length < 500)
                    log.Append(go.name).Append("->").Append(key).Append(';');
            }

            ModLog.Info("[RETUNE] armour changed=" + changed + " : " + log.ToString());
        }

        static string KeyFor(string objectName, UniformArmor a)
        {
            string n = (objectName + " " + (FName != null ? (FName.GetValue(a) as string) : "")).ToLowerInvariant();
            bool turret = n.Contains("turret");
            bool lower = n.Contains("lower");
            bool upper = n.Contains("upper");
            bool side = n.Contains("side");
            bool rear = n.Contains("rear") || n.Contains("back");
            bool roof = n.Contains("roof") || n.Contains("top");
            bool floor = n.Contains("floor") || n.Contains("belly");
            if (turret)
            {
                if (roof)
                    return "turret_roof";
                if (rear)
                    return "turret_rear";
                if (side)
                    return "turret_side";
                return "turret_front";
            }

            if (floor)
                return "floor";
            if (roof)
                return "roof";
            if (rear)
                return "rear";
            if (lower)
                return side ? "side_left" : "front_lower";
            if (upper)
                return "front_upper";
            if (side)
                return "side_left";
            return null;
        }
    }
}

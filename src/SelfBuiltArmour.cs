using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Adds the armour pieces that the stock vehicle already has geometry for but no armour component:
    /// the mantlet collider and the sight blockers. Their transforms are correct by construction, so only a
    /// MeshCollider + UniformArmor is added on the same object.</summary>
    internal static class SelfBuiltArmour
    {
        // stock object name fragment -> (display name, ke, ce)
        static readonly (string key, string label, float ke, float ce)[] Items =
        {
            ("thrown turret gun collider", "Gun mantlet", 120f, 140f),
            ("optic cover sight blocker", "Sight shroud", 30f, 40f),
            ("trigger sight blocker", "Sight shroud 2", 30f, 40f),
            ("thrown turret collider", "Turret shell", 100f, 120f),
        };
        internal static void Run(Vehicle vic)
        {
            if (vic == null)
                return;
            var filters = new List<MeshFilter>();
            foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
                if (mf != null && mf.sharedMesh != null)
                    filters.Add(mf);
            int made = 0;
            foreach (var it in Items)
            {
                MeshFilter src = null;
                foreach (var mf in filters)
                {
                    if (mf.gameObject.name.ToLowerInvariant().Contains(it.key))
                    {
                        src = mf;
                        break;
                    }
                }

                if (src == null)
                {
                    ModLog.Info("[SELFARM] missing " + it.key);
                    continue;
                }

                // skip only when armour is already there; a bare collider (mantlet, sight) still needs armour
                if (src.GetComponent<UniformArmor>() != null || src.GetComponent<VariableArmor>() != null)
                    continue;
                var mc = src.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = src.sharedMesh;
                mc.convex = false;
                src.gameObject.layer = 8;
                // rename so VanillaArmorKill does not treat this object as a stock plate and deactivate it
                src.gameObject.name = "B3A_" + src.gameObject.name;
                var ua = src.gameObject.AddComponent<UniformArmor>();
                ua.PrimarySabotRha = it.ke;
                ua.PrimaryHeatRha = it.ce;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                try
                {
                    ua.SetName(it.label);
                }
                catch
                {
                }

                made++;
            }

            ModLog.Info("[SELFARM] added=" + made);
        }
    }
}

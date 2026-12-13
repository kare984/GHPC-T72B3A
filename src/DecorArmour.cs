using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Adds armour to the model's own decor meshes: Arena-M launcher boxes and the turret-rear
    /// storage boxes. UniformArmorInfo is attached as a marker so VanillaArmorKill leaves them alone.</summary>
    internal static class DecorArmour
    {
        static readonly (string key, string label, float ke, float ce)[] Items =
        {
            ("ex_decor_07", "APS launcher", 20f, 25f),
            ("ex_decor_08", "APS launcher", 20f, 25f),
            ("ex_decor_04", "Storage box", 10f, 15f),
            ("ex_decor_05", "Storage box", 10f, 15f),
        };
        static int unreadable;
        internal static void Run(Vehicle vic)
        {
            if (vic == null)
                return;
            int made = 0;
            foreach (var it in Items)
            {
                foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    if (!mf.gameObject.name.ToLowerInvariant().Contains(it.key))
                        continue;
                    if (mf.GetComponent<UniformArmor>() != null)
                        continue;
                    if (!mf.sharedMesh.isReadable)
                    {
                        if (unreadable++ == 0)
                            ModLog.Info("[DECOR] skipping unreadable meshes (first: " + mf.gameObject.name + ") - no collider is created for those, per-piece log suppressed");
                        continue;
                    }

                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    mf.gameObject.layer = 8;
                    var ua = mf.gameObject.AddComponent<UniformArmor>();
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

                    // no UniformArmorInfo here: that marks a piece as X-ray only and hides it in the normal view.
                    // The B3A_ prefix below keeps VanillaArmorKill from closing it instead.
                    mf.gameObject.name = "B3A_" + mf.gameObject.name;
                    made++;
                }
            }

            ModLog.Info("[DECORARM] added=" + made);
        }
    }
}

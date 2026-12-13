using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Replaces the vanilla turret armour colliders with the mesh of our own turret shell, so the
    /// armour follows the new turret instead of being re-registered as a new object.</summary>
    internal static class TurretArmourReplace
    {
        internal const bool SwapEnabled = false; // see the DEPRECATED note in Run()
        internal static void Run(Vehicle vic)
        {
            if (vic == null)
                return;
            Transform turretBone = null;
            MeshFilter turretMesh = null;
            foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                string n = mf.gameObject.name.ToLowerInvariant();
                if (n.Contains("bone_turret") || n.Contains("turret") && n.Contains("body"))
                {
                    turretMesh = mf;
                    turretBone = mf.transform;
                    break;
                }
            }

            if (turretMesh == null)
            {
                ModLog.Info("[TURSWAP] model turret mesh not found");
                return;
            }

            if (!SwapEnabled)
            {
                ModLog.Info("[TURSWAP] disabled -> stock turret colliders kept (armour: col_turret_*)");
                return;
            }

            if (turretMesh.sharedMesh == null || !turretMesh.sharedMesh.isReadable)
            {
                ModLog.Info("[TURSWAP] skip: turret mesh not readable -> stock turret colliders kept");
                return;
            }

            int changed = 0;
            foreach (var va in Resources.FindObjectsOfTypeAll<VariableArmor>())
            {
                if (va == null)
                    continue;
                var owner = va.GetComponentInParent<Vehicle>(true);
                if (owner != vic)
                    continue;
                string n = va.gameObject.name.ToLowerInvariant();
                if (!n.Contains("turret"))
                    continue;
                var mc = va.GetComponent<MeshCollider>();
                if (mc == null)
                    continue;
                mc.sharedMesh = turretMesh.sharedMesh; // our turret shape
                mc.convex = false;
                changed++;
            }

            ModLog.Info("[TURSWAP] turret colliders replaced=" + changed + " mesh=" + turretMesh.gameObject.name);
        }
    }
}

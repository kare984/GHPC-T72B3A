using System.Collections;
using System.Linq;
using GHPC;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.State;
using GHPC.Vehicle;
using GHPC.AI;
using UnityEngine;

namespace B3AMod
{
    internal static class B3ASpawnerInstaller
    {
        internal const string Showcase = "TR01_showcase";
        static int sceneGeneration;
        internal static void OnSceneLoaded(string name)
        {
            sceneGeneration++;
            if (name == Showcase)
                StateController.RunOrDefer(GameState.PlayerReady, Spawn, GameStatePriority.Medium);
        }

        static IEnumerator Spawn(GameState state)
        {
            int generation = sceneGeneration;
            for (int i = 0; i < 300 && generation == sceneGeneration; i++)
            {
                B3AUnitRegistry.EnsureRegistered();
                var vehicles = Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None);
                if (vehicles.Any(B3AUnitRegistry.IsOurs))
                    yield break;
                var anchor = vehicles.FirstOrDefault(v => v.UniqueName == "T80B") ?? vehicles.FirstOrDefault(v => v.UniqueName == B3AUnitRegistry.Base);
                var spawner = Object.FindObjectOfType<UnitSpawner>();
                if (anchor != null && spawner != null)
                {
                    Vector3 position;
                    if (TryPosition(anchor.transform.position, anchor.transform.right, vehicles.Select(v => v.transform.position).ToArray(), out position))
                    {
                        RaycastHit hit;
                        if (Physics.Raycast(position + Vector3.up * 30, Vector3.down, out hit, 60, 1 << GHPC.Utility.CodeUtils.LAYER_INDEX_TERRAIN))
                            position = hit.point;
                        var unit = spawner.SpawnUnit(B3AUnitRegistry.Key, new UnitMetaData { Name = B3AUnitRegistry.Key, Allegiance = (Faction)0, Position = position, Rotation = anchor.transform.rotation, UnitType = (UnitType)0 }, (WaypointHolder)null, (Transform)null);
                        ModLog.Info("[B3A_SHOWCASE] nativeSpawn=" + (unit != null) + " position=" + position);
                        yield break;
                    }
                }

                yield return null;
            }

            ModLog.Info("[B3A_SHOWCASE] no free placement or native spawner after readiness wait");
        }

        internal static bool TryPosition(Vector3 origin, Vector3 right, Vector3[] occupied, out Vector3 result)
        {
            foreach (float offset in new[]
            {
                7f,
                -7f,
                14f,
                -14f,
                21f,
                -21f,
                28f,
                -28f,
                35f,
                -35f
            }

            )
            {
                var point = origin + right * offset;
                if (!occupied.Any(p => Vector3.Distance(p, point) < 6f))
                {
                    result = point;
                    return true;
                }
            }

            result = default(Vector3);
            return false;
        }
    }
}

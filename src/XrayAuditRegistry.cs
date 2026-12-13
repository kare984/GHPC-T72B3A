using System.Collections.Generic;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Read-only identity list; survives reparenting into detached collider groups.</summary>
    internal static class XrayAuditRegistry
    {
        internal sealed class Entry
        {
            internal Vehicle Vehicle;
            internal Renderer Renderer;
            internal string Role;
        }

        static readonly Dictionary<Renderer, Entry> entries = new Dictionary<Renderer, Entry>();
        internal static void Register(Vehicle vehicle, GameObject piece, string role)
        {
            if (vehicle == null || piece == null)
                return;
            XrayLayerWatch watcher = null;
            if (ModLog.Verbose)
                watcher = vehicle.GetComponent<XrayLayerWatch>() ?? vehicle.gameObject.AddComponent<XrayLayerWatch>();
            foreach (var r in piece.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                entries[r] = new Entry
                {
                    Vehicle = vehicle,
                    Renderer = r,
                    Role = role
                };
                if (watcher != null)
                    watcher.Add(r);
            }
        }

        internal static List<Entry> ForVehicle(Vehicle vehicle)
        {
            var result = new List<Entry>();
            var dead = new List<Renderer>();
            foreach (var pair in entries)
            {
                var entry = pair.Value;
                if (entry.Renderer == null || entry.Vehicle == null)
                    dead.Add(pair.Key);
                else if (entry.Vehicle == vehicle)
                    result.Add(entry);
            }

            foreach (var key in dead)
                entries.Remove(key);
            return result;
        }
    }
}

using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Marker on the radar volume that surrounds a vehicle carrying the Arena system.
    /// The round hits this trigger before it reaches the armour, so interception can
    /// happen at standoff instead of on the hull.
    /// </summary>
    public class ArenaApsVolume : MonoBehaviour
    {
        public ArenaSystem system;
    }
}

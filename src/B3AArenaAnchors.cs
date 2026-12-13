using UnityEngine;

namespace B3AMod
{
    // Authored model coordinates from the verified Blender launch bones. Never aim these at a threat.
    internal sealed class ArenaAnchor
    {
        internal readonly string Model, Bone;
        internal readonly Vector3 Point, Axis;
        internal ArenaAnchor(string m, string b, Vector3 p, Vector3 a)
        {
            Model = m;
            Bone = b;
            Point = p;
            Axis = a;
        }
    }

    internal static class B3AArenaAnchors
    {
        internal static readonly ArenaAnchor[] All =
        {
            new ArenaAnchor("aps_ammo_01_xray", "bone_rocket_01", new Vector3(0.2079235f, 1.7551659f, -1.2589185f), new Vector3(-0.3130484f, 0.9102251f, -0.2710923f)),
            new ArenaAnchor("aps_ammo_02_xray", "bone_rocket_02", new Vector3(0.2816806f, 1.8006176f, -1.1982517f), new Vector3(-0.3179160f, 0.9073321f, -0.2750960f)),
            new ArenaAnchor("aps_ammo_03_xray", "bone_rocket_03", new Vector3(0.4291713f, 1.7900326f, -1.1081090f), new Vector3(-0.2323322f, 0.9476930f, -0.2188602f)),
            new ArenaAnchor("aps_ammo_04_xray", "bone_rocket_07", new Vector3(0.5576255f, 1.8068024f, -0.9720415f), new Vector3(0.2881205f, 0.8981935f, -0.3320166f)),
            new ArenaAnchor("aps_ammo_05_xray", "bone_rocket_08", new Vector3(0.6162392f, 1.7589575f, -1.0447666f), new Vector3(0.2903946f, 0.8964118f, -0.3348384f)),
            new ArenaAnchor("aps_ammo_06_xray", "bone_rocket_09", new Vector3(0.7607759f, 1.8002647f, -0.7783999f), new Vector3(0.2678569f, 0.9217113f, -0.2805370f)),
            new ArenaAnchor("aps_ammo_07_xray", "bone_rocket_10", new Vector3(-0.1313650f, 1.7835619f, 1.3393419f), new Vector3(0.1672327f, 0.9639762f, 0.2068409f)),
            new ArenaAnchor("aps_ammo_08_xray", "bone_rocket_04", new Vector3(0.2421066f, 1.7566837f, 1.2561201f), new Vector3(-0.3142349f, 0.9159207f, 0.2496911f)),
            new ArenaAnchor("aps_ammo_09_xray", "bone_rocket_05", new Vector3(0.3165087f, 1.7984033f, 1.1967173f), new Vector3(-0.3142316f, 0.9159228f, 0.2496877f)),
            new ArenaAnchor("aps_ammo_10_xray", "bone_rocket_06", new Vector3(0.4975847f, 1.7971855f, 1.1370590f), new Vector3(-0.2824954f, 0.9326181f, 0.2245435f)),
            new ArenaAnchor("aps_ammo_11_xray", "bone_rocket_11", new Vector3(0.6077878f, 1.8014433f, 1.0149118f), new Vector3(0.2443671f, 0.9250844f, 0.2906949f)),
            new ArenaAnchor("aps_ammo_12_xray", "bone_rocket_12", new Vector3(0.6675130f, 1.7580000f, 1.0904075f), new Vector3(0.2443673f, 0.9250855f, 0.2906912f)),
        };
    }
}

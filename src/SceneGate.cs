using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Safe replacement for Resources.FindObjectsOfTypeAll.
    ///
    /// Every mission restart runs the scene teardown and the new load at the same time, and during that window a
    /// whole-scene enumeration returns objects that are already being destroyed. Reading .gameObject / .transform
    /// on those throws, and an exception thrown out of the loader's callback takes the whole game down (this is
    /// exactly what crashed the game at ~10% of the loading bar).
    ///
    /// So: never enumerate while a level transition is still settling, and never let the enumeration itself
    /// throw. Callers just get an empty array early and retry on their next tick.
    /// </summary>
    internal static class SceneGate
    {
        /// <summary>true once the level has been running long enough that teardown of the previous one is done</summary>
        public static bool Ready => Time.timeSinceLevelLoad > 1.5f;

        public static T[] All<T>()
            where T : Object
        {
            if (!Ready)
                return System.Array.Empty<T>();
            try
            {
                return Resources.FindObjectsOfTypeAll<T>();
            }
            catch
            {
                return System.Array.Empty<T>();
            }
        }

        /// <summary>is this object still usable (alive, with a live scene)?</summary>
        public static bool Alive(Object o)
        {
            if (o == null)
                return false;
            try
            {
                var c = o as Component;
                var g = o as GameObject;
                if (c != null)
                    return c.gameObject != null && c.gameObject.scene.IsValid();
                if (g != null)
                    return g.scene.IsValid();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}

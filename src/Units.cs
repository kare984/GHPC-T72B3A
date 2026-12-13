namespace B3AMod
{
    internal static class Units
    {
        /// <summary>Source units (1/40 m, the FBX authoring frame) to metres.</summary>
        public static float UnitsToMetres(float u)
        {
            return u * 0.025f;
        }

        /// <summary>Metres to source units (1/40 m).</summary>
        public static float MetresToUnits(float m)
        {
            return m * 40f;
        }

        /// <summary>Whole-vector helper, because most call sites scale a vector rather than a scalar.</summary>
        public static UnityEngine.Vector3 UnitsToMetres(UnityEngine.Vector3 u)
        {
            return u * 0.025f;
        }
    }
}

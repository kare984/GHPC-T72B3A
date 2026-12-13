using UnityEngine;

namespace B3AMod
{
    internal static class SuspensionGeometry
    {
        internal static float Angle(Vector3 offset) => Mathf.Atan2(offset.y, -offset.z) * Mathf.Rad2Deg;
        internal static Vector3 Arm(Vector3 rest, float angle)
        {
            float length = Mathf.Sqrt(rest.y * rest.y + rest.z * rest.z), a = angle * Mathf.Deg2Rad;
            return new Vector3(rest.x, length * Mathf.Sin(a), -length * Mathf.Cos(a));
        }

        internal static Quaternion Turn(Vector3 from, Vector3 to) => Quaternion.FromToRotation(new Vector3(0, from.y, from.z), new Vector3(0, to.y, to.z));
        internal static bool Elbow(Vector3 a, Vector3 b, Vector3 restC, Vector3 c, out Vector3 joint)
        {
            Vector2 ab = new Vector2(b.y - a.y, b.z - a.z), bc = new Vector2(restC.y - b.y, restC.z - b.z);
            Vector2 ac = new Vector2(c.y - a.y, c.z - a.z);
            float d = ac.magnitude, l = ab.magnitude, r = bc.magnitude;
            joint = b;
            if (d < 1e-6f || d > l + r - 1e-5f || d < Mathf.Abs(l - r) + 1e-5f)
                return false;
            float x = (d * d + l * l - r * r) / (2 * d), height = Mathf.Sqrt(Mathf.Max(0, l * l - x * x));
            Vector2 u = ac / d, perp = new Vector2(-u.y, u.x);
            Vector2 restAC = new Vector2(restC.y - a.y, restC.z - a.z);
            float sign = restAC.x * ab.y - restAC.y * ab.x >= 0 ? 1 : -1;
            Vector2 q = u * x + perp * (height * sign);
            joint = new Vector3(b.x, a.y + q.x, a.z + q.y);
            return true;
        }
    }
}

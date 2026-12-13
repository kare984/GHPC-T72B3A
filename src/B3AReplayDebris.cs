using UnityEngine;

namespace B3AMod
{
    internal static class B3AReplayDebris
    {
        static Material steel, copper, charred;
        static Material Surface(string name, Color color, float metallic)
        {
            var m = new Material(Shader.Find("Standard"))
            {
                name = name,
                color = color
            };
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", .28f);
            return m;
        }

        internal static void Build(AmmoType ammo, Vector3 point, Vector3 incoming, bool animated)
        {
            if (B3AArenaEffects.ReplayRoot == null || ammo == null)
                return;
            if (steel == null)
            {
                steel = Surface("AAR fractured tungsten", new Color(.36f, .38f, .40f), .72f);
                copper = Surface("AAR liner copper", new Color(.60f, .25f, .09f), .65f);
                charred = Surface("AAR ruptured casing", new Color(.16f, .17f, .15f), .3f);
            }

            var axis = incoming.normalized;
            var right = Vector3.Cross(axis, Vector3.up).normalized;
            if (right.sqrMagnitude < .1f)
                right = Vector3.right;
            var up = Vector3.Cross(right, axis).normalized;
            bool ke = ammo.Category == AmmoType.AmmoCategory.Penetrator;
            bool missile = ammo.Guidance != AmmoType.GuidanceType.Unguided;
            int count = ke ? 27 : 36;
            float strength = B3AArenaEffects.WarheadScale(ammo);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.39996f;
                var radial = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                var direction = (axis * (ke ? 1.8f : .3f) + radial * (ke ? .35f : 1)).normalized;
                bool major = ke ? i < 4 : i < 8;
                float travel = major ? .25f + i * .16f : .6f + (i % 9) * .16f;
                var go = GameObject.CreatePrimitive(ke ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                go.name = ke ? (major ? "AAR fractured rod section" : "AAR tungsten chip") : (missile && i < 4 ? "AAR detached missile fin" : "AAR torn casing petal");
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(B3AArenaEffects.ReplayRoot, true);
                go.transform.position = point + direction * travel;
                go.transform.rotation = Quaternion.LookRotation(direction, up) * Quaternion.Euler(ke ? 90 : 15, i * 37, major ? i * 21 : 50);
                go.transform.localScale = ke ? (major ? new Vector3(.026f, .085f + i * .019f, .026f) : new Vector3(.008f, .012f, .008f)) : (missile && i < 4 ? new Vector3(.16f, .008f, .12f) : new Vector3(.045f + (i % 3) * .025f, .007f, .09f + (i % 5) * .014f)) * Mathf.Min(strength, 1.4f);
                go.GetComponent<Renderer>().sharedMaterial = ke ? steel : charred;
                if (animated)
                {
                    var move = go.AddComponent<B3AReplayShard>();
                    move.Velocity = direction * (major ? 4 : 9);
                    move.Spin = new Vector3(i * 43 + 90, 120, i * 19);
                    go.AddComponent<B3AArenaFxLifetime>().Seconds = 1.5f;
                }
            }

            if (!ke && ammo.Category == AmmoType.AmmoCategory.ShapedCharge)
            {
                // A broken, dispersed liner, with a short interrupted jet rather than an
                // intact multi-metre penetrator aimed through the protected vehicle.
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 2.39996f;
                    var off = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * (.015f + i * .012f);
                    var start = point + axis * (.09f + i * .085f) + off;
                    B3AArenaEffects.Streak("AAR disrupted copper jet", start, start + axis * (.08f - i * .004f), .022f - i * .0014f, new Color(1, .65f, .25f), animated ? .55f : 0);
                }
            }
        }
    }

    internal sealed class B3AReplayShard : MonoBehaviour
    {
        internal Vector3 Velocity, Spin;
        void Update()
        {
            if (!GHPC.AarController.InAar)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            Velocity += Vector3.down * 3 * dt;
            transform.position += Velocity * dt;
            transform.Rotate(Spin * dt, Space.Self);
        }
    }
}

using System;
using System.Reflection;
using GHPC.Effects;
using UnityEngine;

namespace B3AMod
{
    internal static class B3AArenaEffects
    {
        static Material smoke, flash, line;
        internal static Transform ReplayRoot;
        static GameObject impactPrefab;
        static AmmoType impactAmmo;
        static bool Usable(Material material)
        {
            return material != null && material.shader != null && material.shader.isSupported && material.shader.name != "Hidden/InternalErrorShader";
        }

        static GameObject NativeBurst(AmmoType ammo, Vector3 point, Vector3 direction, float scale)
        {
            GameObject visual = null;
            try
            {
                if (ammo != impactAmmo || impactPrefab == null)
                {
                    impactAmmo = ammo;
                    impactPrefab = null;
                    var manager = ParticleEffectsManager.Instance;
                    var db = manager != null ? effects?.GetValue(manager) as ImpactEffectsDatabaseScriptable : null;
                    ImpactEffectDataScriptable data;
                    if (db != null && ammo != null && db.TryGetCachedImpactEffectData(ammo, (ParticleEffectsManager.FusedStatus)1, (ParticleEffectsManager.SurfaceMaterial)12, false, out data) && data != null)
                        impactPrefab = data.EffectPrefab;
                }

                if (impactPrefab == null)
                    return null;
                // Inactive parent prevents Awake/OnEnable on the copied prefab. Remove
                // every behaviour/physics/audio component before making particles visible.
                var root = new GameObject("Arena-M native particle explosion");
                visual = root;
                root.SetActive(false);
                root.transform.SetParent(ReplayRoot, true);
                root.transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
                var copy = UnityEngine.Object.Instantiate(impactPrefab, root.transform, false);
                foreach (var c in copy.GetComponentsInChildren<Component>(true))
                    if (c != null && !(c is Transform) && !(c is ParticleSystem) && !(c is ParticleSystemRenderer) && !(c is Light))
                        UnityEngine.Object.DestroyImmediate(c);
                root.transform.localScale = Vector3.one * scale;
                root.SetActive(true);
                copy.SetActive(true);
                foreach (var ps in copy.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.loop = false;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    main.useUnscaledTime = GHPC.AarController.InAar;
                    ps.Play();
                }

                root.AddComponent<B3AArenaFxLifetime>().Seconds = 5;
                return root;
            }
            catch (Exception e)
            {
                if (visual != null)
                    UnityEngine.Object.Destroy(visual);
                ModLog.Info("[ARENA_M_FX] particle template unavailable: " + e.Message);
                return null;
            }
        }

        internal static float WarheadScale(AmmoType ammo)
        {
            return ammo == null ? 1 : Mathf.Clamp(Mathf.Pow(Mathf.Max(.15f, ammo.TntEquivalentKg), 1f / 3f), .85f, 2.4f);
        }

        static readonly FieldInfo effects = typeof(ParticleEffectsManager).GetField("_impactEffectsScriptable", BindingFlags.Instance | BindingFlags.NonPublic);
        static void Resolve(AmmoType ammo)
        {
            // Controlled soft sprites for the supplemental cloud; native prefab FX
            // above retain their own flipbook animation and renderer materials.
            if (smoke == null)
                smoke = Fallback("Arena-M smoke fallback", new Color(.35f, .36f, .34f, .55f));
            if (flash == null)
                flash = Fallback("Arena-M flash fallback", Color.white);
        }

        static Material Fallback(string name, Color tint)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            if (shader == null)
                return null;
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Clamp;
            bool fire = name.Contains("flash");
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float radius = new Vector2((x - 31.5f) / 31.5f, (y - 31.5f) / 31.5f).magnitude;
                    float noise = Mathf.PerlinNoise(x * .14f, y * .14f) * .65f + Mathf.PerlinNoise(x * .32f + 7, y * .32f + 11) * .35f;
                    float alpha = Mathf.Clamp01((1 - radius) * 1.5f + (noise - .5f) * .7f);
                    float core = Mathf.Clamp01(1 - radius * 1.8f);
                    pixels[y * 64 + x] = fire ? new Color(1, Mathf.Lerp(.16f, 1, core), Mathf.Lerp(.015f, .9f, core * core), alpha * alpha) : new Color(1, 1, 1, alpha * alpha);
                }

            texture.SetPixels(pixels);
            texture.Apply();
            var material = new Material(shader)
            {
                name = name,
                mainTexture = texture
            };
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", tint);
            if (material.HasProperty("_TintColor"))
                material.SetColor("_TintColor", tint);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.renderQueue = 3000;
            return material;
        }

        static void Puff(string name, Vector3 point, Vector3 direction, Material material, int count, float size, float speed, float life)
        {
            if (material == null)
                return;
            var go = new GameObject(name);
            go.transform.SetParent(ReplayRoot, true);
            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = .1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .65f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(80, count);
            main.useUnscaledTime = GHPC.AarController.InAar;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = name.Contains("fireball") || name.Contains("blast cloud") ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
            shape.angle = 20;
            shape.radius = name.Contains("expanding") ? .55f : .04f;
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.gray, 1) }, new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = material == flash ? 2 : 1;
            ps.Play();
            ps.Emit(count);
            go.AddComponent<B3AArenaFxLifetime>().Seconds = life + .5f;
        }

        internal static void Launch(MeshFilter model, Vector3 origin, Vector3 fixedAxis, AmmoType ammo)
        {
            Resolve(ammo);
            Puff("Arena-M launch smoke", origin, fixedAxis, smoke, 20, .35f, 4, .9f);
            Puff("Arena-M launch flash", origin, fixedAxis, flash, 8, .20f, 4, .09f);
            var go = new GameObject("Arena-M launched " + model.name);
            go.transform.SetPositionAndRotation(model.transform.position, model.transform.rotation);
            go.transform.localScale = model.transform.lossyScale;
            go.transform.SetParent(ReplayRoot, true);
            go.AddComponent<MeshFilter>().sharedMesh = model.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = model.GetComponent<Renderer>().sharedMaterials;
            var flight = go.AddComponent<B3AArenaFlight>();
            flight.Direction = fixedAxis.normalized;
            flight.InitialPosition = go.transform.position;
        }

        internal static void Burst(AmmoType ammo, Vector3 point, Vector3 incoming)
        {
            if (ReplayRoot != null)
                B3AReplayDebris.Build(ammo, point, incoming, true);
            if (ammo != null && ammo.Category == AmmoType.AmmoCategory.Penetrator)
            {
                Kinetic(point, incoming);
                return;
            }

            float strength = WarheadScale(ammo);
            NativeBurst(ammo, point, -incoming, strength);
            Resolve(ammo);
            Puff("Arena-M intercept flash", point, -incoming, flash, 28, .7f, 10, .16f);
            Puff("Arena-M intercept smoke", point, Vector3.up, smoke, 32, .65f, 5, 1.3f);
            Puff("Arena-M warhead fire", point, incoming, flash, 18, .45f, 8, .32f);
            Puff("Arena-M warhead breakup", point, Vector3.up, smoke, 24, .28f, 9, 1.8f);
            Puff("Arena-M expanding fireball", point, Vector3.up, flash, 70, 2.1f * strength, 7 * strength, .55f);
            Puff("Arena-M expanding blast cloud", point, Vector3.up, smoke, 100, 1.7f * strength, 5 * strength, 3.4f);
            var side = Vector3.Cross(incoming.normalized, Vector3.up).normalized;
            if (side.sqrMagnitude < .1f)
                side = Vector3.right;
            for (int i = 0; i < 48; i++)
            {
                float a = i * 2.39996f;
                var d = (incoming * .35f + side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)).normalized;
                float travel = (1.2f + (i % 7) * .48f) * strength;
                Streak("Arena-M casing fragment", point + d * (travel - .35f), point + d * travel, .023f, new Color(1, .7f, .25f), .55f);
            }
        }

        internal static void Countermeasure(AmmoType ammo, Vector3 origin, Vector3 axis, Vector3 contact)
        {
            Resolve(ammo);
            var burst = origin + axis.normalized * 1.8f;
            var direction = (contact - burst).normalized;
            Puff("Arena-M countermeasure airburst", burst, direction, flash, 50, 1.6f, 12, .3f);
            Puff("Arena-M countermeasure cloud", burst, axis, smoke, 60, .7f, 5, 1.5f);
            var right = Vector3.Cross(direction, Vector3.up).normalized;
            if (right.sqrMagnitude < .1f)
                right = Vector3.right;
            var up = Vector3.Cross(right, direction).normalized;
            for (int i = 0; i < 64; i++)
            {
                float a = i * 2.39996f;
                var end = contact + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * (.3f + (i % 7) * .24f);
                var position = Vector3.Lerp(burst, end, .15f + (i % 9) * .095f);
                Streak("Arena-M directed fragments", position, position + direction * (.25f + (i % 4) * .1f), .024f, new Color(1, .8f, .4f), .24f);
            }
        }

        static void Kinetic(Vector3 point, Vector3 direction)
        {
            Resolve(null);
            Puff("Arena-M penetrator impact sparks", point, -direction, flash, 90, .16f, 22, .5f);
            Puff("Arena-M penetrator dust", point, Vector3.up, smoke, 35, .45f, 4, 1.1f);
            var side = Vector3.Cross(direction, Vector3.up).normalized;
            if (side.sqrMagnitude < .1f)
                side = Vector3.right;
            for (int i = 4; i < 18; i++)
            {
                float a = i * 2.39996f;
                var d = (direction + side * Mathf.Cos(a) * .45f + Vector3.up * Mathf.Sin(a) * .35f).normalized;
                float travel = 2 + (i % 5) * .8f;
                Streak("Arena-M hot tungsten sparks", point + d * (travel - .16f), point + d * travel, .008f, new Color(1, .65f, .28f), .55f);
            }
        }

        internal static GameObject Streak(string name, Vector3 start, Vector3 end, float width, Color color, float life)
        {
            if (ReplayRoot == null)
                return null; // Explanatory trajectories exist only under the AAR owner.
            if (line == null)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
                if (shader == null)
                    return null;
                line = new Material(shader)
                {
                    name = "Arena-M luminous traces"
                };
            }

            var go = new GameObject(name);
            go.transform.SetParent(ReplayRoot, true);
            var r = go.AddComponent<LineRenderer>();
            r.sharedMaterial = line;
            r.useWorldSpace = true;
            r.positionCount = 2;
            r.SetPosition(0, start);
            r.SetPosition(1, end);
            r.startWidth = width;
            r.endWidth = width * .25f;
            r.startColor = r.endColor = color;
            r.numCapVertices = 2;
            if (life > 0)
                go.AddComponent<B3AArenaFxLifetime>().Seconds = life;
            return go;
        }
    }

    internal sealed class B3AArenaFlight : MonoBehaviour
    {
        internal Vector3 Direction, InitialPosition;
        float age;
        void Update()
        {
            age += GHPC.AarController.InAar ? Time.unscaledDeltaTime : Time.deltaTime;
            gameObject.layer = GHPC.AarController.ShowXray ? 15 : 0;
            transform.position = InitialPosition + Direction * (30 * age);
            if (age >= .09f)
                Destroy(gameObject);
        }
    }

    internal sealed class B3AArenaFxLifetime : MonoBehaviour
    {
        internal float Seconds = 1;
        float age;
        bool replay;
        Light[] lights;
        float[] intensities;
        void Awake()
        {
            replay = GHPC.AarController.InAar;
            lights = GetComponentsInChildren<Light>(true);
            intensities = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++)
                intensities[i] = lights[i].intensity;
        }

        void Update()
        {
            age += replay ? Time.unscaledDeltaTime : Time.deltaTime;
            gameObject.layer = GHPC.AarController.ShowXray ? 15 : 0;
            for (int i = 0; lights != null && i < lights.Length; i++)
                if (lights[i] != null)
                    lights[i].intensity = intensities[i] * Mathf.Pow(Mathf.Clamp01(1 - age / .2f), 2);
            if (age >= Seconds || (replay && !GHPC.AarController.InAar))
                Destroy(gameObject);
        }
    }
}

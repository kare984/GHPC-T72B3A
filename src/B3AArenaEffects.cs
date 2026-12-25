using UnityEngine;

namespace B3AMod
{
    internal static class B3AArenaEffects
    {
        static Material smoke, flash, ember, line;
        internal static Transform ReplayRoot;
        internal static float WarheadScale(AmmoType ammo)
        {
            return ammo == null ? 1 : Mathf.Clamp(Mathf.Pow(Mathf.Max(.15f, ammo.TntEquivalentKg), 1f / 3f), .85f, 2.4f);
        }

        // A ground-impact prefab includes terrain interaction writers and seasonal
        // emitters. An airburst owns only its own visible sprites, also in AAR.
        static void Resolve()
        {
            if (smoke == null)
                smoke = SpriteMaterial("Arena-M smoke", new Color(.35f, .36f, .34f, .55f));
            if (flash == null)
                flash = SpriteMaterial("Arena-M flash", Color.white);
            if (ember == null)
                ember = SpriteMaterial("Arena-M sparks", Color.white);
        }

        static Material SpriteMaterial(string name, Color tint)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            if (shader == null)
                return null;
            const int res = 128;
            var texture = new Texture2D(res, res, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Clamp;
            bool fire = name.Contains("flash"), spark = name.Contains("sparks");
            var pixels = new Color[res * res];
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float u = (x + .5f) * (2f / res) - 1, v = (y + .5f) * (2f / res) - 1;
                    float radius = Mathf.Sqrt(u * u + v * v);
                    int i = y * res + x;
                    if (spark)
                    {
                        float hot = Mathf.Clamp01(1f - radius);
                        pixels[i] = new Color(1, .51f + .49f * hot, .09f + .73f * hot * hot, hot * hot);
                        continue;
                    }
                    // Distinct turbulent lobes and a soft perimeter, baked once.
                    // No scene-colour, terrain or screen-space shader dependency.
                    float broad = Mathf.PerlinNoise(4.63f + u * 2.9f, 3.91f + v * 2.9f);
                    float detail = Mathf.PerlinNoise(12.1f + u * 7.4f, 8.35f + v * 7.4f);
                    float grain = Mathf.PerlinNoise(15.2f + u * 19f, 4.63f + v * 19f);
                    float curl = (broad - .5f) * .98f + (detail - .5f) * .46f + (grain - .5f) * .23f;
                    float heat = Mathf.Clamp01(1.04f - 1.22f * radius + curl);
                    float alpha = Mathf.Clamp01((1f - radius) * 5) * Mathf.SmoothStep(0, 1, heat * 1.3f);
                    if (fire)
                    {
                        float core = Mathf.SmoothStep(0, 1, heat);
                        pixels[i] = new Color(1, .37f + .63f * core, .047f + .92f * core * core, alpha);
                    }
                    else
                    {
                        float shade = .79f + .21f * detail;
                        pixels[i] = new Color(shade, shade, shade, alpha * .83f);
                    }
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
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

        static void Puff(string name, Vector3 point, Vector3 direction, Material material, int count, float size, float speed, float life, bool radial = false, bool sparks = false)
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
            shape.shapeType = radial ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
            shape.angle = 20;
            shape.radius = radial ? (sparks ? .14f : Mathf.Clamp(size * .31f, .12f, .62f))
                : Mathf.Clamp(size * .22f, .04f, .28f);
            if (sparks)
                main.gravityModifier = .7f;
            else
            {
                main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2f);
                if (material == smoke)
                {
                    var growth = ps.sizeOverLifetime;
                    growth.enabled = true;
                    growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0f, .64f, 1f, 1.8f));
                    var drag = ps.limitVelocityOverLifetime;
                    drag.enabled = true;
                    drag.limit = .65f;
                    drag.dampen = .055f;
                    main.gravityModifier = -.05f;
                }
            }
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.gray, 1) }, new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sparks && ember != null ? ember : material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (sparks)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 1.6f;
                r.velocityScale = .018f;
            }
            r.sortingOrder = sparks ? 3 : material == flash ? 2 : 1;
            ps.Play();
            ps.Emit(count);
            go.AddComponent<B3AArenaFxLifetime>().Seconds = life + .5f;
        }

        internal static void Launch(MeshFilter model, Vector3 origin, Vector3 fixedAxis, AmmoType ammo)
        {
            Resolve();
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
            Resolve();
            Puff("Arena-M intercept flash", point, -incoming, flash, 7, 2.1f * strength, 6, .11f, true);
            Puff("Arena-M warhead fire", point, incoming, flash, 12, .65f, 8, .23f);
            Puff("Arena-M expanding fireball", point, Vector3.up, flash, 24, 1.75f * strength, 5 * strength, .38f, true);
            Puff("Arena-M casing sparks", point, Vector3.up, flash, 42, .068f, 18 * strength, .36f, true, true);
            Puff("Arena-M expanding blast cloud", point, Vector3.up, smoke, 58, 1.58f * strength, 5 * strength, 3.4f, true);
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
            Resolve();
            var burst = origin + axis.normalized * 1.8f;
            var direction = (contact - burst).normalized;
            Puff("Arena-M countermeasure airburst", burst, direction, flash, 13, .97f, 10, .21f);
            Puff("Arena-M countermeasure sparks", burst, direction, flash, 21, .052f, 16, .22f, false, true);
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
            Resolve();
            Puff("Arena-M penetrator impact sparks", point, -direction, flash, 58, .076f, 22, .45f, false, true);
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
        void Awake()
        {
            replay = GHPC.AarController.InAar;
        }

        void Update()
        {
            age += replay ? Time.unscaledDeltaTime : Time.deltaTime;
            gameObject.layer = GHPC.AarController.ShowXray ? 15 : 0;
            if (age >= Seconds || (replay && !GHPC.AarController.InAar))
                Destroy(gameObject);
        }
    }
}

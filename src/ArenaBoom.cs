using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Self contained interceptor warhead: a compact fireball plus smoke and a handful of
    /// debris, built from a runtime particle system so it does not depend on the incoming
    /// round's ammunition (an APFSDS with no HE filler still produces a proper blast).
    /// </summary>
    internal static class ArenaBoom
    {
        static Material fireMat;
        static Material smokeMat;
        static Material debrisMat;
        static Texture2D soft;
        static Texture2D Soft()
        {
            if (soft != null)
                return soft;
            const int size = 64;
            soft = new Texture2D(size, size, TextureFormat.RGBA32, false);
            soft.name = "ArenaBoom soft";
            soft.wrapMode = TextureWrapMode.Clamp;
            var centre = new Vector2(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), centre) / (size / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    soft.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }

            soft.Apply();
            return soft;
        }

        static Material MakeMat(string name, Color colour, bool additive)
        {
            var shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (shader == null)
                shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            var m = new Material(shader)
            {
                name = name
            };
            if (m.HasProperty("_Color"))
                m.SetColor("_Color", colour);
            if (m.HasProperty("_TintColor"))
                m.SetColor("_TintColor", colour);
            if (m.HasProperty("_MainTex"))
                m.SetTexture("_MainTex", Soft());
            if (!additive && m.HasProperty("_Mode"))
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = 3000;
            }

            return m;
        }

        static void EnsureMaterials()
        {
            if (fireMat != null)
                return;
            fireMat = MakeMat("ArenaBoom fire", new Color(1f, 0.66f, 0.28f, 0.85f), false);
            smokeMat = MakeMat("ArenaBoom smoke", new Color(0.62f, 0.60f, 0.57f, 0.75f), false);
            debrisMat = MakeMat("ArenaBoom debris", new Color(0.25f, 0.22f, 0.18f, 1f), false);
        }

        static ParticleSystem Burst(string name, Vector3 point, Material mat, int count, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float speedMin, float speedMax, Color colour)
        {
            var go = new GameObject(name);
            go.transform.position = point;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.duration = 0.1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = colour;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.15f;
            main.maxParticles = count * 2;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.material = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>Spawns the interceptor warhead effect at the detonation point.</summary>
        public static void Spawn(Vector3 point, float scale)
        {
            EnsureMaterials();
            scale = Mathf.Clamp(scale, 1f, 6f);
            try
            {
                // bright core
                Burst("ArenaBoomFire", point, fireMat, 12, 0.20f, 0.34f, 0.35f * scale, 0.70f * scale, 1.2f, 3.6f, new Color(1f, 0.78f, 0.42f, 1f));
                // smoke ball
                Burst("ArenaBoomSmoke", point, smokeMat, 14, 0.55f, 0.90f, 0.55f * scale, 1.05f * scale, 0.7f, 2.2f, new Color(0.72f, 0.70f, 0.67f, 0.85f));
                // debris
                Burst("ArenaBoomDebris", point, debrisMat, 10, 0.30f, 0.55f, 0.05f * scale, 0.10f * scale, 9f, 16f, new Color(0.30f, 0.26f, 0.20f, 1f));
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("T-72B3A: blast spawn failed: " + e.Message);
            }
        }
    }
}

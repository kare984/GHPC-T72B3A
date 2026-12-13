using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace B3AMod
{
    /// <summary>
    /// Interceptor effects built at runtime. Shapes are simple quads/spheres, but the
    /// materials are borrowed from the game itself (its particle smoke / muzzle flash
    /// materials), so the look matches the rest of GHPC instead of a flat colour.
    ///
    /// Sequence: launch puff at the tube -> dart flies along that tube's own axis ->
    /// blast at the intercept point with fragments sprayed in a cone back along the
    /// incoming round's path.
    /// </summary>
    internal static class ArenaFx
    {
        static Material smokeMat;
        static Material fireMat;
        static Material sparkMat;
        static Material debrisMat;
        static bool resolved;
        static readonly string[] SmokeKeys =
        {
            "smoke",
            "Smoke",
            "SMOKE",
            "dust",
            "Dust",
            "steam"
        };
        static readonly string[] FireKeys =
        {
            "flash",
            "Flash",
            "fire",
            "Fire",
            "explo",
            "Explo",
            "burn",
            "Burn",
            "muzzle",
            "Muzzle"
        };
        static readonly string[] SparkKeys =
        {
            "spark",
            "Spark",
            "tracer",
            "Tracer",
            "flare",
            "Flare",
            "glow"
        };
        static bool HasAny(string s, string[] keys)
        {
            if (string.IsNullOrEmpty(s))
                return false;
            foreach (var k in keys)
                if (s.Contains(k))
                    return true;
            return false;
        }

        /// <summary>Scans the scene once for the game's own particle materials.</summary>
        static void ResolveMaterials()
        {
            if (resolved)
                return;
            resolved = true;
            Renderer[] all;
            try
            {
                all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            }
            catch
            {
                return;
            }

            foreach (var r in all)
            {
                if (r == null || r.sharedMaterials == null)
                    continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null)
                        continue;
                    string n = m.name ?? "";
                    if (smokeMat == null && HasAny(n, SmokeKeys))
                    {
                        smokeMat = m;
                        continue;
                    }

                    if (fireMat == null && HasAny(n, FireKeys))
                    {
                        fireMat = m;
                        continue;
                    }

                    if (sparkMat == null && HasAny(n, SparkKeys))
                    {
                        sparkMat = m;
                        continue;
                    }
                }

                if (smokeMat != null && fireMat != null && sparkMat != null)
                    break;
            }

            UnityEngine.Debug.Log("T72B3A fx materials: smoke=" + (smokeMat != null ? smokeMat.name : "generated") + " fire=" + (fireMat != null ? fireMat.name : "generated") + " spark=" + (sparkMat != null ? sparkMat.name : "generated"));
        }

        static Texture2D softTex;
        /// <summary>Soft round falloff used by the generated materials, so quads read as puffs.</summary>
        static Texture2D SoftTexture()
        {
            if (softTex != null)
                return softTex;
            const int size = 64;
            softTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            softTex.name = "ArenaFx soft";
            softTex.wrapMode = TextureWrapMode.Clamp;
            var centre = new Vector2(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), centre) / (size / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            softTex.Apply();
            return softTex;
        }

        static Material MakeGenerated(Shader shader, string name, Color colour, bool emissive)
        {
            var m = new Material(shader)
            {
                name = name
            };
            if (m.HasProperty("_Color"))
                m.SetColor("_Color", colour);
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", colour);
            var tex = SoftTexture();
            if (m.HasProperty("_MainTex"))
                m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseMap"))
                m.SetTexture("_BaseMap", tex);
            if (emissive && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(colour.r, colour.g * 0.75f, colour.b * 0.4f) * 0.8f);
            }

            if (m.HasProperty("_Mode"))
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
            }

            return m;
        }

        static void EnsureMaterials()
        {
            if (smokeMat != null && fireMat != null)
                return;
            ResolveMaterials();
            var shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            if (smokeMat == null)
                smokeMat = MakeGenerated(shader, "ArenaFx smoke", new Color(0.80f, 0.80f, 0.78f, 0.45f), false);
            if (fireMat == null)
                fireMat = MakeGenerated(shader, "ArenaFx fire", new Color(1f, 0.72f, 0.28f, 0.85f), true);
            if (sparkMat == null)
                sparkMat = MakeGenerated(shader, "ArenaFx spark", new Color(1f, 0.62f, 0.20f, 0.95f), true);
            // debris is a solid little chunk, not a soft sprite
            if (debrisMat == null)
            {
                debrisMat = new Material(shader)
                {
                    name = "ArenaFx debris"
                };
                if (debrisMat.HasProperty("_Color"))
                    debrisMat.SetColor("_Color", new Color(0.18f, 0.16f, 0.13f, 1f));
                if (debrisMat.HasProperty("_BaseColor"))
                    debrisMat.SetColor("_BaseColor", new Color(0.18f, 0.16f, 0.13f, 1f));
                if (debrisMat.HasProperty("_Metallic"))
                    debrisMat.SetFloat("_Metallic", 0.4f);
                if (debrisMat.HasProperty("_Glossiness"))
                    debrisMat.SetFloat("_Glossiness", 0.2f);
            }
        }

        static void Strip(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null)
                Object.Destroy(c);
        }

        static GameObject Quad(string name, Vector3 pos, float size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Strip(go);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return go;
        }

        static GameObject Sphere(string name, Vector3 pos, float size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Strip(go);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return go;
        }

        /// <summary>Spawns the full launch - flight - detonation sequence.</summary>
        public static void Intercept(Vector3 from, Vector3 target, Vector3 tubeAxis, Color tint)
        {
            EnsureMaterials();
            var root = new GameObject("ArenaFx");
            var runner = root.AddComponent<ArenaFxRunner>();
            runner.Init(from, target, tubeAxis);
        }

        internal class ArenaFxRunner : MonoBehaviour
        {
            Vector3 from;
            Vector3 target;
            Vector3 axis;
            float t;
            const float flight = 0.05f;
            const float blast = 0.45f;
            const float total = flight + blast;
            readonly List<GameObject> darts = new List<GameObject>();
            readonly List<GameObject> puffs = new List<GameObject>();
            readonly List<GameObject> trail = new List<GameObject>();
            readonly List<GameObject> frags = new List<GameObject>();
            readonly List<Vector3> frag_dirs = new List<Vector3>();
            readonly List<Vector3> frag_spin = new List<Vector3>();
            readonly List<GameObject> cloud = new List<GameObject>();
            GameObject flash;
            GameObject muzzle;
            bool exploded;
            public void Init(Vector3 a, Vector3 b, Vector3 dir)
            {
                from = a;
                target = b;
                axis = dir.sqrMagnitude > 0.0001f ? dir.normalized : (b - a).normalized;
                // Detonation has to happen on the frame the round is stopped, otherwise the
                // shell visibly lands on the tank while our effect is still playing. So the
                // blast is placed exactly on the round and the launch is only a very short
                // tracer flash from the cell.
                blast_at = b;
                burst_dir = (b - a).sqrMagnitude > 0.01f ? (b - a).normalized : axis;
                muzzle = ArenaFx.Quad("muzzle", a + axis * 0.05f, 0.5f, ArenaFx.fireMat);
                for (int i = 0; i < 7; i++)
                    puffs.Add(ArenaFx.Quad("puff", a, 0.35f, ArenaFx.smokeMat));
                for (int i = 0; i < 10; i++)
                    trail.Add(ArenaFx.Quad("trail", a, 0.30f, ArenaFx.smokeMat));
                darts.Add(ArenaFx.Sphere("dart", a + axis * 0.1f, 0.30f, ArenaFx.fireMat));
            }

            Vector3 blast_at;
            Vector3 burst_dir;
            /// <summary>Straight line along the tube groove.</summary>
            Vector3 Path(float k)
            {
                return Vector3.Lerp(from, blast_at, Mathf.Clamp01(k));
            }

            public void Simulate(float time)
            {
                t = time;
                Step();
            }

            void Update()
            {
                t += Time.deltaTime;
                Step();
                if (t > total + 0.15f)
                    Destroy(gameObject);
            }

            void Billboard(Transform tr)
            {
                var cam = Camera.main;
                if (cam == null)
                    return;
                tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position);
            }

            void Fade(GameObject go, float alpha)
            {
                var r = go.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null)
                    return;
                if (!r.sharedMaterial.HasProperty("_Color"))
                    return;
                Color c = r.sharedMaterial.color;
                c.a = alpha;
                r.material.color = c;
            }

            void Step()
            {
                float f = Mathf.Clamp01(t / flight);
                Vector3 head = Path(f);
                foreach (var d in darts)
                {
                    if (d == null)
                        continue;
                    d.transform.position = head;
                    d.transform.localScale = Vector3.one * Mathf.Lerp(0.34f, 0.18f, f);
                    Billboard(d.transform);
                }

                // muzzle flash: bright puff that dies within 0.12 s
                if (muzzle != null)
                {
                    float k = Mathf.Clamp01(t / 0.12f);
                    muzzle.transform.position = from + axis * (0.05f + 0.25f * k);
                    muzzle.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.4f, k);
                    Billboard(muzzle.transform);
                    Fade(muzzle, Mathf.Lerp(1f, 0f, k));
                    if (k >= 1f)
                        muzzle.SetActive(false);
                }

                // tracer trail behind the dart
                for (int i = 0; i < trail.Count; i++)
                {
                    var q = trail[i];
                    if (q == null)
                        continue;
                    float lag = 0.018f * (i + 1);
                    float kf = Mathf.Clamp01((t - lag) / flight);
                    if (kf <= 0f)
                    {
                        q.SetActive(false);
                        continue;
                    }

                    q.SetActive(true);
                    Vector3 pos = Path(kf);
                    q.transform.position = pos;
                    float alpha = 0.85f * (1f - (float)i / trail.Count) * Mathf.Clamp01(1f - kf / 1.6f);
                    q.transform.localScale = Vector3.one * Mathf.Lerp(0.34f, 0.16f, kf);
                    Billboard(q.transform);
                    Fade(q, alpha * (t >= flight ? Mathf.Clamp01(1f - (t - flight) / 0.4f) : 1f));
                    if (t >= flight + 0.4f)
                        q.SetActive(false);
                }

                for (int i = 0; i < puffs.Count; i++)
                {
                    var p = puffs[i];
                    if (p == null)
                        continue;
                    float delay = i * 0.03f;
                    float k = Mathf.Clamp01((t - delay) / 0.55f);
                    Vector3 drift = Random.insideUnitSphere * 0.10f;
                    p.transform.position = Vector3.Lerp(from, from + axis * 0.5f, k) + drift;
                    p.transform.localScale = Vector3.one * Mathf.Lerp(0.30f, 1.35f, k);
                    Billboard(p.transform);
                    Fade(p, Mathf.Lerp(0.75f, 0f, k));
                    if (k >= 1f)
                        p.SetActive(false);
                }

                if (!exploded && t >= flight)
                {
                    exploded = true;
                    Explode(blast_at);
                }

                if (flash != null)
                {
                    float k = Mathf.Clamp01((t - flight) / blast);
                    flash.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 3.2f, k);
                    Billboard(flash.transform);
                    Fade(flash, Mathf.Lerp(0.9f, 0f, k));
                    if (k >= 1f)
                        flash.SetActive(false);
                }

                for (int i = 0; i < cloud.Count; i++)
                {
                    var q = cloud[i];
                    if (q == null)
                        continue;
                    float k = Mathf.Clamp01((t - flight) / blast);
                    q.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 3.0f, k);
                    Billboard(q.transform);
                    Fade(q, Mathf.Lerp(0.85f, 0f, k));
                    if (k >= 1f)
                        q.SetActive(false);
                }

                for (int i = 0; i < frags.Count && i < frag_dirs.Count; i++)
                {
                    var fr = frags[i];
                    if (fr == null)
                        continue;
                    float age = Mathf.Max(0f, t - flight);
                    fr.transform.position = target + frag_dirs[i] * (26f * age);
                    if (i < frag_spin.Count)
                        fr.transform.Rotate(frag_spin[i] * (Time.deltaTime * 60f), Space.Self);
                }
            }

            void Explode(Vector3 point)
            {
                // Arena-M kills with a fragmentation cloud: a short orange core inside a
                // much larger pale smoke ball, plus dark shrapnel sprayed at the threat
                flash = ArenaFx.Quad("blast", point, 0.6f, ArenaFx.fireMat);
                cloud.Clear();
                for (int i = 0; i < 5; i++)
                {
                    var q = ArenaFx.Quad("cloud", point + Random.insideUnitSphere * 0.25f, 0.8f, ArenaFx.smokeMat);
                    cloud.Add(q);
                }

                Vector3 back = burst_dir;
                for (int i = 0; i < 36; i++)
                {
                    Vector3 dir = (back + Random.insideUnitSphere * 0.30f).normalized;
                    var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    f.name = "frag";
                    Strip(f);
                    f.transform.position = point;
                    f.transform.rotation = Quaternion.LookRotation(dir);
                    f.transform.localScale = new Vector3(0.045f, 0.045f, 0.10f);
                    var r = f.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.sharedMaterial = ArenaFx.debrisMat;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }

                    Destroy(f, 0.5f);
                    frags.Add(f);
                    frag_dirs.Add(dir);
                    frag_spin.Add(Random.insideUnitSphere * 8f);
                }
            }
        }
    }
}

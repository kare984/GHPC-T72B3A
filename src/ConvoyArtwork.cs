using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    // Independent convex lens with three shallow concentric flutes. Local +Z points out.
    internal static class ConvoyArtwork
    {
        static Mesh glass;
        static readonly Material[] materials = new Material[8];
        static readonly Color[] colors =
        {
            new Color(.87f, .035f, .012f),
            new Color(.07f, .85f, .24f),
            new Color(1f, .51f, .035f),
            new Color(.77f, .048f, .016f)
        };
        // The lamp beside the louvres is a 12-sided cup, with a raised
        // six-sided shoulder inside. Match both rings of bone_turret.
        static Mesh turretLens;
        internal static Mesh TurretLens()
        {
            if (turretLens != null)
                return turretLens;
            var v = new Vector3[19];
            var uv = new Vector2[19];
            var faces = new List<int>(72);
            v[0] = new Vector3(0, 0, .00842f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                v[7 + i] = dir * .01975f + Vector3.forward * .00073f;
                if (i % 2 == 0)
                    v[1 + i / 2] = dir * .01283f + Vector3.forward * .00681f;
            }

            for (int i = 0; i < 6; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % 6, p = 7 + i * 2, q = p + 1, r = 7 + (i * 2 + 2) % 12;
                faces.AddRange(new[] { 0, a, b, a, p, q, a, q, b, b, q, r });
            }

            for (int i = 0; i < v.Length; i++)
                uv[i] = new Vector2(.5f + v[i].x / .0395f, .5f + v[i].y / .0395f);
            turretLens = new Mesh
            {
                name = "B3A domed GST",
                vertices = v,
                uv = uv,
                triangles = faces.ToArray()
            };
            turretLens.RecalculateNormals();
            return turretLens;
        }

        // Backlight behind the turret marker's own red glass. A dim edge
        // leaves the bezel visible and a small warm core picks out the bulb.
        static Texture2D RedDiffuser()
        {
            const int n = 128;
            var map = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "B3A GST red glass",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (2 * x + 1f) / n - 1f, v = (2 * y + 1f) / n - 1f;
                    float q = u * u + v * v, r = Mathf.Sqrt(q);
                    float groove = Mathf.SmoothStep(0, 1, (r - .5f) * 10);
                    float rim = 1f - Mathf.SmoothStep(0, 1, (r - .81f) * 5.5f);
                    float glass = (.65f + .29f * Mathf.Exp(-q * 2.8f) + .14f * groove * Mathf.Cos(52 * r)) * (.966f + .034f * Mathf.Cos(86 * u)) * (.22f + .78f * rim);
                    pixels[y * n + x] = new Color(.94f, .055f, .016f) * glass + new Color(.105f, .225f, .064f) * Mathf.Exp(-q * 12f);
                }

            map.SetPixels32(pixels);
            map.Apply(true, true);
            return map;
        }

        internal static Material Surface(int tint, bool on)
        {
            int index = 2 * tint + (on ? 1 : 0);
            var mat = materials[index];
            if (mat != null)
                return mat;
            var color = colors[tint];
            mat = new Material(Shader.Find("Standard"))
            {
                name = "B3A marker " + index
            };
            mat.color = Color.Lerp(new Color(.022f, .019f, .017f), color, on ? (tint == 3 ? .56f : .82f) : .18f);
            mat.SetFloat("_Glossiness", tint == 3 ? .51f : .67f);
            if (on)
            {
                mat.EnableKeyword("_EMISSION");
                if (tint == 3)
                {
                    mat.SetTexture("_EmissionMap", RedDiffuser());
                    mat.SetColor("_EmissionColor", new Color(.91f, 1f, 1f));
                }
                else
                    mat.SetColor("_EmissionColor", color * 1.55f);
            }

            return materials[index] = mat;
        }

        internal static Mesh Lens()
        {
            if (glass != null)
                return glass;
            const int sides = 48;
            var vertices = new List<Vector3>
            {
                new Vector3(0, 0, .038f)
            };
            var faces = new List<int>();
            float[] r =
            {
                .29f,
                .31f,
                .33f,
                .36f,
                .38f,
                .40f,
                .43f,
                .45f,
                .47f,
                .49f,
                .5f
            };
            float[] z =
            {
                .038f,
                .023f,
                .036f,
                .034f,
                .021f,
                .034f,
                .032f,
                .018f,
                .028f,
                .018f,
                0f
            };
            for (int ring = 0; ring < r.Length; ring++)
            {
                int start = vertices.Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * (2 * Mathf.PI / sides);
                    vertices.Add(new Vector3(r[ring] * Mathf.Cos(a), r[ring] * Mathf.Sin(a), z[ring]));
                    int x = start + j, y = start + (j + 1) % sides;
                    if (ring == 0)
                        faces.AddRange(new[] { 0, x, y });
                    else
                        faces.AddRange(new[] { x - sides, x, y, x - sides, y, y - sides });
                }
            }

            glass = new Mesh
            {
                name = "B3A fluted glass",
                vertices = vertices.ToArray(),
                triangles = faces.ToArray()
            };
            var uv = new Vector2[vertices.Count];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(vertices[i].x + .5f, vertices[i].y + .5f);
            glass.uv = uv;
            glass.RecalculateNormals();
            return glass;
        }
    }
}

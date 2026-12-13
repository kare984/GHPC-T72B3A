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
            new Color(1f, .85f, .59f)
        };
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
            mat.color = Color.Lerp(new Color(.022f, .019f, .017f), color, on ? .82f : tint == 3 ? .29f : .18f);
            mat.SetFloat("_Glossiness", tint == 3 ? .27f : .67f);
            if (on)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * (tint == 3 ? 3.8f : 1.55f));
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
            glass.RecalculateNormals();
            return glass;
        }

        // Each digit is drawn locally from bevelled bars. The camera sees the +Z face.
        static readonly int[] Segments =
        {
            63,
            6,
            91,
            79,
            102,
            109,
            125,
            7,
            127,
            111
        };
        internal static void WriteNumber(Mesh mesh, int[] digits)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                int mask = Segments[digits[i]];
                for (int j = 0; j < 7; j++)
                {
                    if ((mask & (1 << j)) == 0)
                        continue;
                    bool vertical = j != 0 && j != 3 && j != 6;
                    float x = (1 - i) * .029f + (j == 1 || j == 2 ? -.010f : j == 4 || j == 5 ? .010f : 0);
                    float y = j == 0 ? .020f : j == 3 ? -.020f : j == 6 ? 0 : j == 1 || j == 5 ? .010f : -.010f;
                    int k = v.Count;
                    void P(float u, float w) => v.Add(new Vector3(x + (vertical ? -w : u), y + (vertical ? u : w), 0));
                    P(-.0096f, 0);
                    P(-.0074f, -.0022f);
                    P(.0074f, -.0022f);
                    P(.0096f, 0);
                    P(.0074f, .0022f);
                    P(-.0074f, .0022f);
                    for (int n = 1; n <= 4; n++)
                        tri.AddRange(new[] { k, k + n, k + n + 1 });
                }
            }

            mesh.Clear();
            mesh.vertices = v.ToArray();
            mesh.triangles = tri.ToArray();
            mesh.RecalculateNormals();
        }
    }
}

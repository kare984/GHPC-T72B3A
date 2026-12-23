using UnityEngine;

namespace B3AMod
{
    // A recessed die-cut insert behind the protective bars. Its silhouette,
    // lettering and glass are generated once per change of tactical number.
    internal sealed class B3AStencil
    {
        const int W = 448, H = 320;
        readonly Texture2D paint, light;
        readonly Material dark, lit;
        internal readonly Mesh mesh;
        internal Material Surface(bool powered) => powered ? lit : dark;
        // Stencil centre lines in mm, with bridges across the enclosed counters.
        static readonly float[][] Glyphs =
        {
            new float[]
            {
                -1.6f,
                18,
                -5,
                17.5f,
                -8,
                15,
                -9.5f,
                11,
                -9.5f,
                -11,
                -8,
                -15,
                -5,
                -17.5f,
                -1.6f,
                -18,
                99,
                0,
                1.6f,
                -18,
                5,
                -17.5f,
                8,
                -15,
                9.5f,
                -11,
                9.5f,
                11,
                8,
                15,
                5,
                17.5f,
                1.6f,
                18
            },
            new float[]
            {
                -8,
                11,
                1.8f,
                18,
                1.8f,
                -18,
                99,
                0,
                -6,
                -18,
                9,
                -18
            },
            new float[]
            {
                -9,
                10,
                -8,
                14,
                -5,
                17,
                0,
                18,
                5,
                17,
                8,
                14,
                9,
                10,
                8,
                5,
                5,
                1,
                -8,
                -13,
                -9,
                -18,
                9,
                -18
            },
            new float[]
            {
                -9,
                18,
                8,
                18,
                8,
                15,
                -2,
                2,
                3,
                2,
                7,
                0,
                9,
                -4,
                9,
                -11,
                7,
                -15,
                4,
                -17.5f,
                0,
                -18,
                -5,
                -17,
                -8,
                -14,
                -9,
                -10
            },
            new float[]
            {
                6,
                -18,
                6,
                18,
                3,
                18,
                -10,
                -5,
                -10,
                -7,
                -.4f,
                -7,
                99,
                0,
                6,
                -7,
                11,
                -7
            },
            new float[]
            {
                8,
                18,
                -7,
                18,
                -8,
                1,
                -4,
                3,
                2,
                4,
                6,
                2,
                9,
                -2,
                9,
                -10,
                7,
                -15,
                3,
                -18,
                -3,
                -18,
                -7,
                -16,
                -9,
                -12
            },
            new float[]
            {
                8,
                13,
                5,
                17,
                0,
                18,
                -5,
                16,
                -8,
                12,
                -9,
                6,
                -9,
                -10,
                -7,
                -15,
                -3,
                -18,
                2,
                -18,
                7,
                -15,
                9,
                -10,
                9,
                -4,
                7,
                0,
                3,
                3,
                -2,
                3
            },
            new float[]
            {
                -9,
                12,
                -9,
                18,
                9,
                18,
                9,
                15,
                3,
                3,
                -1,
                -8,
                -3,
                -18
            },
            new float[]
            {
                -1.8f,
                18,
                -5,
                17,
                -8,
                14,
                -9,
                10,
                -8,
                5,
                -4,
                1,
                4,
                -1,
                8,
                -5,
                9,
                -10,
                8,
                -14,
                5,
                -17,
                1.8f,
                -18,
                99,
                0,
                -1.8f,
                -18,
                -5,
                -17,
                -8,
                -14,
                -9,
                -10,
                -8,
                -5,
                -4,
                -1,
                4,
                1,
                8,
                5,
                9,
                10,
                8,
                14,
                5,
                17,
                1.8f,
                18
            },
            new float[]
            {
                -8,
                -13,
                -5,
                -17,
                0,
                -18,
                5,
                -16,
                8,
                -12,
                9,
                -6,
                9,
                10,
                7,
                15,
                3,
                18,
                -2,
                18,
                -7,
                15,
                -9,
                10,
                -9,
                4,
                -7,
                0,
                -3,
                -3,
                2,
                -3
            }
        };
        internal B3AStencil()
        {
            mesh = new Mesh
            {
                name = "B3A recessed insert"
            };
            // The rear of the vehicle faces local +Z at this fixture.
            mesh.vertices = new[]
            {
                new Vector3(.056f, -.04f, 0),
                new Vector3(-.056f, -.04f, 0),
                new Vector3(-.056f, .04f, 0),
                new Vector3(.056f, .04f, 0)
            };
            mesh.uv = new[]
            {
                Vector2.zero,
                Vector2.right,
                Vector2.one,
                Vector2.up
            };
            mesh.triangles = new[]
            {
                0,
                2,
                1,
                0,
                3,
                2
            };
            mesh.RecalculateNormals();
            paint = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                name = "B3A blackened shutter",
                wrapMode = TextureWrapMode.Clamp
            };
            light = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                name = "B3A backlight",
                wrapMode = TextureWrapMode.Clamp
            };
            dark = new Material(Shader.Find("Standard"))
            {
                name = "B3A shutter",
                mainTexture = paint
            };
            dark.SetFloat("_Glossiness", .3f);
            lit = new Material(dark)
            {
                name = "B3A illuminated stencil"
            };
            lit.EnableKeyword("_EMISSION");
            lit.SetTexture("_EmissionMap", light);
            lit.SetColor("_EmissionColor", new Color(.9f, 1f, .9f));
        }

        static void Stroke(float[] coverage, float x, float y, float a, float b, bool start, bool end)
        {
            float dx = a - x, dy = b - y;
            float len = Mathf.Max(.00001f, dx * dx + dy * dy);
            int left = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(x, a) + 47) * 4));
            int right = Mathf.Min(W - 1, Mathf.CeilToInt((Mathf.Max(x, a) + 65) * 4));
            int bottom = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(y, b) + 31) * 4));
            int top = Mathf.Min(H - 1, Mathf.CeilToInt((Mathf.Max(y, b) + 49) * 4));
            for (int j = bottom; j <= top; j++)
                for (int i = left; i <= right; i++)
                {
                    float u = (i + .5f) * .25f - 56 - x, v = (j + .5f) * .25f - 40 - y;
                    float s = (u * dx + v * dy) / len;
                    if ((end && s > 1f) || (start && s < 0f))
                        continue;
                    s = Mathf.Clamp01(s);
                    u -= s * dx;
                    v -= s * dy;
                    int k = j * W + i;
                    coverage[k] = Mathf.Min(coverage[k], u * u + v * v);
                }
        }

        internal void Stamp(int[] digits)
        {
            var distance = new float[W * H];
            for (int i = 0; i < distance.Length; i++)
                distance[i] = 100;
            for (int k = 0; k < 3; k++)
            {
                var path = Glyphs[digits[k]];
                // The B3A guard leaves two 48 mm openings. A separate hundreds
                // stencil goes on the left, with the two suffix digits paired.
                float x = k == 0 ? -30.1f : k == 1 ? 18.6f : 40.1f;
                float w = k == 0 ? .95f : .73f, h = 1f;
                for (int j = 2; j < path.Length; j += 2)
                {
                    if (path[j] == 99 || path[j - 2] == 99)
                        continue;
                    Stroke(distance, x + w * path[j - 2], h * path[j - 1], x + w * path[j], h * path[j + 1], j == 2 || path[j - 4] == 99, j + 2 == path.Length || path[j + 2] == 99);
                }
            }

            var body = new Color32[W * H];
            var lamp = new Color32[W * H];
            uint rng = 723;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    rng = unchecked(rng * 1664525u + 1013904223u);
                    float grain = (rng >> 24) / 255f - .5f;
                    float d = Mathf.Sqrt(distance[i]) + grain * .12f;
                    float edge = x < W / 2 ? 2.42f : 2.1f;
                    float hole = Mathf.Clamp01((edge - d) * 2.5f);
                    float rim = Mathf.Clamp01(1 - Mathf.Abs(edge + .17f - d) * 2.1f);
                    float u = 2f * x / W - 1, v = 2f * y / H - 1;
                    float lightness = 1 - .34f * (u * u + v * v);
                    float diffuser = (.915f + .064f * Mathf.Sin(.43f * x) + grain * .055f) * lightness;
                    float patina = 1f + grain * .1f + .032f * Mathf.Sin(x * .147f + y * .066f);
                    float line = Mathf.Abs(v);
                    float frame = Mathf.SmoothStep(1, 0, Mathf.Clamp01((line - .71f) * 6));
                    float tint = (.65f + .35f * frame) * patina;
                    float radius = Mathf.Max(Mathf.Abs(Mathf.Abs(u) - .53f) * 2.43f, Mathf.Abs(v) * 1.055f);
                    float seal = Mathf.SmoothStep(0, 1, (radius - .8f) * 9);
                    float bevel = Mathf.Clamp01(1 - Mathf.Abs(radius - .882f) * 38);
                    tint = tint * (1 - .78f * seal) + bevel * .63f;
                    body[i] = Color.Lerp(new Color(.137f, .148f, .137f) * tint, new Color(.34f, .124f, .074f) * patina, hole) + new Color(.084f, .071f, .061f) * rim;
                    float halo = Mathf.Exp(-Mathf.Max(0, d - edge) * .52f);
                    lamp[i] = new Color(.13f, .033f, .017f) * lightness * frame * (1 - seal) + new Color(.21f, .067f, .027f) * halo * lightness + new Color(.74f, .39f, .142f) * hole * diffuser;
                }

            paint.SetPixels32(body);
            paint.Apply();
            light.SetPixels32(lamp);
            light.Apply();
        }

        internal void Release()
        {
            Object.Destroy(mesh);
            Object.Destroy(dark);
            Object.Destroy(lit);
            Object.Destroy(paint);
            Object.Destroy(light);
        }
    }
}

using UnityEngine;
using GHPC;

namespace B3AMod
{
    // Cosmetic bearing overlap, not an extra protection layer. The measured roof
    // opening and turret skirt leave a 25 mm vertical seam in the source model.
    internal sealed class TurretRingSleeve : MonoBehaviour
    {
        Renderer surface;
        internal static void Install(Transform hull, Vector3 localCentre, float tilt)
        {
            Material material = null;
            foreach (var mf in hull.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name == "HUL_@root")
                {
                    var r = mf.GetComponent<Renderer>();
                    if (r != null)
                        material = r.sharedMaterial;
                    break;
                }

            if (material == null)
            {
                ModLog.Info("[TURRETRING] hull material unavailable; sleeve skipped");
                return;
            }

            const int n = 192;
            var vertices = new Vector3[n * 4];
            var uv = new Vector2[n * 4];
            var triangles = new int[n * 24];
            for (int i = 0; i < n; i++)
            {
                float a = i * 2 * Mathf.PI / n;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                vertices[i * 4] = d * 1.041f + Vector3.up * (-.006f);
                vertices[i * 4 + 1] = d * 1.073f + Vector3.up * (-.006f);
                vertices[i * 4 + 2] = d * 1.041f + Vector3.up * .038f;
                vertices[i * 4 + 3] = d * 1.073f + Vector3.up * .038f;
                for (int j = 0; j < 4; j++)
                    uv[i * 4 + j] = new Vector2((float)i / n, j >= 2 ? 1 : 0);
                int b = i * 4, c = ((i + 1) % n) * 4, k = i * 24;
                int[] faces =
                {
                    b,
                    b + 2,
                    c + 2,
                    b,
                    c + 2,
                    c,
                    b + 1,
                    c + 3,
                    b + 3,
                    b + 1,
                    c + 1,
                    c + 3,
                    b + 2,
                    b + 3,
                    c + 3,
                    b + 2,
                    c + 3,
                    c + 2,
                    b,
                    c + 1,
                    b + 1,
                    b,
                    c,
                    c + 1
                };
                for (int j = 0; j < 24; j++)
                    triangles[k + j] = faces[j];
            }

            var mesh = new Mesh
            {
                name = "B3A bearing sleeve visual"
            };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("B3A bearing sleeve visual");
            go.transform.SetParent(hull, false);
            go.transform.localPosition = localCentre;
            go.transform.localRotation = Quaternion.AngleAxis(tilt, Vector3.right);
            go.transform.localScale = Vector3.one / Mathf.Abs(hull.lossyScale.x);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            go.AddComponent<TurretRingSleeve>().surface = renderer;
            ModLog.Info("[TURRETRING] visualSleeve=1 radiusM=1.041/1.073 heightM=-0.006/0.038 colliders=0");
        }

        void LateUpdate()
        {
            if (surface != null)
                surface.enabled = !AarController.ShowXray && !AarController.InAar;
        }
    }
}

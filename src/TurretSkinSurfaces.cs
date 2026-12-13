using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace B3AMod
{
    // The display meshes still contain internal detail and overlapping cuts.
    // These are only the shared, single-sided query surfaces for armor_skins.
    internal static class TurretSkinSurfaces
    {
        static readonly string[] Keys =
        {
            "turret_front",
            "turret_side_left",
            "turret_side_right",
            "turret_rear",
            "turret_top"
        };
        static readonly Dictionary<string, Mesh> Surfaces = new Dictionary<string, Mesh>();
        internal static Mesh Get(string key, Mesh display)
        {
            if (System.Array.IndexOf(Keys, key) < 0)
                return display;
            if (Surfaces.TryGetValue(key, out var hit) && hit != null)
                return hit;
            // Recreate cached meshes after Unity unloads an unused scene.
            using (var stream = typeof(TurretSkinSurfaces).Assembly.GetManifestResourceStream("B3A.TurretSkins"))
            using (var reader = new BinaryReader(stream))
            {
                foreach (string part in Keys)
                {
                    int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
                    if (Surfaces.TryGetValue(part, out hit) && hit != null)
                    {
                        stream.Seek(12 * vertices + 2 * indices, SeekOrigin.Current);
                        continue;
                    }

                    var points = new Vector3[vertices];
                    var faces = new int[indices];
                    for (int i = 0; i < vertices; i++)
                        points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    for (int i = 0; i < indices; i++)
                        faces[i] = reader.ReadUInt16();
                    Surfaces[part] = new Mesh
                    {
                        name = "B3A query " + part,
                        vertices = points,
                        triangles = faces
                    };
                }
            }

            return Surfaces[key];
        }
    }
}

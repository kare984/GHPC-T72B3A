using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace B3AMod
{
    // Store prefiltered alpha-independent mip chains as binary assets. Unity's texture build
    // path can rebuild mip levels; the binary path preserves the authored data.
    internal static class B3ASpecularMaps
    {
        static readonly Dictionary<string, Texture2D> maps = new Dictionary<string, Texture2D>();
        internal static void Load(AssetBundle bundle)
        {
            if (bundle == null)
                return;
            foreach (var asset in bundle.LoadAllAssets<TextAsset>())
            {
                const string suffix = "_filtered_gloss";
                if (!asset.name.EndsWith(suffix, StringComparison.Ordinal))
                    continue;
                string key = asset.name.Substring(0, asset.name.Length - suffix.Length);
                if (maps.TryGetValue(key, out var existing) && existing != null)
                    continue;
                var bytes = asset.bytes;
                if (bytes.Length < 16 || BitConverter.ToInt32(bytes, 0) != 0x53413342)
                    throw new InvalidDataException("Invalid filtered specular map " + key);
                int width = BitConverter.ToInt32(bytes, 4), height = BitConverter.ToInt32(bytes, 8), version = BitConverter.ToInt32(bytes, 12);
                if (width < 4 || height < 4 || width > 8192 || height > 8192 || (version != 1 && version != 2))
                    throw new InvalidDataException("Invalid specular dimensions " + key);
                int expected = 0;
                for (int w = width, h = height;; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
                {
                    expected += Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * 16;
                    if (w == 1 && h == 1)
                        break;
                }

                if (bytes.Length != expected + 16)
                    throw new InvalidDataException("Filtered specular data length " + key);
                var data = new byte[expected];
                Buffer.BlockCopy(bytes, 16, data, 0, expected);
                var texture = new Texture2D(width, height, version == 2 ? TextureFormat.DXT5 : TextureFormat.BC7, true, true)
                {
                    name = key + " prefiltered specular",
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 16,
                    ignoreMipmapLimit = true
                };
                texture.LoadRawTextureData(data);
                texture.Apply(false, true);
                maps[key] = texture;
            }
        }

        internal static Texture For(Material source)
        {
            string key = source.name.Replace(" (Instance)", "").Replace("(Clone)", "").Trim();
            return maps.TryGetValue(key, out var value) && value != null ? value : source.HasProperty("_DetailMask") ? source.GetTexture("_DetailMask") : null;
        }
    }
}

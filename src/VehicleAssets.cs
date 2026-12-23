using System;
using System.IO;
using System.Linq;
using MelonLoader;
using MelonLoader.Utils;

namespace B3AMod
{
    // Only the vehicle assets belong to this assembly. All optional community
    // integrations live in the independent plugin.
    internal static class VehicleAssets
    {
        internal static bool VehicleEnabled { get; private set; }

        internal static void Check()
        {
            string folder = Path.Combine(MelonEnvironment.ModsDirectory, "T72B3A");
            var required = new[]
            {
                "t72b3a_parts",
                "b3a_textures",
                "b3a_external_armor"
            };
            var missing = required.Where(name => !File.Exists(Path.Combine(folder, name))).ToArray();
            VehicleEnabled = missing.Length == 0;
            if (!VehicleEnabled)
                MelonLogger.Warning("[B3A] 未启用载具，请检查完整资源包 / missing files " + string.Join(", ", missing));
        }
    }
}

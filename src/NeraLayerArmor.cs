using GHPC;
using GHPC.Vehicle;
using GHPC.Equipment;
using UnityEngine;
using System.Reflection;
using System.IO;
using System.Globalization;

namespace B3AMod
{
    internal static class NeraLayerArmor
    {
        // Frontal +X rays through the source model at 40 authoring units/metre.
        // 224 rays intersected the NERA sheets, median solid path 290.514 mm.
        // Whole-pack GAME balance targets, not real-world measured protection.
        // The prior 180/260 budget left the complete median turret at 381/541.
        // Apply one density multiplier to real path length, never a full-pack
        // UniformArmor budget on each of the many thin sheets.
        const float ReferenceSolidPathMm = 290.514f;
        static float wholePackKe = 500f, wholePackCe = 700f;
        static ArmorCodexScriptable material;
        static readonly FieldInfo MaterialField = typeof(VariableArmor).GetField("_armorType", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static void Attach(GameObject piece, Vehicle vehicle)
        {
            if (material == null)
            {
                ReadTuning();
                material = ScriptableObject.CreateInstance<ArmorCodexScriptable>();
                material.name = "B3A_NERA_geometry_calibrated";
                material.ArmorType = new ArmorType
                {
                    Name = "NERA laminate (game calibration)",
                    ThicknessSource = ArmorType.RhaSource.Multipliers,
                    RhaeMultiplierKe = wholePackKe / ReferenceSolidPathMm,
                    RhaeMultiplierCe = wholePackCe / ReferenceSolidPathMm,
                    CanShatterLongRods = false,
                    CanRicochet = false,
                    NormalizesHits = false
                };
                ModLog.Info("[NERATUNING] wholePackKE=" + wholePackKe + " wholePackCE=" + wholePackCe + " referenceSolidPathMm=" + ReferenceSolidPathMm + " mode=physicalPathSingleMultiplier tuning=game_balance");
            }

            foreach (var old in piece.GetComponents<UniformArmor>())
                Object.DestroyImmediate(old);
            foreach (var old in piece.GetComponents<UniformArmorInfo>())
                Object.DestroyImmediate(old);
            var armor = piece.GetComponent<VariableArmor>();
            if (armor == null)
                armor = piece.AddComponent<VariableArmor>();
            MaterialField.SetValue(armor, material);
            armor.Unit = vehicle;
            armor.SetName("Turret NERA sheet " + piece.name.Substring(piece.name.LastIndexOf('_') + 1));
            ModLog.Trace("[NERA] " + piece.name + " native=VariableArmor KEratio=" + material.ArmorType.RhaeMultiplierKe.ToString("F4") + " CEratio=" + material.ArmorType.RhaeMultiplierCe.ToString("F4"));
        }

        static void ReadTuning()
        { /* Whole-pack 500/700 game calibration is fixed. */
        }
    }
}

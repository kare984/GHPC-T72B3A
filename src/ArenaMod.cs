using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Text;
using GHPC.State;
using GHPC.Utility;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

[assembly: MelonInfo(typeof(B3AMod.ArenaMod), "T-72B3A", "0.2.38", "KARE")]
[assembly: MelonGame("Radian Simulations LLC", "GHPC")]
// OnInitializeMelon registers the patches explicitly, including optional ones.
// Letting the loader also call PatchAll would run the same hooks twice.
[assembly: HarmonyDontPatchAll]
namespace B3AMod
{
    /// <summary>
    /// Standalone add-on that mounts an Arena-M APS on T-72 vehicles.
    /// Operates on the standalone T-72B3A unit and its mission replacements.
    /// </summary>
    public class ArenaMod : MelonMod
    {
        internal static FixedSettingsCategory cfg;
        internal static FixedSetting<bool> enabled;
        internal static FixedSetting<int> min_caliber;
        internal static FixedSetting<float> min_speed;
        internal static FixedSetting<float> max_speed;
        internal static FixedSetting<int> ammo;
        internal static FixedSetting<float> scale;
        internal static FixedSetting<float> off_x;
        internal static FixedSetting<float> off_y;
        internal static FixedSetting<float> off_z;
        internal static FixedSetting<float> rot_x;
        internal static FixedSetting<float> rot_y;
        internal static FixedSetting<float> rot_z;
        internal static FixedSetting<bool> strip_turret_ubh;
        internal static FixedSetting<bool> replace_turret;
        internal static FixedSetting<float> turret_scale;
        internal static FixedSetting<float> turret_off_x;
        internal static FixedSetting<float> turret_off_y;
        internal static FixedSetting<float> turret_off_z;
        internal static FixedSetting<float> turret_yaw;
        internal static FixedSetting<float> turret_pitch;
        internal static FixedSetting<bool> full_vehicle;
        internal static FixedSetting<float> turret_wx;
        internal static FixedSetting<float> turret_wy;
        internal static FixedSetting<float> turret_wz;
        internal static FixedSetting<float> turret_wex;
        internal static FixedSetting<float> turret_wey;
        internal static FixedSetting<float> turret_wez;
        internal static FixedSetting<float> ref_off_x;
        internal static FixedSetting<float> ref_off_y;
        internal static FixedSetting<float> ref_off_z;
        internal static FixedSetting<float> turret_roll;
        internal static FixedSetting<bool> turret_nudge;
        internal static FixedSetting<bool> bind_barrel;
        internal static FixedSetting<bool> turret_autoalign;
        internal static FixedSetting<float> turret_move_step;
        internal static FixedSetting<float> turret_rot_step;
        internal static FixedSetting<bool> hide_turret_stowage;
        internal static FixedSetting<float> group_offset;
        internal static FixedSetting<int> config_version;
        internal static FixedSetting<bool> use_vehicle_material;
        internal static FixedSetting<float> intercept_radius;
        internal static FixedSetting<float> smoke_rack;
        internal static FixedSetting<float> cone_horizontal;
        internal static FixedSetting<float> chance_1000;
        internal static FixedSetting<float> chance_slow;
        internal static FixedSetting<float> chance_top;
        internal static FixedSetting<float> detect_radius;
        internal static FixedSetting<bool> small_blast;
        internal static FixedSetting<float> blast_size;
        internal static FixedSetting<float> aps_metallic;
        internal static FixedSetting<int> aps_material_mode;
        internal static FixedSetting<float> aps_tint;
        internal static FixedSetting<float> aps_gloss;
        internal static FixedSetting<bool> interceptor_fx;
        internal static FixedSetting<bool> intercept_shake;
        internal static FixedSetting<float> miss_allow;
        internal static FixedSetting<float> shake_amp;
        internal static FixedSetting<bool> tubes_flipped;
        internal static FixedSetting<float> sector_front_sign;
        internal static FixedSetting<float> sector_right_sign;
        internal static FixedSetting<bool> mount_any_t72;
        internal static FixedSetting<string> replace_target;
        internal static FixedSetting<float> missile_x;
        internal static FixedSetting<float> missile_y;
        internal static FixedSetting<float> missile_z;
        internal static FixedSetting<float> missile_sx;
        internal static FixedSetting<float> missile_sy;
        internal static FixedSetting<float> missile_sz;
        internal static FixedSetting<float> missile_size;
        internal static FixedSetting<float> missile_rx;
        internal static FixedSetting<float> missile_ry;
        internal static FixedSetting<float> missile_rz;
        internal static FixedSetting<bool> missile_from_prefab;
        internal static FixedSetting<bool> snap_missiles;
        internal static FixedSetting<bool> show_missiles;
        internal static FixedSetting<float> bag_r;
        internal static FixedSetting<float> bag_g;
        internal static FixedSetting<float> bag_b;
        internal static GameObject arena_prefab;
        internal static GameObject turret_prefab;
        private static AssetBundle turret_bundle;
        private static AssetBundle bundle;
        private static HarmonyLib.Harmony harmony;
        private static float nextArmourSweep;
        private static bool vakillFirst;
        internal static FixedSetting<bool> SolidArmorEnabled;
        private static Transform FindSwapPart(GHPC.Vehicle.Vehicle vic, string kind)
        {
            if (vic == null)
                return null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("b3a") && n.Contains(kind))
                    return t;
            }

            return null;
        }

        /// <summary>
        /// Another mod occasionally writes a duplicated, mojibake key into the shared
        /// MelonPreferences.cfg. A single bad line makes MelonLoader drop the whole file, so
        /// every mod (including legacy) loses its settings and the T-72B3 conversion stops
        /// working. This rewrites a clean copy for the next launch.
        /// </summary>
        private static void RepairPreferencesFile()
        {
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(typeof(ArenaMod).Assembly.Location) ?? ".", "..", "UserData", "MelonPreferences.cfg");
                path = Path.GetFullPath(path);
                if (!File.Exists(path))
                    return;
                var lines = File.ReadAllLines(path);
                var seen = new System.Collections.Generic.HashSet<string>();
                var output = new System.Collections.Generic.List<string>();
                string section = "";
                int removed = 0;
                foreach (var line in lines)
                {
                    var sectionMatch = System.Text.RegularExpressions.Regex.Match(line, @"^\s*\[(.+)\]\s*$");
                    if (sectionMatch.Success)
                    {
                        section = sectionMatch.Groups[1].Value;
                        output.Add(line);
                        continue;
                    }

                    // drop lines that are clearly corrupted (replacement characters)
                    if (line.IndexOf('\uFFFD') >= 0)
                    {
                        removed++;
                        continue;
                    }

                    var keyMatch = System.Text.RegularExpressions.Regex.Match(line, @"^\s*(""([^""]+)""|[A-Za-z0-9_]+)\s*=");
                    if (keyMatch.Success)
                    {
                        string key = section + "|" + keyMatch.Groups[2].Value + keyMatch.Groups[1].Value;
                        if (!seen.Add(key))
                        {
                            removed++;
                            continue;
                        }
                    }

                    output.Add(line);
                }

                if (removed > 0)
                {
                    File.WriteAllLines(path, output);
                    MelonLogger.Warning("T-72B3A: repaired MelonPreferences.cfg, removed " + removed + " corrupted line(s); restart to get clean configs");
                }
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: preferences repair skipped: " + e.Message);
            }
        }

        public override void OnEarlyInitializeMelon()
        {
            VehicleAssets.Check();
        }

        public override void OnInitializeMelon()
        {
            if (!VehicleAssets.VehicleEnabled)
                return;
            B3APlayerPreferences.Initialize();
            ArmourRaycastLayerPatch.Install();
            cfg = new FixedSettingsCategory();
            enabled = cfg.CreateEntry<bool>("Arena-M APS", true);
            enabled.Comment = "Mounts the Arena-M active protection system on T-72M / T-72M1";
            enabled.Description = " ";
            min_caliber = cfg.CreateEntry<int>("Min Engagement Caliber", 70);
            min_speed = cfg.CreateEntry<float>("Min Engagement Velocity", 70f);
            max_speed = cfg.CreateEntry<float>("Max Engagement Velocity", 1800f);
            ammo = cfg.CreateEntry<int>("Interceptor Ammo", 12);
            scale = cfg.CreateEntry<float>("Model Scale", 1f);
            scale.Comment = "Kit is 3.2 m wide against a 2.3 m turret; 0.7 - 0.8 usually fits";
            off_x = cfg.CreateEntry<float>("Offset X", 0f);
            off_y = cfg.CreateEntry<float>("Offset Y", 0f);
            off_z = cfg.CreateEntry<float>("Offset Z", 0f);
            off_x.Comment = "Numpad 4/6 in game; Shift = 5x step";
            rot_x = cfg.CreateEntry<float>("Rotation X", 0f);
            rot_y = cfg.CreateEntry<float>("Rotation Y", 0f);
            rot_z = cfg.CreateEntry<float>("Rotation Z", 0f);
            rot_y.Comment = "Insert / Delete in game";
            replace_turret = cfg.CreateEntry<bool>("Replace T-72B3 turret with B3A model", false);
            replace_turret.Comment = "On: the finished T-72B3A turret (with its launcher boxes) replaces legacy turret skin";
            turret_scale = cfg.CreateEntry<float>("Turret scale", 1f);
            turret_off_x = cfg.CreateEntry<float>("Turret offset X", -0.0099f);
            turret_off_y = cfg.CreateEntry<float>("Turret offset Y", 0.0964f);
            turret_off_z = cfg.CreateEntry<float>("Turret offset Z", -0.0126f);
            ref_off_x = cfg.CreateEntry<float>("Reference offset X", -0.11f);
            ref_off_y = cfg.CreateEntry<float>("Reference offset Y", 1.92f);
            ref_off_z = cfg.CreateEntry<float>("Reference offset Z", -0.12f);
            ref_off_x.Comment = "Factory turret position taken from t_72b3_arena_m_0.obj, relative to the hull origin";
            turret_pitch = cfg.CreateEntry<float>("Turret pitch", 0f);
            full_vehicle = cfg.CreateEntry<bool>("T-72B3A full vehicle", false, "On: every legacy converted T-72 shows the finished T-72B3A model (hull + turret + Arena cells)");
            turret_wx = cfg.CreateEntry<float>("Turret world X", 0f);
            turret_wy = cfg.CreateEntry<float>("Turret world Y", 0f);
            turret_wz = cfg.CreateEntry<float>("Turret world Z", 0f);
            turret_wex = cfg.CreateEntry<float>("Turret world RX", 0f);
            turret_wey = cfg.CreateEntry<float>("Turret world RY", 0f);
            turret_wez = cfg.CreateEntry<float>("Turret world RZ", 0f);
            turret_roll = cfg.CreateEntry<float>("Turret roll", 0f);
            turret_autoalign = cfg.CreateEntry<bool>("Turret auto align", false);
            turret_autoalign.Comment = "Off: the model already carries its own position from the source asset";
            bind_barrel = cfg.CreateEntry<bool>("Bind barrel to gun bone", false);
            bind_barrel.Comment = "Off by default: re-parenting the tube to the gun bone can disturb the model scale";
            turret_nudge = cfg.CreateEntry<bool>("Turret placement keys", false); // 19:45 disabled by default: it shares numpad 2/4/6/8/9 with the skin nudge, so both moved at once
            turret_nudge.Comment = "Numpad 4/6 2/8 7/9 move, 1/3 yaw, PageUp/Down pitch, Home/End roll, 5 resets rotation";
            turret_move_step = cfg.CreateEntry<float>("Turret move step", 0.1f);
            turret_move_step.Comment = "Metres per key press; hold Alt for ten times that";
            turret_rot_step = cfg.CreateEntry<float>("Turret rotate step", 0.1f);
            turret_rot_step.Comment = "Degrees per key press; Ctrl = 0.01, Alt = 10";
            turret_yaw = cfg.CreateEntry<float>("Turret extra yaw", 0f);
            turret_yaw.Comment = "Extra rotation in degrees, use it if the new turret faces the wrong way";
            group_offset = cfg.CreateEntry<float>("Group bearing offset (deg)", 0f);
            group_offset.Comment = "Rotates the threat bearing used for group selection; try 180 if the wrong group fires";
            hide_turret_stowage = cfg.CreateEntry<bool>("Hide turret rear stowage", true);
            hide_turret_stowage.Comment = "Hides the rear turret stowage bin so the Arena frame does not clip into it";
            strip_turret_ubh = cfg.CreateEntry<bool>("Remove turret Relikt + slat", true);
            strip_turret_ubh.Comment = "Drops legacy's 'TURRET RELIKT' and 'TURRET SLAT' groups as soon as the " + "T-72B3M conversion is done, so the turret rear stays clear of the Arena launchers. " + "Turret Kontakt-5, the hull Relikt bags and the hull side slat are untouched.";
            config_version = cfg.CreateEntry<int>("Config Version", 7);
            if (config_version.Value < 5)
            {
                scale.Value = 0.96f;
                off_x.Value = 0f;
                off_y.Value = -0.22f;
                off_z.Value = -0.42f;
                rot_x.Value = 180f;
                rot_y.Value = -360f;
                rot_z.Value = -90f;
                MelonLogger.Msg("T-72B3A: config migrated to version 5 (placement frozen to the in-game tuned values)");
            }

            if (config_version.Value < 6)
            {
                strip_turret_ubh.Value = true;
                MelonLogger.Msg("T-72B3A: config migrated to version 6 (turret UBH removal)");
            }

            if (config_version.Value < 7)
            {
                // Frozen from the 2026-10-22 in-game session with the Relikt bags and
                // slat screens already gone, i.e. the first look at the bare turret.
                scale.Value = 0.96f;
                off_x.Value = 0f;
                off_y.Value = -0.22f;
                off_z.Value = -0.42f;
                rot_x.Value = 180f;
                rot_y.Value = -360f;
                rot_z.Value = -90f;
                MelonLogger.Msg("T-72B3A: config migrated to version 7 (final placement locked)");
            }

            if (config_version.Value < 8)
            {
                // Frozen from the 2026-10-23 in-game session: the player nudged the finished
                // APS-1 assembly into place by hand, so these values are final.
                scale.Value = 0.97f;
                off_x.Value = -0.22f;
                off_y.Value = 0.56f;
                off_z.Value = -0.43f;
                rot_x.Value = 360f;
                rot_y.Value = -360f;
                rot_z.Value = -90f;
                MelonLogger.Msg("T-72B3A: config migrated to version 8 (APS-1 placement locked)");
            }

            if (config_version.Value < 13)
            {
                // proven configuration: drop the turret half of legacy kit before it spawns, so
                // the turret rear stays clear while the hull kit is untouched
                if (strip_turret_ubh != null)
                    strip_turret_ubh.Value = true;
                MelonLogger.Msg("T-72B3A: config migrated to version 13 (turret rear removal active)");
            }

            if (config_version.Value < 16)
            {
                // rolled back to the pre-turret-swap state: the kit lives on the stock turret
                if (replace_turret != null)
                    replace_turret.Value = false;
                if (turret_nudge != null)
                    turret_nudge.Value = false;
                if (bind_barrel != null)
                    bind_barrel.Value = false;
                MelonLogger.Msg("T-72B3A: config migrated to version 16 (turret swap rolled back)");
            }

            if (config_version.Value < 9)
            {
                // the kit belongs on the Kontakt-5 conversion only, not on every T-72
                if (mount_any_t72 != null)
                    mount_any_t72.Value = false;
                MelonLogger.Msg("T-72B3A: config migrated to version 9 (mount restricted to the K-5 conversion)");
            }

            if (config_version.Value != 16)
            {
                config_version.Value = 16;
                MelonPreferences.Save();
            }

            use_vehicle_material = cfg.CreateEntry<bool>("Use vehicle material", true);
            use_vehicle_material.Comment = "Copies the turret material onto the kit so it matches the tank";
            intercept_radius = cfg.CreateEntry<float>("Intercept Radius", 4.5f);
            intercept_radius.Comment = "Radar trigger sphere around the tank; rounds are engaged at this standoff";
            smoke_rack = cfg.CreateEntry<float>("Smoke rack outward (m)", 0.12f);
            smoke_rack.Comment = "Slides the turret smoke launchers outboard so the tubes clear the APS frame";
            cone_horizontal = cfg.CreateEntry<float>("Interceptor cone (deg)", 45f);
            cone_horizontal.Comment = "Horizontal half-angle each interceptor can engage; elevation is unrestricted (+/-90 deg)";
            chance_1000 = cfg.CreateEntry<float>("Hit chance at 1000 m/s", 1.0f);
            chance_1000.Comment = "Interception probability at 1000 m/s; everything slower than that is always intercepted";
            chance_slow = cfg.CreateEntry<float>("Hit chance below 1000 m/s", 1.0f);
            chance_slow.Comment = "Probability for targets slower than 1000 m/s (1 = always)";
            chance_top = cfg.CreateEntry<float>("Hit chance at 1800 m/s", 0.35f);
            chance_top.Comment = "Probability at the fastest engageable speed; linear between 1000 and 1800 m/s, 1 = always";
            tubes_flipped = cfg.CreateEntry<bool>("Tube directions flipped", false);
            tubes_flipped.Comment = "On: the opposite tube is chosen (use when a front shot spends a rear tube)";
            sector_front_sign = cfg.CreateEntry<float>("Sector front sign", -1f);
            sector_front_sign.Comment = "Set to 1 if a front threat consumes a rear tube (or vice versa)";
            sector_right_sign = cfg.CreateEntry<float>("Sector right sign", 1f);
            sector_right_sign.Comment = "Set to -1 if left and right interceptors are swapped";
            miss_allow = cfg.CreateEntry<float>("Max miss distance (m)", 3f);
            miss_allow.Comment = "A round only counts as a threat if its path passes this close to the tank";
            intercept_shake = cfg.CreateEntry<bool>("Intercept camera shake", true);
            intercept_shake.Comment = "Small camera kick when an interceptor detonates";
            shake_amp = cfg.CreateEntry<float>("Intercept shake strength", 0.06f);
            shake_amp.Comment = "Camera offset in metres at full strength";
            interceptor_fx = cfg.CreateEntry<bool>("Interceptor explosion", true);
            interceptor_fx.Comment = "On: the interceptor plays its own warhead blast; Off: the shell detonates normally";
            aps_material_mode = cfg.CreateEntry<int>("APS material mode", 0);
            aps_material_mode.Comment = "0 = flat colour, 1 = duplicate the turret material (camo included)";
            aps_tint = cfg.CreateEntry<float>("APS tint", 1.0f);
            aps_tint.Comment = "Multiplier on the colour sampled from the vehicle, 1 = identical";
            aps_metallic = cfg.CreateEntry<float>("APS metallic", 0.55f);
            aps_metallic.Comment = "Metal response of the launcher, 0 = painted, 1 = bare steel";
            aps_gloss = cfg.CreateEntry<float>("APS glossiness", 0.5f);
            aps_gloss.Comment = "Highlight sharpness, the tank sits around 0.4 - 0.6";
            blast_size = cfg.CreateEntry<float>("Interceptor blast size", 2.2f);
            blast_size.Comment = "Radius scale of the interceptor warhead explosion in metres";
            small_blast = cfg.CreateEntry<bool>("Small HE blast instead of shell detonation", true);
            small_blast.Comment = "Uses the round blast effect instead of the full shell detonation, so the explosion is 125mm/105mm sized";
            detect_radius = cfg.CreateEntry<float>("Detection radius (m)", 7.5f);
            detect_radius.Comment = "Rounds entering this sphere around the tank are engaged by the matching sector";
            replace_target = cfg.CreateEntry<string>("Replace vehicle", "T72M1");
            replace_target.Comment = "Which vehicle the model replaces: T72M1 or T72M. Only this variant is swapped.";
            mount_any_t72 = cfg.CreateEntry<bool>("Mount on every T-72", false);
            mount_any_t72.Comment = "On: any T-72 variant (M, M1, B, B3, ...) gets the kit, no B3M conversion required. " + "Off: only the variants legacy converts";
            missile_x = cfg.CreateEntry<float>("Missile Origin X", 1.20f);
            missile_y = cfg.CreateEntry<float>("Missile Origin Y", 0.15f);
            missile_z = cfg.CreateEntry<float>("Missile Origin Z", -0.45f);
            missile_x.Comment = "Kit-local position of the first interceptor; Alt + numpad in game";
            missile_sx = cfg.CreateEntry<float>("Missile Step X", 0.0f);
            missile_sy = cfg.CreateEntry<float>("Missile Step Y", -0.12f);
            missile_sz = cfg.CreateEntry<float>("Missile Step Z", 0.0f);
            missile_sx.Comment = "Spacing between neighbouring cells; Alt + PageUp/PageDown";
            missile_size = cfg.CreateEntry<float>("Missile Size", 0.21f);
            missile_size.Comment = "Longest edge of the block in metres; Alt + numpad +/-";
            snap_missiles = cfg.CreateEntry<bool>("Snap missiles into recesses", false);
            snap_missiles.Comment = "At spawn, raycasts down onto the kit and drops each interceptor " + "into the 12 deepest recesses. Works in game world space, so it does not depend on the prefab's local axes";
            show_missiles = cfg.CreateEntry<bool>("Show interceptor models", true);
            show_missiles.Comment = "Off: the 12 block models stay hidden until their placement is finalised; " + "the interception logic and the 12 round ammo pool keep working";
            missile_from_prefab = cfg.CreateEntry<bool>("Missile placement from prefab", true);
            missile_from_prefab.Comment = "On: the 12 blocks keep the transform authored in Unity. " + "Off: they are rebuilt in game from the origin/step/rotation entries below, tunable with Alt + numpad";
            missile_rx = cfg.CreateEntry<float>("Missile Pitch", 0f);
            missile_ry = cfg.CreateEntry<float>("Missile Yaw", 0f);
            missile_rz = cfg.CreateEntry<float>("Missile Roll", 0f);
            missile_rx.Comment = "Degrees; Alt + numpad * and / for pitch, 1 and 3 for yaw, 0 and . for roll";
            bag_r = cfg.CreateEntry<float>("Hull bag colour R", 0.36f);
            bag_g = cfg.CreateEntry<float>("Hull bag colour G", 0.39f);
            bag_b = cfg.CreateEntry<float>("Hull bag colour B", 0.29f);
            bag_r.Comment = "Flat colour for the hull side Relikt bags / slat, which legacy ships without a material";
            harmony = new HarmonyLib.Harmony("T-72B3A");
            RoofStation.Install(harmony);
            B3ASummerNet.Register(harmony);
            B3ASpawnPolicy.Register(harmony);
            SosnaVegetation.Register(harmony);
            B3AVisualEffects.Register(harmony);
            B3AXrayDisplay.Register(harmony);
            B3AMissionMenu.Register(harmony);
            B3ACompassTicks.Register(harmony);
            harmony.CreateClassProcessor(typeof(B3AAinetFuze)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaSlewGeometry)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaRangefinder)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaManualRange)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaClosePoint)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaDirectionInput)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaHoldAimPoint)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaLockLead)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaPlayerTakeover)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaMissilePose)).Patch();
            harmony.CreateClassProcessor(typeof(B3AMissileSteering)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaLaunch)).Patch();
            harmony.CreateClassProcessor(typeof(B3ACookoffEffects)).Patch();
            harmony.CreateClassProcessor(typeof(B3ACookoffParticleActivate)).Patch();
            harmony.CreateClassProcessor(typeof(B3ACookoffParticleDeactivate)).Patch();
            harmony.CreateClassProcessor(typeof(B3AHullAmmoFire)).Patch();
            harmony.CreateClassProcessor(typeof(B3ACompartmentFireBurst)).Patch();
            harmony.CreateClassProcessor(typeof(B3ACompartmentSmoke)).Patch();
            harmony.CreateClassProcessor(typeof(B3ACompartmentFlame)).Patch();
            harmony.CreateClassProcessor(typeof(B3ALaserEvents.ActualPulse)).Patch();
            harmony.CreateClassProcessor(typeof(B3ALaserEvents.AiMeasurement)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaDefaultSight.Rescan)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaDefaultSight.Enter)).Patch();
            harmony.CreateClassProcessor(typeof(B3ASmokeDirection)).Patch();
            harmony.CreateClassProcessor(typeof(B3AMuzzleBeforeFire)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaCommanderInput)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaCommanderLase)).Patch();
            harmony.CreateClassProcessor(typeof(SosnaCommanderCamera)).Patch();
            // HitProbe.Register(harmony);
            EraRetire.Register(harmony);
            RoundHitProbe.Register(harmony);
            // DISABLED: RenamePatches.Register(harmony);      // rename before the label is drawn (no scan, no flash)
            InstallInterceptor();
            MelonLogger.Msg("T-72B3A mod initialised");
        }

        /// <summary>
        /// LiveRound has two penCheck overloads (with and without an ITarget). Patching
        /// by name alone is ambiguous, so every overload is hooked explicitly.
        /// </summary>
        private static void InstallInterceptor()
        {
            try
            {
                harmony.Patch(typeof(GHPC.Weapons.LiveRound).GetMethod("DoUpdate"), prefix: new HarmonyMethod(typeof(B3AArenaM).GetMethod("BeforeRound")));
                B3AArenaSettings.Refresh();
                var prefix = new HarmonyMethod(typeof(ArenaInterceptor).GetMethod("Prefix"));
                int patched = 0;
                foreach (var m in typeof(GHPC.Weapons.LiveRound).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name != "penCheck")
                        continue;
                    harmony.Patch(m, prefix: prefix);
                    patched++;
                }

                MelonLogger.Msg("T-72B3A: penCheck overloads hooked = " + patched);
                if (patched == 0)
                    MelonLogger.Warning("T-72B3A: no penCheck method found, APS will not fire");
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: interceptor hook failed: " + e);
            }
        }

        /// <summary>
        /// legacy ships the UBH kit without a base material, so the hull Relikt bags and the
        /// hull side slat render as flat white. Give them a matte pale green that matches
        /// the canvas bags on the real vehicle. Geometry and colliders stay untouched.
        /// </summary>
        internal static void RecolorHullUbh(Vehicle vic)
        {
            if (vic == null)
                return;
            if (bag_r == null)
                return;
            Shader shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Legacy Shaders/Diffuse");
            if (shader == null)
                return;
            var mat = new Material(shader);
            mat.name = "T72B3A hull UBH canvas";
            Color c = new Color(bag_r.Value, bag_g.Value, bag_b.Value);
            foreach (var prop in new[]
            {
                "_Color",
                "_BaseColor",
                "_TintColor"
            }

            )
                if (mat.HasProperty(prop))
                    mat.SetColor(prop, c);
            foreach (var tex in new[]
            {
                "_MainTex",
                "_BaseMap",
                "_BumpMap",
                "_MetallicGlossMap",
                "_GlossMap",
                "_SpecGlossMap",
                "_DetailMask",
                "_OcclusionMap",
                "_SpecularMap",
                "_CamoMap",
                "_EmissionMap"
            }

            )
                if (mat.HasProperty(tex))
                    mat.SetTexture(tex, null);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", 0f);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            int touched = 0;
            foreach (var tr in vic.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null)
                    continue;
                string n = Norm(tr.name);
                if (!(n.Contains("RELIKT") || n.Contains("SLAT")))
                    continue;
                foreach (var r in tr.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    r.sharedMaterial = mat;
                    touched++;
                }
            }

            if (touched > 0)
                MelonLogger.Msg("T-72B3A: hull UBH canvas recoloured, renderers=" + touched);
        }

        private static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            return s.ToUpperInvariant().Replace("  ", " ").Trim();
        }

        /// <summary>
        /// Removes the turret half of legacy's UBH package from one vehicle: the
        /// "TURRET RELIKT" bags and the "TURRET SLAT" screens. The parent
        /// "TURRET STUFF" node is kept alive because legacy reparents it directly and
        /// would throw on a missing child, and the turret Kontakt-5 group inside it
        /// stays as well. Everything is collected first, then destroyed, so no
        /// destroyed object is ever touched again.
        /// </summary>
        internal static int TryStripTurretUbh(Vehicle vic, string source, bool verbose, out bool sawStuff)
        {
            sawStuff = false;
            if (vic == null)
                return 0;
            Transform root = vic.transform;
            Transform[] all;
            try
            {
                all = root.GetComponentsInChildren<Transform>(true);
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: UBH scan failed: " + e.Message);
                return 0;
            }

            var stuff = new List<Transform>();
            var strays = new List<Transform>();
            foreach (var tr in all)
            {
                if (tr == null)
                    continue;
                string n = Norm(tr.name);
                bool isStuff = n.Contains("TURRET STUFF") || (n.Contains("TURRET") && n.Contains("STUFF"));
                if (isStuff)
                {
                    stuff.Add(tr);
                    continue;
                }

                if (n.Contains("RELIKT") || n.Contains("SLAT"))
                    strays.Add(tr);
            }

            var targets = new List<GameObject>();
            sawStuff = stuff.Count > 0;
            foreach (var st in stuff)
            {
                foreach (Transform child in st)
                {
                    if (child == null)
                        continue;
                    string n = Norm(child.name);
                    if (n.Contains("RELIKT") || n.Contains("SLAT"))
                        targets.Add(child.gameObject);
                }
            }

            foreach (var go in targets)
            {
                MelonLogger.Msg("T-72B3A: dropping '" + go.name + "' under '" + (go.transform.parent != null ? go.transform.parent.name : "?") + "' (" + source + ")");
                Object.Destroy(go);
            }

            if (verbose)
            {
                MelonLogger.Msg("T-72B3A: scan (" + source + ") transforms=" + all.Length + " turretStuffNodes=" + stuff.Count + " strays=" + strays.Count + " removed=" + targets.Count);
                foreach (var st in stuff)
                    MelonLogger.Msg("T-72B3A:   TURRET STUFF at " + PathOf(st, root) + " children=" + st.childCount + " raw='" + st.name + "'");
                int shown = 0;
                foreach (var s in strays)
                {
                    if (shown++ >= 12)
                        break;
                    MelonLogger.Msg("T-72B3A:   stray '" + s.name + "' at " + PathOf(s, root));
                }
            }

            if (targets.Count > 0)
                MelonLogger.Msg("T-72B3A: turret UBH removed: " + targets.Count + " group(s) (" + source + ")");
            return targets.Count;
        }

        private static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            int guard = 0;
            for (var c = t; c != null && guard < 12; c = c.parent, guard++)
            {
                parts.Insert(0, c.name);
                if (c == root)
                    break;
            }

            return string.Join("/", parts.ToArray());
        }

        internal static void DumpVehicle(Vehicle vic, string fileName)
        {
            if (vic == null)
                return;
            try
            {
                var lines = new List<string>();
                lines.Add("=== vehicle " + vic.UniqueName + " name='" + vic.gameObject.name + "' ===");
                foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    lines.Add((t.gameObject.activeSelf ? "+ " : "- ") + PathOf(t, vic.transform) + (t.childCount == 0 && t.GetComponent<Renderer>() != null ? "  [renderer]" : ""));
                }

                string path = Path.Combine(MelonEnvironment.ModsDirectory, fileName);
                File.WriteAllLines(path, lines.ToArray());
                MelonLogger.Msg("T-72B3A: dumped " + lines.Count + " entries to " + fileName);
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: dump failed " + e.Message);
            }
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (!VehicleAssets.VehicleEnabled)
                return;
            B3AVisualEffects.ResetWindow();
            B3ACookoffEffects.Reset();
            B3ANativeMaterial.SceneChanged();
            // static caches from the previous scene point at destroyed objects. The mission-restart crash happened
            // inside the vehicle conversion, right where those stale references get touched, so they are cleared
            // before anything else runs.
            FullVehicleSwap.ResetStatics();
            // independent of any vehicle being converted: the unit must be registered and the proving-ground spawner
            // started even when no T-72M1 is swapped
            UnitBootstrapInstaller.Run();
            B3ASpawnerInstaller.OnSceneLoaded(sceneName);
            GunBarrelFollow.ResetStatics();
            MuzzleBinder.ResetStatics();
            // FireProbe.ResetStatics();
            ModLog.Trace("[Scene] " + sceneName + " loaded, statics reset");
            StateController.RunOrDefer(GameState.PlayerReady, new GameStateEventHandler(MountAll), GameStatePriority.Medium);
        }

        private static IEnumerator MountAll(GameState _)
        {
            MelonLoader.MelonCoroutines.Start(RescanLoop()); // turret meshes appear after spawn
            bool fullSwap = full_vehicle != null && full_vehicle.Value;
            if ((enabled == null || !enabled.Value) && !fullSwap)
                yield break;
            MountPass();
            yield break;
        }

        private static Vehicle vehicleForRegister;
        private float next_scan;
        private float nextMeshRescan;
        private readonly float meshRescanStart = 0f;
        public override void OnUpdate()
        {
            if (!VehicleAssets.VehicleEnabled)
                return;
            SeasonFinish.Tick();
            B3AVisualEffects.UpdateWindow();
            B3ACookoffEffects.Pump();
            // DeltaProbe retired: BLENDER 098 located the 0.65 m frame difference analytically
            if (ModLog.Verbose)
                TurretPartNames.Tick(); // one-shot name dump for the turret/gun/hatch meshes
            if (ModLog.Verbose)
                ArmourSelfCheck.Tick(); // prints every armour holder bounds in hull space, once
            // GroupRegister and LateGroupRegister operate on each converted owner only.
            {
                var hv = vehicleForRegister != null ? vehicleForRegister : MeshPieceArmour.TrackedVehicle();
                HullSideArmour.Run(hv);
                RearBaseArmour.Run(hv);
                RoofFillArmour.Run(hv);
                GlacisArmour.Run(hv);
            } // TurretFillArmour disabled 16:30: its plate rendered as exploded shards around the turret

            var cntVic = vehicleForRegister != null ? vehicleForRegister : MeshPieceArmour.TrackedVehicle();
            if (ModLog.Verbose)
                ArmourCountCheck.Tick(cntVic != null ? cntVic.gameObject : null);
            if (ModLog.Verbose)
                DeployedBundleCheck.Tick(); // deployed vs built bundle hashes (RESEARCH 200)
            if (ModLog.Verbose)
                ArmourVisReport.Tick(); // five-condition report for every marked collider (RESEARCH 223)
            if (ModLog.Verbose)
                EraSlotCheck.Tick(MeshPieceArmour.TrackedVehicle());
            if (ModLog.Verbose)
                AxisProbe.Tick(MeshPieceArmour.TrackedVehicle());
            AutoFit.Tick(MeshPieceArmour.TrackedVehicle());
            if (ModLog.Verbose)
                TurretSkinProbe.Tick(MeshPieceArmour.TrackedVehicle()); // height check against the turret-local manifest   // BLENDER 271: settle the azimuth convention with a measurement   // ERA positions vs ERA_SLOTS.txt
            if (ModLog.Verbose)
                SkinYawSolve.Tick(); // solves the turret skin yaw from geometry, once per session
            if (ModLog.Verbose)
                TurretYawDiag.Tick(MeshPieceArmour.TrackedVehicle());
            if (ModLog.Verbose)
                SceneArmourScan.Tick(); // read-only armour dump, runs once per session
            // KEEPOFF sweep removed: walking every collider once a second was the frame-time spike the user reported.
            bool fullSwap = full_vehicle != null && full_vehicle.Value;
            if ((enabled == null || !enabled.Value) && !fullSwap)
                return;
            if (Time.time < next_scan)
                return;
            next_scan = Time.time + 5f;
            if (ModLog.Verbose)
                DiagDumpOnce();
            if (ModLog.Verbose)
                DetailWatch();
            MountPass();
        }

        /// <summary>legacy renames a swapped vehicle by overwriting the unit display strings at runtime (its
        /// proxy DLL carries "DisplayName"/"ShortName"). The scenario data keeps the original type, which is
        /// why the briefing still says T-72M1. We do the same: rewrite any string member that looks like a
        /// unit/vehicle name, and log exactly what was touched.</summary>
        /// <summary>Re-attaches the track driver when the vehicle hierarchy was replaced after the swap.</summary>
        internal static void EnsureTrackDriver(Vehicle vic)
        {
            if (vic == null)
                return;
            Transform hull = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name.ToLowerInvariant().Contains("b3a hull"))
                {
                    hull = t;
                    break;
                }

            if (hull == null)
                return;
            int have = 0;
            foreach (var d in hull.GetComponents<RingTrackDriver>())
                have++;
            if (have >= 2)
                return;
            foreach (var side in new[]
            {
                true,
                false
            }

            )
            {
                bool exists = false;
                foreach (var d in hull.GetComponents<RingTrackDriver>())
                    if (d.isLeft == side)
                        exists = true;
                if (exists)
                    continue;
                var nd = hull.gameObject.AddComponent<RingTrackDriver>();
                nd.vehicle = vic.transform;
                nd.isLeft = side;
                MelonLogger.Msg("[Ring] re-attached driver side=" + (side ? "L" : "R"));
            }
        }

        private static UnityEngine.GameObject renameHost;
        private static readonly System.Collections.Generic.HashSet<int> renameDone = new System.Collections.Generic.HashSet<int>();
        internal static void TryRenameVehicle(Vehicle vic)
        {
            if (vic == null)
                return;
            const string NEWNAME = "T-72B3A";
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            int changed = 0;
            var hits = new System.Text.StringBuilder();
            var seen = new System.Collections.Generic.HashSet<object>();
            int visits = 0;
            // The display name is not a direct string field of any component, so walk the object graph:
            // plain classes (list entries, definitions) are visited too, depth-limited with a cycle guard.
            void Walk(object obj, string path, int depth)
            {
                if (obj == null || depth > 5 || visits > 300000 || hits.Length > 600)
                    return;
                var ty = obj.GetType();
                if (ty.IsPrimitive || obj is string)
                    return;
                if (!seen.Add(obj))
                    return;
                visits++;
                System.Reflection.FieldInfo[] flds;
                try
                {
                    flds = ty.GetFields(flags);
                }
                catch
                {
                    return;
                }

                foreach (var fi in flds)
                {
                    object val = null;
                    try
                    {
                        val = fi.GetValue(obj);
                    }
                    catch
                    {
                        continue;
                    }

                    if (val == null)
                        continue;
                    if (val is string sv)
                    {
                        string lv = sv.ToLowerInvariant();
                        if (lv.IndexOf("t-72m1") < 0 && lv.IndexOf("kpz") < 0)
                            continue;
                        if (fi.IsInitOnly)
                        {
                            hits.Append(path).Append(".").Append(fi.Name).Append("=").Append(sv).Append(" (ro); ");
                            continue;
                        }

                        try
                        {
                            fi.SetValue(obj, NEWNAME);
                            changed++;
                            hits.Append(path).Append(".").Append(fi.Name).Append(" ok; ");
                        }
                        catch
                        {
                            hits.Append(path).Append(".").Append(fi.Name).Append(" (fail); ");
                        }

                        continue;
                    }

                    // Unity.Collections containers implement IEnumerable but throw NotImplementedException;
                    // enumerating game data can throw too, so skip unsafe types and guard the loop.
                    {
                        var vty = val.GetType();
                        string vns = vty.Namespace ?? "";
                        bool unsafeEnum = vns.StartsWith("Unity.Collections");
                        if (!unsafeEnum && val is System.Collections.IEnumerable en && !(val is UnityEngine.Object))
                        {
                            int i = 0;
                            try
                            {
                                foreach (var item in en)
                                {
                                    if (i++ > 200)
                                        break;
                                    Walk(item, path + "." + fi.Name + "[" + (i - 1) + "]", depth + 1);
                                }
                            }
                            catch (System.Exception)
                            {
                            }

                            continue;
                        }
                    }

                    if (val.GetType().IsPrimitive)
                        continue;
                    Walk(val, path + "." + fi.Name, depth + 1);
                }
            }

            var roots = Resources.FindObjectsOfTypeAll(typeof(UnityEngine.Object));
            int scanned = 0;
            foreach (var r in roots)
            {
                if (r == null)
                    continue;
                if (!(r is MonoBehaviour) && !(r is ScriptableObject))
                    continue;
                scanned++;
                if (scanned > 20000)
                    break;
                Walk(r, r.GetType().Name, 0);
            }

            MelonLogger.Msg("[Rename] patched=" + changed + " roots=" + scanned + " visits=" + visits + (hits.Length > 0 ? " | " + hits.ToString() : " | no KPz / T-72M1 string anywhere in the graph"));
        }

        private static bool mount_logged;
        private static bool mount_logged_once;
        private bool diag_done;
        /// <summary>Read-only snapshot of every T-72 in the scene: names, string fields, node tree, renderer state.
        /// Writes to Mods/B3A_debug.log so the swap problems can be diagnosed from real data instead of guesses.</summary>
        private void DiagDumpOnce()
        {
            if (diag_done || Time.timeSinceLevelLoad < 6f)
                return;
            diag_done = true;
            try
            {
                foreach (var vic in Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
                {
                    if (vic == null)
                        continue;
                    int on = 0, off = 0;
                    foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r != null)
                        {
                            if (r.enabled)
                                on++;
                            else
                                off++;
                        }
                    }

                    MelonLogger.Msg("[DIAG] vehicle unique='" + vic.UniqueName + "' go='" + vic.gameObject.name + "' renderers on=" + on + " off=" + off + " layers=" + Layers(vic));
                }
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("[DIAG] failed " + e.Message);
            }
        }

        private static string Layers(Vehicle v)
        {
            var d = new System.Collections.Generic.Dictionary<int, int>();
            foreach (var t in v.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                int l = t.gameObject.layer;
                d[l] = d.ContainsKey(l) ? d[l] + 1 : 1;
            }

            var sb = new System.Text.StringBuilder();
            foreach (var kv in d)
                sb.Append(kv.Key).Append(':').Append(kv.Value).Append(' ');
            return sb.ToString();
        }

        private static string PathOf2(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent)
                sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        /// <summary>Watches the two detail parts every few seconds AFTER creation, to find out who switches them
        /// off later in the frame loop (creation-time state is already known to be fine).</summary>
        private static void DetailWatch()
        {
            try
            {
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r == null)
                        continue;
                    string n = r.gameObject.name.ToLowerInvariant();
                    if (n != "ex_decor_12" && n != "roll_02")
                        continue;
                    string off = "";
                    for (var p = r.transform; p != null; p = p.parent)
                        if (!p.gameObject.activeSelf)
                            off += p.name + "<";
                    string refInfo = "";
                    foreach (var rr in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    {
                        if (rr == null)
                            continue;
                        string rn = rr.gameObject.name.ToLowerInvariant();
                        if (rn == "gun_barrel" || rn == "gun_barrel_02")
                        {
                            refInfo = rn + " boundsC=" + rr.bounds.center.ToString("0.00");
                            break;
                        }
                    }

                    MelonLogger.Msg("[WATCH] " + n + " boundsC=" + r.bounds.center.ToString("0.00") + " " + refInfo);
                    MelonLogger.Msg("[WATCH] " + n + " enabled=" + r.enabled + " activeInHierarchy=" + r.gameObject.activeInHierarchy + " layer=" + r.gameObject.layer + " visible=" + r.isVisible + " inactiveParents=" + (off.Length > 0 ? off : "none"));
                }
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("[WATCH] " + e.Message);
            }
        }

        private static void MountPass()
        {
            // Default: mount on the base tanks the B3M conversion is applied to, which is the
            // behaviour the kit was originally tuned against. The optional "every T-72" switch
            // widens this to any T-72 variant.
            bool any_t72 = mount_any_t72 != null && mount_any_t72.Value;
            if (!mount_logged)
            {
                mount_logged = true;
                MelonLogger.Msg("T-72B3A: mount pass starting, arena=" + (enabled != null && enabled.Value) + " fullVehicle=" + (full_vehicle != null && full_vehicle.Value));
            }

            var vics = Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None);
            foreach (var vic in vics)
            {
                if (vic == null)
                    continue;
                if (!B3ASpawnPolicy.SelectExisting(vic))
                    continue;
                if (!B3AConversionInstalled.NeedsPass(vic))
                    continue;
                if (full_vehicle != null && full_vehicle.Value)
                {
                    FullVehicleSwap.TrySwap(vic);
                    if (!FullVehicleSwap.IsDone(vic))
                        continue;
                    // display name: legacy rewrites the unit strings the same way; this is what makes the game call
                    // the vehicle T-72B3A instead of T-72M1
                    // rename must NOT depend on the swap finishing: the swap can throw late and IsDone stays false,
                    // which silently skipped the rename every run. Run it once per vehicle instead.
                    {
                        int id = vic.GetInstanceID();
                        if (renameDone.Add(id))
                        {
                            // DISABLED (own unit now carries the name): TryRenameVehicle(vic);
                            if (renameHost == null)
                            {
                                renameHost = new UnityEngine.GameObject("B3A_Rename");
                                UnityEngine.Object.DontDestroyOnLoad(renameHost);
                            // DISABLED: renameHost.AddComponent<RenameDisplay>();
                            }

                            UnitBootstrapInstaller.Run();
                            OpticProbe.Run(vic);
                        }

                        // only OUR unit entry is modified: vanilla T-72M1 vehicles (AI, other missions) stay untouched
                        if (!B3AUnitRegistry.IsOurs(vic))
                            continue;
                        // FloorRoofArmour disabled: replaced by the skin patches cut from the model surface
                        // FrontLowerArmour disabled: replaced by the skin patches cut from the model surface
                        SkinPatchArmour.Run(vic);
                        VanillaArmorKill.Run(vic);
                        // RingArmour retired (user 14:37): the hull roof skin replaces it
                        RoofDeckArmour.Run(vic); // hull roof deck, fixed to the hull, collision only
                        // The five turret skins exclusively own the shell. No second side bundle.
                        // HullSideBaseArmour removed (BLENDER 202 / RESEARCH 302): a second installer (HullSideArmour) mounts the
                        // same bundle, so both were adding the plates - total went 85 -> 87. That one carries the user's 80/100
                        // values, so it is the survivor; two installers for one piece is exactly the double-count we keep fixing.
                        // ArmourSweep retired: its 96 rays were a frame-time spike
                        MeshPieceArmour.Run(vic);
                        LateGroupRegister.Arm(vic); // RESEARCH 357: the game rebuilds the collider group after spawn - re-register
                        ArmourSelfCheck.Arm(vic);
                        TurretPartNames.SetVehicle(vic);
                        // ModelMeshArmour OFF by user request: it tinted the model's own meshes green/purple in X-ray. Waiting for BLENDER's skin meshes.
                        // diagnostic probes off (2026-11-08): SkinAlignProbe / NodeOffsetProbe / SkinLocalProbe / ModelRootProbe / WhiteRendererProbe
                        // SkinVisualOff disabled: the user needs to see the patches to verify their orientation
                        B3AInterior.Arm(vic); // protects native functional interior nodes from exterior-armour cleanup
                        B3AAmmoLoadout.Arm(vic);
                        B3APowerpack.Arm(vic);
                        B3AOptionalProtection.Arm(vic);
                        B3ASummerNet.Arm(vic);
                        B3ATextures.Arm(vic);
                        B3AArenaM.Arm(vic);
                        ArmorFullInstaller.Run(vic, true);
                        EraArmourInstaller.Run(vic, true);
                        B3AHullDecor.Arm(vic);
                        B3AConvoyLamps.Arm(vic);
                        B3ATurretUtilities.Arm(vic);
                        B3ANativeEffects.Arm(vic);
                        B3AFuelInterior.Arm(vic);
                        B3AExteriorArmor.Arm(vic);
                        SosnaFireControl.Arm(vic);
                        B3ALaserWarning.Arm(vic);
                        try
                        {
                            DamageManifest.Run(vic.transform);
                        }
                        catch (System.Exception e)
                        {
                            ModLog.Info("[DMG] failed: " + e.Message);
                        }

                        ArmorRetune.Run(vic);
                        // diagnostic scanners removed: they walked every collider on a timer and cost frames
                        // RegionArmourInstaller was disabled because its ARM_* boxes were mis-scaled (a front plate
                        // measured 2.23 m tall) and showed up as walls of colour in X-ray view. That scale bug was the
                        // 40-units-per-metre FBX being read as metres; BLENDER fixed the file (x2.5) and the rebuilt bundle
                        // now measures 5.54 / 2.30 / 4.09 m, so the installer is re-enabled for one measuring round.
                        // Watch: [REGLAYER] layers={8}, [REGBOX] x11, [MASK2] az=0/180, and whether X-ray shows walls again.
                        // RegionArmourInstaller stays DISABLED for now: BLENDER's 4th skin patch (skin_turret_rear) covers the
                        // az=180 gap without it, and enabling 11 boxes on top of skin patches would double-count. Re-enable
                        // only after the skin set is measured.
                        // RegionArmourInstaller.Run(vic, true);
                        DmInstaller.Run(vic, false);
                        if (ModLog.Verbose)
                            HullArmourList.Run(vic);
                        // per-piece shifting removed: T-90A route keeps the stock plates untouched
                        // TurretArmourReplace disabled (RESEARCH 050): swapping the stock turret collider meshes for the
                        // 200k-vertex bone_turret skeleton destroyed three real armour pieces once the mesh became readable.
                        // SelfBuiltArmour disabled: the four stock meshes chosen earlier were the wrong objects (RESEARCH 031)
                        ArmourNudge.Tick(vic);
                        ArmourHeightTrim.Run(vic);
                        // ModelArmourGhost stays off: the translucency must only apply while X-ray mode is active
                        // translucent composite/liner so multi-layer penetration is visible in the normal view (user request)
                        // DecorArmour disabled: adding armour to the decor boxes hid them (user: revert to their original state)
                        if (ModLog.Verbose)
                            ColliderGroupList.Run(vic);
                        ArmourUnderFollower.Run(vic);
                        GroupRegister.Run(vic.gameObject);
                        if (ModLog.Verbose)
                            MeshReadableCheck.Run(vic);
                        CompositeFit.Run(vic);
                        // 17:45 the user confirmed the hull composite position WITH this offset (16:08 run); the shipped bundle is
                        // byte-identical either way, so the offset - not the asset - is what was approved.
                        {
                            var hn = vic.GetComponent<HullCompositeNudge>();
                            if (hn == null)
                                vic.gameObject.AddComponent<HullCompositeNudge>();
                        }

                        if (ModLog.Verbose)
                            OversizeProbe.Run(vic);
                        if (ModLog.Verbose)
                            WideColliderProbe.Run(vic);
                        if (ModLog.Verbose)
                            StockColliderProbe.Run(vic);
                        if (ModLog.Verbose)
                            AlignProbe.Run(vic);
                        XraySizeProbe.Run(vic);
                        if (ModLog.Verbose)
                            ColliderDump.Run(vic.gameObject);
                        if (ModLog.Verbose)
                            LayerProbe.Run();
                        if (ModLog.Verbose)
                            BoundsProbe.Run(vic.gameObject);
                        if (ModLog.Verbose)
                            GroupStateProbe.Run(vic.gameObject);
                        // ArmourFollow.Run(vic);   // OFF: detaching to the scene root would DOUBLE-DRIVE the holder
                        // (LateFollow and ArmorFollower both write the transform). The fix is the kinematic Rigidbody on
                        // each holder (ArmorFullInstaller.MakeHolder). Detaching itself proved harmless to group
                        // registration (UNITY#040), so this switch is about the double driver, not about the group.
                        ArmourUnderFollower.Run(vic);
                        GroupRegister.Run(vic.gameObject);
                        if (ModLog.Verbose)
                            MeshReadableCheck.Run(vic);
                        CompositeFit.Run(vic);
                        if (ModLog.Verbose)
                            OversizeProbe.Run(vic);
                        if (ModLog.Verbose)
                            WideColliderProbe.Run(vic);
                        if (ModLog.Verbose)
                            StockColliderProbe.Run(vic);
                        if (ModLog.Verbose)
                            AlignProbe.Run(vic);
                        XraySizeProbe.Run(vic);
                        B3AConversionInstalled.Complete(vic);
                    // VanillaArmourFitInstaller.Run(vic, false);
                    }
                }

                if (vic.GetComponent<B3AArenaM>() != null || vic.GetComponent<ArenaSystem>() != null)
                    continue;
                // only the player vehicle receives our extra systems; AI T-72s stay untouched
                if (vic.GetComponentInChildren<PlayerControl>(true) == null)
                    continue;
                var turret = vic.transform.Find("---MESH---/HULL/TURRET");
                if (turret == null)
                {
                    foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                        if (t.name == "TURRET")
                        {
                            turret = t;
                            break;
                        }
                }

                if (turret == null)
                    continue;
                var sys = vic.gameObject.AddComponent<ArenaSystem>();
                sys.Init(vic, turret);
                MelonLogger.Msg("T-72B3A: mounted on " + vic.UniqueName + " (generic T-72 mount)");
            }
        }

        internal static GameObject GetPrefab()
        {
            if (arena_prefab != null)
                return arena_prefab;
            string path = Path.Combine(MelonEnvironment.ModsDirectory, "T72B3A", "t72b3a");
            if (!File.Exists(path))
            {
                MelonLogger.Warning("T-72B3A: bundle not found at " + path);
                return null;
            }

            bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
            {
                MelonLogger.Warning("T-72B3A: could not load bundle");
                return null;
            }

            arena_prefab = bundle.LoadAsset<GameObject>("T72B3A ARENA");
            if (arena_prefab == null)
                MelonLogger.Warning("T-72B3A: prefab 'T72B3A ARENA' missing from bundle");
            return arena_prefab;
        }

        /// <summary>
        /// The finished T-72B3A turret (launcher boxes + twelve interceptors). Loaded from its
        /// own bundle so the swap only happens when the player has the APS enabled.
        /// </summary>
        internal static GameObject GetTurretPrefab()
        {
            if (turret_prefab != null)
                return turret_prefab;
            string path = Path.Combine(MelonEnvironment.ModsDirectory, "T72B3A", "t72b3a_turret");
            if (!File.Exists(path))
            {
                MelonLogger.Warning("T-72B3A: turret bundle not found at " + path);
                return null;
            }

            turret_bundle = AssetBundle.LoadFromFile(path);
            if (turret_bundle == null)
            {
                MelonLogger.Warning("T-72B3A: could not load turret bundle");
                return null;
            }

            var names = turret_bundle.GetAllAssetNames();
            foreach (var n in names)
            {
                if (!n.EndsWith(".prefab"))
                    continue;
                turret_prefab = turret_bundle.LoadAsset<GameObject>(n);
                if (turret_prefab != null)
                {
                    MelonLogger.Msg("T-72B3A: turret prefab loaded from " + n);
                    break;
                }
            }

            if (turret_prefab == null)
                MelonLogger.Warning("T-72B3A: no prefab inside the turret bundle");
            return turret_prefab;
        }

        /// <summary>Waits for the turret swap and re-scans for new model meshes for the first half minute.</summary>
        private static IEnumerator RescanLoop()
        {
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSeconds(2f);
                foreach (var gv in Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None))
                {
                    if (gv == null)
                        continue;
                    if (gv.GetComponentInChildren<PlayerControl>(true) == null)
                        continue;
                    MeshPieceArmour.RescanTracked();
                }
            }
        }
    }
}

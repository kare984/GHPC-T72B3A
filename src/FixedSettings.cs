using System;
using System.Collections.Generic;
using System.Globalization;

namespace B3AMod
{
    internal sealed class FixedSetting<T>
    {
        internal T Value;
        internal string Comment, Description;
        internal FixedSetting(T value)
        {
            Value = value;
        }
    }

    // Frozen from the accepted installed setup. Never loads player geometry or armor tuning.
    internal sealed class FixedSettingsCategory
    {
        static readonly Dictionary<string, string> accepted = new Dictionary<string, string>
        {
            {
                "Arena-M APS",
                "true"
            },
            {
                "Min Engagement Caliber",
                "70"
            },
            {
                "Min Engagement Velocity",
                "70.0"
            },
            {
                "Max Engagement Velocity",
                "1800.0"
            },
            {
                "Interceptor Ammo",
                "12"
            },
            {
                "Model Scale",
                "0.970000028610229"
            },
            {
                "Vertical Offset (m)",
                "0.0"
            },
            {
                "Use vehicle material",
                "true"
            },
            {
                "Offset X",
                "-0.219999998807907"
            },
            {
                "Offset Y",
                "0.560000002384186"
            },
            {
                "Offset Z",
                "-0.430000007152557"
            },
            {
                "Rotation X",
                "360.0"
            },
            {
                "Rotation Y",
                "-360.0"
            },
            {
                "Rotation Z",
                "-90.0"
            },
            {
                "Hide turret UBH parts",
                "true"
            },
            {
                "Config Version",
                "16"
            },
            {
                "Turret UBH offset X",
                "0.0"
            },
            {
                "Turret UBH offset Y",
                "0.0"
            },
            {
                "Turret UBH offset Z",
                "0.0"
            },
            {
                "Hide turret Kontakt-5 tiles",
                "false"
            },
            {
                "Plain turret (no ERA)",
                "true"
            },
            {
                "Strip turret UBH before spawn",
                "true"
            },
            {
                "Remove turret Relikt + slat",
                "true"
            },
            {
                "Intercept Radius",
                "4.5"
            },
            {
                "Hull bag colour R",
                "0.360000014305115"
            },
            {
                "Hull bag colour G",
                "0.389999985694885"
            },
            {
                "Hull bag colour B",
                "0.28999999165535"
            },
            {
                "Missile Origin X",
                "0.190000921487808"
            },
            {
                "Missile Origin Y",
                "0.150000005960464"
            },
            {
                "Missile Origin Z",
                "-0.0300001334398985"
            },
            {
                "Missile Step X",
                "0.0"
            },
            {
                "Missile Step Y",
                "-0.119999997317791"
            },
            {
                "Missile Step Z",
                "0.0"
            },
            {
                "Missile Size",
                "0.209999993443489"
            },
            {
                "Missile Pitch",
                "0.0"
            },
            {
                "Missile Yaw",
                "-55.0"
            },
            {
                "Missile Roll",
                "20.0"
            },
            {
                "Missile placement from prefab",
                "true"
            },
            {
                "Snap missiles into recesses",
                "true"
            },
            {
                "Show interceptor models",
                "true"
            },
            {
                "Smoke rack outward (m)",
                "0.119999997317791"
            },
            {
                "Mount on every T-72",
                "false"
            },
            {
                "Interceptor cone (deg)",
                "45.0"
            },
            {
                "Hit chance at 1000 m/s",
                "1.0"
            },
            {
                "Hit chance below 1000 m/s",
                "1.0"
            },
            {
                "Hit chance at 1800 m/s",
                "1.0"
            },
            {
                "Max miss distance (m)",
                "3.0"
            },
            {
                "Detection radius (m)",
                "7.5"
            },
            {
                "Small HE blast instead of shell detonation",
                "true"
            },
            {
                "Interceptor blast size",
                "2.5"
            },
            {
                "Tube directions flipped",
                "false"
            },
            {
                "Sector front sign",
                "-1.0"
            },
            {
                "Sector right sign",
                "1.0"
            },
            {
                "Hide turret rear stowage",
                "true"
            },
            {
                "Group bearing offset (deg)",
                "0.0"
            },
            {
                "Intercept camera shake",
                "true"
            },
            {
                "Intercept shake strength",
                "0.0599999986588955"
            },
            {
                "Interceptor explosion",
                "true"
            },
            {
                "APS material mode",
                "3"
            },
            {
                "APS metallic",
                "0.550000011920929"
            },
            {
                "APS glossiness",
                "0.5"
            },
            {
                "APS tint",
                "1.0"
            },
            {
                "Replace T-72B3 turret with B3A model",
                "true"
            },
            {
                "Turret scale",
                "1.0"
            },
            {
                "Turret offset X",
                "-0.0100133400410414"
            },
            {
                "Turret offset Y",
                "0.0960401520133018"
            },
            {
                "Turret offset Z",
                "-0.0100068375468254"
            },
            {
                "Turret extra yaw",
                "269.839782714844"
            },
            {
                "Turret pitch",
                "0.0"
            },
            {
                "Turret roll",
                "0.0"
            },
            {
                "Turret auto align",
                "false"
            },
            {
                "Turret placement keys",
                "false"
            },
            {
                "Turret move step",
                "0.100000001490116"
            },
            {
                "Turret rotate step",
                "0.100000001490116"
            },
            {
                "Reference offset X",
                "-0.109999999403954"
            },
            {
                "Reference offset Y",
                "1.91999995708466"
            },
            {
                "Reference offset Z",
                "-0.119999997317791"
            },
            {
                "Bind barrel to gun bone",
                "false"
            },
            {
                "Turret world X",
                "0.0"
            },
            {
                "Turret world Y",
                "0.0"
            },
            {
                "Turret world Z",
                "0.0"
            },
            {
                "Turret world RX",
                "359.837524414063"
            },
            {
                "Turret world RY",
                "355.875823974609"
            },
            {
                "Turret world RZ",
                "359.380859375"
            },
            {
                "T-72B3A full vehicle",
                "true"
            },
            {
                "Replace vehicle",
                "T72M1"
            },
        };
        internal static IEnumerable<string> LegacyKeys => accepted.Keys;

        internal FixedSetting<T> CreateEntry<T>(string key, T fallback, string description = null)
        {
            string raw;
            T value = fallback;
            if (accepted.TryGetValue(key, out raw))
                value = (T)Convert.ChangeType(raw, typeof(T), CultureInfo.InvariantCulture);
            return new FixedSetting<T>(value);
        }
    }
}

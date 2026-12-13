using System;
using System.IO;
using UnityEngine;
using MelonLoader.Utils;

namespace B3AMod
{
    [Serializable]
    internal sealed class ArenaSpeedBand
    {
        public float minimum, maximum, chancePercent;
        public ArenaSpeedBand(float a, float b, float p)
        {
            minimum = a;
            maximum = b;
            chancePercent = p;
        }
    }

    [Serializable]
    internal sealed class ArenaMSettings
    {
        public string instructions = "mode只能选Range或Bands，互斥。速度m/s，概率0至100。horizontalHalfAngle为每发模型固定方位两侧半角；verticalCenterElevation±verticalHalfAngle为相对炮塔水平面的防护俯仰范围。detectionRadius是探测半径，interceptRadius是拦截半径，单位米；前者不得小于后者。Bands各档下限包含、上限不包含，最后一档包含上限。非法配置保留上次有效值。保存后约2秒生效。";
        [Newtonsoft.Json.JsonIgnore]
        public string coverageReference = "当前测试：每发水平±45度、垂直±45度，保留定向安装间隙；70–1800m/s。公开Arena资料仅说明忽略碎片和小口径目标，未给出可核实的统一尺寸阈值；35mm等效口径、50m探测/12m拦截均为游戏筛选/测试设定，不是Arena-M实测指标。https://ciar.org/ttk/mbt/armor.vif2.ru/Tanks/EQP/arena.html";
        public bool enabled = true, effects = true;
        public string mode = "Range";
        public float horizontalHalfAngle = 45, verticalHalfAngle = 45, verticalCenterElevation = 0;
        public float minimumSpeed = 70, maximumSpeed = 1800;
        public ArenaSpeedBand[] bands =
        {
            new ArenaSpeedBand(200, 1000, 100),
            new ArenaSpeedBand(1000, 1500, 75),
            new ArenaSpeedBand(1500, 2000, 50)
        };
        public float detectionRadius = 50, interceptRadius = 12, maximumMissDistance = 3, minimumCaliberMm = 35;
        [Newtonsoft.Json.JsonIgnore]
        public float launchLeadSeconds = .06f;
        internal static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        internal void Validate()
        {
            if (mode != "Range" && mode != "Bands")
                throw new InvalidDataException("mode must be Range or Bands");
            if (!Finite(horizontalHalfAngle) || horizontalHalfAngle <= 0 || horizontalHalfAngle > 180 || !Finite(verticalHalfAngle) || verticalHalfAngle <= 0 || verticalHalfAngle > 180)
                throw new InvalidDataException("Half angles must be >0 and <=180");
            if (!Finite(verticalCenterElevation) || verticalCenterElevation - verticalHalfAngle < -90 || verticalCenterElevation + verticalHalfAngle > 90)
                throw new InvalidDataException("Elevation bounds must remain inside -90..90 degrees");
            if (!Finite(detectionRadius) || detectionRadius < interceptRadius || detectionRadius > 200 || !Finite(interceptRadius) || interceptRadius < 3 || interceptRadius > 100 || !Finite(maximumMissDistance) || maximumMissDistance <= 0 || maximumMissDistance > interceptRadius || !Finite(minimumCaliberMm) || minimumCaliberMm < 0 || !Finite(launchLeadSeconds) || launchLeadSeconds < 0 || launchLeadSeconds > .25f)
                throw new InvalidDataException("Invalid detection/interception geometry/caliber/lead");
            // Only the selected speed scheme is validated and evaluated.
            if (mode == "Range")
            {
                if (!Finite(minimumSpeed) || !Finite(maximumSpeed) || minimumSpeed < 0 || maximumSpeed <= minimumSpeed)
                    throw new InvalidDataException("Invalid Range speed bounds");
            }
            else
            {
                if (bands == null || bands.Length != 3)
                    throw new InvalidDataException("Bands requires exactly three bands");
                for (int i = 0; i < 3; i++)
                {
                    var b = bands[i];
                    if (b == null || !Finite(b.minimum) || !Finite(b.maximum) || !Finite(b.chancePercent) || b.minimum < 0 || b.maximum <= b.minimum || b.chancePercent < 0 || b.chancePercent > 100 || (i > 0 && b.minimum < bands[i - 1].maximum))
                        throw new InvalidDataException("Invalid or overlapping speed band " + (i + 1));
                }
            }
        }

        internal float Chance(float speed)
        {
            if (!Finite(speed) || speed < 0)
                return 0;
            if (mode == "Range")
                return speed >= minimumSpeed && speed <= maximumSpeed ? 1 : 0;
            if (mode != "Bands")
                return 0;
            for (int i = 0; i < bands.Length; i++)
            {
                var b = bands[i];
                if (speed >= b.minimum && (speed < b.maximum || (i == bands.Length - 1 && speed == b.maximum)))
                    return b.chancePercent / 100f;
            }

            return 0;
        }
    }

    internal static class B3AArenaSettings
    {
        internal static ArenaMSettings Current = new ArenaMSettings();
        internal static string Serialize(ArenaMSettings config) => Newtonsoft.Json.JsonConvert.SerializeObject(config, Newtonsoft.Json.Formatting.Indented);
        internal static ArenaMSettings Parse(string text)
        {
            var config = Newtonsoft.Json.JsonConvert.DeserializeObject<ArenaMSettings>(text, new Newtonsoft.Json.JsonSerializerSettings { MissingMemberHandling = Newtonsoft.Json.MissingMemberHandling.Error });
            if (config == null)
                throw new InvalidDataException("Empty APS configuration");
            config.Validate();
            return config;
        }

        static string stamp;
        static float next;
        static string lastError;
        internal static void Refresh()
        {
            if (Time.unscaledTime < next)
                return;
            next = Time.unscaledTime + 2;
            try
            {
                var config = B3APlayerPreferences.Arena();
                var now = Serialize(config);
                if (now == stamp)
                    return;
                Current = config;
                stamp = now;
                lastError = null;
                ModLog.Info("[ARENA_M_CONFIG] mode=" + config.mode + " horizontalHalfAngle=" + config.horizontalHalfAngle + " elevationMin=" + (config.verticalCenterElevation - config.verticalHalfAngle) + " elevationMax=" + (config.verticalCenterElevation + config.verticalHalfAngle) + " legacySpeedAndChanceSettingsIgnored=1");
            }
            catch (Exception e)
            {
                if (e.Message != lastError)
                {
                    lastError = e.Message;
                    ModLog.Info("[ARENA_M_CONFIG] retained last valid settings: " + e.Message);
                }
            }
        }
    }
}

using GHPC.Vehicle;
using GHPC.Weapons;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Intercepts rounds that reach a vehicle carrying the Arena system.
    /// The preferred hit is the radar trigger volume, which sits outside the armour,
    /// so the round is stopped at standoff. A direct hit on the vehicle itself is still
    /// intercepted, which keeps the system working even if the game's raycast ignores
    /// triggers.
    /// </summary>
    internal static class ArenaInterceptor
    {
        public static bool Prefix(LiveRound __instance, object[] __args)
        {
            if (__instance == null)
                return true;
            if (ArenaMod.enabled == null || !ArenaMod.enabled.Value)
                return true;
            if (__instance.IsSpall)
                return true;
            // one round must never eat two interceptors: if the detection zone already
            // engaged it, this path stays out of the way
            if (ArenaSystem.IsHandled(__instance))
                return true;
            if (__args == null || __args.Length < 1)
                return true;
            var col = __args[0] as Collider;
            if (col == null)
                return true;
            ArenaSystem system = null;
            bool standoff = false;
            var vol = col.GetComponent<ArenaApsVolume>();
            if (vol != null && vol.system != null)
            {
                system = vol.system;
                standoff = true;
            }
            else
            {
                var vic = col.GetComponentInParent<Vehicle>();
                if (vic != null)
                    system = vic.GetComponent<ArenaSystem>();
            }

            if (system == null || !system.mounted)
                return true;
            float caliber;
            try
            {
                caliber = __instance.ShotInfo.TypeInfo.Caliber;
            }
            catch
            {
                caliber = 0f;
            }

            float speed = __instance.CurrentSpeed;
            if (debug_seen < 3)
            {
                debug_seen++;
                MelonLogger.Msg("T-72B3A: penCheck reached us, caliber=" + caliber + " speed=" + speed.ToString("0") + " args=" + __args.Length);
            }

            if (caliber != 0f && caliber < ArenaMod.min_caliber.Value)
            {
                MelonLogger.Msg("T-72B3A: skipped, caliber " + caliber + " below limit");
                return true;
            }

            if (speed < ArenaMod.min_speed.Value || speed > ArenaMod.max_speed.Value)
            {
                MelonLogger.Msg("T-72B3A: skipped, speed " + speed.ToString("0") + " outside engagement window");
                return true;
            }

            // penCheck(Collider, Vector3 surfaceNormal, Vector3 roundPath, Vector3 impactPoint)
            Vector3 point = __args.Length > 3 ? (Vector3)__args[3] : __instance.transform.position;
            Vector3 path = __args.Length > 2 ? (Vector3)__args[2] : Vector3.zero;
            // Only engage rounds still closing on the tank: something already flying
            // away from us must not eat a cell.
            Vector3 to_tank = system.transform.position - point;
            if (to_tank.sqrMagnitude > 0.0001f && path.sqrMagnitude > 0.0001f && Vector3.Dot(path.normalized, to_tank.normalized) < 0f)
                return true;
            if (!system.TryConsumeDirectional(point, speed))
            {
                MelonLogger.Msg("T-72B3A: intercept attempt rejected (bearing or speed roll)");
                return true;
            }

            system.OnIntercept(point);
            system.CleanUpDecals(point);
            ArenaSystem.MarkHandled(__instance);
            MelonLogger.Msg("T-72B3A: intercepted (" + caliber + "mm, " + speed.ToString("0") + " m/s" + (standoff ? ", standoff" : ", hull hit") + ")");
            AddStoryLine(__instance);
            try
            {
                ArenaSystem.BlastRound(__instance);
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: detonate failed: " + e.Message);
            }

            return false;
        }

        const string StoryText = "Arena-M interception";
        static bool story_probed;
        static int debug_seen;
        /// <summary>
        /// Runs once per live round per frame: if the round is inside the detection zone of
        /// any equipped T-72, that vehicle engages it. Much cheaper than scanning the scene.
        /// </summary>
        public static void ZoneUpdate(LiveRound __instance)
        {
            try
            {
                if (__instance == null || __instance.IsSpall)
                    return;
                if (ArenaMod.enabled == null || !ArenaMod.enabled.Value)
                    return;
                ArenaSystem.TryZoneIntercept(__instance);
            }
            catch
            {
            }
        }

        static System.Reflection.MethodInfo story_add;
        /// <summary>
        /// Records the interception in the shot story that the after-action report renders,
        /// so the hit list shows the Arena-M entry instead of nothing.
        /// </summary>
        static void AddStoryLine(LiveRound round)
        {
            try
            {
                var story = round.Story;
                if (story == null)
                    return;
                if (!story_probed)
                {
                    story_probed = true;
                    foreach (var m in story.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    {
                        if (m.Name != "TryAddStoryEvent" && m.Name != "AddStoryEvent")
                            continue;
                        var ps = m.GetParameters();
                        if (ps.Length != 1)
                            continue;
                        MelonLogger.Msg("T-72B3A: story event method " + m.Name + " takes " + ps[0].ParameterType.FullName);
                        if (ps[0].ParameterType == typeof(string))
                        {
                            story_add = m;
                            break;
                        }
                    }

                    if (story_add == null)
                        MelonLogger.Warning("T-72B3A: no string story event method; AAR entry skipped");
                }

                if (story_add != null)
                {
                    story_add.Invoke(story, new object[] { StoryText });
                    MelonLogger.Msg("T-72B3A: AAR story line added");
                }
            }
            catch (System.Exception e)
            {
                MelonLogger.Warning("T-72B3A: story line failed: " + e.Message);
            }
        }
    }
}

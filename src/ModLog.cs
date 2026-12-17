using System;
using System.IO;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Log gate: keeps the MelonLoader console readable.
    ///   Info  - important, one-off lines (swap result, bind results) -> console + file
    ///   Trace - diagnostics -> disabled unless verbose mode is on.
    /// Verbose mode is enabled by creating a file named "B3A_verbose.txt" next to the mod DLL.
    /// The file log lives at Mods/B3A_debug.log and is de-duplicated (identical consecutive lines
    /// are dropped). Normal play does not write the diagnostic file.
    /// </summary>
    public static class ModLog
    {
        public const bool DIAG_NOISE = false;
        private static bool _init;
        private static bool _verbose;
        private static string _path;
        private static string _last;
        private static readonly object _lock = new object ();
        private static readonly Dictionary<string, DateTime> recent = new Dictionary<string, DateTime>();
        private static void Init()
        {
            if (_init)
                return;
            _init = true;
            try
            {
                string dir = Path.GetDirectoryName(typeof(ModLog).Assembly.Location) ?? ".";
                _verbose = File.Exists(Path.Combine(dir, "B3A_verbose.txt"));
                _path = Path.Combine(dir, "B3A_debug.log");
                if (File.Exists(_path) && new FileInfo(_path).Length > 4 * 1024 * 1024)
                    File.Delete(_path);
            }
            catch
            {
                _verbose = false;
                _path = null;
            }
        }

        public static bool Verbose
        {
            get
            {
                Init();
                return _verbose;
            }
        }

        /// <summary>Important line: always visible.</summary>
        public static void Info(string msg)
        {
            Init();
            if (!_verbose && !IsImportant(msg))
                return;
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                if (!_verbose && recent.TryGetValue(msg, out var previous) && (now - previous).TotalSeconds < 60)
                    return;
                if (recent.Count >= 512)
                    recent.Clear();
                recent[msg] = now;
            }

            MelonLogger.Msg(msg);
            if (_verbose)
                Write(msg);
        }

        private static bool IsImportant(string msg)
        {
            // Failures remain visible; per-piece installation records are diagnostic.
            foreach (var word in new[]
            {
                "failed",
                "missing",
                "error",
                "exception",
                "unavailable",
                "stopped",
                "cannot",
                "invalid"
            }

            )
                if (msg.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return msg.StartsWith("[UNIT]", StringComparison.Ordinal) || msg.StartsWith("[B3A_VISUALS]", StringComparison.Ordinal) || msg.StartsWith("[B3A_MENU]", StringComparison.Ordinal) || msg.StartsWith("[SOSNA", StringComparison.Ordinal) || msg.StartsWith("[SOSNARETICLE]", StringComparison.Ordinal) || msg.StartsWith("[B3A_FIELD_KONTAKT]", StringComparison.Ordinal) || msg.StartsWith("[B3A_TEXTURES]", StringComparison.Ordinal) || msg.StartsWith("[B3A_ANTENNA] textured rig installed", StringComparison.Ordinal) || msg.StartsWith("[EXTERIOR_ARMOR]", StringComparison.Ordinal) || msg.StartsWith("[B3AINTERIOR] installed", StringComparison.Ordinal);
        }

        /// <summary>Diagnostic tags that are only interesting while debugging. They stay OUT of the log file
        /// unless B3A_verbose.txt exists, so a normal run produces a short, readable log.</summary>
        private static readonly string[] NoiseTags =
        {
            "[GP]",
            "[BP]",
            "[TF]",
            "[Canvas]",
            "[TrackMesh]",
            "[Shield]",
            "[LS]",
            "[TC]",
            "[RP]",
            "[MG]",
            "[IS]",
            "[IS2]",
            "[CT]",
            "[SB]",
            "[ER]",
            "[RB]",
            "[BO]",
            "[OT]",
            "[GN]",
            "[CS]",
            "[TG]",
            "[TG2]",
            "[WheelLocal]",
            "[WheelDyn]",
            "[WheelLocalRay]",
            "[WheelPathDump]",
            "[WheelCfgDump]",
            "[StockRenderDump]",
            "[ModelSet]",
            "[HullInvDump]",
            "[HULLROT]",
            "[SelfTest]",
            "[Ring]",
            "[Tracks]",
            "[TrackMesh]",
        };
        private static bool IsNoise(string msg)
        {
            for (int i = 0; i < NoiseTags.Length; i++)
                if (msg.StartsWith(NoiseTags[i], StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>Diagnostic: enabled only by B3A_verbose.txt.</summary>
        public static void Trace(string msg)
        {
            Init();
            if (!_verbose)
                return; // keep the log readable in normal play
            if (_verbose)
                MelonLogger.Msg(msg);
            Write(msg);
        }

        private static void Write(string msg)
        {
            Init();
            if (_path == null)
                return;
            lock (_lock)
            {
                if (msg == _last)
                    return; // drop the flood of identical per-frame lines
                _last = msg;
                try
                {
                    File.AppendAllText(_path, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + Environment.NewLine);
                }
                catch
                {
                }
            }
        }
    }
}

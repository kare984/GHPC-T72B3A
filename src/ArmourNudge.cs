using System;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Live nudge for the whole armour-internal set. Numpad 8/2 move it forward/back, 9/3 up/down,
    /// 5 toggles the step between 0.01 m and 0.001 m. Left/right and roll are deliberately not offered.
    /// Every change is logged as an absolute offset so the numbers can be copied back into the code later.</summary>
    internal static class ArmourNudge
    {
        static Vector3 _offset; // cumulative, applied on top of the installer's own placement
        static Vector3 _applied;
        static bool _coarse = true; // 0.01 m per press, or 0.001 m
        static Vehicle _vic;
        static object _keyboard;
        static PropertyInfo _currentItem;
        static bool _inputProbed;
        internal static void Tick(Vehicle vic)
        {
            if (vic == null)
                return;
            if (_vic != vic)
            {
                _vic = vic;
                _offset = Vector3.zero;
                _applied = Vector3.zero;
            }

            float step = _coarse ? 0.01f : 0.001f;
            Vector3 d = Vector3.zero;
            if (Pressed("Keypad8"))
                d.z += step;
            if (Pressed("Keypad2"))
                d.z -= step;
            if (Pressed("Keypad9"))
                d.y += step;
            if (Pressed("Keypad3"))
                d.y -= step;
            if (Pressed("Keypad5"))
            {
                _coarse = !_coarse;
                ModLog.Info("[NUDGE] step=" + (_coarse ? "0.010" : "0.001") + " m");
            }

            if (d != Vector3.zero)
            {
                _offset += d;
                Apply(_offset - _applied);
                _applied = _offset;
                ModLog.Info("[NUDGE] offset=" + Fmt(_offset) + " step=" + (_coarse ? "0.010" : "0.001"));
            }
        }

        static void Apply(Vector3 delta)
        {
            if (_vic == null || delta == Vector3.zero)
                return;
            foreach (var f in _vic.GetComponentsInChildren<ArmorFollower>(true))
            {
                if (f == null)
                    continue;
                f.localOffset = f.localOffset + delta;
            }

            foreach (var t in _vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (!(t.name.StartsWith("B3A_ARMOUR") || t.name.StartsWith("B3A_ARMOR")))
                    continue;
                if (t.GetComponent<ArmorFollower>() != null)
                    continue; // already moved through the follower
                t.localPosition = t.localPosition + delta;
            }
        }

        static bool _inputWarned;
        // Direct legacy Input: the reflection route through Unity.InputSystem silently failed, and the game does
        // accept the old API here. Any exception is logged once so a broken binding cannot go unnoticed again.
        static bool Pressed(string key)
        {
            try
            {
                return Input.GetKeyDown((KeyCode)Enum.Parse(typeof(KeyCode), key));
            }
            catch (Exception e)
            {
                if (!_inputWarned)
                {
                    _inputWarned = true;
                    ModLog.Info("[NUDGE] input unavailable: " + e.GetType().Name + " " + e.Message);
                }

                return false;
            }
        }

        static string Fmt(Vector3 v) => v.x.ToString("F3") + "/" + v.y.ToString("F3") + "/" + v.z.ToString("F3");
    }
}

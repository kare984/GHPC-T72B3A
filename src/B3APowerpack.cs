using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(600)]
    internal sealed class B3APowerpack : MonoBehaviour
    {
        B3AVehicleSettings settings;
        bool done;
        float born;
        internal static void Arm(Vehicle v)
        {
            if (v == null || v.GetComponent<B3APowerpack>() != null)
                return;
            var c = v.gameObject.AddComponent<B3APowerpack>();
            c.settings = B3AVehicleSettings.Read();
            c.born = Time.time;
        }

        void LateUpdate()
        {
            if (done || Time.time - born < 3)
                return;
            var chassis = GetComponentInChildren<NwhChassis>(true);
            if (chassis?.VehicleController == null)
                return;
            try
            {
                Apply(chassis, settings);
                done = true;
            }
            catch (Exception e)
            {
                done = true;
                ModLog.Info("[B3A_POWERPACK] failed: " + e);
            }
        }

        internal static void Apply(NwhChassis chassis, B3AVehicleSettings s)
        {
            s.Validate();
            var vc = chassis.VehicleController;
            var original = typeof(NwhChassis).GetField("_originalEnginePower", BindingFlags.Instance | BindingFlags.NonPublic);
            float old = (float)original.GetValue(chassis);
            float condition = old > 0 ? Mathf.Clamp01(vc.engine.maxPower / old) : 1;
            float power = s.Horsepower / 1.341f;
            original.SetValue(chassis, power);
            vc.engine.maxPower = power * condition;
            if (s.transmission != "Classic_4")
            {
                var tr = vc.transmission;
                float factor = 4.2f / s.ReverseTarget;
                tr.ReverseGears = tr.ReverseGears.Select(r => r * factor).ToList();
                tr.reverseThrottleLimit = 1;
                tr.shiftDuration = Mathf.Min(tr.shiftDuration, .25f);
            }

            ModLog.Info("[B3A_POWERPACK] engine=" + s.engine + " ratedHp=" + s.Horsepower + " nativeDamageFraction=" + condition + " transmission=" + s.transmission + " reverseTargetKmh=" + s.ReverseTarget + " forwardRatiosPreserved=1");
        }
    }
}

using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Weaponry;
using UnityEngine;

namespace B3AMod
{
    internal static class B3AAmmoCatalog
    {
        internal sealed class Spec
        {
            internal string Id, Family;
            internal float Velocity, Pen, Mass, Tnt;
            internal bool Tandem;
            internal Spec(string id, string family, float velocity, float pen, float mass, float tnt = 0, bool tandem = false)
            {
                Id = id;
                Family = family;
                Velocity = velocity;
                Pen = pen;
                Mass = mass;
                Tnt = tnt;
                Tandem = tandem;
            }
        }

        internal static readonly Spec[] Specs =
        {
            new Spec("3BM60", "APFSDS", 1660, 580, 5.12f),
            new Spec("3BM42", "APFSDS", 1700, 457, 4.85f),
            new Spec("3BM22", "APFSDS", 1760, 425, 4.83f),
            new Spec("3BK14M", "HEAT", 905, 450, 19, 5.2f),
            new Spec("3BK18M", "HEAT", 905, 550, 19, 5.2f),
            new Spec("3BK29M", "HEAT", 915, 650, 18.4f, 5.4f, true),
            new Spec("3OF26", "HE", 850, 35, 23, 5.48f),
            new Spec("3OF26_AINET", "HE", 850, 35, 23, 5.48f),
            new Spec("9M119M", "ATGM", 400, 750, 17.2f, 5.4f, true),
            new Spec("9M119M1", "ATGM", 400, 850, 17.2f, 5.83f, true)
        };
        static readonly Dictionary<string, AmmoType.AmmoClip> cache = new Dictionary<string, AmmoType.AmmoClip>();
        internal static string Normalize(string id)
        {
            return (id ?? "").Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");
        }

        internal static string Family(string id)
        {
            return Specs.FirstOrDefault(s => s.Id == id)?.Family;
        }

        internal static AmmoType Copy(AmmoType ammo)
        {
            return (AmmoType)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ammo, null);
        }

        internal static AmmoType.AmmoClip Get(string id, AmmoType[] templates)
        {
            id = Normalize(id);
            if (cache.TryGetValue(id, out var clip) && clip.MinimalPattern != null && clip.MinimalPattern.All(c => c != null && c.AmmoType != null && c.AmmoType.VisualModel != null))
                return clip;
            cache.Remove(id);
            var s = Specs.First(x => x.Id == id);
            AmmoType.AmmoCategory category = s.Family == "APFSDS" ? AmmoType.AmmoCategory.Penetrator : s.Family == "HE" ? AmmoType.AmmoCategory.Explosive : AmmoType.AmmoCategory.ShapedCharge;
            // The same native index is used by the particle and decal caches.
            // Prefer a registered visual source so this also works without a co-mod.
            var source = templates.Where(a => a != null && a.VisualModel != null && a.Caliber >= 120 && a.Caliber <= 130 && a.Category == category && a.Guidance == AmmoType.GuidanceType.Unguided).OrderByDescending(a => a.CachedIndex > 0).FirstOrDefault();
            if (source == null)
                throw new InvalidOperationException("Native125mm template unavailable for " + s.Family);
            var ammo = Copy(source);
            ammo.Name = id == "3OF26_AINET" ? "3OF26 Ainet 定时空爆" : id == "9M119M1" ? "9M119M1 Invar-M" : id == "9M119M" ? "9M119M Invar" : id;
            ammo.Caliber = 125;
            ammo.MuzzleVelocity = s.Velocity;
            ammo.Mass = s.Mass;
            ammo.RhaPenetration = s.Pen;
            ammo.TntEquivalentKg = s.Tnt;
            ammo.Tandem = s.Tandem;
            ammo.CachedIndex = source.CachedIndex;
            ammo.Guidance = AmmoType.GuidanceType.Unguided;
            ammo.Flight = AmmoType.FlightPattern.Direct;
            ammo.RangedFuseTime = 0;
            ammo.ShortName = s.Family == "APFSDS" ? AmmoType.AmmoShortName.Sabot : s.Family == "HEAT" ? AmmoType.AmmoShortName.Heat : s.Family == "HE" ? AmmoType.AmmoShortName.He : AmmoType.AmmoShortName.Missile;
            if (s.Family == "APFSDS")
            {
                float diameter = id == "3BM60" ? .024f : id == "3BM42" ? .03f : .036f;
                ammo.SectionalArea = Mathf.PI * diameter * diameter / 4;
                typeof(AmmoType).GetField("_radius", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ammo, 0f);
            }

            if (s.Family == "ATGM")
            {
                var missile = templates.FirstOrDefault(a => a != null && a.Guidance == AmmoType.GuidanceType.SACLOS && a.ShotVisual != null);
                if (missile != null)
                {
                    ammo.ShotVisual = missile.ShotVisual;
                    ammo.VisualType = missile.VisualType;
                }

                ammo.Guidance = AmmoType.GuidanceType.SACLOS;
                ammo.TurnSpeed = 1.2f;
                ammo.ArmingDistance = 75;
                ammo.MaximumRange = 5000;
                ammo.GuidanceLeadDistance = 300;
                ammo.GuidanceLockoutTime = .08f;
                ammo.NoLeadCompensation = true;
                ammo.Coeff = .05f;
            }

            var codex = ScriptableObject.CreateInstance<AmmoCodexScriptable>();
            codex.name = "B3A " + id;
            codex.AmmoType = ammo;
            clip = new AmmoType.AmmoClip
            {
                Name = ammo.Name,
                MinimalPattern = new[]
                {
                    codex
                },
                Capacity = 1
            };
            cache[id] = clip;
            return clip;
        }
    }
}

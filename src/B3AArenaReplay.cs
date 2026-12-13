using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Utility;
using GHPC.Vehicle;
using UnityEngine;
using NativeShotInfo = GHPC.Weapons.ShotInfo;

namespace B3AMod
{
    // Native frame/Story data is the source of truth, including after disk reload.
    // Combat Overhaul is optional: read its existing shot-camera phase, rather
    // than installing a second V key or guessing the flight duration.
    internal sealed class B3AArenaReplay : MonoBehaviour
    {
        const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags StaticFields = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly FieldInfo treeField = typeof(AarController).GetField("_activeShotInfoTree", InstanceFields);
        FieldInfo phaseField, clockField, aarPlayback;
        bool resolved, launched, burst;
        NativeShotInfo selected;
        NativeShotInfo.ShotSubHitInfo terminal;
        B3AArenaM.Slot slot;
        GameObject root, diagram;
        string previousPhase = "None";
        internal static void Ensure()
        {
            var aar = AarController.Instance;
            if (aar != null && aar.GetComponent<B3AArenaReplay>() == null)
                aar.gameObject.AddComponent<B3AArenaReplay>();
        }

        void Resolve()
        {
            if (resolved)
                return;
            resolved = true;
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "GHPCCombatOverhaul");
            var type = assembly?.GetType("B.Bv");
            var phase = type?.GetField("aIr", StaticFields);
            var clock = type?.GetField("aiF", StaticFields);
            var playing = type?.GetField("aIT", StaticFields);
            if (phase != null && phase.FieldType.IsEnum && Enum.GetNames(phase.FieldType).Contains("Strike") && clock?.FieldType == typeof(float) && playing?.FieldType == typeof(bool))
            {
                phaseField = phase;
                clockField = clock;
                aarPlayback = playing;
                ModLog.Info("[ARENA_M_REPLAY_FX] shot-camera phase bridge ready");
            }
            else
                ModLog.Info("[ARENA_M_REPLAY_FX] native static AAR active; optional shot-camera phase bridge unavailable");
        }

        internal static bool IsInterception(NativeShotInfo shot)
        {
            return shot?.Story != null && shot.Story.FinalStory.Contains("Arena-M interception");
        }

        internal static NativeShotInfo.ShotSubHitInfo Terminal(NativeShotInfo shot)
        {
            return shot?.AllShotFrames?.LastOrDefault(f => !f.IsJet && f.HitVehicle != null);
        }

        internal void Select(NativeShotInfo shot)
        {
            Clear();
            if (!AarController.InAar)
                return;
            selected = shot;
            terminal = IsInterception(shot) ? Terminal(shot) : null;
            if (terminal == null)
                return;
            root = new GameObject("Arena-M replay effects");
            root.transform.SetParent(transform, false);
            var owner = terminal.HitVehicle as Vehicle;
            var rig = owner != null ? owner.GetComponent<B3AArenaM>() : null;
            slot = rig?.Slots.FirstOrDefault(s => shot.Story.FinalStory.Split('\n').Any(l => l.Trim() == "Arena-M countermeasure: " + s.Anchor.Bone));
            diagram = new GameObject("Arena-M replay breakup diagram");
            diagram.transform.SetParent(root.transform, false);
            B3AArenaEffects.ReplayRoot = diagram.transform;
            try
            {
                var p = Point();
                var incoming = terminal.InstantVector.normalized;
                var side = Vector3.Cross(incoming, Vector3.up).normalized;
                if (side.sqrMagnitude < .1f)
                    side = Vector3.right;
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.39996f;
                    var d = (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) + incoming * .2f).normalized;
                    B3AArenaEffects.Streak("Arena-M replay casing trace", p + d * .15f, p + d * (.6f + (i % 3) * .35f), .018f, new Color(1, .55f, .15f), 0);
                }

                if (slot != null)
                {
                    var origin = slot.Launch.position;
                    var airburst = origin + slot.Launch.forward * 1.8f;
                    B3AArenaEffects.Streak("Arena-M replay ejection path", origin, airburst, .025f, Color.yellow, 0);
                    for (int i = -1; i <= 1; i++)
                        B3AArenaEffects.Streak("Arena-M replay directed fragment path", airburst, p + side * i * .4f, .012f, new Color(1, .7f, .3f), 0);
                }

                B3AReplayDebris.Build(shot.TypeInfo, p, incoming, false);
            }
            finally
            {
                B3AArenaEffects.ReplayRoot = null;
            }
        }

        Vector3 Point()
        {
            return terminal.ParentTransform != null ? terminal.ParentTransform.TransformPoint(terminal.LocalPosition) : terminal.WorldPosition;
        }

        internal void Animate(bool launch)
        {
            if (!AarController.InAar || root == null || terminal == null || !B3AArenaSettings.Current.effects)
                return;
            B3AArenaEffects.ReplayRoot = root.transform;
            try
            {
                if (launch)
                {
                    if (slot != null)
                        B3AArenaEffects.Launch(slot.Model, slot.Launch.position, slot.Launch.forward, selected.TypeInfo);
                }
                else
                {
                    if (slot != null)
                        B3AArenaEffects.Countermeasure(selected.TypeInfo, slot.Launch.position, slot.Launch.forward, Point());
                    B3AArenaEffects.Burst(selected.TypeInfo, Point(), terminal.InstantVector.normalized);
                }
            }
            finally
            {
                B3AArenaEffects.ReplayRoot = null;
            }
        }

        void LateUpdate()
        {
            if (!AarController.InAar)
            {
                if (selected != null)
                    Clear();
                return;
            }

            try
            {
                Resolve();
                var tree = treeField?.GetValue(AarController.Instance) as GHPC.DataStructures.Tree<NativeShotInfo>;
                var shot = tree?.root?.Data;
                if (!ReferenceEquals(shot, selected))
                    Select(shot);
                if (root == null)
                    return;
                string phase = phaseField != null && (bool)aarPlayback.GetValue(null) ? phaseField.GetValue(null).ToString() : "None";
                float clock = clockField != null ? (float)clockField.GetValue(null) : 0;
                Advance(phase, clock);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.gameObject.layer = AarController.ShowXray ? 15 : 0;
            }
            catch (Exception e)
            {
                Clear();
                enabled = false;
                ModLog.Info("[ARENA_M_REPLAY_FX] disabled optional overlay: " + e.Message);
            }
        }

        internal void Advance(string phase, float clock)
        {
            if (root == null)
                return;
            if (phase == "Fly" && previousPhase != "Fly")
            {
                launched = false;
                burst = false;
                ClearTransient();
            }

            if (phase == "Strike" && clock >= .35f && !launched)
            {
                launched = true;
                Animate(true);
            }

            if ((phase == "Hit" || phase == "Xray" || phase == "Record") && previousPhase == "Strike" && !burst)
            {
                if (!launched)
                {
                    launched = true;
                    Animate(true);
                }

                burst = true;
                Animate(false);
            }

            if (phase == "None" && previousPhase != "None")
                ClearTransient();
            foreach (var r in diagram.GetComponentsInChildren<Renderer>(true))
                r.forceRenderingOff = phase != "None";
            previousPhase = phase;
        }

        static void Release(GameObject obj)
        {
            obj.SetActive(false);
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        void ClearTransient()
        {
            if (root == null)
                return;
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                var child = root.transform.GetChild(i).gameObject;
                if (child != diagram)
                    Release(child);
            }
        }

        void Clear()
        {
            if (root != null)
                Release(root);
            root = null;
            diagram = null;
            selected = null;
            terminal = null;
            slot = null;
            previousPhase = "None";
            launched = burst = false;
        }

        void OnDisable()
        {
            Clear();
        }
    }
}

using System;
using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    // A sight candidate only: no lock state, persistent tracking or auto aim.
    internal sealed class SosnaTargetBox
    {
        internal Vehicle Candidate { get; private set; }

        float nextScan;
        internal void Clear()
        {
            Candidate = null;
            nextScan = 0;
        }

        internal Vehicle Acquire(Camera camera, Vehicle owner)
        {
            Scan(camera, owner, true);
            return Candidate;
        }

        // Armour plates (ours and GHPC's stock LateFollow armour) are detached
        // from the Vehicle hierarchy by design. A lock ray that hits such a
        // plate must still resolve to its owning vehicle, otherwise the target
        // becomes un-lockable from the front even with a clear view.
        Collider ownerCacheCollider;
        Vehicle ownerCacheVehicle;
        float ownerCacheUntil;
        Vehicle OwnerOf(Collider c)
        {
            if (c == null)
                return null;
            if (c == ownerCacheCollider && Time.unscaledTime < ownerCacheUntil)
                return ownerCacheVehicle;
            var v = ResolveOwner(c);
            ownerCacheCollider = c;
            ownerCacheVehicle = v;
            ownerCacheUntil = Time.unscaledTime + 1f;
            return v;
        }

        Vehicle ResolveOwner(Collider c)
        {
            var v = c.GetComponentInParent<Vehicle>();
            if (v != null)
                return v;
            foreach (var a in c.GetComponentsInParent<UniformArmor>(true))
                if (a != null && a.Unit is Vehicle uv)
                    return uv;
            foreach (var a in c.GetComponentsInParent<VariableArmor>(true))
                if (a != null && a.Unit is Vehicle vv)
                    return vv;
            var af = c.GetComponentInParent<ArmorFollower>();
            if (af != null)
            {
                var t = af.posTarget != null ? af.posTarget : af.rotTarget;
                if (t != null)
                {
                    v = t.GetComponentInParent<Vehicle>();
                    if (v != null)
                        return v;
                }
            }

            var lft = AccessTools.TypeByName("GHPC.Utility.LateFollow");
            if (lft != null)
            {
                var f = lft.GetField("ParentUnit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null)
                    foreach (var lf in c.GetComponentsInParent(lft, true))
                        if (f.GetValue(lf)is Vehicle lv)
                            return lv;
            }

            return null;
        }

        static bool IsEnemy(Vehicle v, Vehicle owner) => v != null && v != owner && v.Allegiance != GHPC.Faction.Neutral && v.Allegiance != owner.Allegiance && !v.Neutralized;
        // The old RaycastNonAlloc(128) silently rejected a lock when the ray
        // crossed more than 128 colliders. Normal candidate scanning is now a
        // single closest-hit ray (cheap); the 5x5 acquisition gate is only
        // cast when X is actually pressed.
        internal void Scan(Camera camera, Vehicle owner, bool force = false)
        {
            if (!force && Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + .1f;
            Candidate = null;
            if (camera == null || owner == null)
                return;
            if (!force)
            {
                if (Physics.Raycast(camera.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out var hit, 6000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var v = OwnerOf(hit.collider);
                    if (IsEnemy(v, owner))
                        Candidate = v;
                }

                return;
            }

            float radius = Screen.height * .012f;
            Vehicle best = null;
            float bestScore = float.MaxValue;
            for (int iy = -1; iy <= 1; iy++)
                for (int ix = -1; ix <= 1; ix++)
                {
                    float px = ix * radius, py = iy * radius;
                    var viewport = new Vector3(.5f + px / Screen.width, .5f + py / Screen.height, 0f);
                    if (!Physics.Raycast(camera.ViewportPointToRay(viewport), out var hit, 6000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;
                    var collider = hit.collider;
                    if (collider == null)
                        continue;
                    var vehicle = OwnerOf(collider);
                    if (!IsEnemy(vehicle, owner))
                        continue;
                    float score = ix * ix + iy * iy;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = vehicle;
                    }
                }

            Candidate = best;
        }

        internal string CenterHitInfo(Camera camera, Vehicle owner)
        {
            if (camera == null)
                return "noCamera";
            if (!Physics.Raycast(camera.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out var hit, 6000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return "noHit";
            var v = OwnerOf(hit.collider);
            return hit.collider.name + "/" + (v == null ? "noVehicle" : v.name) + " d=" + hit.distance.ToString("F0");
        }

        internal bool ScreenBounds(Camera camera, out Rect rect) => BoundsFor(Candidate, camera, out rect);
        Renderer[] eligibleRenderers;
        Vehicle rendererCacheTarget;
        float rendererCacheNext;
        Vehicle poseTarget;
        Transform poseRoot;
        Vector3 poseCenterLocal, poseExtents;
        float poseNext;
        bool poseValid;
        void RefreshRendererCache(Vehicle target)
        {
            var all = target.GetComponentsInChildren<Renderer>();
            var list = new System.Collections.Generic.List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null)
                    continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
                    continue;
                if (r.GetComponentInParent<Reticle.ReticleMesh>() != null)
                    continue;
                list.Add(r);
            }

            eligibleRenderers = list.ToArray();
            rendererCacheTarget = target;
            rendererCacheNext = Time.unscaledTime + 2f;
        }

        // The renderer bounds only need to be sampled a few times per second.
        // Between samples track the cached centre through the vehicle root so
        // aiming/lead stays smooth without walking every Renderer each frame.
        void RefreshPose(Vehicle target)
        {
            if (poseTarget == target && Time.unscaledTime < poseNext)
                return;
            if (eligibleRenderers == null || rendererCacheTarget != target || Time.unscaledTime >= rendererCacheNext)
                RefreshRendererCache(target);
            Bounds b = default(Bounds);
            bool found = false;
            for (int i = 0; i < eligibleRenderers.Length; i++)
            {
                var renderer = eligibleRenderers[i];
                if (renderer == null)
                    continue;
                if (!renderer.enabled || renderer.forceRenderingOff || renderer.bounds.size.sqrMagnitude > 900f)
                    continue;
                if (!found)
                {
                    b = renderer.bounds;
                    found = true;
                }
                else
                    b.Encapsulate(renderer.bounds);
            }

            bool had = poseTarget == target && poseValid && poseRoot != null;
            poseRoot = target.transform;
            if (found && poseRoot != null)
            {
                var sampled = poseRoot.InverseTransformPoint(b.center);
                if (had)
                {
                    // Blend the sampled pose instead of snapping: the box/aim
                    // centre then follows the target without 5 Hz jumps.
                    poseCenterLocal = Vector3.Lerp(poseCenterLocal, sampled, .45f);
                    poseExtents = Vector3.Lerp(poseExtents, b.extents, .45f);
                }
                else
                {
                    poseCenterLocal = sampled;
                    poseExtents = b.extents;
                }
            }

            poseTarget = target;
            poseValid = found;
            poseNext = Time.unscaledTime + .2f;
        }

        internal bool WorldBounds(Vehicle target, out Bounds bounds)
        {
            bounds = default(Bounds);
            if (target == null || target.Neutralized)
                return false;
            RefreshPose(target);
            if (!poseValid || poseRoot == null)
                return false;
            bounds = new Bounds(poseRoot.TransformPoint(poseCenterLocal), poseExtents);
            return true;
        }

        internal bool WorldCenter(Vehicle target, out Vector3 center)
        {
            center = Vector3.zero;
            if (target == null || target.Neutralized)
                return false;
            RefreshPose(target);
            if (!poseValid || poseRoot == null)
                return false;
            center = poseRoot.TransformPoint(poseCenterLocal);
            return true;
        }

        internal bool BoundsFor(Vehicle target, Camera camera, out Rect rect)
        {
            rect = default(Rect);
            if (!WorldBounds(target, out var bounds))
                return false;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = -min;
            for (int i = 0; i < 8; i++)
            {
                var p = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var s = camera.WorldToScreenPoint(p);
                if (s.z <= camera.nearClipPlane)
                    return false;
                var q = new Vector2(s.x, Screen.height - s.y);
                min = Vector2.Min(min, q);
                max = Vector2.Max(max, q);
            }

            var center = (min + max) * .5f;
            var size = Vector2.Max(max - min + Vector2.one * 8f, Vector2.one * 24f);
            min = Vector2.Max(Vector2.zero, center - size * .5f);
            max = Vector2.Min(new Vector2(Screen.width, Screen.height), center + size * .5f);
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return rect.width > 0 && rect.height > 0;
        }

        internal void Draw(Camera camera)
        {
            if (!ScreenBounds(camera, out var r))
                return;
            var old = GUI.color;
            GUI.color = Color.white;
            float t = Mathf.Max(1f, Screen.height / 1080f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}

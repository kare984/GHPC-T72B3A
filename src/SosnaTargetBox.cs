using System;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    // A sight candidate only: no lock state, persistent tracking or auto aim.
    internal sealed class SosnaTargetBox
    {
        readonly RaycastHit[] hits = new RaycastHit[128];
        static readonly Comparison<RaycastHit> Nearer = (a, b) => a.distance.CompareTo(b.distance);
        static readonly System.Collections.Generic.Comparer<RaycastHit> HitOrder = System.Collections.Generic.Comparer<RaycastHit>.Create(Nearer);
        internal Vehicle Candidate { get; private set; }

        float nextScan;
        internal void Clear()
        {
            Candidate = null;
            nextScan = 0;
        }

        internal void Scan(Camera camera, Vehicle owner)
        {
            if (Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + .05f;
            Candidate = null;
            int count = Physics.RaycastNonAlloc(camera.ViewportPointToRay(new Vector3(.5f, .5f, 0)), hits, 6000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // A saturated buffer cannot prove line of sight.
            if (count == hits.Length)
                return;
            Array.Sort(hits, 0, count, HitOrder);
            for (int i = 0; i < count; i++)
            {
                var collider = hits[i].collider;
                if (collider == null)
                    continue;
                var vehicle = collider.GetComponentInParent<Vehicle>();
                if (vehicle == owner)
                    continue;
                if (vehicle != null && vehicle.Allegiance != GHPC.Faction.Neutral && vehicle.Allegiance != owner.Allegiance && !vehicle.Neutralized)
                    Candidate = vehicle;
                break; // Terrain, buildings and friendlies occlude enemies too.
            }
        }

        internal bool ScreenBounds(Camera camera, out Rect rect)
        {
            rect = default(Rect);
            if (Candidate == null || Candidate.Neutralized)
                return false;
            Bounds bounds = default(Bounds);
            bool found = false;
            foreach (var renderer in Candidate.GetComponentsInChildren<Renderer>())
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
                    continue;
                if (!renderer.enabled || renderer.forceRenderingOff || renderer.bounds.size.sqrMagnitude > 900f)
                    continue;
                if (renderer.GetComponentInParent<Reticle.ReticleMesh>() != null)
                    continue;
                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                    bounds.Encapsulate(renderer.bounds);
            }

            if (!found)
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

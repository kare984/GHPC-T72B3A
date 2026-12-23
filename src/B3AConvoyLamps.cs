using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Vehicle;
using GHPC.Effects;
using UnityEngine;

namespace B3AMod
{
    [DefaultExecutionOrder(560)]
    internal sealed class B3AConvoyLamps : MonoBehaviour
    {
        // Centre and facing of the outer glass in ex_decor_11 mesh space.
        static readonly Vector3 Glass = new Vector3(.3773742f, .1779146f, .8731073f);
        static readonly Vector3 GlassNormal = new Vector3(.998900294f, -.009389607f, .045935094f).normalized;
        internal static readonly Vector3 Lens = new Vector3(.928451633f, 2.18208313f, -.444928885f);
        internal static readonly Vector3 Outward = new Vector3(.998900294f, .045935094f, .009389607f).normalized;
        internal static readonly Vector3[] Rear =
        {
            new Vector3(3.18878784f, 1.25641527f, -1.20142899f),
            new Vector3(3.10771866f, 1.24635839f, 1.25893593f)
        };
        static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo Values = typeof(MergedVehicleNumberControl).GetField("_allValues", F);
        readonly Dictionary<Renderer, bool> hidden = new Dictionary<Renderer, bool>();
        readonly Dictionary<Light, int> muted = new Dictionary<Light, int>();
        readonly Dictionary<Light, Renderer> fronts = new Dictionary<Light, Renderer>();
        readonly Renderer[] rearGlass = new Renderer[2];
        readonly Light[] rearGlow = new Light[2];
        LightBandExclusiveItem turretControl, hullControl, plateControl;
        MergedVehicleNumberControl numberSource;
        MeshFilter fixture;
        Renderer fixtureRenderer, turretGlass, numberFace;
        Light turretGlow;
        B3AStencil panel;
        Transform lensRoot, fallbackFrame, hullFrame;
        float next, nextFixture, nextDigits;
        int lastNumber = -1;
        bool complete;
        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<B3AConvoyLamps>() == null)
                v.gameObject.AddComponent<B3AConvoyLamps>();
        }

        static string Clean(string s) => s.Replace("(Clone)", "").Trim();
        internal bool Complete => fixture != null && hullFrame != null && turretControl != null && plateControl != null && hullControl != null && fronts.Count == 4 && muted.Count >= 4 && hidden.Count >= 3 && numberSource != null;

        void OnEnable()
        {
            Camera.onPreCull += BeforeDraw;
        }

        void OnDisable()
        {
            Camera.onPreCull -= BeforeDraw;
        }

        void BeforeDraw(Camera camera)
        {
            if (lensRoot != null)
                AlignLens();
        }

        void LateUpdate()
        {
            if (lensRoot != null)
                Sync();
            if (Time.unscaledTime < next || (complete && Complete))
                return;
            next = Time.unscaledTime + 1f;
            var frame = transform.Find("B3A_FINE_ERA_TURRET");
            if (frame == null)
                return;
            try
            {
                Install(GetComponent<Vehicle>(), frame);
                if (!complete && Complete)
                {
                    complete = true;
                    ModLog.Info("[B3A_CONVOY] turret dome and recessed stencil ready");
                }
            }
            catch (Exception e)
            {
                next = Time.unscaledTime + 10;
                ModLog.Info("[B3A_CONVOY] binding failed: " + e);
            }
        }

        static IEnumerable<T> References<T>(LightBandExclusiveItem controller, string cached, string serialized)
            where T : UnityEngine.Object
        {
            foreach (string name in new[]
            {
                cached,
                serialized
            }

            )
            {
                var array = typeof(LightBandExclusiveItem).GetField(name, F)?.GetValue(controller) as T[];
                if (array != null)
                    foreach (var item in array)
                        if (item != null)
                            yield return item;
            }
        }

        void FindFixture()
        {
            nextFixture = Time.unscaledTime + 1f;
            fixture = null;
            fixtureRenderer = null;
            foreach (var root in VehicleArmourScope.Roots(gameObject))
            {
                foreach (var model in root.GetComponentsInChildren<TurretYaw>(true))
                {
                    foreach (var mesh in model.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mesh.name != "ex_decor_11" || mesh.sharedMesh == null || !mesh.gameObject.activeSelf)
                            continue;
                        if (gameObject.activeInHierarchy && !mesh.gameObject.activeInHierarchy)
                            continue;
                        var renderer = mesh.GetComponent<Renderer>();
                        if (renderer == null || !renderer.enabled)
                            continue;
                        fixture = mesh;
                        fixtureRenderer = renderer;
                        return;
                    }
                }
            }
        }

        void AlignLens()
        {
            if ((fixture == null || fixtureRenderer == null || !fixtureRenderer.enabled || !fixture.gameObject.activeSelf || (!fixture.gameObject.activeInHierarchy && gameObject.activeInHierarchy)) && Time.unscaledTime >= nextFixture)
                FindFixture();
            // Recover the moving fixture when the visual prefab is swapped.
            // Its authored glass, not a second rotating frame, defines the pose.
            if (fixture != null)
            {
                var t = fixture.transform;
                lensRoot.SetPositionAndRotation(t.TransformPoint(Glass), Quaternion.LookRotation(t.TransformDirection(GlassNormal), t.TransformDirection(Vector3.forward)));
            }
            else if (fallbackFrame != null)
            {
                lensRoot.SetPositionAndRotation(fallbackFrame.TransformPoint(Lens), Quaternion.LookRotation(fallbackFrame.TransformDirection(Outward), fallbackFrame.up));
            }
        }

        static Transform Child(Transform parent, string name, Vector3 point, Vector3 normal)
        {
            var t = new GameObject("B3A " + name).transform;
            t.SetParent(parent, false);
            t.localPosition = point;
            t.localRotation = Quaternion.LookRotation(normal, Vector3.up);
            t.localScale = Vector3.one / Mathf.Max(.00001f, Mathf.Abs(parent.lossyScale.x));
            return t;
        }

        static Renderer Surface(Transform parent, string name, Mesh mesh, float width, float depth, int tint)
        {
            var t = Child(parent, name, Vector3.forward * depth, Vector3.forward);
            t.localScale *= width;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = ConvoyArtwork.Surface(tint, tint == 1 || tint == 2);
            return r;
        }

        static Light Glow(Transform parent, float size)
        {
            var l = Child(parent, "convoy glow", Vector3.forward * (size * .14f), Vector3.forward).gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, .07f, .025f);
            l.intensity = .48f;
            l.range = size * 2.1f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        void Build(Transform frame, Transform hull)
        {
            fallbackFrame = frame;
            if (lensRoot == null)
            {
                lensRoot = Child(transform, "convoy lens", Vector3.zero, Vector3.forward);
                // Coordinates measured in this model's ex_decor_11 frame. The red
                // marker on the turret casting has its own axis above the number box.
                var marker = new Vector3(.00475f, .11963f, -.09935f);
                var normal = new Vector3(.00939f, -.04594f, .9989f).normalized;
                turretGlass = Surface(lensRoot, "turret red", ConvoyArtwork.TurretLens(), 1, 0, 3);
                turretGlass.transform.localPosition = marker;
                turretGlass.transform.localRotation = Quaternion.LookRotation(normal, Vector3.up);
                turretGlow = Glow(lensRoot, .044f);
                turretGlow.transform.localPosition = marker + normal * .024f;
                // Glass is at -15.1 mm, inside face of the mask at -11.4 to -10.2 mm.
                panel = new B3AStencil();
                numberFace = Surface(lensRoot, "convoy number", panel.mesh, 1f, -.0128f, 0);
                numberFace.transform.localPosition += Vector3.right * .00054f;
                numberFace.sharedMaterial = panel.Surface(false);
                numberFace.enabled = false;
            }

            if (fixture == null)
                FindFixture();
            if (hull == null || hull == hullFrame)
                return;
            hullFrame = hull;
            for (int i = 0; i < 2; i++)
            {
                if (rearGlass[i] != null)
                    Destroy(rearGlass[i].transform.parent.gameObject);
                var t = Child(hull, "rear marker " + i, Rear[i] + Vector3.right * .0045f, Vector3.right);
                rearGlass[i] = Surface(t, "rear red", ConvoyArtwork.Lens(), .046f, 0, 0);
                rearGlow[i] = Glow(t, .046f);
            }
        }

        void Hide(Renderer r)
        {
            if (r == null)
                return;
            if (!hidden.ContainsKey(r))
                hidden.Add(r, r.forceRenderingOff);
            r.forceRenderingOff = true;
        }

        void Bind(LightBandExclusiveItem c)
        {
            string name = Clean(c.name);
            bool turret = name == "turret marker lamps", hull = name == "GST Markers";
            bool plate = name == "Convoy Lights control" || name == "Convoy Lights meshes";
            if (!turret && !hull && !plate)
                return;
            if (turret)
                turretControl = c;
            if (plate)
                plateControl = c;
            if (hull)
                hullControl = c;
            foreach (var r in References<Renderer>(c, "_renderers", "Renderers"))
            {
                string key = Clean(r.name);
                if ((key == "Object001" && (hull || plate)) || (plate && key == "convoy number lights") || (key == "GST emission" && hull && hullFrame != null))
                    Hide(r);
            }

            if (plate && c.InverseObject != null && Clean(c.InverseObject.name).StartsWith("convoy number lights", StringComparison.Ordinal))
                foreach (var r in c.InverseObject.GetComponentsInChildren<Renderer>(true))
                    Hide(r);
            foreach (var l in References<Light>(c, "_lights", "Lights"))
            {
                string key = Clean(l.name);
                if ((turret && (key == "GST light red" || key == "numbers glow")) || (hull && hullFrame != null && key.StartsWith("GST light red", StringComparison.Ordinal)))
                {
                    if (!muted.ContainsKey(l))
                        muted.Add(l, l.cullingMask);
                    l.cullingMask = 0;
                }

                // Front and rear emitters originally shared a renderer. Keep the front
                // point lights in place and draw independent green and amber lenses.
                if (!hull || hullFrame == null || fronts.ContainsKey(l))
                    continue;
                bool green = key.StartsWith("GST light green", StringComparison.Ordinal);
                if (!green && !key.StartsWith("GST light yellow", StringComparison.Ordinal))
                    continue;
                var pos = transform.InverseTransformPoint(l.transform.position);
                var outward = green ? Vector3.forward : Vector3.right * Mathf.Sign(pos.x);
                var mount = Child(transform, green ? "front green" : "side amber", pos - outward * .02f, outward);
                fronts.Add(l, Surface(mount, "front marker", ConvoyArtwork.Lens(), .042f, 0, green ? 1 : 2));
            }
        }

        internal static int Install(Vehicle owner, Transform frame)
        {
            var adapter = owner.GetComponent<B3AConvoyLamps>() ?? owner.gameObject.AddComponent<B3AConvoyLamps>();
            adapter.Build(frame, owner.transform.Find("B3A_FINE_ERA_HULL"));
            var controls = VehicleArmourScope.Components(owner.gameObject, typeof(LightBandExclusiveItem)).Cast<LightBandExclusiveItem>().Concat(owner.GetComponentsInChildren<GHPC.Equipment.EquipmentManager>(true).SelectMany(e => (e.AllLamps ?? new GHPC.Equipment.Lamps.LampInfo[0]).Where(i => i != null).SelectMany(i => i.Lamps ?? new LightBandExclusiveItem[0]))).Where(c => c != null).Distinct();
            foreach (var control in controls)
                adapter.Bind(control);
            foreach (var nc in owner.GetComponentsInChildren<MergedVehicleNumberControl>(true))
            {
                if (nc.Meshes == null || !nc.Meshes.Any(m => m != null && Clean(m.name) == "convoy number lights"))
                    continue;
                adapter.numberSource = nc;
                adapter.nextDigits = 0;
                foreach (var mf in nc.Meshes)
                    if (mf != null && Clean(mf.name).StartsWith("convoy number lights", StringComparison.Ordinal))
                        adapter.Hide(mf.GetComponent<Renderer>());
                break;
            }

            adapter.Sync();
            return adapter.hidden.Count + adapter.muted.Count;
        }

        void RefreshNumber()
        {
            if (Time.unscaledTime < nextDigits)
                return;
            nextDigits = Time.unscaledTime + 1;
            var digits = numberSource == null ? null : Values?.GetValue(numberSource) as int[];
            if (digits == null || digits.Length != 3 || digits[0] < 0 || digits[0] > 9 || digits[1] < 0 || digits[1] > 9 || digits[2] < 0 || digits[2] > 9)
            {
                numberFace.enabled = false;
                lastNumber = -1;
                return;
            }

            int id = 100 * digits[0] + 10 * digits[1] + digits[2];
            if (lastNumber == id)
                return;
            panel.Stamp(digits);
            lastNumber = id;
            numberFace.enabled = true;
        }

        static bool Lit(LightBandExclusiveItem c) => c != null && c.enabled && c.SwitchedOn;
        static void Show(Renderer r, int tint, bool on)
        {
            var mat = ConvoyArtwork.Surface(tint, on);
            if (r.sharedMaterial != mat)
                r.sharedMaterial = mat;
        }

        internal void Sync()
        {
            if (lensRoot == null)
                return;
            AlignLens();
            RefreshNumber();
            bool inspecting = GHPC.AarController.ShowXray;
            turretGlass.forceRenderingOff = numberFace.forceRenderingOff = inspecting;
            bool turret = !inspecting && Lit(turretControl), rear = !inspecting && Lit(hullControl);
            Show(turretGlass, 3, turret);
            var plateMaterial = panel.Surface(turret && Lit(plateControl));
            if (numberFace.sharedMaterial != plateMaterial)
                numberFace.sharedMaterial = plateMaterial;
            turretGlow.enabled = turret;
            for (int i = 0; i < 2; i++)
                if (rearGlass[i] != null)
                {
                    rearGlass[i].forceRenderingOff = inspecting;
                    Show(rearGlass[i], 0, rear);
                    rearGlow[i].enabled = rear;
                }

            foreach (var item in fronts)
                if (item.Key != null && item.Value != null)
                    item.Value.enabled = rear && item.Key.enabled;
            foreach (var item in hidden)
                if (item.Key != null && !item.Key.forceRenderingOff)
                    item.Key.forceRenderingOff = true;
        }

        void OnDestroy()
        {
            foreach (var item in hidden)
                if (item.Key != null)
                    item.Key.forceRenderingOff = item.Value;
            foreach (var item in muted)
                if (item.Key != null)
                    item.Key.cullingMask = item.Value;
            panel?.Release();
            if (lensRoot != null)
                Destroy(lensRoot.gameObject);
            foreach (var r in rearGlass)
                if (r != null)
                    Destroy(r.transform.parent.gameObject);
            foreach (var r in fronts.Values)
                if (r != null)
                    Destroy(r.transform.parent.gameObject);
        }
    }
}

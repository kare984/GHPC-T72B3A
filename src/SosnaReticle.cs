using System;
using System.IO;
using System.IO.Compression;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Reticle;
using TMPro;
using UnityEngine;

namespace B3AMod
{
    internal static class SosnaReticle
    {
        static float Scalar(string block, string key, float fallback)
        {
            var m = Regex.Match(block, @"\b" + key + @"\s*:[ri]\s*=\s*([-+\d.eE]+)", RegexOptions.IgnoreCase);
            return m.Success ? float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : fallback;
        }

        static float[] Values(string block, string key, int count)
        {
            var m = Regex.Match(block, @"\b" + key + @"\s*:p[24]\s*=\s*([-+\d.eE,\s]+)", RegexOptions.IgnoreCase);
            if (!m.Success)
                return null;
            var values = m.Groups[1].Value.Split(',');
            if (values.Length < count)
                return null;
            var result = new float[count];
            for (int i = 0; i < count; i++)
                if (!float.TryParse(values[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out result[i]))
                    return null;
            return result;
        }

        static IEnumerable<ReticleTree.TransformElement> Elements(ReticleSO tree)
        {
            if (tree == null)
                yield break;
            var stack = new Stack<ReticleTree.TransformElement>();
            foreach (var p in tree.planes)
                foreach (var e in p.elements)
                    stack.Push(e);
            while (stack.Count > 0)
            {
                var e = stack.Pop();
                yield return e;
                if (e is ReticleTree.GroupBase g)
                    foreach (var c in g.elements)
                        stack.Push(c);
            }
        }

        internal static ReticleSO Build(string path, bool thermal, ReticleSO fontHost, bool skipMoving = false, string name = null, bool movingOnly = false)
        {
            string file = Path.GetFileName(path);
            if (File.Exists(path))
            {
                try
                {
                    return Parse(File.ReadAllText(path), thermal, fontHost, skipMoving, name, movingOnly);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException ||
                                          e is OverflowException || e is InvalidDataException)
                {
                    ModLog.Info("[SOSNARETICLE] Cannot read " + file + " (" + e.GetType().Name + ")");
                }
            }
            // Keep user overrides in Sights. An incomplete installation still
            // gets the matching Sosna or 1A40 artwork for this channel and round.
            ModLog.Info("[SOSNARETICLE] Using embedded " + file);
            using (var source = typeof(SosnaReticle).Assembly.GetManifestResourceStream("B3A.Sights." + file))
            using (var data = new GZipStream(source ?? throw new FileNotFoundException(file), CompressionMode.Decompress))
            using (var reader = new StreamReader(data))
                return Parse(reader.ReadToEnd(), thermal, fontHost, skipMoving, name, movingOnly);
        }

        static ReticleSO Parse(string raw, bool thermal, ReticleSO fontHost, bool skipMoving, string name, bool movingOnly)
        {
            // The source's animated 0000 glyphs are replaced by the actual game
            // range readout; War Thunder radial-movement scripts are not executed.
            if (thermal)
            {
                int footer = raw.IndexOf("drawQuads", StringComparison.OrdinalIgnoreCase);
                if (footer >= 0)
                    raw = raw.Substring(0, footer);
            } // Keep original aim/frame strokes; live multilingual footer replaces static glyphs.

            raw = Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline);
            raw = Regex.Replace(raw, @"//[^\r\n]*", "");
            float factor = thermal ? 1f : Mathf.PI / 3f;
            var thousandth = Regex.Match(raw, @"thousandth:t\s*=\s*([^\r\n;]+)");
            if (thousandth.Success && thousandth.Groups[1].Value.IndexOf("real", StringComparison.OrdinalIgnoreCase) >= 0)
                factor = 1f;
            var tree = ScriptableObject.CreateInstance<ReticleSO>();
            tree.name = name ?? (thermal ? "B3A_Sosna_TV_nofov" : "B3A_Sosna_day_NOFOV");
            tree.lights.Add(new ReticleTree.Light { type = ReticleTree.Light.Type.Powered, color = new RGB(1, 1, 1) });
            tree.lights.Add(new ReticleTree.Light { type = ReticleTree.Light.Type.NightIllumination, color = new RGB(1, 0, 0) });
            var plane = new ReticleTree.FocalPlane(thermal ? ReticleTree.FocalPlane.Type.Second : ReticleTree.FocalPlane.Type.First)
            {
                elements = new List<ReticleTree.TransformElement>()
            };
            tree.planes.Add(plane);
            var group = new ReticleTree.Angular(Vector2.zero, null, ReticleTree.GroupBase.Alignment.Boresight)
            {
                name = "Sosna fixed aiming mark"
            };
            plane.elements.Add(group);
            TMP_FontAsset font = null;
            foreach (var e in Elements(fontHost))
                if (e is ReticleTree.Text t && t.font != null)
                {
                    font = t.font;
                    break;
                }

            if (font == null && TMP_Settings.instance != null)
                font = TMP_Settings.defaultFontAsset;
            Action<Vector2, Vector2, float> line = (a, b, width) =>
            {
                if ((b - a).sqrMagnitude < .0000001f)
                    return;
                var stroke = new ReticleTree.Line((a + b) * .5f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, (b - a).magnitude, width, 0, group);
                stroke.position = new ReticleTree.Position((a.x + b.x) * .5f, (a.y + b.y) * .5f, AngularLength.AngularUnit.MRAD);
                stroke.length = new AngularLength((b - a).magnitude, AngularLength.AngularUnit.MRAD);
                stroke.thickness = new AngularLength(width, AngularLength.AngularUnit.MRAD);
                stroke.visualType = thermal ? ReticleTree.VisualElement.Type.ReflectedAdditive : ReticleTree.VisualElement.Type.Painted;
                stroke.illumination = thermal ? ReticleTree.Light.Type.Powered : ReticleTree.Light.Type.None;
                group.elements.Add(stroke);
            };
            int unsupportedText = 0;
            bool wtMode = skipMoving || movingOnly;
            // The screen reticle raster is written top-down into a Texture2D whose
            // pixel row 0 is the bottom row, so the final image is vertically
            // flipped once. WT sight files are already y-down, so do not flip here
            // a second time (doing so turned the whole 1A40 reticle upside down).
            float ys = 1f;
            foreach (Match m in Regex.Matches(raw, @"\b(line|quad|circle|text)\s*\{([^{}]*)\}", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            {
                string body = m.Groups[2].Value;
                bool thousandthFlag = Regex.IsMatch(body, @"thousandth:b\s*=\s*yes", RegexOptions.IgnoreCase) || (wtMode && Regex.IsMatch(body, @"thousandth:b\s*=\s*true", RegexOptions.IgnoreCase));
                if (!thousandthFlag)
                    continue;
                bool moving = Regex.IsMatch(body, @"move:b\s*=\s*yes", RegexOptions.IgnoreCase);
                if (skipMoving && moving && !movingOnly)
                    continue;
                if (movingOnly && !moving)
                    continue;
                string kind = m.Groups[1].Value.ToLowerInvariant();
                // War Thunder uses quads as filled masks; the screen-overlay
                // renderer only draws strokes, and one 58 mrad quad becomes a
                // giant blob, so backup reticles keep strokes only.
                if (wtMode && kind == "quad")
                    continue;
                if (movingOnly && kind != "line")
                    continue;
                if (kind == "line")
                {
                    var v = Values(body, "line", 4);
                    if (v != null)
                        line(new Vector2(v[0], v[1] * ys) * factor, new Vector2(v[2], v[3] * ys) * factor, movingOnly ? .13f : .10f);
                }
                else if (kind == "quad")
                {
                    var a = Values(body, "tl", 2);
                    var b = Values(body, "tr", 2);
                    var c = Values(body, "br", 2);
                    var d = Values(body, "bl", 2);
                    if (a == null || b == null || c == null || d == null)
                        continue;
                    var tl = new Vector2(a[0], a[1]) * factor;
                    var tr = new Vector2(b[0], b[1]) * factor;
                    var br = new Vector2(c[0], c[1]) * factor;
                    var bl = new Vector2(d[0], d[1]) * factor;
                    if ((tr - tl).sqrMagnitude >= (bl - tl).sqrMagnitude)
                        line((tl + bl) * .5f, (tr + br) * .5f, (bl - tl).magnitude);
                    else
                        line((tl + tr) * .5f, (bl + br) * .5f, (tr - tl).magnitude);
                }
                else if (kind == "circle")
                {
                    var p = Values(body, "pos", 2);
                    var arc = Values(body, "segment", 2);
                    if (p == null || arc == null)
                        continue;
                    var centre = new Vector2(p[0] * factor, p[1] * factor * ys);
                    float radius = Scalar(body, "diameter", 0) * .5f * factor;
                    int steps = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(arc[1] - arc[0]) / 6));
                    for (int j = 0; j < steps; j++)
                    {
                        float x = Mathf.Lerp(arc[0], arc[1], j / (float)steps) * Mathf.Deg2Rad, y = Mathf.Lerp(arc[0], arc[1], (j + 1) / (float)steps) * Mathf.Deg2Rad;
                        line(centre + new Vector2(Mathf.Cos(x), Mathf.Sin(x)) * radius, centre + new Vector2(Mathf.Cos(y), Mathf.Sin(y)) * radius, wtMode ? .10f : Mathf.Max(.08f, Scalar(body, "size", 1) * .1f));
                    }
                }
                else
                {
                    var value = Regex.Match(body, "text:t\\s*=\\s*(?:\"([^\"]*)\"|([^;]*))", RegexOptions.IgnoreCase);
                    var p = Values(body, "pos", 2);
                    if (!value.Success || p == null || font == null)
                        continue;
                    string content = value.Groups[1].Success ? value.Groups[1].Value : value.Groups[2].Value.Trim();
                    if (wtMode && content.IndexOf('〇') >= 0)
                        continue;
                    if (content.IndexOfAny(new[] { '〓', '━', '█' }) >= 0)
                        continue;
                    bool hasGlyphs = true;
                    foreach (char ch in content)
                        if (!font.HasCharacter(ch))
                            hasGlyphs = false;
                    if (!hasGlyphs)
                    {
                        unsupportedText++;
                        continue;
                    }

                    var text = new ReticleTree.Text(new Vector2(p[0] * factor, p[1] * factor * ys), 0, content, Scalar(body, "size", 1), TextAlignmentOptions.Center, group)
                    {
                        font = font
                    };
                    text.position = new ReticleTree.Position(p[0] * factor, p[1] * factor * ys, AngularLength.AngularUnit.MRAD);
                    text.visualType = thermal ? ReticleTree.VisualElement.Type.ReflectedAdditive : ReticleTree.VisualElement.Type.Painted;
                    text.illumination = thermal ? ReticleTree.Light.Type.Powered : ReticleTree.Light.Type.None;
                    group.elements.Add(text);
                }
            }

            if (group.elements.Count < 19)
            {
                UnityEngine.Object.Destroy(tree);
                throw new InvalidDataException("Sight has too few valid strokes");
            }
            ModLog.Info("[SOSNARETICLE] " + tree.name + " elements=" + group.elements.Count + " unsupportedFontLabels=" + unsupportedText + " originalScreenMasksOmitted=1");
            return tree;
        }

        internal static void Apply(ReticleMesh mesh, ReticleSO tree)
        {
            if (mesh == null)
                throw new InvalidDataException("Missing native reticle mesh");
            mesh.reticleSO = tree;
            typeof(ReticleMesh).GetField("SMR", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(mesh, null);
            mesh.Load();
            var renderer = mesh.GetComponent<SkinnedMeshRenderer>();
            if (renderer == null || renderer.sharedMesh == null || renderer.sharedMesh.vertexCount == 0)
                throw new InvalidDataException("Native Sosna reticle mesh generation failed");
            mesh.SetLight(ReticleTree.Light.Type.Powered, 1);
        }
    }
}

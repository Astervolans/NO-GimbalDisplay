using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace GimbalDisplay
{
    /// <summary>
    /// Diagnostic (Advanced.OverlayTest): draws a green additive ribbon on an overlay canvas and puts
    /// a translucent red "native HUD" rectangle on a canvas one sorting order higher. The screenshot
    /// shows whether (1) the additive material renders on the canvas and (2) the higher-order canvas
    /// stays on top of the overlay.
    /// </summary>
    internal sealed class OverlayTestHarness : MonoBehaviour
    {
        public static bool Running { get; private set; }

        private string _directory;

        public static void Begin(string directory)
        {
            if (Running) return;
            Running = true;

            var go = new GameObject("GimbalDisplay.OverlayTest");
            go.hideFlags = HideFlags.HideAndDontSave;
            var harness = go.AddComponent<OverlayTestHarness>();
            harness._directory = directory;
            harness.StartCoroutine(harness.Run());
        }

        private IEnumerator Run()
        {
            for (int i = 0; i < 120 && OverlayMaterial.ShaderName == "<none>"; i++)
            {
                yield return null;
            }

            if (OverlayMaterial.ShaderName == "<none>")
            {
                Plugin.Log.LogWarning("Overlay test aborted: no usable shader.");
                Finish();
                yield break;
            }

            // Our overlay canvas: order 100.
            var ours = new GameObject("GimbalDisplay.TestOverlay") { hideFlags = HideFlags.HideAndDontSave };
            var canvas = ours.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            Stretch(ours.GetComponent<RectTransform>());

            var lines = new GameObject("Lines");
            lines.transform.SetParent(ours.transform, false);
            var linesRect = lines.AddComponent<RectTransform>();
            Stretch(linesRect);
            linesRect.pivot = Vector2.zero;

            var graphic = lines.AddComponent<OverlayGraphic>();
            graphic.raycastTarget = false;
            graphic.color = Color.white;

            Material material = OverlayMaterial.Create();
            if (material != null) graphic.material = material;

            BuildPattern(graphic);
            graphic.Commit();

            // "Native HUD" stand-in, one sorting order higher: a translucent red rectangle.
            var hud = new GameObject("GimbalDisplay.TestHud") { hideFlags = HideFlags.HideAndDontSave };
            var hudCanvas = hud.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 101;
            Stretch(hud.GetComponent<RectTransform>());

            var redObject = new GameObject("Red");
            redObject.transform.SetParent(hud.transform, false);
            var red = redObject.AddComponent<RawImage>();
            red.texture = Texture2D.whiteTexture;
            red.color = new Color(1f, 0f, 0f, 0.65f);
            Stretch(red.GetComponent<RectTransform>());
            red.GetComponent<RectTransform>().anchorMin = new Vector2(0.5f, 0.5f);
            red.GetComponent<RectTransform>().anchorMax = new Vector2(0.5f, 0.5f);
            red.GetComponent<RectTransform>().sizeDelta = new Vector2(900f, 220f);
            red.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;

            yield return new WaitForSecondsRealtime(0.8f);

            Plugin.Log.LogInfo("Overlay test: canvas order=" + canvas.sortingOrder
                               + ", hud stand-in order=" + hudCanvas.sortingOrder
                               + ", shader=" + (material != null ? material.shader.name : "<none>"));

            Capture(Path.Combine(_directory, "overlay-test.png"));

            Destroy(material);
            Destroy(ours);
            Destroy(hud);
            Finish();
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void Finish()
        {
            Running = false;
            Destroy(gameObject);
        }

        private static void BuildPattern(OverlayGraphic graphic)
        {
            graphic.Clear();

            float width = Screen.width;
            float height = Screen.height;
            var center = new Vector2(width * 0.5f, height * 0.5f);
            float radius = Mathf.Min(width, height) * 0.24f;
            var color = new Color32(0, 255, 0, 255);

            // Circle (rounded outline).
            var circle = new List<Vector2>(180);
            const int steps = 180;
            for (int i = 0; i < steps; i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                circle.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }

            HudRibbon.Add(circle, true, color, 2f, true, graphic.Vertices, graphic.Colors, graphic.Triangles);

            // Sharp-cornered square made of four separate runs, each shortened by 2 px at both ends:
            // this simulates the split outlines of the real renderer and must be stitched into one
            // continuous ribbon (gap is below the direction-space stitch tolerance).
            var corner = new[]
            {
                center + new Vector2(-radius * 0.75f, radius * 0.35f),
                center + new Vector2(-radius * 0.15f, radius * 0.35f),
                center + new Vector2(-radius * 0.15f, radius * 0.85f),
                center + new Vector2(-radius * 0.75f, radius * 0.85f),
            };
            var squareRuns = new List<RibbonRun>(4);
            for (int edge = 0; edge < 4; edge++)
            {
                Vector2 a = corner[edge];
                Vector2 b = corner[(edge + 1) % 4];
                Vector2 direction = (b - a).normalized;
                var run = new RibbonRun();
                run.Points.Add(a + direction * 2f);
                run.Points.Add(b - direction * 2f);
                run.StartDirection = ToDirection(run.Points[0]);
                run.EndDirection = ToDirection(run.Points[1]);
                squareRuns.Add(run);
            }

            HudRibbon.AddChained(squareRuns, color, 2f, true, graphic.Vertices, graphic.Colors, graphic.Triangles);

            // Straight run.
            var line = new List<Vector2>
            {
                center + new Vector2(-radius * 1.3f, -radius * 0.7f),
                center + new Vector2(radius * 1.3f, -radius * 0.7f),
            };
            HudRibbon.Add(line, false, color, 2f, true, graphic.Vertices, graphic.Colors, graphic.Triangles);
        }

        private static Vector3 ToDirection(Vector2 point)
        {
            return new Vector3(point.x / 100f, point.y / 100f, 0f);
        }

        /// <summary>Capture the backbuffer and encode it ourselves so the diagnostic always writes a file.</summary>
        private static void Capture(string path)
        {
            try
            {
                Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
                if (texture == null)
                {
                    Plugin.Log.LogWarning("Overlay test: capture returned no texture.");
                    return;
                }

                byte[] png = ImageConversion.EncodeToPNG(texture);
                UnityEngine.Object.Destroy(texture);

                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllBytes(path, png);
                Plugin.Log.LogInfo("Overlay test screenshot: " + path + " (" + png.Length + " bytes)");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogWarning("Overlay test capture failed: " + exception);
            }
        }
    }
}
